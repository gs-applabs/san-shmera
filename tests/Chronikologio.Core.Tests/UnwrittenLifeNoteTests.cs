using Chronikologio.Core;
using Xunit;

namespace Chronikologio.Core.Tests;

public class UnwrittenLifeNoteTests
{
    [Fact]
    public void An_entry_with_a_life_does_not_say_that_the_life_is_unwritten()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !Directory.Exists(Path.Combine(dir, "data", "saints"))) dir = Path.GetDirectoryName(dir);
        var store = DayStore.Load(Path.Combine(dir ?? throw new DirectoryNotFoundException("data folder not found"), "data"));
        var all = store.AllCommemorationsByDay().Where(x => x.C.Details is not null).ToList();
        Assert.NotEmpty(all);
        Assert.DoesNotContain(all, x => x.C.Summary.Contains("δεν έχει ακόμη γραφτεί", StringComparison.Ordinal));
        foreach (var day in all.Select(x => (x.Month, x.Day)).Distinct())
            Assert.DoesNotContain(store.GetDayIn(day.Month, day.Day, "en").Commemorations,
                c => c.Details is not null && c.Summary.Contains("has not been written yet", StringComparison.Ordinal));
    }
}
