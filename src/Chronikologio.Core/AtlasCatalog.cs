using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.VisualBasic.FileIO;

namespace Chronikologio.Core;

/// <summary>Local preview of the documented Pleiades GIS places.csv schema.
/// A file hash identifies bytes, not permission or official provenance.</summary>
public sealed class AtlasCatalog
{
    public const int MaxBytes=128*1024*1024,MaxRows=100000;
    public sealed record Place(string Id,string Title,string Uri,string Provenance,string Precision,double? Latitude,double? Longitude,int? After,int? Before);
    public IReadOnlyList<Place> Places{get;}
    public string Sha256{get;}
    public bool HasTemporalBounds { get; }
    public sealed record TemporalCoverage(int Complete,int Partial,int Unknown,int? Earliest,int? Latest)
    {
        public int Total=>Complete+Partial+Unknown;
    }
    // A continuous historical-year slider has no year zero. The ordinal is
    // a UI coordinate only, never a replacement for the source year label.
    public static long YearOrdinal(int year)=>year==0?throw new ArgumentException("No historical year zero."):
        year<0?(long)year+1:year;
    public static int YearAtOrdinal(long ordinal)
        =>checked((int)(ordinal<=0?ordinal-1:ordinal));
    private readonly string[] foldedTitles;
    private AtlasCatalog(Place[] places,string sha)
    {
        Places=Array.AsReadOnly(places);Sha256=sha;
        HasTemporalBounds=places.Any(p=>p.After.HasValue&&p.Before.HasValue);
        // Normalization is immutable per imported snapshot, not per keystroke.
        foldedTitles=places.Select(p=>TextNorm.Fold(p.Title)).ToArray();
    }
    public static AtlasCatalog Read(string path)
    {
        using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(stream.Length<=0||stream.Length>MaxBytes)throw new InvalidDataException("Atlas file exceeds size limit.");
        var bytes=new byte[(int)stream.Length];stream.ReadExactly(bytes);
        if(stream.ReadByte()!=-1)throw new InvalidDataException("Atlas file changed.");
        return Parse(bytes);
    }
    public static AtlasCatalog Parse(byte[] bytes)
    {
        if(bytes.Length==0||bytes.Length>MaxBytes)throw new InvalidDataException("Invalid atlas file size.");
        string text;
        try{text=new UTF8Encoding(false,true).GetString(bytes).TrimStart('\uFEFF');}
        catch(DecoderFallbackException e){throw new InvalidDataException("Expected UTF-8 CSV.",e);}
        using var parser=new TextFieldParser(new StringReader(text)){TextFieldType=FieldType.Delimited,HasFieldsEnclosedInQuotes=true,TrimWhiteSpace=false};
        parser.SetDelimiters(",");
        string[] header;
        try { header=parser.ReadFields()??throw new InvalidDataException("Missing header."); }
        catch(MalformedLineException e){throw new InvalidDataException("Malformed CSV header.",e);}
        // The rolling GIS export may omit both temporal columns. Preserve unknown dates
        // rather than deriving them from other fields or inventing a historical interval.
        string[] required=["id","title","uri","provenance","location_precision","representative_latitude","representative_longitude"];
        if(header.Distinct(StringComparer.Ordinal).Count()!=header.Length||required.Any(k=>!header.Contains(k,StringComparer.Ordinal)))throw new InvalidDataException("Unexpected Pleiades GIS schema.");
        var hasAfter=header.Contains("year_after_which",StringComparer.Ordinal);
        var hasBefore=header.Contains("year_before_which",StringComparer.Ordinal);
        if(hasAfter!=hasBefore)throw new InvalidDataException("Incomplete temporal column pair.");
        var columns=header.Select((key,index)=>(key,index)).ToDictionary(x=>x.key,x=>x.index,StringComparer.Ordinal);
        var places=new List<Place>();var ids=new HashSet<string>(StringComparer.Ordinal);
        try{
            while(!parser.EndOfData)
            {
                var row=parser.ReadFields()??[];
                if(places.Count>=MaxRows||row.Length!=header.Length)throw new InvalidDataException("Atlas row limit or schema mismatch.");
                string Field(string k)=>row[columns[k]].Trim();
                var id=Field("id");var rawTitle=Field("title");var uri=Field("uri");
                // The retained Pleiades export contains horizontal tabs inside some titles.
                // Normalize only this display whitespace; keep the exact source bytes/hash,
                // all identifier/URI checks and rejection of other control characters.
                var title=System.Text.RegularExpressions.Regex.Replace(rawTitle,@"[ \t]*\t[ \t]*"," ").Trim();var provenance=Field("provenance");var precision=Field("location_precision");
                if(id.Length is 0 or >80||title.Length is 0 or >1000||provenance.Length>4000||precision.Length>256||id.Any(char.IsControl)||title.Any(char.IsControl)||precision.Any(char.IsControl)||!ids.Add(id)||
                    !System.Uri.TryCreate(uri,UriKind.Absolute,out var u)||u.Host!="pleiades.stoa.org"||u.Scheme is not ("http" or "https")||!u.IsDefaultPort||u.UserInfo.Length!=0||u.Query.Length!=0||u.Fragment.Length!=0||u.AbsolutePath!="/places/"+id)
                    throw new InvalidDataException($"Invalid place identity at CSV record {places.Count+2}.");
                double? Coordinate(string k,double limit)
                {
                    var value=Field(k);if(value=="")return null;
                    if(!double.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out var n)||!double.IsFinite(n)||Math.Abs(n)>limit)throw new InvalidDataException("Invalid coordinate.");
                    return n;
                }
                int? Year(string k){var value=Field(k);if(value=="")return null;if(!int.TryParse(value,NumberStyles.Integer,CultureInfo.InvariantCulture,out var n)||n==0)throw new InvalidDataException("Invalid historical year.");return n;}
                var lat=Coordinate("representative_latitude",90);var lon=Coordinate("representative_longitude",180);
                var after=hasAfter?Year("year_after_which"):null;var before=hasBefore?Year("year_before_which"):null;
                if(lat.HasValue!=lon.HasValue||after.HasValue&&before.HasValue&&after>before)throw new InvalidDataException("Inconsistent place bounds.");
                places.Add(new(id,title,uri,provenance,precision,lat,lon,after,before));
            }
        }catch(MalformedLineException e){throw new InvalidDataException("Malformed CSV.",e);}
        return new(places.ToArray(),Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
    }
    // Only the exact recorded Pleiades identifier can be upgraded from HTTP to HTTPS.
    public static Uri? SourceUri(Place place)
    {
        if(!System.Uri.TryCreate(place.Uri,UriKind.Absolute,out var u)||u.Host!="pleiades.stoa.org"||
            u.Scheme is not ("http" or "https")||!u.IsDefaultPort||u.UserInfo.Length!=0||u.Query.Length!=0||u.Fragment.Length!=0||
            u.AbsolutePath!="/places/"+place.Id)return null;
        return new UriBuilder(u){Scheme="https",Port=-1}.Uri;
    }
    private bool Matches(int index,string query,string folded,bool sourceQuery)
    {
        var p=Places[index];
        return query.Length==0||p.Id==query||p.Uri==query||
            sourceQuery&&SourceUri(p)?.AbsoluteUri==query||
            folded.Length>0&&foldedTitles[index].Contains(folded,StringComparison.Ordinal);
    }

