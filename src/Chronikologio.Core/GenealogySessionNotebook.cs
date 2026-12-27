namespace Chronikologio.Core;

/// <summary>Session-only user research notes for explicit GEDCOM person IDs.
/// No file, export, inferred relationship or background persistence.</summary>
public sealed class GenealogySessionNotebook
{
    public const int MaxNotes=200,MaxTextLength=2000;
    private readonly Dictionary<string,string> _notes=new(StringComparer.Ordinal);
    public int Count=>_notes.Count;
    public string Get(string id)=>_notes.GetValueOrDefault(id,"");
    public bool TrySet(string id,string text)
    {
        if(string.IsNullOrWhiteSpace(id)||id.Length>256||text.Length>MaxTextLength)return false;
        if(string.IsNullOrWhiteSpace(text)){_notes.Remove(id);return true;}
        if(!_notes.ContainsKey(id)&&_notes.Count>=MaxNotes)return false;
        _notes[id]=text;return true;
    }
    public void Clear()=>_notes.Clear();
}
