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
