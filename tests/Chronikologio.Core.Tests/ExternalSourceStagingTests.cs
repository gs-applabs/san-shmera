using Chronikologio.Core;
using Xunit;
namespace Chronikologio.Core.Tests;
public sealed class ExternalSourceStagingTests
{
    [Fact]
    public void ValidateStagedBytesWhenExplicitlyRequested()
    {
        var root=Environment.GetEnvironmentVariable("CHRON_SOURCE_STAGING");
        if(string.IsNullOrEmpty(root))return;
        var atlas=AtlasCatalog.Read(Path.Combine(root,"places.csv"));
        Assert.NotEmpty(atlas.Places);
        Assert.Contains(atlas.Places,x=>x.Latitude.HasValue&&x.Longitude.HasValue);
        var coast=Coastline.Read(Path.Combine(root,"coastline.shp"));
        Assert.NotEmpty(coast);
        var museum=MuseumCatalog.Read(Path.Combine(root,"met.json"));
        Assert.NotEmpty(museum.Items);
        Console.WriteLine($"Actual staged records: atlas={atlas.Places.Count}, coast lines={coast.Count}, museum={museum.Items.Count}");
    }
}
