using System.Text;
using Xunit;
using Chronikologio.Core;

namespace Chronikologio.Core.Tests;
public sealed class AtlasCatalogTests
{
    private const string Header="id,title,uri,provenance,location_precision,representative_latitude,representative_longitude,year_after_which,year_before_which\n";
    private const string Row="123,\"Fixture, only\",https://pleiades.stoa.org/places/123,synthetic,rough,37,23,-500,100\n";
    private static AtlasCatalog Parse(string text)=>AtlasCatalog.Parse(Encoding.UTF8.GetBytes(text));
    [Fact] public void PreservesUncertaintyAndHistoricalBounds()
    {
        var c=Parse(Header+Row);var p=Assert.Single(c.Places);
        Assert.Equal("rough",p.Precision);Assert.Equal("Fixture, only",p.Title);Assert.Single(c.Search("Fixture",-100));Assert.Empty(c.Search("",101));Assert.Equal(64,c.Sha256.Length);
    }
    [Fact] public void MalformedQuotedHeaderIsReportedAsInvalidData()
    {
        Assert.Throws<InvalidDataException>(()=>Parse("\"unterminated"));
        Assert.Throws<InvalidDataException>(()=>Parse(Header+"\"unterminated"));
    }
    [Fact] public void RollingGisHeaderWithoutDatesPreservesUnknownBounds()
    {
        const string header="created,description,details,provenance,title,uri,id,representative_latitude,representative_longitude,bounding_box_wkt,location_precision\n";
        var c=Parse(header+"2026-01-01T00:00:00Z,synthetic,,fixture,Fixture,https://pleiades.stoa.org/places/123,123,37,23,,rough\n"+
            "2026-01-01T00:00:00Z,synthetic,,fixture,Unlocated,https://pleiades.stoa.org/places/124,124,,,,rough\n");
        Assert.Equal(2,c.Places.Count);
        Assert.False(c.HasTemporalBounds);
        Assert.All(c.Places,p=>{Assert.Null(p.After);Assert.Null(p.Before);});
        Assert.Null(c.Places[1].Latitude);
        Assert.Empty(c.Search("",-100));
        Assert.Single(c.Search("124"));
        Assert.True(Parse(Header+Row).HasTemporalBounds);
    }
    [Fact] public void AccentInsensitiveSearchAndExactSourceUpgrade()
    {
        var c=Parse(Header+Row.Replace("Fixture, only","Αθήνα").Replace("https://","http://"));
        var p=Assert.Single(c.Search("ΑΘΗΝΑ"));
        Assert.Equal("http://pleiades.stoa.org/places/123",p.Uri);
        Assert.Equal("https://pleiades.stoa.org/places/123",AtlasCatalog.SourceUri(p)?.AbsoluteUri);
        Assert.Single(c.Search("https://pleiades.stoa.org/places/123"));
        Assert.Null(AtlasCatalog.SourceUri(p with{Uri="http://pleiades.stoa.org/places/124"}));
        Assert.Null(AtlasCatalog.SourceUri(p with{Uri="http://pleiades.stoa.org/places/123?x=1"}));
    }
    [Fact] public void RetainedAtlasTabWhitespaceIsNormalizedWithoutChangingSourceHash()
    {
        var row=Row.Replace("Fixture, only","Mittleres Sakarya-Tal\t\tt");
        var bytes=Encoding.UTF8.GetBytes(Header+row);
        var c=AtlasCatalog.Parse(bytes);
        var p=Assert.Single(c.Places);
        Assert.Equal("Mittleres Sakarya-Tal t",p.Title);
        Assert.Equal("123",p.Id);
        Assert.Equal(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant(),c.Sha256);
        Assert.Single(c.Search("Sakarya-Tal t"));
        Assert.Throws<InvalidDataException>(()=>Parse(Header+Row.Replace("Fixture, only","Bad\u0001title")));
        Assert.Throws<InvalidDataException>(()=>Parse(Header+Row.Replace("123,","12\t3,")));
    }
    [Fact] public void TemporalCoverageUsesSameTextScopeAndDoesNotInventMissingBounds()
    {
        var c=Parse(Header+Row+
            "124,Fixture partial,https://pleiades.stoa.org/places/124,synthetic,rough,37,23,-700,\n"+
            "125,Fixture unknown,https://pleiades.stoa.org/places/125,synthetic,rough,37,23,,\n"+
            "126,Other,https://pleiades.stoa.org/places/126,synthetic,rough,37,23,-900,300\n");
        var coverage=c.DescribeTemporalCoverage("Fixture");
        Assert.Equal(3,coverage.Total);Assert.Equal(1,coverage.Complete);Assert.Equal(1,coverage.Partial);Assert.Equal(1,coverage.Unknown);
        Assert.Equal(-500,coverage.Earliest);Assert.Equal(100,coverage.Latest);
        Assert.Single(c.Search("Fixture",-100));
        Assert.Equal(1,c.DescribeTemporalCoverage("https://pleiades.stoa.org/places/124").Partial);
        var unknown=c.DescribeTemporalCoverage("unknown");
        Assert.Null(unknown.Earliest);Assert.Null(unknown.Latest);
        Assert.Equal(-900,c.DescribeTemporalCoverage("").Earliest);
    }

    [Theory]
    [InlineData(-500,-499L)]
    [InlineData(-1,0L)]
    [InlineData(1,1L)]
    [InlineData(2027,2027L)]
    [InlineData(int.MinValue,-2147483647L)]
    [InlineData(int.MaxValue,2147483647L)]
    public void HistoricalSliderOrdinalRoundTripsWithoutYearZero(int year,long ordinal)
    {
        Assert.Equal(ordinal,AtlasCatalog.YearOrdinal(year));
        Assert.Equal(year,AtlasCatalog.YearAtOrdinal(ordinal));
        Assert.Throws<ArgumentException>(()=>AtlasCatalog.YearOrdinal(0));
    }

    [Fact] public void RejectsIncompleteTemporalSchema()
    {
        Assert.Throws<InvalidDataException>(()=>Parse(Header.Replace(",year_before_which","")+Row.Replace(",-500,100",",-500")));
    }
    [Fact] public void RejectsInvalidCoordinatesAndIdentity()
    {
        Assert.Throws<InvalidDataException>(()=>Parse(Header+Row.Replace(",37,23,",",91,23,")));
        Assert.Throws<InvalidDataException>(()=>Parse(Header+Row.Replace("pleiades.stoa.org","example.invalid")));
        Assert.Throws<InvalidDataException>(()=>Parse(Header+Row+Row));
        Assert.Throws<InvalidDataException>(()=>Parse(Header+Row.Replace("-500,100","0,100")));
    }
}
