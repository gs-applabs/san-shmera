using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Chronikologio.Core;

/// <summary>
/// English for the parts of a day that have no entry in the en-*.tsv files: calendar texts (fasting, holidays, name etymologies,
/// source notes, titles) come from data/i18n/text-en.tsv, one "Greek TAB English" per line; names of name days are transliterated.
/// A text without a translation stays as it is.
/// </summary>
public sealed class EnglishText
{
    private readonly Dictionary<string, string> _map = new(StringComparer.Ordinal);

    // The two notes of the date cross-check carry a name inside.
    private static readonly Regex NameCheck = new("^Διασταύρωση ημερομηνίας με το ανοιχτό εορτολόγιο Orthocal \\(βασίζεται στο εορτολόγιο της OCA\\): το όνομα «(?<name>[^»]+)» εμφανίζεται την ίδια ημέρα\\. Έγινε σύγκριση ονομάτων, όχι αντιγραφή κειμένου\\.$", RegexOptions.CultureInvariant);
    private const string FeastCheck = "Διασταύρωση ημερομηνίας με το ανοιχτό εορτολόγιο Orthocal (βασίζεται στο εορτολόγιο της OCA): η εορτή αναφέρεται την ίδια ημέρα. Έγινε έλεγχος ονομάτων από τον συντάκτη, όχι αντιγραφή κειμένου.";

    public int Count => _map.Count;

    public void Add(IEnumerable<string> lines)
    {
        foreach (var line in lines)
        {
            if (line.Length == 0 || line[0] == '#') continue;
            var tab = line.IndexOf('\t');
            if (tab <= 0 || tab == line.Length - 1) continue;
            _map[Paragraphs(line[..tab]).Trim()] = Paragraphs(line[(tab + 1)..]).Trim();
        }
    }

    private static string Paragraphs(string text) => text.Replace(" // ", "\n");

    public string Of(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        if (_map.TryGetValue(text.Trim(), out var english)) return english;
        if (text == FeastCheck) return "Date cross-checked against the open Orthocal calendar (based on the calendar of the OCA): the feast is listed on the same day. The names were checked by the editor; no text was copied.";
        var check = NameCheck.Match(text);
        return check.Success
            ? $"Date cross-checked against the open Orthocal calendar (based on the calendar of the OCA): the name “{Latin(check.Groups["name"].Value)}” appears on the same day. Names were compared; no text was copied."
            : text;
    }

    private string? Optional(string? text) => text is null ? null : Of(text);

    private SourceRef[] Sources(IEnumerable<SourceRef> sources) => sources.Select(s => s with { Citation = Of(s.Citation) }).ToArray();

    private NameDay Name(NameDay n) => n with
    {
        Name = Latin(n.Name),
        Variants = n.Variants.Select(Latin).ToArray(),
        // the Greek forms stay available to the search
        Originals = n.Originals.Length > 0 ? n.Originals : n.Variants.Prepend(n.Name).ToArray(),
        Etymology = new Etymology(Of(n.Etymology.Origin), Of(n.Etymology.Meaning), Optional(n.Etymology.Note))
    };

    // A caption is the Greek name of its subject: the English view shows the English name of the entry instead; a known credit is translated.
    private ImageRef[]? Captions(ImageRef[]? images, string english) => images?.Select(i => i with
    {
        Caption = i.Caption.Any(c => c is >= '\u0370' and <= '\u03ff' or >= '\u1f00' and <= '\u1fff') ? english : i.Caption,
        Creator = Of(i.Creator)
    }).ToArray();

    private Person Of(Person p)
    {
        var name = Of(p.Name);
        return p with { Name = name, Description = Of(p.Description), Region = Of(p.Region), Images = Captions(p.Images, name) };
    }

    public Holiday Holiday(Holiday h) => h with { Name = Of(h.Name), Place = Optional(h.Place), Note = Optional(h.Note) };

    public DayView Apply(DayView v) => v with
    {
        Fasting = Optional(v.Fasting),
        Holidays = v.HolidayList.Select(Holiday).ToList(),
        Commemorations = v.Commemorations.Select(c => c with
        {
            Title = Of(c.Title),
            Summary = Of(c.Summary),
            Details = Optional(c.Details),
            Names = c.Names.Select(Name).ToArray(),
            Sources = Sources(c.Sources),
            Images = Captions(c.Images, Of(c.Title))
        }).ToList(),
        Events = v.Events.Select(e => e with
        {
            Title = Of(e.Title), Summary = Of(e.Summary), Details = Optional(e.Details), Sources = Sources(e.Sources),
            Region = Of(e.Region), Images = Captions(e.Images, Of(e.Title))
        }).ToList(),
        Births = v.People.Select(Of).ToList(),
        Deaths = v.DeathList.Select(Of).ToList()
    };

    /// <summary>Greek letters in Latin letters (the usual passport style); other characters are kept.</summary>
    public static string Latin(string greek)
    {
        // letters without accents; a diaeresis is remembered because it breaks a pair such as "αϊ"
        var letters = new List<(char Letter, bool Upper, bool Apart)>();
        foreach (var ch in greek.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark)
            {
                if (ch == '̈' && letters.Count > 0) letters[^1] = letters[^1] with { Apart = true };
                continue;
            }
            letters.Add((char.ToLowerInvariant(ch), char.IsUpper(ch), false));
        }
        var result = new StringBuilder();
        for (var i = 0; i < letters.Count; i++)
        {
            var (c, upper, _) = letters[i];
            var next = i + 1 < letters.Count && !letters[i + 1].Apart ? letters[i + 1].Letter : '\0';
            var start = i == 0 || !char.IsLetter(letters[i - 1].Letter);
            var used = 1;
            string? part = (c, next) switch
            {
                ('ο', 'υ') => "ou",
                ('ε', 'ι') => "ei",
                ('ο', 'ι') => "oi",
                ('α', 'ι') => "ai",
                ('μ', 'π') => start ? "b" : "mp",
                ('ν', 'τ') => start ? "d" : "nt",
                ('γ', 'γ') => "ng",
                ('γ', 'κ') => start ? "g" : "ng",
                ('α', 'υ') => Voiceless(letters, i + 2) ? "af" : "av",
                ('ε', 'υ') => Voiceless(letters, i + 2) ? "ef" : "ev",
                _ => null
            };
            if (part is not null) used = 2;
            else part = c switch
            {
                'α' => "a", 'β' => "v", 'γ' => "g", 'δ' => "d", 'ε' => "e", 'ζ' => "z", 'η' => "i", 'θ' => "th", 'ι' => "i", 'κ' => "k",
                'λ' => "l", 'μ' => "m", 'ν' => "n", 'ξ' => "x", 'ο' => "o", 'π' => "p", 'ρ' => "r", 'σ' => "s", 'ς' => "s", 'τ' => "t",
                'υ' => "y", 'φ' => "f", 'χ' => "ch", 'ψ' => "ps", 'ω' => "o", _ => c.ToString()
            };
            result.Append(upper ? char.ToUpperInvariant(part[0]) + part[1..] : part);
            i += used - 1;
        }
        return result.ToString();
    }

    private static bool Voiceless(List<(char Letter, bool Upper, bool Apart)> letters, int at) => at < letters.Count && "θκξπστφχψ".Contains(letters[at].Letter);
}
