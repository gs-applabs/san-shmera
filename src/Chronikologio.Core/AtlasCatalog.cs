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
    private AtlasCatalog(Place[] places,string sha){Places=Array.AsReadOnly(places);Sha256=sha;}
    public static AtlasCatalog Read(string path)
    {
        using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(stream.Length>MaxBytes)throw new InvalidDataException("Atlas file exceeds size limit.");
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
        string[] required=["id","title","uri","provenance","location_precision","representative_latitude","representative_longitude","year_after_which","year_before_which"];
        if(header.Distinct(StringComparer.Ordinal).Count()!=header.Length||required.Any(k=>!header.Contains(k,StringComparer.Ordinal)))throw new InvalidDataException("Unexpected Pleiades GIS schema.");
        var columns=required.ToDictionary(k=>k,k=>Array.IndexOf(header,k));
        var places=new List<Place>();var ids=new HashSet<string>(StringComparer.Ordinal);
        try{
            while(!parser.EndOfData)
            {
                var row=parser.ReadFields()??[];
                if(places.Count>=MaxRows||row.Length!=header.Length)throw new InvalidDataException("Atlas row limit or schema mismatch.");
                string Field(string k)=>row[columns[k]].Trim();
                var id=Field("id");var title=Field("title");var uri=Field("uri");var provenance=Field("provenance");var precision=Field("location_precision");
                if(id.Length is 0 or >80||title.Length is 0 or >1000||provenance.Length>4000||!ids.Add(id)||
                    !System.Uri.TryCreate(uri,UriKind.Absolute,out var u)||u.Host!="pleiades.stoa.org"||u.Scheme is not ("http" or "https")||!u.IsDefaultPort||u.UserInfo.Length!=0||u.Query.Length!=0||u.Fragment.Length!=0||u.AbsolutePath!="/places/"+id)
                    throw new InvalidDataException("Invalid place identity.");
                double? Coordinate(string k,double limit)
                {
                    var value=Field(k);if(value=="")return null;
                    if(!double.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out var n)||!double.IsFinite(n)||Math.Abs(n)>limit)throw new InvalidDataException("Invalid coordinate.");
                    return n;
                }
                int? Year(string k){var value=Field(k);if(value=="")return null;if(!int.TryParse(value,NumberStyles.Integer,CultureInfo.InvariantCulture,out var n)||n==0)throw new InvalidDataException("Invalid historical year.");return n;}
                var lat=Coordinate("representative_latitude",90);var lon=Coordinate("representative_longitude",180);
                var after=Year("year_after_which");var before=Year("year_before_which");
                if(lat.HasValue!=lon.HasValue||after.HasValue&&before.HasValue&&after>before)throw new InvalidDataException("Inconsistent place bounds.");
                places.Add(new(id,title,uri,provenance,precision,lat,lon,after,before));
            }
        }catch(MalformedLineException e){throw new InvalidDataException("Malformed CSV.",e);}
        return new(places.ToArray(),Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
    }
    public IReadOnlyList<Place> Search(string query,int? year=null,int limit=100)=>SearchPage(query,year,0,limit).Rows;
    public (IReadOnlyList<Place> Rows,int Total) SearchPage(string query,int? year,int offset,int limit=100)
    {
        if(limit is <1 or >500)throw new ArgumentOutOfRangeException(nameof(limit));
        if(offset<0)throw new ArgumentOutOfRangeException(nameof(offset));
        if(year==0)throw new ArgumentException("No historical year zero.");
        var rows=new List<Place>(limit);int total=0;
        foreach(var p in Places)
        {
            if(!(query.Length==0||p.Title.Contains(query,StringComparison.OrdinalIgnoreCase)||p.Id==query)||
                (year.HasValue&&!(p.After.HasValue&&p.Before.HasValue&&p.After<=year&&p.Before>=year)))continue;
            if(total++>=offset&&rows.Count<limit)rows.Add(p);
        }
        return (rows.AsReadOnly(),total);
    }
}
