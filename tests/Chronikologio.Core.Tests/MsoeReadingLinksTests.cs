using Chronikologio.Core;
using Xunit;

namespace Chronikologio.Core.Tests;

public class MsoeReadingLinksTests
{
    [Fact]
    public void TwelveMonthsHaveDistinctPublisherLinksAndNoUnverifiedDayGuess()
    {
        var months=new HashSet<string>();
        for(int month=1;month<=12;month++)
        {
            var links=MsoeReadingLinks.ForDate(new DateOnly(2024,month,17));
            Assert.Equal(3,links.Count);
            Assert.All(links,link=>
            {
                Assert.Equal("external-reading",link.Kind);
                var uri=Assert.IsType<Uri>(HistoryLink.SourceUri(link.Url));
                Assert.Equal("https",uri.Scheme);
                Assert.Contains(uri.Host,new[]{"msoe.gr","www.msoe.gr"});
                Assert.Empty(uri.Query);
            });
            Assert.True(months.Add(links[0].Url!));
            Assert.Equal("https://msoe.gr/panagion",links[1].Url);
        }
        Assert.Equal(12,months.Count);
    }

    [Theory]
    [InlineData(1,1,"https://www.msoe.gr/min-ianouarios/ianouariou-1h")]
    [InlineData(1,21,"https://msoe.gr/min-ianouarios/ianouariou-21h")]
    [InlineData(1,24,"https://www.msoe.gr/min-ianouarios/ianouariou-24h")]
    [InlineData(2,12,"https://msoe.gr/min-fevrouarios/fevrouariou-12h")]
    [InlineData(2,22,"https://msoe.gr/min-fevrouarios/fevrouariou-22a")]
    [InlineData(7,24,"https://msoe.gr/min-ioulios/iouliou-24h")]
    public void KnownDayUsesExactPublishedPath(int month,int day,string expected)
    {
        var links=MsoeReadingLinks.ForDate(new DateOnly(2024,month,day));
        Assert.Equal(4,links.Count);
        Assert.Equal(expected,links[0].Url);
    }

    [Fact]
    public void LeapDayUsesMonthFallback()
    {
        var links=MsoeReadingLinks.ForDate(new DateOnly(2024,2,29));
        Assert.Equal(3,links.Count);
        Assert.Equal("https://msoe.gr/min-fevrouarios",links[0].Url);
    }
}
