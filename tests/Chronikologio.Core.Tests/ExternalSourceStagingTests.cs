using Chronikologio.Core;
using Xunit;
namespace Chronikologio.Core.Tests;
public sealed class ExternalSourceStagingTests
{
    private static string? Root=>Environment.GetEnvironmentVariable("CHRON_SOURCE_STAGING");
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