    public TemporalCoverage DescribeTemporalCoverage(string query)
    {
        ArgumentNullException.ThrowIfNull(query);
        if(query.Length>2048)throw new ArgumentException("Atlas query exceeds limit.",nameof(query));
        query=query.Trim();var folded=TextNorm.Fold(query);
        bool sourceQuery=query.StartsWith("https://",StringComparison.Ordinal);
        int complete=0,partial=0,unknown=0;
        int? earliest=null,latest=null;
        for(int i=0;i<Places.Count;i++)
        {
            if(!Matches(i,query,folded,sourceQuery))continue;
            var p=Places[i];
            if(p.After is int after&&p.Before is int before)
            {
                complete++;
                earliest=earliest is int lo?Math.Min(lo,after):after;
                latest=latest is int hi?Math.Max(hi,before):before;
            }
            else if(p.After.HasValue||p.Before.HasValue)partial++;
            else unknown++;
        }
        return new(complete,partial,unknown,earliest,latest);
    }

    public IReadOnlyList<Place> Search(string query,int? year=null,int limit=100)=>SearchPage(query,year,0,limit).Rows;
    public (IReadOnlyList<Place> Rows,int Total) SearchPage(string query,int? year,int offset,int limit=100)
    {
        if(limit is <1 or >500)throw new ArgumentOutOfRangeException(nameof(limit));
        if(offset<0)throw new ArgumentOutOfRangeException(nameof(offset));
        if(year==0)throw new ArgumentException("No historical year zero.");
        ArgumentNullException.ThrowIfNull(query);
        if(query.Length>2048)throw new ArgumentException("Atlas query exceeds limit.",nameof(query));
        query=query.Trim();var folded=TextNorm.Fold(query);bool sourceQuery=query.StartsWith("https://",StringComparison.Ordinal);
        var rows=new List<Place>(limit);int total=0;
        for(int i=0;i<Places.Count;i++)
        {
            var p=Places[i];
            if(!Matches(i,query,folded,sourceQuery)||
                (year.HasValue&&!(p.After.HasValue&&p.Before.HasValue&&p.After<=year&&p.Before>=year)))continue;
            if(total++>=offset&&rows.Count<limit)rows.Add(p);
        }
        return (rows.AsReadOnly(),total);
    }
}
