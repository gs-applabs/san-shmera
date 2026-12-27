using System.Text.Json;
using System.Security.Cryptography;

namespace Chronikologio.Core;

/// <summary>Local Met API object records. Public-domain flag is necessary, not proof of local provenance.
/// No network or automatic image loading.</summary>
public sealed class MuseumCatalog
{
    public const int MaxBytes=32*1024*1024,MaxObjects=10000;
    public const string BaseReviewSha="e799bb34b4511678d90580c07a2ac5086dedded6bdd1c5b1ca47b1ebeef5433e";
    public const string ExpansionReviewSha="c7eed19b40bd946d1abef96c3942e750535ad0cc13949947b610158d47943392";
    public sealed record Item(int Id,string Title,string Department,string Culture,string Date,string Medium,string Credit,string ObjectUrl,string? ImageUrl);
    public IReadOnlyList<Item> Items{get;}
    public int Excluded{get;}
    public string Sha256{get;}
    private MuseumCatalog(Item[] items,int excluded,string sha){Items=Array.AsReadOnly(items);Excluded=excluded;Sha256=sha;}
    public static MuseumCatalog Read(string path)
    {
        using var s=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(s.Length>MaxBytes)throw new InvalidDataException("Museum input too large.");
        var bytes=new byte[(int)s.Length];s.ReadExactly(bytes);
        if(s.ReadByte()!=-1)throw new InvalidDataException("Museum file changed while reading.");
        return Parse(bytes);
    }
    public static MuseumCatalog Parse(byte[] bytes)
    {
        if(bytes.Length==0||bytes.Length>MaxBytes)throw new InvalidDataException("Invalid museum input length.");
        try
        {
            using var doc=JsonDocument.Parse(bytes,new JsonDocumentOptions{MaxDepth=32});
            var root=doc.RootElement;
            if(root.ValueKind==JsonValueKind.Array&&root.GetArrayLength()>MaxObjects)
                throw new InvalidDataException("Too many museum records.");
            var rows=root.ValueKind==JsonValueKind.Array?root.EnumerateArray().ToArray():new[]{root};
            var list=new List<Item>();var ids=new HashSet<int>();int excluded=0;
            foreach(var row in rows)
            {
                if(row.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Invalid museum object.");
                // Reject ambiguous provenance, identifiers and rights flags instead of accepting the last duplicate JSON key.
                var keys=new HashSet<string>(StringComparer.Ordinal);
                foreach(var property in row.EnumerateObject())
                    if(!keys.Add(property.Name))throw new InvalidDataException("Duplicate museum field: "+property.Name);
                if(!row.TryGetProperty("objectID",out var idValue)||idValue.ValueKind!=JsonValueKind.Number||
                    !idValue.TryGetInt32(out var id)||id<=0||!ids.Add(id))throw new InvalidDataException("Invalid/duplicate object ID.");
                if(!row.TryGetProperty("isPublicDomain",out var pd)||pd.ValueKind!=JsonValueKind.True){excluded++;continue;}
                string S(string key)
                {
                    if(!row.TryGetProperty(key,out var v)||v.ValueKind==JsonValueKind.Null)return "";
                    if(v.ValueKind!=JsonValueKind.String)throw new InvalidDataException("Invalid museum field: "+key);
                    var s=v.GetString()??"";if(s.Length>4000)throw new InvalidDataException("Museum field too long.");return s;
                }
                string title=S("title"),url=S("objectURL"),image=S("primaryImageSmall");
                if(string.IsNullOrWhiteSpace(title)||!Allowed(url,"www.metmuseum.org")||!new Uri(url).AbsolutePath.StartsWith("/art/collection/search/",StringComparison.Ordinal)||
                    new Uri(url).AbsolutePath.TrimEnd('/').Split('/').Last()!=id.ToString(System.Globalization.CultureInfo.InvariantCulture))
                    throw new InvalidDataException("Invalid museum object URL.");
                if(!Allowed(image,"images.metmuseum.org"))image="";
                list.Add(new(id,title,S("department"),S("culture"),S("objectDate"),S("medium"),S("creditLine"),url,image.Length==0?null:image));
            }
            return new(list.ToArray(),excluded,Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
        }catch(JsonException e){throw new InvalidDataException("Invalid museum JSON.",e);}
    }
    public static MuseumCatalog CombinePinned(MuseumCatalog original,MuseumCatalog additional)
    {
        if(original.Sha256!=BaseReviewSha||additional.Sha256!=ExpansionReviewSha||
           original.Excluded!=0||additional.Excluded!=0)throw new InvalidDataException("Unrecognized museum review snapshot.");
        var items=original.Items.Concat(additional.Items).ToArray();
        if(items.Length>MaxObjects||items.Select(x=>x.Id).Distinct().Count()!=items.Length)
            throw new InvalidDataException("Duplicate museum review object ID.");
        // This is a digest of the two source hashes, not a third source file.
        var sha=Convert.ToHexString(SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(original.Sha256+additional.Sha256))).ToLowerInvariant();
        return new(items,0,sha);
    }
    public MuseumCatalog WithOptionalPinnedExpansion(string? path,out string? warning)
    {
        warning=null;
        if(path is null||!File.Exists(path))return this;
        try{return CombinePinned(this,Read(path));}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
        {warning=ex.Message;return this;}
    }
    private static bool Allowed(string value,string host)=>Uri.TryCreate(value,UriKind.Absolute,out var uri)&&uri.Scheme=="https"&&uri.Host==host&&uri.IsDefaultPort&&uri.UserInfo.Length==0&&uri.Fragment.Length==0&&uri.Query.Length==0;
    public IReadOnlyList<Item> Search(string query,string department="",int limit=100)=>SearchPage(query,department,0,limit).Rows;
    private IEnumerable<Item> Matching(string query,string department,string culture,string medium)
    {
        query=query.Trim();var folded=TextNorm.Fold(query);
        foreach(var x in Items)
        {
            if(department.Length>0&&x.Department!=department||culture.Length>0&&x.Culture!=culture||medium.Length>0&&x.Medium!=medium)continue;
            if(query.Length>0&&x.ObjectUrl!=query&&x.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)!=query&&
                !(folded.Length>0&&new[]{x.Title,x.Culture,x.Date,x.Medium}.Any(v=>TextNorm.Fold(v).Contains(folded,StringComparison.Ordinal))))continue;
            yield return x;
        }
    }

