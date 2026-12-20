using Chronikologio.Core;
using Xunit;

namespace Chronikologio.Core.Tests;

public class IdTests
{
    private static string FindData()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !Directory.Exists(Path.Combine(dir, "data"))) dir = Path.GetDirectoryName(dir);
        return Path.Combine(dir ?? throw new DirectoryNotFoundException("data folder not found"), "data");
    }

    private static IEnumerable<(string Kind, int Month, int Day, int? Year, string Title, string? Id)> Entries(DayStore store)
    {
        for (var i = 0; i < 366; i++)
        {
            var d = new DateOnly(2024, 1, 1).AddDays(i);
            var day = store.GetDay(d.Month, d.Day);
            foreach (var c in day.Commemorations) yield return ("saint", d.Month, d.Day, null, c.Title, c.Id);
            foreach (var e in day.Events) yield return ("event", d.Month, d.Day, e.Year, e.Title, e.Id);
            foreach (var p in day.People) yield return ("birth", d.Month, d.Day, p.Year, p.Name, p.Id);
            foreach (var p in day.DeathList) yield return ("death", d.Month, d.Day, p.Year, p.Name, p.Id);
        }
    }

    [Fact]
    public void TheIdOfAnEntryComesFromItsContent()
    {
        var a = EntryIds.Make("event", 12, 6, 1917, "Η Φινλανδία κηρύσσει την ανεξαρτησία της");
        Assert.Equal(a, EntryIds.Make("event", 12, 6, 1917, "Η  ΦΙΝΛΑΝΔΙΑ κηρύσσει την ανεξαρτησία της"));   // case and accents do not matter
        Assert.NotEqual(a, EntryIds.Make("event", 12, 7, 1917, "Η Φινλανδία κηρύσσει την ανεξαρτησία της"));
        Assert.StartsWith("event:12-06:1917:", a);
        Assert.StartsWith("saint:12-06:x:", EntryIds.Make("saint", 12, 6, null, "Άγιος Νικόλαος"));
    }

    [Fact]
    public void EveryEntryHasAnIdThatIsUniqueAndInTheRegistry()
    {
        var data = FindData();
        var registry = EntryIds.LoadRegistry(data);
        Assert.True(registry.Count > 0, "data/ids/ids.tsv is missing: write it with CHRON_IDS=<path> dotnet test --filter DumpIdRegistry");
        foreach (var region in new[] { "gr", "cy" })
        {
            var all = Entries(DayStore.Load(data, region)).ToList();
            Assert.DoesNotContain(all, e => string.IsNullOrEmpty(e.Id));
            var duplicates = all.GroupBy(e => e.Id).Where(g => g.Count() > 1).Select(g => g.Key + " " + g.First().Title).Take(10).ToList();
            Assert.True(duplicates.Count == 0, region + ": duplicate ids: " + string.Join("; ", duplicates));
            var missing = all.Where(e => !registry.ContainsKey(EntryIds.Key(e.Kind, e.Month, e.Day, e.Year, e.Title))).Select(e => $"{e.Kind} {e.Month:00}-{e.Day:00} {e.Year} {e.Title}").Take(10).ToList();
            Assert.True(missing.Count == 0, region + ": not in the registry (regenerate it with CHRON_IDS): " + string.Join("; ", missing));
        }
    }

    [Theory]
    [InlineData(6, 9, 1815, "Υπογράφεται η τελική πράξη του Συνεδρίου της Βιέννης", "Η Τελική Πράξη του Συνεδρίου της Βιέννης", "event:06-09:1815:15402909")]
    [InlineData(9, 10, 2008, "Λειτουργεί ο Μεγάλος Επιταχυντής Αδρονίων", "Ο Μεγάλος Επιταχυντής Αδρονίων ξεκινά", "event:09-10:2008:87a05f3f")]
    [InlineData(11, 6, 1860, "Ο Αβραάμ Λίνκολν εκλέγεται πρόεδρος", "Ο Λίνκολν εκλέγεται πρόεδρος", "event:11-06:1860:3102e73a")]
    [InlineData(11, 18, 1928, "Η πρεμιέρα του «Steamboat Willie»", "Το «Steamboat Willie» και ο Μίκυ Μάους", "event:11-18:1928:fbb51845")]
    [InlineData(12, 14, 1911, "Ο Ρόαλντ Αμούνσεν φτάνει στον Νότιο Πόλο", "Ο Αμούνδσεν φτάνει στον Νότιο Πόλο", "event:12-14:1911:bf051f05")]
    [InlineData(12, 15, 1791, "Η Διακήρυξη των Δικαιωμάτων των ΗΠΑ", "Επικυρώνεται η Διακήρυξη Δικαιωμάτων", "event:12-15:1791:c2ac9e59")]
    [InlineData(12, 17, 1903, "Οι αδελφοί Ράιτ πραγματοποιούν την πρώτη πτήση με κινητήρα", "Η πρώτη πτήση των αδελφών Ράιτ", "event:12-17:1903:6d55e01b")]
    [InlineData(12, 25, 800, "Ο Καρλομάγνος στέφεται αυτοκράτορας στη Ρώμη", "Ο Καρλομάγνος στέφεται αυτοκράτορας", "event:12-25:800:8f07d789")]
    [InlineData(12, 28, 1895, "Η πρώτη δημόσια προβολή των αδελφών Λουμιέρ", "Η πρώτη δημόσια προβολή κινηματογράφου", "event:12-28:1895:4d13afe6")]
    public void ReviewedHistoricalTitlesRetainTheirOriginalRegistryId(int month,int day,int year,string oldTitle,string newTitle,string id)
    {
        var data=FindData();
        var registry=EntryIds.LoadRegistry(data);
        Assert.Equal(id,registry[EntryIds.Key("event",month,day,year,oldTitle)]);
        Assert.Equal(id,registry[EntryIds.Key("event",month,day,year,newTitle)]);
        var events=DayStore.Load(data,"gr").GetDayIn(month,day,"el").Events;
        Assert.Single(events,e=>e.Id==id);
    }

    [Theory]
    [InlineData(2, 19, 1959, "Οι Συμφωνίες του Λονδίνου", "Οι συμφωνίες Ζυρίχης-Λονδίνου για την Κύπρο", "event:02-19:1959:04ba34bc")]
    [InlineData(7, 15, 1974, "Το πραξικόπημα κατά του Μακαρίου", "Το πραξικόπημα κατά του Μακαρίου στην Κύπρο", "event:07-15:1974:13161471")]
    [InlineData(8, 3, 1977, "Πεθαίνει ο Αρχιεπίσκοπος Μακάριος Γ΄", "Πεθαίνει ο Πρόεδρος και Αρχιεπίσκοπος Μακάριος Γ΄", "event:08-03:1977:e65070ab")]
    [InlineData(11, 15, 1983, "Μονομερής ανακήρυξη του «κράτους» στα κατεχόμενα", "Η μονομερής ανακήρυξη του κατεχομένου βορρά", "event:11-15:1983:099c700d")]
    public void CyprusHistoricalTitleAliasesKeepOriginalId(int month,int day,int year,string oldTitle,string newTitle,string id)
    {
        var data=FindData();
        var registry=EntryIds.LoadRegistry(data);
        Assert.Equal(id,registry[EntryIds.Key("event",month,day,year,oldTitle)]);
        Assert.Equal(id,registry[EntryIds.Key("event",month,day,year,newTitle)]);
        var events=DayStore.Load(data,"cy").GetDayIn(month,day,"el").Events;
        Assert.Single(events,e=>e.Id==id);
        Assert.Single(events,e=>e.Year==year&&(e.Title==oldTitle||e.Title==newTitle));
    }

    [Fact]
    public void DumpIdRegistry()
    {
        var file = Environment.GetEnvironmentVariable("CHRON_IDS");
        if (string.IsNullOrEmpty(file)) return;
        var data = FindData();
        // keep the identifiers already given, add the new ones
        var old = EntryIds.LoadRegistry(data);
        var rows = new SortedDictionary<string, string>(StringComparer.Ordinal);
        // Keep retired titles as aliases: translations, images and saved references
        // can still depend on the stable registry ID after a display-title correction.
        var existing = Path.Combine(data,"ids",EntryIds.RegistryFile);
        if (File.Exists(existing))
            foreach (var line in File.ReadLines(existing))
            {
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith('#')) continue;
                var f=line.Split('|');
                if(f.Length<5||f[2].Length!=5||!int.TryParse(f[2][..2],out var m)||!int.TryParse(f[2][3..],out var d))continue;
                int? year=int.TryParse(f[3],out var y)?y:null;
                var key=EntryIds.Key(f[1],m,d,year,string.Join("|",f.Skip(4)));
                if(old.TryGetValue(key,out var retained)&&retained==f[0])rows[retained+"|"+key]=line;
            }
        foreach (var region in new[] { "gr", "cy" })
            foreach (var e in Entries(DayStore.Load(data, region)))
            {
                var key = EntryIds.Key(e.Kind, e.Month, e.Day, e.Year, e.Title);
                var id = old.TryGetValue(key, out var kept) ? kept : EntryIds.Make(e.Kind, e.Month, e.Day, e.Year, e.Title);
                rows[id + "|" + key] = $"{id}|{e.Kind}|{e.Month:00}-{e.Day:00}|{e.Year}|{e.Title}";
            }
        var lines = new List<string> { "# id|kind|MM-DD|year|title   (stable identifiers; written by the test DumpIdRegistry, never by hand except to keep an id when a title is corrected)" };
        lines.AddRange(rows.Values);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllLines(file, lines, new System.Text.UTF8Encoding(false));
    }
}

