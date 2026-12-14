using Chronikologio.Core;
using Xunit;
namespace Chronikologio.Core.Tests;
public sealed class ExternalSourceStagingTests
{
    private static string? Root=>Environment.GetEnvironmentVariable("CHRON_SOURCE_STAGING");
    [Fact] public void RetainedSnapshot()
    {
        var root=Environment.GetEnvironmentVariable("CHRON_RETAINED_CULTURAL_ROOT");
        if(string.IsNullOrEmpty(root))return;
        byte[] Read(string name,int maxBytes,string sha,long length)
        {
            var entry=Assert.IsType<CulturalPack.Entry>(CulturalPack.Find(root,name,maxBytes));
            Assert.Equal(sha,entry.Sha256);
            Assert.Equal<long?>(length,entry.ExpectedBytes);
            var actualLength=new FileInfo(entry.Path).Length;
            Console.WriteLine($"Retained {name}: expected={length}, actual={actualLength}");
            Assert.True(actualLength==length,$"Retained {name} length: expected {length}, actual {actualLength}.");
            var bytes=CulturalPack.ReadVerified(entry,maxBytes);
            Assert.Equal(length,bytes.LongLength);
            return bytes;
        }
        var atlas=AtlasCatalog.Parse(Read("places.csv",AtlasCatalog.MaxBytes,"6fff6c7643fa3e0fd5ec24ae6d9755150f154bea9610d343a04ad21bdf7e5474",16658231));
        Assert.Equal(42439,atlas.Places.Count);
        Assert.False(atlas.HasTemporalBounds);
        Assert.Contains(atlas.Places,x=>x.Latitude.HasValue&&x.Longitude.HasValue);
        Assert.Equal(1429,Coastline.Parse(Read("coastline.shp",Coastline.MaxBytes,"797d675af9613f80b51ab6049fa32e589974d7a97c6497ca56772965f179ed26",1046728)).Count);
        var museum=MuseumCatalog.Parse(Read("met.json",MuseumCatalog.MaxBytes,"e799bb34b4511678d90580c07a2ac5086dedded6bdd1c5b1ca47b1ebeef5433e",3960));
        Assert.Equal(8,museum.Items.Count);Assert.Equal(0,museum.Excluded);
        using var manifest=System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(Path.Combine(root,"manifest.json")));
        Assert.False(manifest.RootElement.GetProperty("publicReleaseApproved").GetBoolean());
        Assert.Equal(3,manifest.RootElement.GetProperty("files").GetArrayLength());
        Console.WriteLine("Retained snapshot: 42439 places, 1429 coastline lines, 8 museum objects; development only.");
    }
    [Fact] public void AtlasActual()
    {
        if(string.IsNullOrEmpty(Root))return;
        var atlas=AtlasCatalog.Read(Path.Combine(Root,"places.csv"));
        Assert.NotEmpty(atlas.Places);Assert.Contains(atlas.Places,x=>x.Latitude.HasValue&&x.Longitude.HasValue);
        Console.WriteLine($"Actual staged atlas places={atlas.Places.Count}");
    }
    [Fact] public void CoastActual()
    {
        if(string.IsNullOrEmpty(Root))return;
        var coast=Coastline.Read(Path.Combine(Root,"coastline.shp"));
        Assert.NotEmpty(coast);Console.WriteLine($"Actual staged coastline lines={coast.Count}");
    }
    [Fact] public void MuseumActual()
    {
        if(string.IsNullOrEmpty(Root))return;
        var museum=MuseumCatalog.Read(Path.Combine(Root,"met.json"));
        Assert.NotEmpty(museum.Items);Assert.Equal(0,museum.Excluded);
        Console.WriteLine($"Actual staged museum objects={museum.Items.Count}");
    }
}
