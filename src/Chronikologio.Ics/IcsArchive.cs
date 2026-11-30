using System.Security.Cryptography;
using System.Text;
using Chronikologio.Core;

namespace Chronikologio.Ics;

/// <summary>Local, immutable original ICS archive. No subscription, network or background evaluation.
/// Original bytes may contain private metadata. Import/export is always explicit.</summary>
public sealed class IcsArchive
{
    public const int MaxFiles=50;
    private readonly string _root;
    public sealed record Entry(string Id,long Bytes);
    public IcsArchive(string root)=>_root=Path.GetFullPath(root);
    private static string Digest(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    private static bool ValidId(string? id)=>id is {Length:64}&&id.All(c=>c is >= '0' and <= '9' or >= 'a' and <= 'f');
    private string PathFor(string id)
    {
        if(!ValidId(id))throw new ArgumentException("Invalid archive ID.");
        return Path.Combine(_root,id+".ics");
    }
    private static void RejectLink(string path)
    {
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Archive links are not allowed.");
    }
    private void EnsureRoot()
    {
        Directory.CreateDirectory(_root);RejectLink(_root);
    }
    private static byte[] ReadBytes(string path)
    {
        RejectLink(path);
        using var s=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(s.Length<=0||s.Length>AdvancedIcsImport.MaxBytes)throw new InvalidDataException("Invalid archive file length.");
        var bytes=new byte[(int)s.Length];s.ReadExactly(bytes);
        if(s.ReadByte()!=-1)throw new InvalidDataException("Archive file changed during read.");
        return bytes;
    }
    private static string Decode(byte[] bytes)
    {
        try{return new UTF8Encoding(false,true).GetString(bytes).TrimStart('\uFEFF');}
        catch(DecoderFallbackException ex){throw new InvalidDataException("Invalid ICS UTF-8.",ex);}
    }
    public IReadOnlyList<Entry> List()
    {
        if(!Directory.Exists(_root))return Array.Empty<Entry>();
        RejectLink(_root);
        var list=new List<Entry>();
        foreach(var file in Directory.EnumerateFiles(_root,"*.ics").Take(MaxFiles+1))
        {
            if(list.Count>=MaxFiles)throw new InvalidDataException("Archive capacity exceeded.");
            var id=Path.GetFileNameWithoutExtension(file);
            if(!ValidId(id))throw new InvalidDataException("Unexpected file in ICS archive.");
            var bytes=ReadBytes(file);
            if(Digest(bytes)!=id)throw new InvalidDataException("Archived ICS hash mismatch.");
            list.Add(new(id,bytes.LongLength));
        }
        return list.OrderBy(x=>x.Id,StringComparer.Ordinal).ToArray();
    }
    // Validate the selected date range first, so an unsupported or malformed input
    // never gets silently added as a working series. Store the exact validated bytes.
    public Entry Import(string source,DateOnly from,DateOnly through)
    {
        var bytes=ReadBytes(source);
        AdvancedIcsImport.Parse(Decode(bytes),from,through);
        var id=Digest(bytes);
        EnsureRoot();
        using var gate=new FileStream(Path.Combine(_root,"archive.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
        var existing=List();
        if(existing.FirstOrDefault(e=>e.Id==id) is { } same)return same;
        if(existing.Count>=MaxFiles)throw new InvalidDataException("Archive is full.");
        WriteNew(PathFor(id),bytes);
        return new(id,bytes.LongLength);
    }
    private byte[] ReadVerified(string id)
    {
        if(Directory.Exists(_root))RejectLink(_root);
        var bytes=ReadBytes(PathFor(id));
        if(Digest(bytes)!=id)throw new InvalidDataException("Archived ICS hash mismatch.");
        return bytes;
    }
    public PersonalIcsImport.Preview Preview(string id,DateOnly from,DateOnly through,bool includeNotes=false)
        =>AdvancedIcsImport.Parse(Decode(ReadVerified(id)),from,through,includeNotes);
    public void ExportOriginal(string id,string destination)
        =>WriteNew(Path.GetFullPath(destination),ReadVerified(id));
    public void Remove(string id)
    {
        EnsureRoot();
        using var gate=new FileStream(Path.Combine(_root,"archive.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
        ReadVerified(id);File.Delete(PathFor(id));
    }
    private static void WriteNew(string path,byte[] bytes)
    {
        var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            using(var s=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {s.Write(bytes);s.Flush(true);}
            File.Move(temp,path,false);
        }
        finally{try{File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }
}
