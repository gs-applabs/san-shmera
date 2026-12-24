using System.Globalization;
using System.Text;

namespace Chronikologio.Core;

/// <summary>Points of a private GEDCOM document that deserve a second look. It only compares what the file
/// records (names and date texts as written): nothing is merged, changed, inferred or saved.</summary>
public static class GenealogyReview
{
    public const int MaximumFindings = 500;
    public enum Kind { SameNameAndBirth, SameName, SeveralParentFamilies, NoFamily }
    public sealed record Finding(Kind Kind, IReadOnlyList<GedcomPreview.Person> People);
    public sealed record Report(IReadOnlyList<Finding> Findings, int Total);

    public static Report Build(GedcomPreview.Document document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var findings = new List<Finding>();
        var total = 0;
        void Add(Kind kind, IReadOnlyList<GedcomPreview.Person> people)
        {
            total++;
            if (findings.Count < MaximumFindings) findings.Add(new(kind, people));
        }
        // Homonyms are normal in a family (grandchildren take the names of grandparents): a different
        // recorded birth therefore clears the suspicion, and only a missing one leaves it open.
        foreach (var name in document.People.Where(p => Fold(p.Name).Length > 0).GroupBy(p => Fold(p.Name), StringComparer.Ordinal).Where(g => g.Count() > 1))
        {
            var births = name.GroupBy(p => Fold(p.Birth), StringComparer.Ordinal).ToArray();
            foreach (var same in births.Where(g => g.Key.Length > 0 && g.Count() > 1)) Add(Kind.SameNameAndBirth, same.ToArray());
            if (births.Any(g => g.Key.Length == 0)) Add(Kind.SameName, name.ToArray());
        }
        var parentFamilies = new Dictionary<string, int>(StringComparer.Ordinal);
        var linked = new HashSet<string>(StringComparer.Ordinal);
        foreach (var family in document.Families)
        {
            foreach (var id in family.Children) parentFamilies[id] = parentFamilies.GetValueOrDefault(id) + 1;
            if (family.Parents.Count + family.Children.Count > 1) linked.UnionWith(family.Parents.Concat(family.Children));
        }
        foreach (var person in document.People)
        {
            if (parentFamilies.GetValueOrDefault(person.Id) > 1) Add(Kind.SeveralParentFamilies, [person]);
            if (!linked.Contains(person.Id)) Add(Kind.NoFamily, [person]);
        }
        return new(findings.AsReadOnly(), total);
    }

    private static string Fold(string text)
    {
        var folded = new StringBuilder(text.Length);
        var space = false;
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsWhiteSpace(c)) { space = folded.Length > 0; continue; }
            if (space) { folded.Append(' '); space = false; }
            folded.Append(char.ToUpperInvariant(c));
        }
        return folded.ToString();
    }
}
