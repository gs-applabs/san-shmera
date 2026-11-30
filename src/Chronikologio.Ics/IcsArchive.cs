using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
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
    public string ReadForEdit(string id)=>Decode(ReadVerified(id));
    // Replace only the explicitly selected, unchanged content-addressed original.
    // Validate before touching disk; previously materialized personal events are not updated.
    public Entry Replace(string expectedId,string text,DateOnly from,DateOnly through)
    {
        if(text is null||Encoding.UTF8.GetByteCount(text)>AdvancedIcsImport.MaxBytes)
            throw new InvalidDataException("Edited ICS exceeds size limit.");
        AdvancedIcsImport.Parse(text,from,through);
        var bytes=new UTF8Encoding(false,true).GetBytes(text);
        var id=Digest(bytes);
        EnsureRoot();
        using var gate=new FileStream(Path.Combine(_root,"archive.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
        var old=ReadVerified(expectedId);
        if(Decode(old)==text)return new(expectedId,old.LongLength);
        var existing=List();
        if(existing.Any(e=>e.Id==id))throw new InvalidOperationException("Identical edited original is already archived.");
        var path=PathFor(id);
        WriteNew(path,bytes);
        try{File.Delete(PathFor(expectedId));}
        catch{File.Delete(path);throw;}
        return new(id,bytes.LongLength);
    }
    public void ExportOriginal(string id,string destination)
        =>WriteNew(Path.GetFullPath(destination),ReadVerified(id));
    public void Remove(string id)
    {
        EnsureRoot();
        using var gate=new FileStream(Path.Combine(_root,"archive.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
        ReadVerified(id);File.Delete(PathFor(id));
    }
    // Combined export is a distinct format, never a live calendar document.
    public const int MaxBundleBytes=40*1024*1024;
    private const string BundleFormat="chronikologio-private-bundle";
    private sealed record Original(string Id,byte[] Bytes);
    private sealed record Bundle(string Format,int Version,byte[] Calendar,Original[] Originals);
    public sealed record BundleMerge(PersonalCalendar.ImportResult Calendar,int OriginalsAdded,int OriginalsIdentical);
    public void WriteCombinedBackup(PersonalCalendar calendar,string destination)
    {
        EnsureRoot();
        using var gate=new FileStream(Path.Combine(_root,"archive.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
        var temp=Path.Combine(_root,Guid.NewGuid().ToString("N")+".calendar.tmp");
        try
        {
            calendar.WriteBackup(temp);
            var data=File.ReadAllBytes(temp);
            var originals=List().Select(e=>new Original(e.Id,ReadVerified(e.Id))).ToArray();
            var bytes=JsonSerializer.SerializeToUtf8Bytes(new Bundle(BundleFormat,1,data,originals));
            if(bytes.Length>MaxBundleBytes)throw new InvalidDataException("Combined backup exceeds size limit.");
            WriteNew(Path.GetFullPath(destination),bytes);
        }
        finally{File.Delete(temp);}
    }
    public BundleMerge MergeCombinedBackup(PersonalCalendar calendar,string source,string expectedRevision)
    {
        using var stream=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(stream.Length<=0||stream.Length>MaxBundleBytes)throw new InvalidDataException("Invalid combined backup size.");
        var bytes=new byte[(int)stream.Length];stream.ReadExactly(bytes);
        if(stream.ReadByte()!=-1)throw new InvalidDataException("Combined backup changed during read.");
        Bundle bundle;
        try{bundle=JsonSerializer.Deserialize<Bundle>(bytes)??throw new InvalidDataException("Invalid combined backup.");}
        catch(JsonException ex){throw new InvalidDataException("Invalid combined backup JSON.",ex);}
        if(bundle.Format!=BundleFormat||bundle.Version!=1||bundle.Calendar is null||bundle.Calendar.Length>PersonalCalendar.MaxBytes||
           bundle.Originals is null||bundle.Originals.Length>MaxFiles)throw new InvalidDataException("Unsupported combined backup.");
        var ids=new HashSet<string>(StringComparer.Ordinal);
        foreach(var original in bundle.Originals)
        {
            if(original is null||!ValidId(original.Id)||!ids.Add(original.Id)||original.Bytes is null||original.Bytes.Length<=0||
               original.Bytes.Length>AdvancedIcsImport.MaxBytes||Digest(original.Bytes)!=original.Id)
                throw new InvalidDataException("Invalid archived original in combined backup.");
            AdvancedIcsImport.ValidateOriginal(Decode(original.Bytes));
        }
        EnsureRoot();
        using var gate=new FileStream(Path.Combine(_root,"archive.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
        var existing=List().Select(e=>e.Id).ToHashSet(StringComparer.Ordinal);
        var additions=bundle.Originals.Where(e=>!existing.Contains(e.Id)).ToArray();
        if(existing.Count+additions.Length>MaxFiles)throw new InvalidDataException("Archive capacity exceeded.");
        var temp=Path.Combine(_root,Guid.NewGuid().ToString("N")+".calendar.tmp");
        var written=new List<string>();
        try
        {
            WriteNew(temp,bundle.Calendar);
            // Validate the entire incoming calendar before changing either store.
            _=new PersonalCalendar(temp,true).Load();
            if(calendar.Load().Revision!=expectedRevision)throw new InvalidOperationException("Reload before importing.");
            foreach(var item in additions)
            {
                var path=PathFor(item.Id);WriteNew(path,item.Bytes);written.Add(path);
            }
            var merged=calendar.MergeBackup(temp,expectedRevision);
            return new(merged,additions.Length,bundle.Originals.Length-additions.Length);
        }
        catch
        {
            // Existing data is never overwritten. Undo additions on ordinary failure.
            foreach(var path in written)File.Delete(path);
            throw;
        }
        finally{File.Delete(temp);}
    }
    public sealed record ReminderSummary(int Today,int Total,int Unavailable);
    public ReminderSummary CountDue(IEnumerable<PersonalEvent> local,DateOnly today,int daysAhead,bool includeArchive)
    {
        var entries=local.ToArray();
        var due=PersonalCalendar.DueWithin(entries,today,daysAhead);
        if(!includeArchive)return new(due.Count(x=>x.Date==today),due.Count,0);
        var localIds=entries.Select(e=>e.Id).ToHashSet();
        var last=DateOnly.FromDayNumber(Math.Min(DateOnly.MaxValue.DayNumber,today.DayNumber+daysAhead));
        var archived=new Dictionary<Guid,DateOnly>();var ambiguous=new HashSet<Guid>();int unavailable=0;
        IReadOnlyList<Entry> sources;
        try{sources=List();}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidDataException)
        {return new(due.Count(x=>x.Date==today),due.Count,1);}
        foreach(var source in sources)
        {
            try
            {
                foreach(var e in Preview(source.Id,today,last).Events)
                {
                    if(localIds.Contains(e.Id)||ambiguous.Contains(e.Id))continue;
                    if(archived.TryGetValue(e.Id,out var prior)&&prior!=e.Date)
                    {archived.Remove(e.Id);ambiguous.Add(e.Id);continue;}
                    archived[e.Id]=e.Date;
                }
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidDataException){unavailable++;}
        }
        return new(due.Count(x=>x.Date==today)+archived.Values.Count(x=>x==today),due.Count+archived.Count,unavailable+ambiguous.Count);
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
