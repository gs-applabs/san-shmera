using System.Text;
using System.Text.RegularExpressions;

namespace Chronikologio.Core;

/// <summary>Conservative display-level consolidation. Original source records stay in the library.
/// Never use broad phonetic equivalence (e.g. ψ and μπ) for arbitrary names.</summary>
internal static class HistoricalEventIdentity
{
    private static readonly Regex Words = new(@"[\p{L}\p{Nd}]+", RegexOptions.CultureInvariant);
    private static readonly HashSet<string> Stop = new(StringComparer.Ordinal)
    { "και","του","τησ","των","την","τον","στο","στη","στην","στον","απο","για","μετα","με","ειναι","οπωσ","the","and","from","with","that","this" };

    private static string[] Tokens(string text) => Words.Matches(TextNorm.Fold(text))
        .Select(m => m.Value).ToArray();

    private static string Normal(string text) => string.Join(" ",Tokens(text));

    // Reviewed equivalence for the two actual source records, not a global
    // rewriting of Greek text. A different Simpsons event remains independent.
    private static bool SimpsonsPremiere(int month,int day,HistoricalEvent e)
    {
        if(month!=12||day!=17||e.Year!=1989||TextNorm.Fold(e.Region)!="ηπα")return false;
        string title=Normal(e.Title);
        return title is "ξεκινα η σειρα οι σιμπσονσ" or "πρεμιερα των σιμψονσ"
            or "πρεμιερα των σιμπσονσ" or "ξεκινα η σειρα οι σιμψονσ";
    }

    private static HashSet<string> Significant(string text)=>Tokens(text)
        .Where(w=>w.Length>=4&&!Stop.Contains(w)).ToHashSet(StringComparer.Ordinal);

    internal static bool Same(int month,int day,HistoricalEvent a,HistoricalEvent b)
    {
        if(a.Year!=b.Year||Normal(a.Region)!=Normal(b.Region))return false;
        string first=Normal(a.Title),second=Normal(b.Title);
        if(first.Length==0||second.Length==0)return false;
        if(first==second||SimpsonsPremiere(month,day,a)&&SimpsonsPremiere(month,day,b))return true;
        // Two common words alone are insufficient to erase distinct events.
        // Require strong overlap in both title and description, with a known year.
        if(a.Year is null)return false;
        var at=Significant(a.Title);var bt=Significant(b.Title);
        int shared=at.Count(bt.Contains);
        if(shared<3||shared*5<Math.Max(at.Count,bt.Count)*4)return false;
        var ax=Significant(a.Summary);var bx=Significant(b.Summary);
        int description=ax.Count(bx.Contains);
        return description>=4&&description*4>=Math.Max(ax.Count,bx.Count)*3;
    }

    internal static HistoricalEvent Merge(HistoricalEvent first,HistoricalEvent second)
    {
        // Keep the most strongly documented existing entry (including its ID,
        // title, summary and verification). Never promote another text's status.
        var chooseSecond=(int)second.Status>(int)first.Status||
            second.Status==first.Status&&
            ((second.Details?.Length??0)>(first.Details?.Length??0)||
             (second.Details?.Length??0)==(first.Details?.Length??0)&&second.Summary.Length>first.Summary.Length);
        var keep=chooseSecond?second:first;
        var other=chooseSecond?first:second;
        return keep with
        {
            Sources=keep.Sources.Concat(other.Sources).Distinct().ToArray(),
            Images=(keep.Images??Array.Empty<ImageRef>()).Concat(other.Images??Array.Empty<ImageRef>())
                .DistinctBy(i=>i.File,StringComparer.OrdinalIgnoreCase).ToArray()
        };
    }
}
