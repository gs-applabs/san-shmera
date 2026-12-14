using Chronikologio.Core;
using Xunit;

namespace Chronikologio.Core.Tests;

public class EnglishTextTests
{
    [Theory]
    [InlineData("Γεώργιος", "Georgios")]
    [InlineData("Ευαγγελία", "Evangelia")]
    [InlineData("Ευστάθιος", "Efstathios")]
    [InlineData("Μπάμπης", "Bampis")]
    [InlineData("Θεοχάρης", "Theocharis")]
    [InlineData("Λουκία", "Loukia")]
    [InlineData("Ραΐσα", "Raisa")]
    public void Names_are_written_in_Latin_letters(string greek, string latin) => Assert.Equal(latin, EnglishText.Latin(greek));

    [Fact]
    public void A_known_text_is_translated_and_an_unknown_one_is_kept()
    {
        var english = new EnglishText();
        english.Add(new[] { "# comment", "Νηστεία της Τετάρτης.\tWednesday fast.", "Μία // Δύο\tOne // Two" });
        Assert.Equal(2, english.Count);
        Assert.Equal("Wednesday fast.", english.Of("Νηστεία της Τετάρτης."));
        Assert.Equal("One\nTwo", english.Of("Μία\nΔύο"));
        Assert.Equal("Άγνωστο", english.Of("Άγνωστο"));
    }

    [Fact]
    public void An_English_name_day_keeps_the_Greek_forms_for_the_search()
    {
        var day = new DayView(1, 1, new[]
        {
            new Commemoration("Τίτλος", "Περίληψη", null,
                new[] { new NameDay("Βασίλειος", new[] { "Βασιλική" }, new Etymology("ελληνική", "x")) }, Verification.Unverified, Array.Empty<SourceRef>())
        }, Array.Empty<HistoricalEvent>());
        var english = new EnglishText();
        var name = english.Apply(english.Apply(day)).Names.Single();
        Assert.Equal("Vasileios", name.Name);
        Assert.Equal(new[] { "Vasiliki" }, name.Variants);
        Assert.Equal(new[] { "Βασίλειος", "Βασιλική" }, name.Originals);
    }
}

public class EnglishHolidayEvidenceTests
{
    [Theory]
    [InlineData("Ρέθυμνο")]
    [InlineData("Rethymno")]
    public void A_local_holiday_keeps_its_scope_in_both_languages(string place)
    {
        var holiday = new Holiday(new DateOnly(2026, 11, 8), HolidayKind.Local, "x", place);
        Assert.Equal(HolidayScope.LocalPublicService, HolidayEvidence.For(holiday, "gr").Scope);
    }
}

public class LazyEnglishTests
{
    [Fact]
    public void English_asked_after_a_Greek_load_is_read_then()
    {
        var root = Path.Combine(Path.GetTempPath(), "chron-lazy-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "i18n"));
        try
        {
            File.WriteAllText(Path.Combine(root, "i18n", "events-1.tsv"), "01-01|1900|Ελλάδα|Τίτλος|Περίληψη\n");
            File.WriteAllText(Path.Combine(root, "i18n", "text-en.tsv"), "Τίτλος\tTitle\n");
            var store = DayStore.Load(root);
            Assert.Empty(store.Errors);
            Assert.Equal("Title", Assert.Single(store.GetDayIn(1, 1, "en").Events).Title);
        }
        finally { Directory.Delete(root, true); }
    }
}