public class NameDumpTests
{
    [Fact]
    public void DumpNames()
    {
        var file = Environment.GetEnvironmentVariable("CHRON_NAMES");
        if (string.IsNullOrEmpty(file)) return;
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !Directory.Exists(Path.Combine(dir, "data"))) dir = Path.GetDirectoryName(dir);
        var lines = new List<string>();
        foreach (var region in new[] { "gr", "cy" })
        {
            var store = DayStore.Load(Path.Combine(dir!, "data"), region);
            // only the database that was written by hand: the memories taken from the Megas Synaxaristis are not counted (they are what is compared with it)
            foreach (var (m, d, c) in store.AllCommemorationsByDay().Where(x => !x.C.Sources.Any(s => s.Url?.Contains("synaxarion.gr/gr/sid/", StringComparison.Ordinal) == true || s.Url?.Contains("wikipedia.org/wiki/%CE%A0", StringComparison.Ordinal) == true)))
            {
                lines.Add($"title|{m:00}-{d:00}|{c.Title}");
                foreach (var n in c.Names) lines.Add($"{m:00}-{d:00}|{n.Name}|{string.Join(",", n.Variants)}|{n.Etymology.Origin}|{n.Etymology.Meaning}");
            }
        }
        File.WriteAllLines(file, lines.Distinct());
    }
}
