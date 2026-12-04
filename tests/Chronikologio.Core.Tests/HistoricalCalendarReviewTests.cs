using Chronikologio.Core;
using System.Text.Json;
using Xunit;
namespace Chronikologio.Core.Tests;
public sealed class HistoricalCalendarReviewTests
{
    [Fact]
    public void IsolatedBilingualCandidateLoadsExactly()
    {
        var root=Environment.GetEnvironmentVariable("CHRON_HISTORICAL_REVIEW_ROOT");
        if(string.IsNullOrEmpty(root))return;
        using var manifest=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(root,"provenance.json")));
        var m=manifest.RootElement;
        Assert.False(m.GetProperty("publicReleaseApproved").GetBoolean());
        Assert.False(m.GetProperty("legacyContentIncluded").GetBoolean());
        var records=m.GetProperty("records").EnumerateArray().ToArray();
        Assert.Equal(80,records.Length);
        foreach(var region in new[]{"gr","cy"})
        {
            var store=DayStore.Load(Path.Combine(root,"data"),region);
            Assert.Empty(store.Errors);
            Assert.Equal(80,store.DayCount);
            Assert.Equal(80,store.AllCommemorations.Count());
            Assert.Empty(store.AllEvents);
            foreach(var r in records)
            {
                var d=r.GetProperty("date").GetString()!;
                int month=int.Parse(d[..2]),day=int.Parse(d[3..]);
                var el=store.GetDayIn(month,day,"el").Commemorations;
                var en=store.GetDayIn(month,day,"en").Commemorations;
                Assert.Single(el.Where(c=>c.Title==r.GetProperty("titleEl").GetString()&&c.Summary==r.GetProperty("textEl").GetString()));
                Assert.Single(en.Where(c=>c.Title==r.GetProperty("titleEn").GetString()&&c.Summary==r.GetProperty("textEn").GetString()));
            }
        }
        Console.WriteLine("Historical candidate: 80 bilingual records, 80 dates, exact GR and CY load.");
    }
}
