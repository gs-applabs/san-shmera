using System.Security.Cryptography;
using System.Text.Json;

namespace Chronikologio.Core;

public sealed partial class GenealogySessionNotebook
{
    private static readonly byte[] Magic="CHRNBK01"u8.ToArray();
    private const int SaltSize=16,NonceSize=12,TagSize=16,HeaderSize=8+SaltSize+NonceSize+TagSize;
    private const int Iterations=600_000,MaxFileBytes=32*1024*1024;
    public const int MinimumPasswordLength=12,MaximumPasswordLength=256;
    private sealed record StoredNote(string Id,string Text,string[] Evidence);
    private sealed record StoredNotebook(string Fingerprint,StoredNote[] Notes);

    private static void CheckPassword(string password)
    {
        if(password.Length<MinimumPasswordLength||password.Length>MaximumPasswordLength)
            throw new ArgumentException("Notebook password length is out of range.");
    }

    private static HashSet<string> ValidateDocument(GedcomPreview.Document document)
    {
        if(document.SourceFingerprint.Length!=64)throw new InvalidDataException("A parsed GEDCOM preview is required.");
        return document.People.Select(p=>p.Id).ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>Explicit, password-protected new-file save. Contains only notes, evidence
    /// references and encrypted source identity, never the GEDCOM document.</summary>
    public void SaveEncrypted(string path,GedcomPreview.Document document,string password)
    {
        CheckPassword(password);
        var ids=ValidateDocument(document);
        if(_notes.Keys.Any(id=>!ids.Contains(id)))throw new InvalidDataException("Note does not belong to this preview.");
        var payload=new StoredNotebook(document.SourceFingerprint,_notes.OrderBy(x=>x.Key,StringComparer.Ordinal)
            .Select(x=>new StoredNote(x.Key,x.Value.Text,x.Value.Evidence.ToArray())).ToArray());
        var clear=JsonSerializer.SerializeToUtf8Bytes(payload);
        byte[]? key=null;
        string? temporary=null;
        try
        {
            if(clear.Length>MaxFileBytes-HeaderSize)throw new InvalidDataException("Notebook exceeds size limit.");
            var envelope=new byte[HeaderSize+clear.Length];
            Magic.CopyTo(envelope,0);
            RandomNumberGenerator.Fill(envelope.AsSpan(8,SaltSize));
            RandomNumberGenerator.Fill(envelope.AsSpan(8+SaltSize,NonceSize));
            key=Rfc2898DeriveBytes.Pbkdf2(password,envelope.AsSpan(8,SaltSize).ToArray(),Iterations,HashAlgorithmName.SHA256,32);
            using(var aes=new AesGcm(key,TagSize))
                aes.Encrypt(envelope.AsSpan(8+SaltSize,NonceSize),clear,envelope.AsSpan(HeaderSize),
                    envelope.AsSpan(8+SaltSize+NonceSize,TagSize),Magic);
            var target=Path.GetFullPath(path);
            if(File.Exists(target))throw new IOException("Notebook already exists; choose a new file.");
            var candidate=target+"."+Guid.NewGuid().ToString("N")+".tmp";
            using(var stream=new FileStream(candidate,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                temporary=candidate;
                stream.Write(envelope);stream.Flush(true);
            }
            File.Move(temporary,target,overwrite:false);
            temporary=null;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(clear);
            if(key is not null)CryptographicOperations.ZeroMemory(key);
            if(temporary is not null)try{File.Delete(temporary);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }

    /// <summary>Authenticate, check exact source identity and validate all notes before
    /// replacing any current notes. A wrong password or damaged file changes nothing.</summary>
    public void LoadEncrypted(string path,GedcomPreview.Document document,string password)
        =>LoadEncrypted(path,document,password,_=>true);

    public sealed record RecoveryPreview(int Current,int Incoming,int Added,int Changed,int Removed,int Unchanged,
        int CurrentLinks,int IncomingLinks);

    /// <summary>Authenticate and validate once, then offer a count-only preview.
    /// No replacement until the caller explicitly accepts the validated snapshot.</summary>
    public bool LoadEncrypted(string path,GedcomPreview.Document document,string password,Func<RecoveryPreview,bool> approve)
    {
        ArgumentNullException.ThrowIfNull(approve);
        CheckPassword(password);
        var ids=ValidateDocument(document);
        byte[] envelope;
        using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
        {
            if(stream.Length<=HeaderSize||stream.Length>MaxFileBytes)throw new InvalidDataException("Invalid notebook size.");
            envelope=new byte[(int)stream.Length];stream.ReadExactly(envelope);
            if(stream.ReadByte()!=-1)throw new InvalidDataException("Notebook changed while reading.");
        }
        if(!envelope.AsSpan(0,8).SequenceEqual(Magic))throw new InvalidDataException("Unsupported notebook format.");
        var clear=new byte[envelope.Length-HeaderSize];
        byte[]? key=null;
        try
        {
            key=Rfc2898DeriveBytes.Pbkdf2(password,envelope.AsSpan(8,SaltSize).ToArray(),Iterations,HashAlgorithmName.SHA256,32);
            using(var aes=new AesGcm(key,TagSize))
                aes.Decrypt(envelope.AsSpan(8+SaltSize,NonceSize),envelope.AsSpan(HeaderSize),
                    envelope.AsSpan(8+SaltSize+NonceSize,TagSize),clear,Magic);
            var data=JsonSerializer.Deserialize<StoredNotebook>(clear);
            if(data?.Fingerprint!=document.SourceFingerprint||data.Notes is null||data.Notes.Length>MaxNotes)
                throw new InvalidDataException("Notebook does not match the admitted GEDCOM preview.");
            var validated=new GenealogySessionNotebook();
            var seen=new HashSet<string>(StringComparer.Ordinal);
            foreach(var item in data.Notes)
            {
                if(item is null||item.Id is null||item.Text is null||item.Evidence is null||
                    !ids.Contains(item.Id)||!seen.Add(item.Id)||item.Evidence.Any(x=>x is null)||
                    !validated.TrySet(item.Id,item.Text,item.Evidence))
                    throw new InvalidDataException("Invalid notebook entry.");
            }
            var before=_notes.ToArray();
            int added=0,changed=0,unchanged=0;
            foreach(var pair in validated._notes)
            {
                if(!_notes.TryGetValue(pair.Key,out var previous))added++;
                else if(previous.Text==pair.Value.Text&&previous.Evidence.SequenceEqual(pair.Value.Evidence,StringComparer.Ordinal))unchanged++;
                else changed++;
            }
            int removed=before.Count(p=>!validated._notes.ContainsKey(p.Key));
            var preview=new RecoveryPreview(before.Length,validated.Count,added,changed,removed,unchanged,
                before.Sum(p=>p.Value.Evidence.Count),validated._notes.Values.Sum(n=>n.Evidence.Count));
            // No private plaintext buffers or encryption keys need to remain
            // while the confirmation UI is open.
            CryptographicOperations.ZeroMemory(clear);
            if(key is not null){CryptographicOperations.ZeroMemory(key);key=null;}
            if(!approve(preview))return false;
            if(_notes.Count!=before.Length||before.Any(p=>!_notes.TryGetValue(p.Key,out var current)||!ReferenceEquals(current,p.Value)))
                throw new InvalidDataException("Session notes changed during recovery confirmation.");
            _notes.Clear();
            foreach(var pair in validated._notes)_notes.Add(pair.Key,pair.Value);
            return true;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(clear);
            if(key is not null)CryptographicOperations.ZeroMemory(key);
        }
    }
}
