using System.Security.Cryptography;
using System.Text.Json;

namespace Chronikologio.Core;

/// <summary>Development preview pack, not a signature or release authorization.
/// Fixed names only, bounded local reads, verify exact bytes before parsing.</summary>
public static class CulturalPack
{
    public sealed record Entry(string Path,string Sha256,string Attribution,string License);
    public static Entry? Find(string root,string name,int maxBytes)
    {
        if(name is not ("places.csv" or "coastline.shp" or "met.json"))throw new ArgumentException("Unknown cultural file.");
        var manifest=Path.Combine(root,"manifest.json");
        if(!File.Exists(manifest))return null;
        using var s=new FileStream(manifest,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(s.Length>65536)throw new InvalidDataException("Cultural manifest too large.");
        using var doc=JsonDocument.Parse(s,new JsonDocumentOptions{MaxDepth=12});
        var r=doc.RootElement;
        if(r.GetProperty("schemaVersion").GetInt32()!=1||r.GetProperty("purpose").GetString()!="development-preview")throw new InvalidDataException("Unknown cultural manifest.");
        var entries=r.GetProperty("files").EnumerateArray().Where(x=>x.GetProperty("file").GetString()==name).ToArray();
        if(entries.Length==0)return null;if(entries.Length!=1)throw new InvalidDataException("Duplicate cultural manifest entry.");
        var e=entries[0];var path=Path.Combine(root,name);var expected=e.GetProperty("sha256").GetString()??"";
        var length=e.GetProperty("bytes").GetInt64();
        if(length<=0||length>maxBytes||expected.Length!=64||expected.Any(c=>!Uri.IsHexDigit(c)))throw new InvalidDataException("Invalid cultural file manifest.");
        var attribution=e.GetProperty("attribution").GetString()??"";var license=e.GetProperty("license").GetString()??"";
        if(string.IsNullOrWhiteSpace(attribution)||string.IsNullOrWhiteSpace(license))throw new InvalidDataException("Missing cultural attribution.");
        return new(path,expected,attribution,license);
    }
    public static byte[] ReadVerified(Entry e,int maxBytes)
    {
        using var s=new FileStream(e.Path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(s.Length<=0||s.Length>maxBytes)throw new InvalidDataException("Cultural file exceeds limits.");
        var bytes=new byte[(int)s.Length];s.ReadExactly(bytes);
        if(s.ReadByte()!=-1||!Convert.ToHexString(SHA256.HashData(bytes)).Equals(e.Sha256,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Cultural file hash mismatch.");
        return bytes;
    }
}
