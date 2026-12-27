namespace Chronikologio.Core;

/// <summary>Session-only user research notes and manually entered evidence links.
/// No automatic retrieval, inferred relationship or background persistence. Explicit encrypted
/// notebook save/load is implemented separately; GEDCOM content is never exported.</summary>
public sealed partial class GenealogySessionNotebook
{
    public const int MaxNotes=200,MaxTextLength=2000,MaxEvidenceLinks=8,MaxEvidenceUrlLength=2048;
    private sealed record Note(string Text,IReadOnlyList<string> Evidence);
    private readonly Dictionary<string,Note> _notes=new(StringComparer.Ordinal);
    public int Count=>_notes.Count;
    public string Get(string id)=>_notes.TryGetValue(id,out var note)?note.Text:"";
    public IReadOnlyList<string> GetEvidence(string id)=>_notes.TryGetValue(id,out var note)?note.Evidence:Array.Empty<string>();
    public bool TrySet(string id,string text)=>TrySet(id,text,Array.Empty<string>());
    public bool TrySet(string id,string text,IEnumerable<string> evidence)
    {
        if(string.IsNullOrWhiteSpace(id)||id.Length>256||text.Length>MaxTextLength)return false;
        var urls=new List<string>();
        var seen=new HashSet<string>(StringComparer.Ordinal);
        // Reject an invalid edit atomically; the previously saved note remains intact.
        int rows=0;
        foreach(var value in evidence)
        {
            if(++rows>MaxEvidenceLinks*4)return false;
            if(string.IsNullOrWhiteSpace(value))continue;
            var url=value.Trim();
            if(url.Length>MaxEvidenceUrlLength||url.Any(char.IsControl)||HistoryLink.SourceUri(url) is not Uri uri)return false;
            if(seen.Add(uri.AbsoluteUri))urls.Add(uri.AbsoluteUri);
            if(urls.Count>MaxEvidenceLinks)return false;
        }
        if(string.IsNullOrWhiteSpace(text)&&urls.Count==0){_notes.Remove(id);return true;}
        if(!_notes.ContainsKey(id)&&_notes.Count>=MaxNotes)return false;
        _notes[id]=new(text,Array.AsReadOnly(urls.ToArray()));return true;
    }
    public void Clear()=>_notes.Clear();
}
