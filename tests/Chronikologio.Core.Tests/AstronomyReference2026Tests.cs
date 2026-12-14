using Chronikologio.Core;
using Xunit;

namespace Chronikologio.Core.Tests;

// Independent published rounded UT reference values; offline regression fixtures.
// USNO: https://aa.usno.navy.mil/calculated/seasons?dst=false&submit=Get+Data&tz=0&tz_label=true&tz_sign=1&year=2026
// USNO: https://aa.usno.navy.mil/calculated/moon/phases?year=2026
// NASA: https://eclipse.gsfc.nasa.gov/OH/OH2026.html
// UT vs UTC sub-second differences are immaterial to these minute-scale tolerances.
// These tests cover 2026 sample events, not certification of every year/location.
public sealed class AstronomyReference2026Tests
{
    private static readonly Lazy<IReadOnlyList<SkyCalendar.Event>> Annual=new(()=>SkyCalendar.ForYear(2026));
    [Theory]
    [InlineData("june",6,21,8,24,5)]
    [InlineData("september",9,23,0,5,5)]
    [InlineData("december",12,21,20,50,5)]
    [InlineData("moon-2",1,3,10,3,5)]
    [InlineData("moon-3",1,10,15,48,5)]
    [InlineData("moon-0",11,9,7,2,5)]
    [InlineData("moon-1",11,17,11,48,5)]
    [InlineData("moon-2",11,24,14,53,5)]
    [InlineData("moon-3",12,1,6,8,5)]
    [InlineData("solar-eclipse",2,17,12,12,5)]
    [InlineData("lunar-eclipse",3,3,11,34,5)]
    [InlineData("solar-eclipse",8,12,17,46,5)]
    [InlineData("lunar-eclipse",8,28,4,13,5)]
    public void PublishedReference(string kind,int month,int day,int hour,int minute,int toleranceMinutes)
    {
        var expected=new DateTime(2026,month,day,hour,minute,0,DateTimeKind.Utc);
        var actual=Annual.Value.Where(x=>x.Kind==kind).MinBy(x=>Math.Abs((x.Utc-expected).TotalMinutes));
        Assert.NotNull(actual);
        var error=Math.Abs((actual!.Utc-expected).TotalMinutes);
        Assert.True(error<=toleranceMinutes,$"{kind}: expected {expected:O}, actual {actual.Utc:O}, difference {error:F3} minutes");
    }

    [Fact]
    public void EclipseKindsAndCountsMatchPublished2026Catalogue()
    {
        var solar=Annual.Value.Where(x=>x.Kind=="solar-eclipse").ToArray();
        var lunar=Annual.Value.Where(x=>x.Kind=="lunar-eclipse").ToArray();
        Assert.Equal(new[]{"Annular","Total"},solar.Select(x=>x.Detail));
        Assert.Equal(new[]{"Total","Partial"},lunar.Select(x=>x.Detail));
    }

    [Theory]
    [InlineData("athens",3,29)]
    [InlineData("athens",10,25)]
    [InlineData("nicosia",3,29)]
    [InlineData("nicosia",10,25)]
    public void RiseSetRemainWithinLocalCivilDayAtDstTransitions(string siteId,int month,int day)
    {
        var site=SkyCalendar.Sites.Single(x=>x.Id==siteId);
        var date=new DateOnly(2026,month,day);
        var result=SkyCalendar.ForDay(date,site);
        Assert.NotNull(result.SunriseUtc);Assert.NotNull(result.SunsetUtc);
        Assert.All(new[]{result.SunriseUtc,result.SunsetUtc,result.MoonriseUtc,result.MoonsetUtc}.OfType<DateTime>(),
            utc=>Assert.Equal(date,DateOnly.FromDateTime(SkyCalendar.Local(utc,site))));
        Assert.InRange(result.IlluminatedFraction,0,1);
        Assert.InRange(result.MoonPhaseDegrees,0,360);
    }
}
