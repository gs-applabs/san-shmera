using Chronikologio.Core;
using Chronikologio.Ics;
using Xunit;

namespace Chronikologio.Core.Tests;
public sealed class AdvancedIcsImportTests
{
    private static string Calendar(params string[] rows)=>"BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//Synthetic//EN\r\n"+string.Concat(rows)+"END:VCALENDAR\r\n";
    private static string Event(string uid,string start,string title,string fields="")=>"BEGIN:VEVENT\r\nUID:"+uid+"\r\nDTSTAMP:20260101T000000Z\r\n"+start+"\r\nSUMMARY:"+title+"\r\n"+fields+"END:VEVENT\r\n";
    [Fact]
    public void ExpandsSubdailyAndTimeSelectorsAndKeepsSimultaneousDifferentEvents()
    {
        var ics=Calendar(
            Event("a","DTSTART:20260325T090000Z","First","DTEND:20260325T093000Z\r\nRRULE:FREQ=DAILY;BYHOUR=9,15;BYMINUTE=0,30;BYSECOND=0;COUNT=4\r\n"),
            Event("b","DTSTART:20260325T090000Z","Second"));
        var result=AdvancedIcsImport.Parse(ics,new(2026,3,25),new(2026,3,25));
        Assert.Equal(5,result.Events.Count);
        Assert.Equal(new[]{new TimeOnly(9,0),new TimeOnly(9,30),new TimeOnly(15,0),new TimeOnly(15,30)},result.Events.Where(e=>e.Title=="First").Select(e=>e.Span!.StartTime!.Value));
        Assert.Equal(5,result.Events.Select(e=>e.Id).Distinct().Count());
        Assert.All(result.Events,e=>Assert.Null(e.Recurrence));
        Assert.Equal(result.Events,AdvancedIcsImport.Parse(ics,new(2026,3,25),new(2026,3,26)).Events);
    }
    [Fact]
    public void DetachedMoveAndCancellationPreserveOriginalOccurrenceIdentity()
    {
        var master=Event("series","DTSTART;VALUE=DATE:20260325","Original","RRULE:FREQ=DAILY;COUNT=4\r\n");
        var moved=Event("series","DTSTART;VALUE=DATE:20260330","Moved","RECURRENCE-ID;VALUE=DATE:20260326\r\n");
        var cancel=Event("series","DTSTART;VALUE=DATE:20260327","Cancelled","RECURRENCE-ID;VALUE=DATE:20260327\r\nSTATUS:CANCELLED\r\n");
        var from=new DateOnly(2026,3,25);var through=new DateOnly(2026,3,31);
        var baseline=AdvancedIcsImport.Parse(Calendar(master),from,through);
        var expanded=AdvancedIcsImport.Parse(Calendar(master,moved,cancel),from,through);
        Assert.Equal(3,expanded.Events.Count);Assert.Equal(1,expanded.Skipped);
        Assert.Equal(baseline.Events.Single(e=>e.Date==new DateOnly(2026,3,26)).Id,expanded.Events.Single(e=>e.Title=="Moved").Id);
        Assert.Equal(new DateOnly(2026,3,30),expanded.Events.Single(e=>e.Title=="Moved").Date);
        Assert.DoesNotContain(expanded.Events,e=>e.Date==new DateOnly(2026,3,27));
        Assert.Throws<InvalidDataException>(()=>AdvancedIcsImport.Parse(Calendar(master,moved.Replace("RECURRENCE-ID;VALUE=DATE:20260326","RECURRENCE-ID;VALUE=DATE:20260401")),from,through));
    }
    [Fact]
    public void ZonedSeriesTracksDstAndRejectsUnsupportedDefinitions()
    {
        var ics=Calendar(Event("zone","DTSTART;TZID=Europe/Athens:20260328T090000","Zoned",
            "DTEND;TZID=Europe/Athens:20260328T100000\r\nRRULE:FREQ=DAILY;COUNT=3\r\n"));
        var from=new DateOnly(2026,3,28);var through=new DateOnly(2026,3,30);
        var rows=AdvancedIcsImport.Parse(ics,from,through).Events;
        Assert.Equal(new[]{new TimeOnly(7,0),new TimeOnly(6,0),new TimeOnly(6,0)},rows.Select(e=>e.Span!.StartTime!.Value));
        Assert.All(rows,e=>Assert.True(e.Span!.Utc));
        Assert.Throws<InvalidDataException>(()=>AdvancedIcsImport.Parse(ics.Replace("END:VCALENDAR","BEGIN:VTIMEZONE\r\nTZID:Custom/Zone\r\nEND:VTIMEZONE\r\nEND:VCALENDAR"),from,through));
        Assert.Throws<ArgumentException>(()=>AdvancedIcsImport.Parse(ics,from,from.AddDays(366)));
    }
    [Fact]
    public void HourlyFrequencyAndDifferentClockExceptionsAreExpanded()
    {
        var input=Calendar(Event("hourly","DTSTART:20260325T090000Z","Hourly",
            "DTEND:20260325T091500Z\r\nRRULE:FREQ=HOURLY;COUNT=4\r\nEXDATE:20260325T100000Z\r\nRDATE:20260325T141500Z\r\n"));
        var day=new DateOnly(2026,3,25);
        var rows=AdvancedIcsImport.Parse(input,day,day).Events;
        Assert.Equal(new[]{new TimeOnly(9,0),new TimeOnly(11,0),new TimeOnly(12,0),new TimeOnly(14,15)},rows.Select(e=>e.Span!.StartTime!.Value));
        Assert.All(rows,e=>Assert.Equal(15,(e.Span!.EndTime!.Value-e.Span.StartTime!.Value).TotalMinutes));
        Assert.Throws<InvalidDataException>(()=>AdvancedIcsImport.Parse(input.Replace("UID:hourly","UID:"),day,day));
        Assert.Throws<InvalidDataException>(()=>AdvancedIcsImport.Parse(input.Replace("FREQ=HOURLY;COUNT=4","FREQ=HOURLY;INTERVAL=0;COUNT=4"),day,day));
    }
    [Fact]
    public void RejectsRangedOverridesAndOversizedRulesWithoutPartialResult()
    {
        var from=new DateOnly(2026,3,25);
        var original=Event("series","DTSTART:20260325T090000Z","Original","RRULE:FREQ=HOURLY;COUNT=20001\r\n");
        Assert.Throws<InvalidDataException>(()=>AdvancedIcsImport.Parse(Calendar(original),from,from));
        var moved=Event("series","DTSTART:20260325T100000Z","Moved","RECURRENCE-ID;RANGE=THISANDFUTURE:20260325T090000Z\r\n");
        Assert.Throws<InvalidDataException>(()=>AdvancedIcsImport.Parse(Calendar(original,moved),from,from));
    }
}
