using System.Security.Cryptography;
using System.Text.Json;

namespace Chronikologio.Core;

/// <summary>Read-only pinned authority review. No automatic local identity assignment.
/// Raw Wikidata time strings and calendar model are retained, never invented civil dates.</summary>
public sealed class AuthorityReview
{
    public const string SnapshotSha="9c252c675fd557e073fc4f14a580a7939c7a100f17b2cc59219af515b1e47a76";
    public const string ExpansionSha="1dcbfb105a33035060d5d03f3978772aa631a248082da7a029fdba827d1eb80a";
    public const int MaxBytes=8*1024*1024;
    public sealed record Claim(string Property,string Rank,string Value,int? Precision,string Calendar,int References,int Qualifiers,string StatementId);
    public sealed record Person(string Id,long Revision,string Greek,string English,IReadOnlyList<Claim> Claims)
    {
        public string Label(string language)=>(language=="en"?English:Greek) is {Length:>0} name?name:(Greek.Length>0?Greek:English);
        public string Url=>"https://www.wikidata.org/wiki/"+Id;
        public string RevisionUrl=>"https://www.wikidata.org/w/index.php?title="+Id+"&oldid="+Revision.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
    public IReadOnlyList<Person> People{get;}
    private AuthorityReview(IReadOnlyList<Person> people)=>People=people;
    private static void Unique(JsonElement element)
    {
        if(element.ValueKind==JsonValueKind.Object)
        {
            var names=new HashSet<string>(StringComparer.Ordinal);
            foreach(var p in element.EnumerateObject())
            {if(!names.Add(p.Name))throw new InvalidDataException("Duplicate authority field.");Unique(p.Value);}
        }
        else if(element.ValueKind==JsonValueKind.Array)foreach(var x in element.EnumerateArray())Unique(x);
    }
    private static string String(JsonElement e,string key,int max=512)
    {
        if(!e.TryGetProperty(key,out var p))return "";
        var value=p.GetString()??"";
        if(value.Length>max||value.Any(char.IsControl))throw new InvalidDataException("Invalid authority text.");
        return value;
    }
    private static bool Qid(string id)=>id.Length is >=2 and <=20&&id[0]=='Q'&&id[1]!='0'&&id.Skip(1).All(char.IsAsciiDigit);
    public static AuthorityReview ReadPinned(string path)
    {
        using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(stream.Length<=0||stream.Length>MaxBytes)throw new InvalidDataException("Invalid authority file length.");
        var bytes=new byte[(int)stream.Length];stream.ReadExactly(bytes);
        var hash=Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        if(stream.ReadByte()!=-1||hash is not (SnapshotSha or ExpansionSha))
            throw new InvalidDataException("Authority snapshot hash mismatch.");
        return Parse(bytes);
    }
    public static AuthorityReview Combine(AuthorityReview first,AuthorityReview additional)
    {
        var people=first.People.Concat(additional.People).ToArray();
        if(people.Length>500||people.Select(p=>p.Id).Distinct(StringComparer.Ordinal).Count()!=people.Length)
            throw new InvalidDataException("Duplicate or oversized combined authority catalogue.");
        return new AuthorityReview(Array.AsReadOnly(people));
    }
    public static AuthorityReview ReadCombined(string first,string additional)
        =>Combine(ReadPinned(first),ReadPinned(additional));
    public AuthorityReview WithOptionalPinnedExpansion(string? path,out string? warning)
    {
        warning=null;
        if(path is null||!File.Exists(path))return this;
        try{return Combine(this,ReadPinned(path));}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
        {warning=ex.Message;return this;}
    }
    internal static AuthorityReview Parse(byte[] bytes)
    {
        if(bytes.Length<=0||bytes.Length>MaxBytes)throw new InvalidDataException("Invalid authority file length.");
        try
        {
            using var doc=JsonDocument.Parse(bytes,new JsonDocumentOptions{MaxDepth=48});
            Unique(doc.RootElement);
            var people=new List<Person>();var ids=new HashSet<string>(StringComparer.Ordinal);
            foreach(var row in doc.RootElement.EnumerateArray())
            {
                var id=String(row,"id",20);var revision=row.GetProperty("revision").GetInt64();
                if(!Qid(id)||!ids.Add(id)||revision<=0||people.Count>=500)throw new InvalidDataException("Invalid authority identity.");
                var labels=row.GetProperty("labels");var el=String(labels,"el",300);var en=String(labels,"en",300);
                if(string.IsNullOrWhiteSpace(el)&&string.IsNullOrWhiteSpace(en))throw new InvalidDataException("Missing authority label.");
                var claims=new List<Claim>();bool human=false;
                foreach(var p in row.GetProperty("claims").EnumerateObject())
                {
                    if(p.Name is not ("P31" or "P569" or "P570" or "P106" or "P19" or "P20")||p.Value.GetArrayLength()>500)
                        throw new InvalidDataException("Unsupported authority property.");
                    foreach(var c in p.Value.EnumerateArray())
                    {
                        var rank=String(c,"rank",20);var snak=c.GetProperty("mainsnak");
                        if(rank is not ("preferred" or "normal" or "deprecated")||String(snak,"property",20)!=p.Name)
                            throw new InvalidDataException("Invalid authority claim.");
                        var value=String(snak,"snaktype",20);int? precision=null;string calendar="";
                        if(snak.TryGetProperty("datavalue",out var dv))
                        {
                            var v=dv.GetProperty("value");
                            if(p.Name is "P569" or "P570")
                            {
                                value=String(v,"time",80);calendar=String(v,"calendarmodel",160);
                                precision=v.GetProperty("precision").GetInt32();
                                if(precision is <0 or >14||value.Length==0||calendar.Length==0)throw new InvalidDataException("Invalid authority time.");
                            }
                            else
                            {
                                value=String(v,"id",20);if(!Qid(value))throw new InvalidDataException("Invalid entity reference.");
                                if(p.Name=="P31"&&value=="Q5"&&rank!="deprecated")human=true;
                            }
                        }
                        int refs=c.TryGetProperty("references",out var r)?r.GetArrayLength():0;
                        int qualifiers=c.TryGetProperty("qualifiers",out var q)?q.EnumerateObject().Count():0;
                        claims.Add(new(p.Name,rank,value,precision,calendar,refs,qualifiers,String(c,"id",200)));
                    }
                }
                if(!human)throw new InvalidDataException("Authority is not a recorded human candidate.");
                people.Add(new(id,revision,el,en,claims.AsReadOnly()));
            }
            if(people.Count==0)throw new InvalidDataException("Empty authority review.");
            return new(people.AsReadOnly());
        }
        catch(Exception ex) when(ex is JsonException or InvalidOperationException or KeyNotFoundException or FormatException or OverflowException)
        {throw new InvalidDataException("Malformed authority review.",ex);}
    }
    public IReadOnlyList<Person> Search(string query)
    {
        var trimmed=query.Trim();var folded=TextNorm.Fold(trimmed);
        return People.Where(p=>trimmed.Length==0||p.Id.Equals(trimmed,StringComparison.OrdinalIgnoreCase)||
            folded.Length>0&&(TextNorm.Fold(p.Greek).Contains(folded,StringComparison.Ordinal)||TextNorm.Fold(p.English).Contains(folded,StringComparison.Ordinal))).ToArray();
    }
    public IReadOnlyList<Person> NameCandidates(string name)
    {
        var folded=TextNorm.Fold(name.Trim());
        if(folded.Length==0)return Array.Empty<Person>();
        return People.Where(p=>TextNorm.Fold(p.Greek)==folded||TextNorm.Fold(p.English)==folded).ToArray();
    }
}