    public sealed record FacetCount(string Value,int Count);
    public sealed record Exhibition(int Total,IReadOnlyList<Item> Objects,IReadOnlyList<FacetCount> Cultures,IReadOnlyList<FacetCount> Media,IReadOnlyList<FacetCount> Departments);
    public enum Facet { Culture, Medium, Department }
    /// <summary>Navigate only actual displayed exhibit stops, not undisplayed records
    /// represented in the full-filter distribution.</summary>
    public static IReadOnlyList<int> FacetStops(Exhibition exhibition,Facet facet,string value)
    {
        if(!Enum.IsDefined(facet))throw new ArgumentOutOfRangeException(nameof(facet));
        return Enumerable.Range(0,exhibition.Objects.Count).Where(i=>
        {
            var item=exhibition.Objects[i];
            var actual=facet switch{Facet.Culture=>item.Culture,Facet.Medium=>item.Medium,_=>item.Department};
            return string.Equals(actual,value,StringComparison.Ordinal);
        }).ToArray();
    }
    public static int NextFacetStop(IReadOnlyList<int> stops,int current)
    {
        if(stops.Count==0)return -1;
        foreach(var index in stops)if(index>current)return index;
        return stops[0];
    }
    /// <summary>A bounded exhibit of the current selection, using literal recorded metadata.</summary>
    public Exhibition BuildExhibition(string query,string department="",string culture="",string medium="",int limit=12)
    {
        if(limit is <1 or >30)throw new ArgumentOutOfRangeException(nameof(limit));
        var all=Matching(query,department,culture,medium).OrderBy(x=>x.Id).ToArray();
        var selected=all.Length<=limit?all:limit==1?new[]{all[0]}:
            Enumerable.Range(0,limit).Select(i=>all[(int)((long)i*(all.Length-1)/(limit-1))]).ToArray();
        IReadOnlyList<FacetCount> Counts(Func<Item,string> field)=>Array.AsReadOnly(all.GroupBy(field,StringComparer.Ordinal)
            .Select(g=>new FacetCount(g.Key,g.Count())).OrderByDescending(x=>x.Count).ThenBy(x=>x.Value,StringComparer.Ordinal).ToArray());
        return new(all.Length,Array.AsReadOnly(selected),Counts(x=>x.Culture),Counts(x=>x.Medium),Counts(x=>x.Department));
    }

    public (IReadOnlyList<Item> Rows,int Total) SearchPage(string query,string department,int offset,int limit=100,string culture="",string medium="")
    {
        if(limit is <1 or >500)throw new ArgumentOutOfRangeException(nameof(limit));
        if(offset<0)throw new ArgumentOutOfRangeException(nameof(offset));
        var rows=new List<Item>(limit);int total=0;
        foreach(var x in Matching(query,department,culture,medium))
            if(total++>=offset&&rows.Count<limit)rows.Add(x);
        return (rows.AsReadOnly(),total);
    }
}
