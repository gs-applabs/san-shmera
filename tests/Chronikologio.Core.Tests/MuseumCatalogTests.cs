using System.Text;
using Xunit;
using Chronikologio.Core;
namespace Chronikologio.Core.Tests;
public sealed class MuseumCatalogTests
{
    private const string Item="""{"objectID":123,"isPublicDomain":true,"title":"Synthetic fixture","department":"Test","objectURL":"https://www.metmuseum.org/art/collection/search/123","primaryImageSmall":"https://images.metmuseum.org/test.jpg"}""";
    private static MuseumCatalog Parse(string s)=>MuseumCatalog.Parse(Encoding.UTF8.GetBytes(s));
    [Fact] public void OnlyExplicitPublicDomainAndSafeLinks()
    {
        var c=Parse("["+Item+","+Item.Replace("123","124").Replace("true","false")+"]");
        Assert.Single(c.Items);Assert.Equal(1,c.Excluded);Assert.Single(c.Search("fixture","Test"));Assert.Empty(c.Search("fixture","Other"));
        Assert.Null(Assert.Single(Parse(Item.Replace("images.metmuseum.org","example.invalid")).Items).ImageUrl);
    }
    [Fact] public void RejectsWrongIdTypesAndAmbiguousRightsMetadata()
    {
        foreach(var value in new[]{"\"123\"","null","true","{}","[]","123.5"})
            Assert.Throws<InvalidDataException>(()=>Parse(Item.Replace("\"objectID\":123","\"objectID\":"+value)));
        Assert.Throws<InvalidDataException>(()=>Parse(Item.Replace("\"isPublicDomain\":true","\"isPublicDomain\":false,\"isPublicDomain\":true")));
        Assert.Throws<InvalidDataException>(()=>Parse(Item.Replace("\"objectID\":123","\"objectID\":124,\"objectID\":123")));
        Assert.Throws<InvalidDataException>(()=>Parse("["+string.Join(",",Enumerable.Repeat("{}",MuseumCatalog.MaxObjects+1))+"]"));
    }
    [Fact] public void RejectsWrongIdentityAndDuplicates()
    {
        Assert.Throws<InvalidDataException>(()=>Parse(Item.Replace("search/123","search/124")));
        Assert.Throws<InvalidDataException>(()=>Parse("["+Item+","+Item+"]"));
    }
}
