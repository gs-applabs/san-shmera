using System.Buffers.Binary;
using System.Collections;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Resources;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

internal static class Program
{
    const int MaxResource = 128 * 1024 * 1024;
    const int MaxEntries = 100000;
    record Entry(string Kind, string Name, int Bytes, string Sha256, string? Type = null);
    record FileRow(string Path, long Bytes, string Sha256, string Kind, List<Entry> Resources, List<string> Unresolved);
    static string Hash(ReadOnlySpan<byte> b) => Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
    static byte[] Read(PEReader pe, int rva, int size)
    {
        if (rva <= 0 || size < 0 || size > MaxResource) throw new InvalidDataException("Invalid PE resource range");
        if (size == 0) return [];
        var block = pe.GetSectionData(rva);
        if (size > block.Length) throw new InvalidDataException("Truncated PE resource");
        return block.GetContent(0, size).ToArray();
    }
    static int U16(byte[] b, int p) => BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(p, 2));
    static uint U32(byte[] b, int p) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(p, 4));
    static int Int(uint n) => checked((int)n);
    static void Add(List<Entry> rows, Entry entry)
    {
        if (rows.Count >= MaxEntries) throw new InvalidDataException("Resource count exceeds limit");
        rows.Add(entry);
    }
    static void ManagedContainer(byte[] bytes, string name, List<Entry> rows)
    {
        using var reader = new ResourceReader(new MemoryStream(bytes, writable:false));
        IDictionaryEnumerator it = reader.GetEnumerator();
        var names = new HashSet<string>(StringComparer.Ordinal);
        // Key and GetResourceData only: never access Value/Entry, never deserialize user objects.
        while (it.MoveNext())
        {
            if (it.Key is not string key || !names.Add(key)) throw new InvalidDataException("Invalid resource key");
            reader.GetResourceData(key, out string type, out byte[] data);
            if (data.Length > MaxResource) throw new InvalidDataException("Resource entry exceeds limit");
            Add(rows, new("managed-resource-entry", name + "/" + key, data.Length, Hash(data), type));
        }
    }
    static void Native(PEReader pe, DirectoryEntry dir, List<Entry> rows)
    {
        if (dir.Size == 0 && dir.RelativeVirtualAddress == 0) return;
        var b = Read(pe, dir.RelativeVirtualAddress, dir.Size);
        var visited = new HashSet<int>();
        var paths = new HashSet<string>(StringComparer.Ordinal);
        int traversed = 0;
        void Walk(int off, string prefix, int depth)
        {
            if (depth > 8 || !visited.Add(off)) throw new InvalidDataException("Cyclic/shared native directory");
            int count = checked(U16(b, off+12) + U16(b, off+14));
            if (count > (b.Length - off - 16)/8) throw new InvalidDataException("Truncated native directory");
            for (int i=0; i<count; i++)
            {
                if (++traversed > MaxEntries) throw new InvalidDataException("Native resource limit");
                int p = checked(off+16+i*8);
                uint rawName = U32(b,p), target = U32(b,p+4);
                string part;
                if ((rawName & 0x80000000u) != 0)
                {
                    int s = Int(rawName & 0x7fffffffu);
                    int len = U16(b,s);
                    part = "name:" + Convert.ToHexString(b.AsSpan(s+2,checked(len*2)));
                }
                else part = "id:" + rawName.ToString(System.Globalization.CultureInfo.InvariantCulture);
                string path = prefix + "/" + part;
                int dest = Int(target & 0x7fffffffu);
                if ((target & 0x80000000u) != 0) Walk(dest,path,depth+1);
                else
                {
                    if (!paths.Add(path)) throw new InvalidDataException("Duplicate native resource");
                    int rva = Int(U32(b,dest)), length = Int(U32(b,dest+4));
                    _ = U32(b,dest+12);
                    var content = Read(pe,rva,length);
                    Add(rows,new("native-resource",path,length,Hash(content),"codepage:"+U32(b,dest+8)));
                }
            }
        }
        Walk(0,"",0);
    }
    static FileRow Inspect(string root, string file)
    {
        var info = new FileInfo(file);
        using var stream = File.OpenRead(file);
        string digest = Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
        stream.Position = 0;
        var rows = new List<Entry>();
        var unresolved = new List<string>();
        string kind = "loose-file";
        if (Path.GetExtension(file).Equals(".exe",StringComparison.OrdinalIgnoreCase) ||
            Path.GetExtension(file).Equals(".dll",StringComparison.OrdinalIgnoreCase))
        {
            using var pe = new PEReader(stream,PEStreamOptions.LeaveOpen);
            var header = pe.PEHeaders.PEHeader ?? throw new InvalidDataException("Missing PE header");
            kind = pe.HasMetadata ? "managed-pe" : "native-pe";
            Native(pe,header.ResourceTableDirectory,rows);
            if (pe.HasMetadata)
            {
                var md = pe.GetMetadataReader();
                var dir = pe.PEHeaders.CorHeader!.ResourcesDirectory;
                byte[] blob = dir.Size == 0 ? [] : Read(pe,dir.RelativeVirtualAddress,dir.Size);
                var names = new HashSet<string>(StringComparer.Ordinal);
                foreach(var handle in md.ManifestResources)
                {
                    var r = md.GetManifestResource(handle);
                    string name = md.GetString(r.Name);
                    if (!names.Add(name)) throw new InvalidDataException("Duplicate manifest resource");
                    if (!r.Implementation.IsNil) { unresolved.Add("linked-manifest-resource:"+name); continue; }
                    int off = checked((int)r.Offset);
                    int len = Int(U32(blob,off));
                    if (len > MaxResource) throw new InvalidDataException("Managed resource exceeds limit");
                    byte[] data = blob.AsSpan(checked(off+4),len).ToArray();
                    Add(rows,new("managed-manifest-resource",name,len,Hash(data)));
                    if (name.EndsWith(".resources",StringComparison.OrdinalIgnoreCase))
                        ManagedContainer(data,name,rows);
                }
            }
            // Native/managed PE hashes bind the full binary. This scanner does not
            // interpret arbitrary overlays, bundle formats, BAML or compressed custom blobs.
            unresolved.Add("source-origin-and-licence-review-required");
        }
        if (stream.Length != info.Length) throw new InvalidDataException("File size changed during audit");
        return new(Path.GetRelativePath(root,file).Replace('\\','/'),info.Length,digest,kind,
            rows.OrderBy(x=>x.Kind,StringComparer.Ordinal).ThenBy(x=>x.Name,StringComparer.Ordinal).ToList(),unresolved);
    }
    static IEnumerable<string> Files(string dir)
    {
        if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint)!=0) throw new InvalidDataException("Reparse point");
        foreach(var path in Directory.EnumerateFileSystemEntries(dir).OrderBy(x=>x,StringComparer.Ordinal))
        {
            var a=File.GetAttributes(path);
            if ((a & FileAttributes.ReparsePoint)!=0) throw new InvalidDataException("Reparse point");
            if ((a & FileAttributes.Directory)!=0) { foreach(var f in Files(path)) yield return f; }
            else yield return path;
        }
    }
    static void SelfTest()
    {
        using var ms = new MemoryStream();
        using (var w = new ResourceWriter(ms)) { w.AddResource("alpha","text"); w.AddResource("beta",new byte[]{1,2,3}); w.Generate(); }
        var entries = new List<Entry>();
        ManagedContainer(ms.ToArray(),"fixture.resources",entries);
        if (entries.Count!=2 || entries.Any(e=>e.Sha256.Length!=64) || !entries.Any(e=>e.Name=="fixture.resources/beta")) throw new Exception("Resource fixture failed");
        bool rejected=false;
        try { ManagedContainer([1,2,3],"broken",[]); } catch (Exception e) when (e is ArgumentException or BadImageFormatException or IOException) { rejected=true; }
        if (!rejected) throw new Exception("Malformed container accepted");
        var self = typeof(Program).Assembly.Location;
        var actual = Inspect(Path.GetDirectoryName(self)!,self);
        if (actual.Kind!="managed-pe" || !actual.Resources.Any(x=>x.Kind=="managed-resource-entry" && x.Name.EndsWith("/Sample",StringComparison.Ordinal))) throw new Exception("Embedded PE fixture missing");
        Console.WriteLine("PASS: resource container, malformed input, real embedded managed PE");
    }
    static int Main(string[] args)
    {
        try
        {
            if (args.Length==1 && args[0]=="--self-test") { SelfTest(); return 0; }
            if (args.Length!=2) throw new ArgumentException("Usage: EmbeddedResourceAudit ROOT REPORT.json");
            string root=Path.GetFullPath(args[0]), output=Path.GetFullPath(args[1]);
            if (Path.GetRelativePath(root,output) is var rel && !Path.IsPathRooted(rel) && rel!=".." && !rel.StartsWith(".."+Path.DirectorySeparatorChar,StringComparison.Ordinal)) throw new ArgumentException("Report must be outside scanned root");
            var files = new List<FileRow>();
            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var file in Files(root))
            {
                if(files.Count>=MaxEntries) throw new InvalidDataException("File limit");
                var row=Inspect(root,file);
                if(!paths.Add(row.Path)) throw new InvalidDataException("Case-insensitive path collision");
                files.Add(row);
            }
            if(files.Count==0 || !files.Any(x=>x.Kind=="managed-pe")) throw new InvalidDataException("No managed payload");
            var report = new { purpose="embedded-and-loose-preview-inventory-only", publicReleaseApproved=false,
                fileCount=files.Count, peCount=files.Count(x=>x.Kind.EndsWith("-pe",StringComparison.Ordinal)),
                resourceCount=files.Sum(x=>x.Resources.Count),
                limitations=new[]{"No origin or licence approval","Managed entry hashes bind raw encoded resource data, not decoded BAML/assets","Custom opaque blobs, PE overlays and installer bundle contents are not individually interpreted"},
                files=files.OrderBy(x=>x.Path,StringComparer.Ordinal).ToList() };
            Directory.CreateDirectory(Path.GetDirectoryName(output)!);
            using var dest=new FileStream(output,FileMode.CreateNew,FileAccess.Write);
            JsonSerializer.Serialize(dest,report,new JsonSerializerOptions{WriteIndented=true,PropertyNamingPolicy=JsonNamingPolicy.CamelCase});
            Console.WriteLine($"Inventoried {report.fileCount} files, {report.peCount} PE files, {report.resourceCount} resources; no rights approval");
            return 0;
        }
        catch(Exception e) { Console.Error.WriteLine(e.GetType().Name+": "+e.Message); return 1; }
    }
}
