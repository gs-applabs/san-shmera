using System.Text.Json;
using Chronikologio.Core;
using Xunit;

namespace Chronikologio.Core.Tests;

/// <summary>The lines of the day for the News Crawler running without Opsis: a small file, rewritten only when its content changes.</summary>
public class FeedExchangeTests
{
    private static string DataRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !Directory.Exists(Path.Combine(dir, "data"))) dir = Path.GetDirectoryName(dir);
        return Path.Combine(dir ?? throw new DirectoryNotFoundException("data folder not found"), "data");
    }

    private static readonly DayStore Store = DayStore.Load(DataRoot());
    private static readonly DateOnly Day = new(2026, 3, 25);

    [Fact]
    public void FileHasSchema1AndOneEntryPerDayWithLines()
    {
        var json = FeedExchange.Build(Store, Day);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        Assert.Equal(1, root.GetProperty("schema").GetInt32());
        Assert.Equal("san-simera", root.GetProperty("key").GetString());
        var days = root.GetProperty("days");
        Assert.Equal(FeedExchange.DaysAhead, days.GetArrayLength());
        Assert.Equal("2026-03-25", days[0].GetProperty("date").GetString());
        Assert.NotEmpty(days[0].GetProperty("lines").EnumerateArray());
        Assert.All(days.EnumerateArray().SelectMany(d => d.GetProperty("lines").EnumerateArray()), l => Assert.False(string.IsNullOrWhiteSpace(l.GetString())));
        Assert.True(System.Text.Encoding.UTF8.GetByteCount(json) <= FeedExchange.MaxFeedBytes);   // the Crawler refuses bigger files
    }

    [Theory]
    [InlineData("th-TH")]
    [InlineData("ar-SA")]
    [InlineData("el-GR")]
    public void WireDateUsesGregorianCalendarRegardlessOfProcessCulture(string culture)
    {
        var before = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo(culture);
            using var doc = JsonDocument.Parse(FeedExchange.Build(Store, Day));
            var actual = doc.RootElement.GetProperty("days").EnumerateArray().Select(d=>d.GetProperty("date").GetString()).ToArray();
            Assert.Equal(Enumerable.Range(0, FeedExchange.DaysAhead).Select(i=>Day.AddDays(i).ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture)),actual);
        }
        finally { System.Globalization.CultureInfo.CurrentCulture = before; }
    }

    [Fact]
    public void OversizedOrCorruptExistingFileIsReplacedWithCanonicalUtf8()
    {
        var dir = Path.Combine(Path.GetTempPath(), "chron-feed-repair-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, FeedExchange.FileName);
            File.WriteAllBytes(path, new byte[FeedExchange.MaxFeedBytes + 1]);
            Assert.True(FeedExchange.TryWrite(Store, Day, dir));
            var expected = File.ReadAllBytes(path);
            Assert.InRange(expected.Length, 1, FeedExchange.MaxFeedBytes);
            var corrupt = (byte[])expected.Clone();
            corrupt[0] = 0;
            File.WriteAllBytes(path, corrupt);
            Assert.True(FeedExchange.TryWrite(Store, Day, dir));
            Assert.Equal(expected, File.ReadAllBytes(path));
            Assert.False(FeedExchange.TryWrite(Store, Day, dir));
            Assert.Empty(Directory.GetFiles(dir, "*.tmp"));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void OversizedNewPayloadDoesNotReplaceLastUsableFeed()
    {
        var dir = Path.Combine(Path.GetTempPath(), "chron-feed-budget-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var data = Path.Combine(dir, "data");
            Directory.CreateDirectory(data);
            // A synthetic oversized name; ticker policy intentionally does not truncate name-day lines.
            File.WriteAllText(Path.Combine(data, "saints-test.tsv"),
                "03-25|Synthetic feast|Synthetic summary|" + new string('A', FeedExchange.MaxFeedBytes + 1) + "~~~");
            var oversized = DayStore.Load(data);
            Assert.True(System.Text.Encoding.UTF8.GetByteCount(FeedExchange.Build(oversized, Day)) > FeedExchange.MaxFeedBytes);
            var feed = Path.Combine(dir, "feeds");
            using var publisher = new FeedPublication(feed);
            Assert.Equal(FeedWriteResult.Written, publisher.Publish(Store, Day));
            var path = Path.Combine(feed, FeedExchange.FileName);
            var previous = File.ReadAllBytes(path);
            Assert.Equal(FeedWriteResult.Unavailable, publisher.Publish(oversized, Day));
            Assert.Equal(previous, File.ReadAllBytes(path));
            Assert.Empty(Directory.GetFiles(feed, "*.tmp"));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void ConcurrentPublishLeavesValidJsonAndNoTemporaryFiles()
    {
        var dir = Path.Combine(Path.GetTempPath(), "chron-feeds-" + Guid.NewGuid().ToString("N"));
        try
        {
            Assert.True(FeedExchange.TryWrite(Store, Day, dir));
            Parallel.For(0, 16, i => FeedExchange.TryWrite(Store, Day.AddDays(i % 3), dir));
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, FeedExchange.FileName)));
            Assert.Equal(FeedExchange.DaysAhead, doc.RootElement.GetProperty("days").GetArrayLength());
            Assert.Empty(Directory.GetFiles(dir, "*.tmp"));
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public void CooperativePublisherRetainsOwnershipUntilDisposed()
    {
        var dir=Path.Combine(Path.GetTempPath(),"chron-lease-"+Guid.NewGuid().ToString("N"));
        try
        {
            using var first=new FeedPublication(dir);
            using var second=new FeedPublication(dir);
            Assert.Equal(FeedWriteResult.Written,first.Publish(Store,Day));
            Assert.True(first.HasOwnership);
            Assert.Equal(FeedWriteResult.Busy,second.Publish(Store,Day.AddDays(1)));
            Assert.False(second.HasOwnership);
            Assert.Equal(FeedWriteResult.Unchanged,first.Publish(Store,Day));
            first.Dispose();
            Assert.Equal(FeedWriteResult.Written,second.Publish(Store,Day.AddDays(1)));
            Assert.Equal(FeedWriteResult.Unavailable,first.Publish(Store,Day));
        }
        finally { if(Directory.Exists(dir))Directory.Delete(dir,true); }
    }

    [Fact]
    public void OneShotWriterCannotBypassAnActivePublisher()
    {
        var dir=Path.Combine(Path.GetTempPath(),"chron-one-shot-"+Guid.NewGuid().ToString("N"));
        try
        {
            using var owner=new FeedPublication(dir);
            Assert.Equal(FeedWriteResult.Written,owner.Publish(Store,Day));
            var path=Path.Combine(dir,FeedExchange.FileName);
            var original=File.ReadAllBytes(path);
            Assert.False(FeedExchange.TryWrite(Store,Day.AddDays(1),dir));
            Assert.Equal(original,File.ReadAllBytes(path));
            Assert.Empty(Directory.GetFiles(dir,"*.tmp"));
            owner.Dispose();
            Assert.True(FeedExchange.TryWrite(Store,Day.AddDays(1),dir));
            Assert.False(FeedExchange.TryWrite(Store,Day.AddDays(1),dir));
            using var successor=new FeedPublication(dir);
            Assert.Equal(FeedWriteResult.Written,successor.Publish(Store,Day.AddDays(2)));
        }
        finally { if(Directory.Exists(dir))Directory.Delete(dir,true); }
    }

    [Fact]
    public void OneShotConcurrentCallsCannotReplaceOwnedFeed()
    {
        var dir=Path.Combine(Path.GetTempPath(),"chron-one-shot-race-"+Guid.NewGuid().ToString("N"));
        try
        {
            using var owner=new FeedPublication(dir);
            Assert.Equal(FeedWriteResult.Written,owner.Publish(Store,Day));
            var path=Path.Combine(dir,FeedExchange.FileName);
            var original=File.ReadAllBytes(path);
            var results=Enumerable.Range(1,16).AsParallel().Select(i=>FeedExchange.TryWrite(Store,Day.AddDays(i),dir)).ToArray();
            Assert.All(results,result=>Assert.False(result));
            Assert.Equal(original,File.ReadAllBytes(path));
            Assert.Empty(Directory.GetFiles(dir,"*.tmp"));
        }
        finally { if(Directory.Exists(dir))Directory.Delete(dir,true); }
    }

    [Fact]
    public void WritesOnlyWhenTheContentChangesAndNeverThrows()
    {
        var dir = Path.Combine(Path.GetTempPath(), "chron-feeds-" + Guid.NewGuid().ToString("N"));
        try
        {
            Assert.True(FeedExchange.TryWrite(Store, Day, dir));
            Assert.True(File.Exists(Path.Combine(dir, FeedExchange.FileName)));
            Assert.False(FeedExchange.TryWrite(Store, Day, dir));            // same day, same lines: no write
            Assert.True(FeedExchange.TryWrite(Store, Day.AddDays(1), dir));  // the next day: new content
            Assert.False(File.Exists(Path.Combine(dir, FeedExchange.FileName + ".tmp")));
            // the folder cannot be created (a file is in the way): false, no exception
            var blocker = Path.Combine(dir, "blocker");
            File.WriteAllText(blocker, "x");
            Assert.False(FeedExchange.TryWrite(Store, Day, Path.Combine(blocker, "feeds")));
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }
    [Fact]
    public void CanonicalFeedMatchesEveryDayOfBothRegionalCalendarsAndBothLanguages()
    {
        var original=Loc.Language;
        try
        {
            foreach(var region in DayStore.Regions)
            {
                var store=DayStore.Load(DataRoot(),region);
                foreach(var language in new[]{"el","en"})
                {
                    Assert.True(Loc.Set(language));
                    for(var date=new DateOnly(2028,1,1);date.Year==2028;date=date.AddDays(1))
                    {
                        var json=FeedExchange.Build(store,date,1);
                        using var doc=JsonDocument.Parse(json);
                        var root=doc.RootElement;
                        Assert.Equal(region,root.GetProperty("region").GetString());
                        Assert.Equal(language,root.GetProperty("language").GetString());
                        var row=root.GetProperty("days")[0];
                        Assert.Equal(date.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture),row.GetProperty("date").GetString());
                        var expected=SanSimeraFeed.BuildForTicker(store,date).Take(12).Where(x=>!string.IsNullOrWhiteSpace(x.Text)).Select(x=>x.Text);
                        Assert.Equal(expected,row.GetProperty("lines").EnumerateArray().Select(x=>x.GetString()));
                        Assert.InRange(System.Text.Encoding.UTF8.GetByteCount(json),1,FeedExchange.MaxFeedBytes);
                    }
                }
            }
        }
        finally{Loc.Set(original);}
    }
}
