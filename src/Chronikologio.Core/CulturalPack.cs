using System.Security.Cryptography;
using System.Text.Json;

namespace Chronikologio.Core;

/// <summary>Development preview pack, not a signature or release authorization.
/// Fixed names only, bounded local reads, verify exact bytes before parsing.</summary>
public static class CulturalPack
{
    private const int MaxManifestBytes=65536;
    public sealed record Entry(string Path,string Sha256,string Attribution,string License)
    {
        public long? ExpectedBytes { get; init; }
    }

    private static void UniqueFields(JsonElement element)
    {
        if(element.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Expected cultural manifest object.");
        var keys=new HashSet<string>(StringComparer.Ordinal);
        foreach(var property in element.EnumerateObject())
            if(!keys.Add(property.Name))throw new InvalidDataException("Duplicate cultural manifest field: "+property.Name);
    }

    public static Entry? Find(string root,string name,int maxBytes)
    {
        if(name is not ("places.csv" or "coastline.shp" or "met.json"))throw new ArgumentException("Unknown cultural file.");
        if(maxBytes<=0)throw new ArgumentOutOfRangeException(nameof(maxBytes));
        var manifest=Path.Combine(root,"manifest.json");
        if(!File.Exists(manifest))return null;
        using var s=new FileStream(manifest,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(s.Length<=0||s.Length>MaxManifestBytes)throw new InvalidDataException("Invalid cultural manifest length.");
        var bytes=new byte[(int)s.Length];s.ReadExactly(bytes);
        if(s.ReadByte()!=-1)throw new InvalidDataException("Cultural manifest changed while reading.");
        try
        {
            using var doc=JsonDocument.Parse(bytes,new JsonDocumentOptions{MaxDepth=12});
            var r=doc.RootElement;
            UniqueFields(r);
            if(r.GetProperty("schemaVersion").GetInt32()!=1||r.GetProperty("purpose").GetString()!="development-preview")
                throw new InvalidDataException("Unknown cultural manifest.");
            var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Entry? found=null;
            foreach(var e in r.GetProperty("files").EnumerateArray())
            {
                UniqueFields(e);
                var file=e.GetProperty("file").GetString()??"";
                if(file.Length==0||!names.Add(file))throw new InvalidDataException("Invalid or duplicate cultural manifest entry.");
                if(file!=name)continue;
                var expected=e.GetProperty("sha256").GetString()??"";
                var length=e.GetProperty("bytes").GetInt64();
                if(length<=0||length>maxBytes||expected.Length!=64||expected.Any(c=>!Uri.IsHexDigit(c)))
                    throw new InvalidDataException("Invalid cultural file manifest.");
                var attribution=e.GetProperty("attribution").GetString()??"";
                var license=e.GetProperty("license").GetString()??"";
                if(string.IsNullOrWhiteSpace(attribution)||string.IsNullOrWhiteSpace(license))
                    throw new InvalidDataException("Missing cultural attribution.");
                found=new Entry(Path.Combine(root,name),expected,attribution,license){ExpectedBytes=length};
            }
            return found;
        }
        catch(Exception ex) when(ex is JsonException or InvalidOperationException or KeyNotFoundException or FormatException or OverflowException)
        {throw new InvalidDataException("Malformed cultural manifest.",ex);}
    }
    public static byte[] ReadVerified(Entry e,int maxBytes)
    {
        using var s=new FileStream(e.Path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(s.Length<=0||s.Length>maxBytes)throw new InvalidDataException("Cultural file exceeds limits.");
        if(e.ExpectedBytes is long length&&s.Length!=length)throw new InvalidDataException($"Cultural file length mismatch: {Path.GetFileName(e.Path)} (expected {length}, actual {s.Length}).");
        var bytes=new byte[(int)s.Length];s.ReadExactly(bytes);
        if(s.ReadByte()!=-1||!Convert.ToHexString(SHA256.HashData(bytes)).Equals(e.Sha256,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Cultural file hash mismatch.");
        return bytes;
    }
}
