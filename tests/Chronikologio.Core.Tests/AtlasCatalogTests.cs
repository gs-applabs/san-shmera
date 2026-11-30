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
    [Fact] public void RejectsInvalidCoordinatesAndIdentity()
    {
        Assert.Throws<InvalidDataException>(()=>Parse(Header+Row.Replace(",37,23,",",91,23,")));
        Assert.Throws<InvalidDataException>(()=>Parse(Header+Row.Replace("pleiades.stoa.org","example.invalid")));
        Assert.Throws<InvalidDataException>(()=>Parse(Header+Row+Row));
        Assert.Throws<InvalidDataException>(()=>Parse(Header+Row.Replace("-500,100","0,100")));
    }
}
