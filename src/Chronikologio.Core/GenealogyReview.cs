using System.Globalization;
using System.Text;

namespace Chronikologio.Core;

/// <summary>Points of a private GEDCOM document that deserve a second look. It only compares what the file
/// records (names and date texts as written): nothing is merged, changed, inferred or saved.</summary>
public static class GenealogyReview
{
    public const int MaximumFindings = 500;
    public enum Kind { SameNameAndBirth, SameName, SeveralParentFamilies, NoFamily, InvalidExactBirth, InvalidExactDeath, DeathBeforeBirth, RecordedParentBornAfterChild }
    public enum DateCheck { NotComparable, Valid, Invalid }
    private static readonly string[] Months=["JAN","FEB","MAR","APR","MAY","JUN","JUL","AUG","SEP","OCT","NOV","DEC"];

    // Review only full modern Gregorian date literals, never infer a calendar
    // conversion, day, month, timezone or historical adoption of the calendar.
    public static DateCheck CheckExactDate(string text,out DateOnly date)
    {
        date=default;
        var parts=text.Trim().Split(' ',StringSplitOptions.RemoveEmptyEntries);
        if(parts.Length==4&&parts[0]=="@#DGREGORIAN@")parts=parts[1..];
        if(parts.Length!=3||parts[0].Length is <1 or >2||parts[2].Length!=4||
            !int.TryParse(parts[0],NumberStyles.None,CultureInfo.InvariantCulture,out var day)||
            !int.TryParse(parts[2],NumberStyles.None,CultureInfo.InvariantCulture,out var year)||
            year<1583||year>9999)return DateCheck.NotComparable;
        int month=Array.IndexOf(Months,parts[1])+1;
        if(month==0)return DateCheck.NotComparable;
        if(day<1||day>DateTime.DaysInMonth(year,month))return DateCheck.Invalid;
        date=new DateOnly(year,month,day);
        return DateCheck.Valid;
    }
    public sealed record Finding(Kind Kind, IReadOnlyList<GedcomPreview.Person> People);
    public sealed record Report(IReadOnlyList<Finding> Findings, int Total)
    {
        public IReadOnlyDictionary<Kind,int> Counts {get;init;}=
            new System.Collections.ObjectModel.ReadOnlyDictionary<Kind,int>(new Dictionary<Kind,int>());
        public int FilteredTotal {get;init;}
    }

    // Compute category totals even when one category is selected. Apply the
    // display cap after filtering, so common findings cannot hide other kinds.
    public static Report Build(GedcomPreview.Document document,Kind? filter=null)
    {
        ArgumentNullException.ThrowIfNull(document);
        if(filter is {} selected&&!Enum.IsDefined(selected))throw new ArgumentOutOfRangeException(nameof(filter));
        var findings = new List<Finding>();
        var counts=Enum.GetValues<Kind>().ToDictionary(k=>k,_=>0);
        var total = 0;
        var filteredTotal=0;
        void Add(Kind kind, IReadOnlyList<GedcomPreview.Person> people)
        {
            total++;counts[kind]++;
            if(filter is {} requested&&requested!=kind)return;
            filteredTotal++;
            if (findings.Count < MaximumFindings) findings.Add(new(kind, people));
        }
        // Homonyms are normal in a family (grandchildren take the names of grandparents): a different
        // recorded birth therefore clears the suspicion, and only a missing one leaves it open.
        foreach (var name in document.People.Where(p => Fold(p.Name).Length > 0).GroupBy(p => Fold(p.Name), StringComparer.Ordinal).Where(g => g.Count() > 1))
        {
            var births = name.GroupBy(p => BirthKey(p.Birth), StringComparer.Ordinal).ToArray();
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
            var birth=CheckExactDate(person.Birth,out var born);
            var death=CheckExactDate(person.Death,out var died);
            if(birth==DateCheck.Invalid)Add(Kind.InvalidExactBirth,[person]);
            if(death==DateCheck.Invalid)Add(Kind.InvalidExactDeath,[person]);
            if(birth==DateCheck.Valid&&death==DateCheck.Valid&&died<born)
                Add(Kind.DeathBeforeBirth,[person]);
        }
        // Compare only two actual complete Gregorian dates on explicit
        // parent/child membership edges. This is a review cue, not biological
        // parentage, adoption, or a proposed automatic correction.
        var byId=document.People.ToDictionary(p=>p.Id,StringComparer.Ordinal);
        var dates=new Dictionary<string,DateOnly>(StringComparer.Ordinal);
        foreach(var person in document.People)
            if(CheckExactDate(person.Birth,out var date)==DateCheck.Valid)dates[person.Id]=date;
        var seenPairs=new HashSet<(string Parent,string Child)>();
        foreach(var family in document.Families)
            foreach(var parent in family.Parents)
                foreach(var child in family.Children)
                    if(dates.TryGetValue(parent,out var parentBorn)&&dates.TryGetValue(child,out var childBorn)&&
                        parentBorn>childBorn&&seenPairs.Add((parent,child)))
                        Add(Kind.RecordedParentBornAfterChild,[byId[parent],byId[child]]);
        return new(findings.AsReadOnly(),total)
        {
            Counts=new System.Collections.ObjectModel.ReadOnlyDictionary<Kind,int>(counts),
            FilteredTotal=filteredTotal
        };
    }

    private static string BirthKey(string text)
        =>CheckExactDate(text,out var date)==DateCheck.Valid
            ?"DATE:"+date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture):Fold(text);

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
