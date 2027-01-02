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
    public sealed record Entry(GedcomPreview.Person Person,string Text,IReadOnlyList<string> Evidence)
    {
        public string DisplayLabel=>Person.DisplayLabel;
    }
    public sealed record Overview(IReadOnlyList<Entry> Entries,int TotalPeople,int TotalLinks,int MatchingLinks);

    /// <summary>Session-only projection of notes belonging to the supplied
    /// preview. Search literal person names/IDs, note text and evidence links.
    /// No retrieval, persistence or inferred cross-person identity.</summary>
    public Overview Browse(GedcomPreview.Document document,string query,bool evidenceOnly,
        System.Globalization.CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(culture);
        query=query.Trim();
        if(query.Length>GedcomPreview.MaxSearchLength)throw new ArgumentException("Search exceeds length limit.");
        var people=document.People.ToDictionary(p=>p.Id,StringComparer.Ordinal);
        var compare=culture.CompareInfo;
        const System.Globalization.CompareOptions options=System.Globalization.CompareOptions.IgnoreCase|
            System.Globalization.CompareOptions.IgnoreNonSpace;
        bool Match(string value)=>compare.IndexOf(value,query,options)>=0;
        var entries=_notes.Where(p=>people.ContainsKey(p.Key))
            .Select(p=>new Entry(people[p.Key],p.Value.Text,p.Value.Evidence)).ToArray();
        var rows=entries.Where(e=>!evidenceOnly||e.Evidence.Count>0)
            .Where(e=>query.Length==0||e.Person.Id==query||Match(e.Person.Name)||Match(e.Text)||
                e.Evidence.Any(url=>url.Contains(query,StringComparison.Ordinal)))
            .OrderBy(e=>e.Person.Name,StringComparer.Create(culture,true))
            .ThenBy(e=>e.Person.Id,StringComparer.Ordinal).ToArray();
        return new(Array.AsReadOnly(rows),entries.Length,entries.Sum(e=>e.Evidence.Count),rows.Sum(e=>e.Evidence.Count));
    }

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
