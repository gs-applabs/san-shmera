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

    private static readonly (string Name,int Limit)[] Files=
        [("places.csv",AtlasCatalog.MaxBytes),("coastline.shp",Coastline.MaxBytes),("met.json",MuseumCatalog.MaxBytes)];
    public enum IntegrityState { MissingManifest, InvalidManifest, NotDeclared, MissingFile, InvalidFile, Verified }
    public sealed record IntegrityRow(string Name,IntegrityState State);
    public sealed record IntegrityReport(IReadOnlyList<IntegrityRow> Rows)
    {
        public int Verified=>Rows.Count(r=>r.State==IntegrityState.Verified);
    }

    private static Dictionary<string,Entry>? ReadManifest(string root)
    {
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
            // A development-preview manifest is never public release approval.
            if(r.TryGetProperty("publicReleaseApproved",out var approval)&&approval.ValueKind!=JsonValueKind.False)
                throw new InvalidDataException("A development preview cannot approve public release.");
            var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var found=new Dictionary<string,Entry>(StringComparer.Ordinal);
            foreach(var e in r.GetProperty("files").EnumerateArray())
            {
                UniqueFields(e);
                var file=e.GetProperty("file").GetString()??"";
                if(file.Length==0||!names.Add(file))throw new InvalidDataException("Invalid or duplicate cultural manifest entry.");
                var spec=Files.FirstOrDefault(x=>x.Name==file);
                if(spec.Name is null)continue;
                var expected=e.GetProperty("sha256").GetString()??"";
                var length=e.GetProperty("bytes").GetInt64();
                if(length<=0||length>spec.Limit||expected.Length!=64||expected.Any(c=>!Uri.IsHexDigit(c)))
                    throw new InvalidDataException("Invalid cultural file manifest.");
                var attribution=e.GetProperty("attribution").GetString()??"";
                var license=e.GetProperty("license").GetString()??"";
                if(string.IsNullOrWhiteSpace(attribution)||string.IsNullOrWhiteSpace(license))
                    throw new InvalidDataException("Missing cultural attribution.");
                found.Add(file,new Entry(Path.Combine(root,file),expected,attribution,license){ExpectedBytes=length});
            }
            return found;
        }
        catch(Exception ex) when(ex is JsonException or InvalidOperationException or KeyNotFoundException or FormatException or OverflowException)
        {throw new InvalidDataException("Malformed cultural manifest.",ex);}
    }
    public static Entry? Find(string root,string name,int maxBytes)
    {
        if(!Files.Any(x=>x.Name==name))throw new ArgumentException("Unknown cultural file.");
        if(maxBytes<=0)throw new ArgumentOutOfRangeException(nameof(maxBytes));
        var entries=ReadManifest(root);
        if(entries is null||!entries.TryGetValue(name,out var entry))return null;
        if(entry.ExpectedBytes>maxBytes)throw new InvalidDataException("Invalid cultural file manifest.");
        return entry;
    }

    private static int ValidateLength(FileStream stream,Entry entry,int maxBytes)
    {
        if(stream.Length<=0||stream.Length>maxBytes)throw new InvalidDataException("Cultural file exceeds limits.");
        if(entry.ExpectedBytes is long length&&stream.Length!=length)throw new InvalidDataException($"Cultural file length mismatch: {Path.GetFileName(entry.Path)} (expected {length}, actual {stream.Length}).");
        return checked((int)stream.Length);
    }
    private static void VerifyDigest(FileStream stream,Entry entry,byte[] digest)
    {
        if(stream.ReadByte()!=-1||!Convert.ToHexString(digest).Equals(entry.Sha256,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Cultural file hash mismatch.");
    }

    public static byte[] ReadVerified(Entry e,int maxBytes)
    {
        using var s=new FileStream(e.Path,FileMode.Open,FileAccess.Read,FileShare.Read);
        var bytes=new byte[ValidateLength(s,e,maxBytes)];s.ReadExactly(bytes);
        VerifyDigest(s,e,SHA256.HashData(bytes));
        return bytes;
    }

    // Same exact length/hash contract as the loaders, with bounded streaming
    // memory for an explicit integrity diagnostic. No parsing or trust claim.
    private static void VerifyStream(Entry entry,int limit)
    {
        using var stream=new FileStream(entry.Path,FileMode.Open,FileAccess.Read,FileShare.Read);
        int remaining=ValidateLength(stream,entry,limit);
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer=new byte[64*1024];
        while(remaining>0)
        {
            int read=stream.Read(buffer,0,Math.Min(remaining,buffer.Length));
            if(read==0)throw new InvalidDataException("Cultural file changed while reading.");
            hash.AppendData(buffer,0,read);remaining-=read;
        }
        VerifyDigest(stream,entry,hash.GetHashAndReset());
    }

    public static IntegrityReport Inspect(string root)
    {
        IntegrityReport All(IntegrityState state)=>new(Array.AsReadOnly(Files.Select(x=>new IntegrityRow(x.Name,state)).ToArray()));
        Dictionary<string,Entry>? entries;
        try{entries=ReadManifest(root);}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
        {return All(IntegrityState.InvalidManifest);}
        if(entries is null)return All(IntegrityState.MissingManifest);
        var rows=new List<IntegrityRow>();
        foreach(var spec in Files)
        {
            var state=IntegrityState.NotDeclared;
            if(entries.TryGetValue(spec.Name,out var entry))
            {
                try{VerifyStream(entry,spec.Limit);state=IntegrityState.Verified;}
                catch(FileNotFoundException){state=IntegrityState.MissingFile;}
                catch(DirectoryNotFoundException){state=IntegrityState.MissingFile;}
                catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
                {state=IntegrityState.InvalidFile;}
            }
            rows.Add(new(spec.Name,state));
        }
        return new(rows.AsReadOnly());
    }
}
