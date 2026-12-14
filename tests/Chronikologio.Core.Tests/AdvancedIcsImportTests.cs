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
    public void EmbeddedAnnualZoneUsesDeclaredOffsetsNotSystemZone()
    {
        const string definition="BEGIN:VTIMEZONE\r\nTZID:Custom/Fixture\r\nBEGIN:DAYLIGHT\r\nDTSTART:20250330T030000\r\nTZOFFSETFROM:+0230\r\nTZOFFSETTO:+0330\r\nRRULE:FREQ=YEARLY;BYMONTH=3;BYDAY=-1SU\r\nEND:DAYLIGHT\r\nBEGIN:STANDARD\r\nDTSTART:20251026T040000\r\nTZOFFSETFROM:+0330\r\nTZOFFSETTO:+0230\r\nRRULE:FREQ=YEARLY;BYMONTH=10;BYDAY=-1SU\r\nEND:STANDARD\r\nEND:VTIMEZONE\r\n";
        var text=Calendar(Event("custom","DTSTART;TZID=Custom/Fixture:20260328T090000","Custom","DTEND;TZID=Custom/Fixture:20260328T100000\r\nRRULE:FREQ=DAILY;COUNT=3\r\n")).Replace("END:VCALENDAR",definition+"END:VCALENDAR");
        var from=new DateOnly(2026,3,28);var through=from.AddDays(2);
        var rows=AdvancedIcsImport.Parse(text,from,through).Events;
        Assert.Equal(new[]{new TimeOnly(6,30),new TimeOnly(5,30),new TimeOnly(5,30)},rows.Select(e=>e.Span!.StartTime!.Value));
        Assert.All(rows,e=>Assert.True(e.Span!.Utc));
        Assert.Throws<InvalidDataException>(()=>AdvancedIcsImport.Parse(text.Replace("20260328T090000","20260328T033000").Replace("20260328T100000","20260328T043000"),from,through));
        Assert.Throws<InvalidDataException>(()=>AdvancedIcsImport.Parse(text.Replace("TZOFFSETTO:+0330","TZOFFSETTO:+0430"),from,through));
        var until=AdvancedIcsImport.Parse(text.Replace("COUNT=3","UNTIL=20260330T052959Z"),from,through);
        Assert.Equal(2,until.Events.Count);
        Assert.Equal(3,AdvancedIcsImport.Parse(text.Replace("COUNT=3","UNTIL=20260330T053000Z"),from,through).Events.Count);
        var duration=text.Replace("DTEND;TZID=Custom/Fixture:20260328T100000","DURATION:PT1H");
        Assert.Equal(rows,AdvancedIcsImport.Parse(duration,from,through).Events);
        var crossing=AdvancedIcsImport.Parse(duration.Replace("20260328T090000","20260328T023000").Replace("PT1H","PT2H"),from,through).Events;
        Assert.All(crossing,e=>Assert.Equal(TimeSpan.FromHours(2),Elapsed(e)));
        Assert.Throws<InvalidDataException>(()=>AdvancedIcsImport.Parse(text.Replace("COUNT=3","UNTIL=20260330T090000"),from,through));
    }
    [Fact]
    public void NamedZoneRangeRetainsLocalClockAcrossDst()
    {
        var master=Event("zone","DTSTART;TZID=Europe/Athens:20260327T090000","Original","DTEND;TZID=Europe/Athens:20260327T100000\r\nRRULE:FREQ=DAILY;COUNT=4\r\n");
        var range=Event("zone","DTSTART;TZID=Europe/Athens:20260328T110000","Moved","DTEND;TZID=Europe/Athens:20260328T120000\r\nRECURRENCE-ID;TZID=Europe/Athens;RANGE=THISANDFUTURE:20260328T090000\r\n");
        var from=new DateOnly(2026,3,27);var through=from.AddDays(3);
        var rows=AdvancedIcsImport.Parse(Calendar(master,range),from,through).Events;
        Assert.Equal(new[]{new TimeOnly(7,0),new TimeOnly(9,0),new TimeOnly(8,0),new TimeOnly(8,0)},rows.Select(e=>e.Span!.StartTime!.Value));
        Assert.Equal(AdvancedIcsImport.Parse(Calendar(master),from,through).Events.Select(e=>e.Id),rows.Select(e=>e.Id));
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
    public void ThisAndFutureShiftsDurationAndRetainsIdentity()
    {
        var master=Event("series","DTSTART:20260325T090000Z","Original","DTEND:20260325T100000Z\r\nRRULE:FREQ=DAILY;COUNT=4\r\n");
        var range=Event("series","DTSTART:20260326T110000Z","Changed","DTEND:20260326T123000Z\r\nRECURRENCE-ID;RANGE=THISANDFUTURE:20260326T090000Z\r\n");
        var point=Event("series","DTSTART:20260327T140000Z","Single change","DTEND:20260327T150000Z\r\nRECURRENCE-ID:20260327T090000Z\r\n");
        var from=new DateOnly(2026,3,25);var through=from.AddDays(3);
        var original=AdvancedIcsImport.Parse(Calendar(master),from,through).Events;
        var rows=AdvancedIcsImport.Parse(Calendar(master,range,point),from,through).Events;
        Assert.Equal(original.Select(x=>x.Id),rows.Select(x=>x.Id));
        Assert.Equal(new[]{new TimeOnly(9,0),new TimeOnly(11,0),new TimeOnly(14,0),new TimeOnly(11,0)},rows.Select(x=>x.Span!.StartTime!.Value));
        Assert.Equal(new TimeOnly(12,30),rows[3].Span!.EndTime);
        Assert.Equal("Changed",rows[3].Title);
        var cancel=Event("series","DTSTART:20260326T090000Z","Cancel","RECURRENCE-ID;RANGE=THISANDFUTURE:20260326T090000Z\r\nSTATUS:CANCELLED\r\n");
        Assert.Single(AdvancedIcsImport.Parse(Calendar(master,cancel),from,through).Events);
    }
    [Fact]
    public void ThisAndFutureCanMoveLaterOriginalsIntoRequestedDateWindow()
    {
        var master=Event("range","DTSTART;VALUE=DATE:20260401","Original","RRULE:FREQ=DAILY;COUNT=3\r\n");
        var shifted=Event("range","DTSTART;VALUE=DATE:20260330","Earlier","RECURRENCE-ID;VALUE=DATE;RANGE=THISANDFUTURE:20260401\r\n");
        var day=new DateOnly(2026,3,31);
        var row=Assert.Single(AdvancedIcsImport.Parse(Calendar(master,shifted),day,day).Events);
        Assert.Equal(day,row.Date);
        Assert.Equal("Earlier",row.Title);
    }
    [Fact]
    public void RejectsUnknownRangesAndOversizedRulesWithoutPartialResult()
    {
        var from=new DateOnly(2026,3,25);
        var original=Event("series","DTSTART:20260325T090000Z","Original","RRULE:FREQ=HOURLY;COUNT=20001\r\n");
        Assert.Throws<InvalidDataException>(()=>AdvancedIcsImport.Parse(Calendar(original),from,from));
        var moved=Event("series","DTSTART:20260325T100000Z","Moved","RECURRENCE-ID;RANGE=THISANDPRIOR:20260325T090000Z\r\n");
        Assert.Throws<InvalidDataException>(()=>AdvancedIcsImport.Parse(Calendar(original,moved),from,from));
    }

    private static string FixedDateZone(string daylightStart="20250415T030000",string daylightRule="FREQ=YEARLY;BYMONTH=4;BYMONTHDAY=15",
        string standardStart="20251015T040000",string standardRule="FREQ=YEARLY;BYMONTH=10;BYMONTHDAY=15",string offset="+0200")
        =>"BEGIN:VTIMEZONE\r\nTZID:Custom/FixedAnnual\r\nBEGIN:DAYLIGHT\r\nDTSTART:"+daylightStart+"\r\nTZOFFSETFROM:"+offset+"\r\nTZOFFSETTO:+0300\r\nRRULE:"+daylightRule+"\r\nEND:DAYLIGHT\r\nBEGIN:STANDARD\r\nDTSTART:"+standardStart+"\r\nTZOFFSETFROM:+0300\r\nTZOFFSETTO:"+offset+"\r\nRRULE:"+standardRule+"\r\nEND:STANDARD\r\nEND:VTIMEZONE\r\n";
    private static string FixedDateCalendar(string zone,string start="20260414T090000",string end="20260414T100000")
        =>Calendar(zone,Event("fixed","DTSTART;TZID=Custom/FixedAnnual:"+start,"Fixed annual",
            "DTEND;TZID=Custom/FixedAnnual:"+end+"\r\nRRULE:FREQ=DAILY;COUNT=3\r\n"));
    [Fact]
    public void EmbeddedFixedAnnualDatesUseDeclaredOffsets()
    {
        var day=new DateOnly(2026,4,14);
        var rows=AdvancedIcsImport.Parse(FixedDateCalendar(FixedDateZone()),day,day.AddDays(2)).Events;
        Assert.Equal(new[]{new TimeOnly(7,0),new TimeOnly(6,0),new TimeOnly(6,0)},rows.Select(e=>e.Span!.StartTime!.Value));
        Assert.All(rows,e=>Assert.True(e.Span!.Utc));
        var autumn=new DateOnly(2026,10,14);
        var autumnRows=AdvancedIcsImport.Parse(FixedDateCalendar(FixedDateZone(),"20261014T090000","20261014T100000"),autumn,autumn.AddDays(2)).Events;
        Assert.Equal(new[]{new TimeOnly(6,0),new TimeOnly(7,0),new TimeOnly(7,0)},autumnRows.Select(e=>e.Span!.StartTime!.Value));
    }
    [Fact]
    public void EmbeddedMixedFixedAndWeekdayRulesAreSupported()
    {
        var zone=FixedDateZone(standardStart:"20251026T040000",standardRule:"FREQ=YEARLY;BYMONTH=10;BYDAY=-1SU");
        var day=new DateOnly(2026,10,24);
        var rows=AdvancedIcsImport.Parse(FixedDateCalendar(zone,"20261024T090000","20261024T100000"),day,day.AddDays(2)).Events;
        Assert.Equal(new[]{new TimeOnly(6,0),new TimeOnly(7,0),new TimeOnly(7,0)},rows.Select(e=>e.Span!.StartTime!.Value));
    }
    [Fact]
    public void EmbeddedFixedDateRejectsUnrepresentableRulesAndNegativeZero()
    {
        var day=new DateOnly(2026,4,14);
        foreach(var zone in new[]{
            FixedDateZone(daylightRule:"FREQ=YEARLY;BYMONTH=4;BYMONTHDAY=16"),
            FixedDateZone(daylightStart:"20240229T030000",daylightRule:"FREQ=YEARLY;BYMONTH=2;BYMONTHDAY=29",standardStart:"20241015T040000"),
            FixedDateZone(daylightRule:"FREQ=YEARLY;BYMONTH=4;BYMONTHDAY=15,16"),
            FixedDateZone(daylightRule:"FREQ=YEARLY;BYMONTH=4;BYMONTHDAY=-1"),
            FixedDateZone(offset:"-0000")})
            Assert.Throws<InvalidDataException>(()=>AdvancedIcsImport.Parse(FixedDateCalendar(zone),day,day.AddDays(2)));
    }
    [Fact]
    public void EmbeddedZoneAfterCalendarEndIsRejected()
    {
        var day=new DateOnly(2026,4,14);
        var text=Calendar(Event("fixed","DTSTART;TZID=Custom/FixedAnnual:20260414T090000","Fixed"))+FixedDateZone();
        Assert.Throws<InvalidDataException>(()=>AdvancedIcsImport.Parse(text,day,day));
    }

    private static string ExplicitZone(string daylightDates="RDATE:20260415T030000,20270415T030000\r\n",string winterFrom="+0300")
        =>"BEGIN:VTIMEZONE\r\nTZID:Custom/History\r\n"+
            "BEGIN:STANDARD\r\nDTSTART:20250101T000000\r\nTZOFFSETFROM:+0200\r\nTZOFFSETTO:+0200\r\nEND:STANDARD\r\n"+
            "BEGIN:DAYLIGHT\r\nDTSTART:20250415T030000\r\nTZOFFSETFROM:+0200\r\nTZOFFSETTO:+0300\r\n"+daylightDates+"END:DAYLIGHT\r\n"+
            "BEGIN:STANDARD\r\nDTSTART:20251015T040000\r\nTZOFFSETFROM:"+winterFrom+"\r\nTZOFFSETTO:+0200\r\nRDATE:20261015T040000\r\nRDATE;VALUE=DATE-TIME:20271015T040000\r\nEND:STANDARD\r\nEND:VTIMEZONE\r\n";
    private static string HistoricalCalendar(string zone,string start="20260414T090000",string end="20260414T100000",string rule="COUNT=3")
        =>Calendar(zone,Event("historical","DTSTART;TZID=Custom/History:"+start,"Historical",
            "DTEND;TZID=Custom/History:"+end+"\r\nRRULE:FREQ=DAILY;"+rule+"\r\n"));
    [Fact]
    public void EmbeddedExplicitHistoryUsesRdateAndMultipleObservances()
    {
        var day=new DateOnly(2026,4,14);
        var rows=AdvancedIcsImport.Parse(HistoricalCalendar(ExplicitZone()),day,day.AddDays(2)).Events;
        Assert.Equal(new[]{new TimeOnly(7,0),new TimeOnly(6,0),new TimeOnly(6,0)},rows.Select(e=>e.Span!.StartTime!.Value));
        var autumn=new DateOnly(2027,10,14);
        var winter=AdvancedIcsImport.Parse(HistoricalCalendar(ExplicitZone(),"20271014T090000","20271014T100000"),autumn,autumn.AddDays(2)).Events;
        Assert.Equal(new[]{new TimeOnly(6,0),new TimeOnly(7,0),new TimeOnly(7,0)},winter.Select(e=>e.Span!.StartTime!.Value));
    }
    [Fact]
    public void EmbeddedExplicitHistoryConvertsUtcUntil()
    {
        var day=new DateOnly(2026,4,14);
        var rows=AdvancedIcsImport.Parse(HistoricalCalendar(ExplicitZone(),rule:"UNTIL=20260415T060000Z"),day,day.AddDays(2)).Events;
        Assert.Equal(2,rows.Count);
    }
    [Fact]
    public void EmbeddedExplicitHistoryRejectsBrokenOffsetChainAndMixedRules()
    {
        var day=new DateOnly(2026,4,14);
        foreach(var zone in new[]{
            ExplicitZone(winterFrom:"+0400"),
            ExplicitZone("RRULE:FREQ=YEARLY;BYMONTH=4;BYMONTHDAY=15\r\n"),
            ExplicitZone("RDATE:20240415T030000\r\n"),
            ExplicitZone("RDATE:20260415T030000Z\r\n"),
            ExplicitZone("RDATE;VALUE=DATE:20260415\r\n")})
            Assert.Throws<InvalidDataException>(()=>AdvancedIcsImport.Parse(HistoricalCalendar(zone),day,day.AddDays(2)));
    }
    [Fact]
    public void EmbeddedExplicitHistoryRejectsGapOverlapAndUnknownPast()
    {
        foreach(var date in new[]{"20260415T033000","20261015T033000","20241231T090000"})
        {
            var day=new DateOnly(int.Parse(date[..4]),int.Parse(date[4..6]),int.Parse(date[6..8]));
            var end=date[..9]+"120000";
            Assert.Throws<InvalidDataException>(()=>AdvancedIcsImport.Parse(HistoricalCalendar(ExplicitZone(),date,end),day,day.AddDays(2)));
        }
    }
    [Fact]
    public void EmbeddedExplicitHistoryRejectsConflictingOnset()
    {
        var zone=ExplicitZone().Replace("END:VTIMEZONE\r\n","BEGIN:STANDARD\r\nDTSTART:20260415T030000\r\nTZOFFSETFROM:+0200\r\nTZOFFSETTO:+0400\r\nEND:STANDARD\r\nEND:VTIMEZONE\r\n");
        var day=new DateOnly(2026,4,14);
        Assert.Throws<InvalidDataException>(()=>AdvancedIcsImport.Parse(HistoricalCalendar(zone),day,day.AddDays(2)));
    }

    private static TimeSpan Elapsed(PersonalEvent e)=>e.Span!.EndDate.ToDateTime(e.Span.EndTime!.Value)-e.Date.ToDateTime(e.Span.StartTime!.Value);
    private static string DurationCalendar(string start,string duration,string zone,string recurrence="COUNT=1")
        =>Calendar(zone,Event("duration","DTSTART;TZID=Custom/History:"+start,"Duration",
            "DURATION:"+duration+"\r\nRRULE:FREQ=DAILY;"+recurrence+"\r\n"));
    [Theory]
    [InlineData("20260414T090000","P1D",23)]
    [InlineData("20260414T090000","PT24H",24)]
    [InlineData("20261014T090000","P1D",25)]
    [InlineData("20261014T090000","PT24H",24)]
    [InlineData("20260414T090000","P1DT2H",25)]
    [InlineData("20261014T090000","P1DT2H",27)]
    [InlineData("20260414T090000","P1W",167)]
    public void EmbeddedDurationDistinguishesNominalAndElapsedTime(string start,string duration,int hours)
    {
        var day=new DateOnly(int.Parse(start[..4]),int.Parse(start[4..6]),int.Parse(start[6..8]));
        var rows=AdvancedIcsImport.Parse(DurationCalendar(start,duration,ExplicitZone()),day.AddDays(-1),day.AddDays(1)).Events;
        Assert.Equal(TimeSpan.FromHours(hours),Elapsed(Assert.Single(rows)));
    }
    [Theory]
    [InlineData("20260415T023000")]
    [InlineData("20261015T023000")]
    public void EmbeddedExactDurationCrossesTransition(string start)
    {
        var day=new DateOnly(int.Parse(start[..4]),int.Parse(start[4..6]),int.Parse(start[6..8]));
        var row=Assert.Single(AdvancedIcsImport.Parse(DurationCalendar(start,"PT2H",ExplicitZone()),day.AddDays(-1),day.AddDays(1)).Events);
        Assert.Equal(TimeSpan.FromHours(2),Elapsed(row));
    }
    [Fact]
    public void EmbeddedNominalDurationIsRecomputedForEveryOccurrence()
    {
        var day=new DateOnly(2026,4,13);
        var rows=AdvancedIcsImport.Parse(DurationCalendar("20260413T090000","P1D",ExplicitZone(),"COUNT=3"),day,day.AddDays(2)).Events;
        Assert.Equal(new[]{24d,23d,24d},rows.Select(e=>Elapsed(e).TotalHours));
    }
    [Fact]
    public void EmbeddedDurationRejectsAmbiguousNominalEndpoint()
    {
        var day=new DateOnly(2026,4,14);
        Assert.Throws<InvalidDataException>(()=>AdvancedIcsImport.Parse(DurationCalendar("20260414T033000","P1D",ExplicitZone()),day,day));
    }

    [Theory]
    [InlineData("20260415T023000","20260415T043000",1)]
    [InlineData("20261015T023000","20261015T043000",3)]
    public void EmbeddedDtendPreservesExactAnchorDuration(string start,string end,int hours)
    {
        var day=new DateOnly(int.Parse(start[..4]),int.Parse(start[4..6]),int.Parse(start[6..8]));
        var rows=AdvancedIcsImport.Parse(HistoricalCalendar(ExplicitZone(),start,end),day.AddDays(-1),day.AddDays(3)).Events;
        Assert.Equal(3,rows.Count);
        Assert.All(rows,e=>Assert.Equal(TimeSpan.FromHours(hours),Elapsed(e)));
    }
    [Theory]
    [InlineData("20260414T023000","20260414T033000")]
    [InlineData("20261014T023000","20261014T033000")]
    public void EmbeddedDtendDoesNotReinterpretDerivedWallEndpoint(string start,string end)
    {
        var day=new DateOnly(int.Parse(start[..4]),int.Parse(start[4..6]),int.Parse(start[6..8]));
        var rows=AdvancedIcsImport.Parse(HistoricalCalendar(ExplicitZone(),start,end),day.AddDays(-1),day.AddDays(3)).Events;
        Assert.Equal(3,rows.Count);
        Assert.All(rows,e=>Assert.Equal(TimeSpan.FromHours(1),Elapsed(e)));
    }
    [Theory]
    [InlineData("20260415T023000","20260415T033000")]
    [InlineData("20261015T023000","20261015T033000")]
    [InlineData("20260415T090000","20260415T090000")]
    public void EmbeddedDtendRejectsInvalidDeclaredAnchor(string start,string end)
    {
        var day=new DateOnly(int.Parse(start[..4]),int.Parse(start[4..6]),int.Parse(start[6..8]));
        Assert.Throws<InvalidDataException>(()=>AdvancedIcsImport.Parse(HistoricalCalendar(ExplicitZone(),start,end),day.AddDays(-1),day.AddDays(3)));
    }
    [Fact]
    public void EmbeddedDetachedDtendOverridesExactDurationAndPreservesId()
    {
        var master=Event("series","DTSTART;TZID=Custom/History:20260414T023000","Master",
            "DTEND;TZID=Custom/History:20260414T043000\r\nRRULE:FREQ=DAILY;COUNT=3\r\n");
        var point=Event("series","DTSTART;TZID=Custom/History:20260415T023000","Override",
            "DTEND;TZID=Custom/History:20260415T043000\r\nRECURRENCE-ID;TZID=Custom/History:20260415T023000\r\n");
        var day=new DateOnly(2026,4,13);
        var original=AdvancedIcsImport.Parse(Calendar(ExplicitZone(),master),day,day.AddDays(4)).Events;
        var rows=AdvancedIcsImport.Parse(Calendar(ExplicitZone(),master,point),day,day.AddDays(4)).Events;
        Assert.Equal(original.Select(e=>e.Id),rows.Select(e=>e.Id));
        Assert.Equal(new[]{2d,1d,2d},rows.Select(e=>Elapsed(e).TotalHours));
        Assert.Equal("Override",rows[1].Title);
    }
    [Fact]
    public void EmbeddedFutureRangeDtendKeepsAnchorDuration()
    {
        var master=Event("series","DTSTART;TZID=Custom/History:20260414T023000","Master",
            "DTEND;TZID=Custom/History:20260414T043000\r\nRRULE:FREQ=DAILY;COUNT=3\r\n");
        var range=Event("series","DTSTART;TZID=Custom/History:20260415T023000","Changed",
            "DTEND;TZID=Custom/History:20260415T043000\r\nRECURRENCE-ID;TZID=Custom/History;RANGE=THISANDFUTURE:20260415T023000\r\n");
        var day=new DateOnly(2026,4,13);
        var original=AdvancedIcsImport.Parse(Calendar(ExplicitZone(),master),day,day.AddDays(4)).Events;
        var rows=AdvancedIcsImport.Parse(Calendar(ExplicitZone(),master,range),day,day.AddDays(4)).Events;
        Assert.Equal(original.Select(e=>e.Id),rows.Select(e=>e.Id));
        Assert.Equal(new[]{2d,1d,1d},rows.Select(e=>Elapsed(e).TotalHours));
        Assert.Equal("Changed",rows[2].Title);
    }

    private static string PeriodCalendar(string periods,string extra="")
    {
        return Calendar(ExplicitZone(),Event("period","DTSTART;TZID=Custom/History:20260414T090000","Periods",
            "DURATION:PT1H\r\nRRULE:FREQ=DAILY;COUNT=3\r\nRDATE;TZID=Custom/History;VALUE=PERIOD:"+periods+"\r\n"+extra));
    }
    [Fact]
    public void EmbeddedRdatePeriodsOverrideMasterDurationAndKeepOccurrenceIdentity()
    {
        var day=new DateOnly(2026,4,14);
        var source=PeriodCalendar("20260415T090000/PT3H,20260417T090000/20260417T110000");
        var rows=AdvancedIcsImport.Parse(source,day,day.AddDays(3)).Events;
        Assert.Equal(new[]{1d,3d,1d,2d},rows.Select(e=>Elapsed(e).TotalHours));
        var baseline=AdvancedIcsImport.Parse(source.Replace(";VALUE=PERIOD","").Replace("/PT3H","").Replace("/20260417T110000",""),day,day.AddDays(3)).Events;
        Assert.Equal(baseline.Select(e=>e.Id),rows.Select(e=>e.Id));
    }
    [Theory]
    [InlineData("20260415T023000/20260415T043000",1)]
    [InlineData("20260415T023000/PT2H",2)]
    [InlineData("20260414T080000/P1D",23)]
    [InlineData("20261015T023000/20261015T043000",3)]
    public void EmbeddedRdatePeriodsRespectDeclaredTransitionDuration(string period,int hours)
    {
        var date=new DateOnly(int.Parse(period[..4]),int.Parse(period[4..6]),int.Parse(period[6..8]));
        var rows=AdvancedIcsImport.Parse(PeriodCalendar(period),date.AddDays(-1),date.AddDays(2)).Events;
        var expected=period.StartsWith("20260414",StringComparison.Ordinal)?new TimeOnly(6,0):
            period.StartsWith("20261015",StringComparison.Ordinal)?new TimeOnly(23,30):new TimeOnly(0,30);
        // A UTC clock time alone is not unique across dates or DST changes.
        // The autumn occurrence at 02:30 local is on the previous UTC date.
        var utcDate=period.StartsWith("20261015",StringComparison.Ordinal)?date.AddDays(-1):date;
        var occurrence=Assert.Single(rows,e=>e.Date==utcDate&&e.Span!.StartTime==expected);
        Assert.True(occurrence.Span!.Utc);
        Assert.Equal(TimeSpan.FromHours(hours),Elapsed(occurrence));
    }
    [Fact]
    public void EmbeddedRdatePeriodObeysExdateAndDetachedOverride()
    {
        var day=new DateOnly(2026,4,14);
        var source=PeriodCalendar("20260415T090000/PT3H,20260417T090000/PT4H","EXDATE;TZID=Custom/History:20260417T090000\r\n");
        var point=Event("period","DTSTART;TZID=Custom/History:20260415T090000","Changed",
            "DURATION:PT2H\r\nRECURRENCE-ID;TZID=Custom/History:20260415T090000\r\n");
        source=source.Replace("END:VCALENDAR",point+"END:VCALENDAR");
        var rows=AdvancedIcsImport.Parse(source,day,day.AddDays(4)).Events;
        Assert.Equal(new[]{1d,2d,1d},rows.Select(e=>Elapsed(e).TotalHours));
    }
    [Theory]
    [InlineData("20260415T090000/PT0H")]
    [InlineData("20260415T090000/20260415T080000")]
    [InlineData("20260415T023000/20260415T033000")]
    [InlineData("20260415T090000/PT2H,20260415T090000/PT3H")]
    [InlineData("20260415T090000Z/PT2H")]
    public void EmbeddedRdatePeriodRejectsInvalidOrConflictingIntervals(string period)
    {
        var day=new DateOnly(2026,4,14);
        Assert.Throws<InvalidDataException>(()=>AdvancedIcsImport.Parse(PeriodCalendar(period),day,day.AddDays(4)));
    }

    private static string FiniteHistory(string daylightRule="FREQ=YEARLY;BYMONTH=4;BYMONTHDAY=15;COUNT=2",
        string standardRule="FREQ=YEARLY;BYMONTH=10;BYMONTHDAY=15;UNTIL=20261015T010000Z")
        =>"BEGIN:VTIMEZONE\r\nTZID:Custom/History\r\n"+
            "BEGIN:STANDARD\r\nDTSTART:20250101T000000\r\nTZOFFSETFROM:+0200\r\nTZOFFSETTO:+0200\r\nEND:STANDARD\r\n"+
            "BEGIN:DAYLIGHT\r\nDTSTART:20250415T030000\r\nTZOFFSETFROM:+0200\r\nTZOFFSETTO:+0300\r\nRRULE:"+daylightRule+"\r\nRDATE:20260415T030000,20270415T030000\r\nEND:DAYLIGHT\r\n"+
            "BEGIN:STANDARD\r\nDTSTART:20251015T040000\r\nTZOFFSETFROM:+0300\r\nTZOFFSETTO:+0200\r\nRRULE:"+standardRule+"\r\nRDATE:20271015T040000\r\nEND:STANDARD\r\nEND:VTIMEZONE\r\n";
    [Fact]
    public void EmbeddedFiniteHistoricalRulesMergeWithRdatesAndDeduplicate()
    {
        var zone=FiniteHistory();
        var day=new DateOnly(2026,4,14);
        var rows=AdvancedIcsImport.Parse(HistoricalCalendar(zone),day,day.AddDays(2)).Events;
        Assert.Equal(new[]{new TimeOnly(7,0),new TimeOnly(6,0),new TimeOnly(6,0)},rows.Select(e=>e.Span!.StartTime!.Value));
        var autumn=new DateOnly(2027,10,14);
        var winter=AdvancedIcsImport.Parse(HistoricalCalendar(zone,"20271014T090000","20271014T100000"),autumn,autumn.AddDays(2)).Events;
        Assert.Equal(new[]{new TimeOnly(6,0),new TimeOnly(7,0),new TimeOnly(7,0)},winter.Select(e=>e.Span!.StartTime!.Value));
        var after=new DateOnly(2028,4,15);
        var fixedRows=AdvancedIcsImport.Parse(HistoricalCalendar(zone,"20280415T090000","20280415T100000"),after,after.AddDays(2)).Events;
        Assert.All(fixedRows,e=>Assert.Equal(new TimeOnly(7,0),e.Span!.StartTime!.Value));
    }
    [Theory]
    [InlineData("FREQ=YEARLY;BYMONTH=4;BYMONTHDAY=15;COUNT=0")]
    [InlineData("FREQ=YEARLY;BYMONTH=4;BYMONTHDAY=15;COUNT=129")]
    [InlineData("FREQ=YEARLY;BYMONTH=4;BYMONTHDAY=15;COUNT=2;UNTIL=20270415T010000Z")]
    [InlineData("FREQ=YEARLY;BYMONTH=4;BYMONTHDAY=15;UNTIL=20240415T010000Z")]
    [InlineData("FREQ=YEARLY;BYMONTH=4;BYMONTHDAY=15;UNTIL=20270415T010000")]
    [InlineData("FREQ=YEARLY;BYMONTH=4;BYMONTHDAY=15;UNTIL=24000415T010000Z")]
    public void EmbeddedFiniteHistoryRejectsUnboundedOrInvalidTermination(string rule)
    {
        var day=new DateOnly(2026,4,14);
        Assert.Throws<InvalidDataException>(()=>AdvancedIcsImport.Parse(HistoricalCalendar(FiniteHistory(rule)),day,day.AddDays(2)));
    }
    [Fact]
    public void EmbeddedFiniteHistoryRejectsMissingOffsetTransition()
    {
        var day=new DateOnly(2026,4,14);
        var zone=FiniteHistory(standardRule:"FREQ=YEARLY;BYMONTH=10;BYMONTHDAY=15;UNTIL=20261015T005959Z");
        Assert.Throws<InvalidDataException>(()=>AdvancedIcsImport.Parse(HistoricalCalendar(zone),day,day.AddDays(2)));
    }
}
