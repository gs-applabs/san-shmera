using System.Text;
using Xunit;
using Chronikologio.Core;
namespace Chronikologio.Core.Tests;
public sealed class MuseumCatalogTests
{
    private const string Item="""{"objectID":123,"isPublicDomain":true,"title":"Synthetic fixture","department":"Test","objectURL":"https://www.metmuseum.org/art/collection/search/123","primaryImageSmall":"https://images.metmuseum.org/test.jpg"}""";
    private static MuseumCatalog Parse(string s)=>MuseumCatalog.Parse(Encoding.UTF8.GetBytes(s));
    [Fact] public void EightCuratedExhibitionsHaveDistinctNarrativesAndRealRetainedCoverage()
    {
        var tours=CuratedMuseumExhibitions.All;
        Assert.Equal(8,tours.Count);
        Assert.Equal(8,tours.Select(x=>x.Id).Distinct().Count());
        foreach(var tour in tours)
        {
            Assert.True(tour.Stops.Count>=5);
            Assert.Equal(tour.Stops.Count,tour.Stops.Select(s=>s.Id).Distinct().Count());
            Assert.All(tour.Stops,s=>{Assert.True(s.Greek.Length>80);Assert.True(s.English.Length>80);});
            Assert.Throws<InvalidDataException>(()=>CuratedMuseumExhibitions.Build(Parse(Item),tour));
        }
        var root=Environment.GetEnvironmentVariable("CHRON_RETAINED_CULTURAL_ROOT");
        if(string.IsNullOrEmpty(root))return;
        var original=MuseumCatalog.Read(Path.Combine(root,"met.json"));
        var additional=MuseumCatalog.Read(Path.Combine(root,"..","source-evidence","giga2-46571820545","met.json"));
        var combined=MuseumCatalog.CombinePinned(original,additional);
        var index=File.ReadLines(Path.Combine(root,"images","index.tsv")).Select(line=>line.Split('\t')).ToDictionary(s=>int.Parse(s[0]),s=>s);
        Assert.Equal(39,combined.Items.Count);
        Assert.Equal(combined.Items.Select(x=>x.Id).OrderBy(x=>x),tours.SelectMany(x=>x.Stops).Select(x=>x.Id).Distinct().OrderBy(x=>x));
        foreach(var tour in tours)
        {
            var exhibit=CuratedMuseumExhibitions.Build(combined,tour);
            Assert.Equal(tour.Stops.Select(s=>s.Id),exhibit.Objects.Select(s=>s.Id));
            foreach(var item in exhibit.Objects)
            {
                var row=index[item.Id];
                Assert.Equal(item.ImageUrl,row[2]);
                var bytes=File.ReadAllBytes(Path.Combine(root,"images",item.Id+".webp"));
                Assert.Equal(row[1],Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant());
            }
        }
    }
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
    [Fact] public void CombinedRecordedFacetsAndPagination()
    {
        var rows=Enumerable.Range(1,205).Select(i=>new{objectID=i,isPublicDomain=true,title="Synthetic",department=i<=105?"A":"B",culture=i%2==0?"Greek":"Roman",medium=i%3==0?"Marble":"Bronze",objectURL="https://www.metmuseum.org/art/collection/search/"+i});
        var c=MuseumCatalog.Parse(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(rows));
        var page=c.SearchPage("","A",0,10,"Greek","Marble");
        Assert.Equal(17,page.Total);Assert.Equal(10,page.Rows.Count);
        Assert.All(page.Rows,x=>{Assert.Equal("Greek",x.Culture);Assert.Equal("Marble",x.Medium);Assert.Equal("A",x.Department);});
        Assert.Equal(7,c.SearchPage("","A",10,10,"Greek","Marble").Rows.Count);
        Assert.Empty(c.SearchPage("","A",0,10,"Unknown","Marble").Rows);
    }
    [Fact] public void ExhibitionUsesAllMatchingRowsAndLiteralFacets()
    {
        var rows=Enumerable.Range(1,205).Select(i=>new{objectID=i,isPublicDomain=true,title="Synthetic",department=i<=105?"A":"B",culture=i%2==0?"Greek":"Roman",medium=i%3==0?"Marble":"Bronze",objectURL="https://www.metmuseum.org/art/collection/search/"+i});
        var c=MuseumCatalog.Parse(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(rows));
        var exhibit=c.BuildExhibition("","A","Greek","Marble",8);
        Assert.Equal(c.SearchPage("","A",0,10,"Greek","Marble").Total,exhibit.Total);
        Assert.Equal(17,exhibit.Total);Assert.Equal(8,exhibit.Objects.Count);
        Assert.Equal(8,exhibit.Objects.Select(x=>x.Id).Distinct().Count());
        Assert.All(exhibit.Objects,x=>{Assert.Equal("Greek",x.Culture);Assert.Equal("Marble",x.Medium);Assert.Equal("A",x.Department);});
        Assert.Equal(17,Assert.Single(exhibit.Media).Count);
        Assert.Equal(17,Assert.Single(exhibit.Cultures).Count);
        Assert.Equal(17,Assert.Single(exhibit.Departments).Count);
        Assert.Empty(c.BuildExhibition("nonexistent").Objects);
    }
    [Fact] public void FacetNavigationUsesOnlyActualStopsAndWraps()
    {
        var items=new[]{
            new MuseumCatalog.Item(1,"A","D","Greek","","Bronze","","",null),
            new MuseumCatalog.Item(2,"B","D","Roman","","Marble","","",null),
            new MuseumCatalog.Item(3,"C","D","Greek","","Marble","","",null)};
        var exhibition=new MuseumCatalog.Exhibition(10,items,
            new[]{new MuseumCatalog.FacetCount("Greek",6),new MuseumCatalog.FacetCount("Other",2)},
            Array.Empty<MuseumCatalog.FacetCount>(),Array.Empty<MuseumCatalog.FacetCount>());
        var stops=MuseumCatalog.FacetStops(exhibition,MuseumCatalog.Facet.Culture,"Greek");
        Assert.Equal(new[]{0,2},stops);
        Assert.Equal(2,MuseumCatalog.NextFacetStop(stops,0));
        Assert.Equal(0,MuseumCatalog.NextFacetStop(stops,2));
        Assert.Empty(MuseumCatalog.FacetStops(exhibition,MuseumCatalog.Facet.Culture,"Other"));
        Assert.Equal(-1,MuseumCatalog.NextFacetStop(Array.Empty<int>(),0));
        Assert.Equal(new[]{1,2},MuseumCatalog.FacetStops(exhibition,MuseumCatalog.Facet.Medium,"Marble"));
    }
    [Fact] public void ExactIdAndAccentInsensitiveSearch()
    {
        var c=Parse("["+Item.Replace("Synthetic fixture","Αθήνα")+","+Item.Replace("123","1234")+"]");
        Assert.Equal(123,Assert.Single(c.Search("123")).Id);
        Assert.Equal(123,Assert.Single(c.Search("ΑΘΗΝΑ")).Id);
        Assert.Equal(1234,Assert.Single(c.Search("https://www.metmuseum.org/art/collection/search/1234")).Id);
    }
    [Fact] public void CorruptOptionalExpansionDoesNotHideBase()
    {
        var c=Parse(Item);var path=Path.GetTempFileName();
        try{File.WriteAllText(path,"invalid");Assert.Same(c,c.WithOptionalPinnedExpansion(path,out var warning));Assert.NotNull(warning);}
        finally{File.Delete(path);}
    }
    [Fact] public void RejectsWrongIdentityAndDuplicates()
    {
        Assert.Throws<InvalidDataException>(()=>Parse(Item.Replace("search/123","search/124")));
        Assert.Throws<InvalidDataException>(()=>Parse("["+Item+","+Item+"]"));
    }
}
