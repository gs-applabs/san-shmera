using Chronikologio.Core;
using Xunit;
namespace Chronikologio.Core.Tests;
public sealed class ExpandedEvidenceTests
{
    [Fact]
    public void ActualExpandedCataloguesRemainDisjointAndPinned()
    {
        DirectoryInfo? directory=new(AppContext.BaseDirectory);
        while(directory is not null&&!Directory.Exists(Path.Combine(directory.FullName,"source-evidence","giga2-46505903627")))directory=directory.Parent;
        if(directory is null)throw new InvalidDataException("Missing original source evidence.");
        var evidence=Path.Combine(directory.FullName,"source-evidence");
        var first=Path.Combine(evidence,"giga2-46505903627","authority-candidates.json");
        var additional=Path.Combine(evidence,"giga2-46571820545","authority-candidates.json");
        if(!File.Exists(additional))
        {
            Assert.NotEqual("1",Environment.GetEnvironmentVariable("CHRON_VERIFY_EXPANDED_EVIDENCE"));
            return;
        }
        var original=AuthorityReview.ReadPinned(first);var extra=AuthorityReview.ReadPinned(additional);
        Assert.Equal(5,original.People.Count);Assert.Equal(20,extra.People.Count);
        var combined=AuthorityReview.ReadCombined(first,additional);
        Assert.Equal(25,combined.People.Count);
        Assert.Single(combined.Search("Q868"));Assert.Single(combined.Search("Q937"));
        Assert.Throws<InvalidDataException>(()=>AuthorityReview.Combine(original,original));
        var baseMuseum=MuseumCatalog.Read(Path.Combine(directory.FullName,"cultural-data","met.json"));
        var extraMuseum=MuseumCatalog.Read(Path.Combine(evidence,"giga2-46571820545","met.json"));
        Assert.Equal(8,baseMuseum.Items.Count);Assert.Equal(31,extraMuseum.Items.Count);
        Assert.Equal(39,MuseumCatalog.CombinePinned(baseMuseum,extraMuseum).Items.Count);
        Assert.Throws<InvalidDataException>(()=>MuseumCatalog.CombinePinned(baseMuseum,baseMuseum));
    }
}
