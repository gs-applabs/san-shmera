using Chronikologio.Core;
using Xunit;

namespace Chronikologio.Core.Tests;

public sealed class PersonalIcsImportTests : IDisposable
{
    private readonly string _root=Path.Combine(Path.GetTempPath(),"chron-ics-"+Guid.NewGuid().ToString("N"));
    public void Dispose(){if(Directory.Exists(_root))Directory.Delete(_root,true);}
    private static string Calendar(params string[] events)=>"BEGIN:VCALENDAR\r\nVERSION:2.0\r\n"+string.Concat(events)+"END:VCALENDAR\r\n";
    private static string Event(string uid,string start,string extra="",string title="Γιορτή\\, φίλου")=>
        "BEGIN:VEVENT\r\nUID:"+uid+"\r\n"+start+"\r\nSUMMARY:"+title+"\r\n"+extra+"END:VEVENT\r\n";

    [Fact]
    public void PreviewImportsOnlySingleDayAllDayRecordsAndDoesNotImportNotes()
    {
        var input=Calendar(
            Event("a","DTSTART;VALUE=DATE:20260228","DTEND;VALUE=DATE:20260301\r\nDESCRIPTION:private\r\n"),
            Event("b","DTSTART:20260301T090000Z"),
            Event("c","DTSTART;VALUE=DATE:20260301","RRULE:FREQ=YEARLY\r\n"),
            Event("d","DTSTART;VALUE=DATE:20260301","DTEND;VALUE=DATE:20260303\r\n"),
            Event("e","DTSTART;VALUE=DATE:20260301","BEGIN:VALARM\r\nACTION:DISPLAY\r\nEND:VALARM\r\n"),
            Event("f","DTSTART;VALUE=DATE:20260301","ATTACH:https://example.invalid/a\r\n"));
        var result=PersonalIcsImport.Parse(input);
        Assert.Equal(5,result.Skipped);
        var e=Assert.Single(result.Events);
        Assert.Equal("Γιορτή, φίλου",e.Title);
        Assert.Equal(new DateOnly(2026,2,28),e.Date);
        Assert.Equal("",e.Notes);
        Assert.False(e.Yearly);
        Assert.Equal(e.Id,Assert.Single(PersonalIcsImport.Parse(input).Events).Id);
    }

    [Fact]
    public void ExtendedOneOffEventsPreserveRangeAndTimeWithoutLegacyDataLoss()
    {
        var input=Calendar(
            Event("a","DTSTART;VALUE=DATE:20260325","DTEND;VALUE=DATE:20260328\r\n"),
            Event("b","DTSTART:20260325T090000Z","DTEND:20260325T103000Z\r\n"),
            Event("c","DTSTART:20260325T080000","DTEND:20260326T090000\r\n"),
            Event("d","DTSTART;TZID=Europe/Athens:20260325T080000"),
            Event("e","DTSTART:20260325T090000Z","DTEND:20260325T080000Z\r\n"),
            Event("f","DTSTART;VALUE=DATE:20260325","DURATION:P3D\r\n"));
        Assert.Empty(PersonalIcsImport.Parse(input).Events);
        var preview=PersonalIcsImport.Parse(input,allowExtended:true);
        Assert.Equal(2,preview.Skipped);Assert.Equal(4,preview.Events.Count);
        Assert.Equal(new DateOnly(2026,3,27),preview.Events[0].Span!.EndDate);
        Assert.Equal(new TimeOnly(9,0),preview.Events[1].Span!.StartTime);
        Assert.True(preview.Events[1].Span!.Utc);
        Assert.False(preview.Events[2].Span!.Utc);
        var path=Path.Combine(_root,"personal.json");
        var store=new PersonalCalendar(path,true);
        var saved=store.MergeIcs(preview,"");
        Assert.Equal(4,saved.Added);
        var bytes=File.ReadAllBytes(path);
        Assert.Throws<InvalidDataException>(()=>new PersonalCalendar(path).Load());
        Assert.Throws<InvalidDataException>(()=>new PersonalCalendar(path).Save(saved.Snapshot.Revision,Array.Empty<PersonalEvent>()));
        Assert.Equal(bytes,File.ReadAllBytes(path));
        Assert.Equal(3,PersonalCalendar.DueWithin(saved.Snapshot.Events,new(2026,3,26),0).Count);
        var full=Path.Combine(_root,"full.ics");
        store.WriteFullIcs(full,DateTime.UtcNow);
        var roundtrip=PersonalIcsImport.Read(full,allowExtended:true);
        Assert.Equal(saved.Snapshot.Events,roundtrip.Events);
        var backup=Path.Combine(_root,"backup.json");store.WriteBackup(backup);
        Assert.Equal(saved.Snapshot.Events,new PersonalCalendar(backup,true).Load().Events);
    }

    [Fact]
    public void ExtendedCadencesSkipInvalidDatesAndHonorCountAndUntil()
    {
        var input=Calendar(
            Event("a","DTSTART;VALUE=DATE:20260131","RRULE:FREQ=MONTHLY;COUNT=3\r\n"),
            Event("b","DTSTART;VALUE=DATE:20260325","RRULE:FREQ=DAILY;INTERVAL=2;UNTIL=20260329\r\n"),
            Event("c","DTSTART;VALUE=DATE:20240229","RRULE:FREQ=YEARLY;COUNT=2\r\n"),
            Event("d","DTSTART;VALUE=DATE:20260325","RRULE:FREQ=WEEKLY;INTERVAL=2\r\n"),
            Event("e","DTSTART;VALUE=DATE:20260325","RRULE:FREQ=WEEKLY;BYDAY=1MO,WE\r\n"),
            Event("f","DTSTART;VALUE=DATE:20260325","RRULE:FREQ=DAILY;COUNT=2;UNTIL=20260401\r\n"));
        Assert.Empty(PersonalIcsImport.Parse(input,true).Events);
        var preview=PersonalIcsImport.Parse(input,true,allowExtended:true);
        Assert.Equal(2,preview.Skipped);Assert.Equal(4,preview.Events.Count);
        var a=preview.Events[0];var b=preview.Events[1];var c=preview.Events[2];var d=preview.Events[3];
        Assert.Equal(new DateOnly(2026,3,31),a.Recurrence!.Next(a.Date,new(2026,2,1)));
        Assert.Equal(new DateOnly(2026,5,31),a.Recurrence.Next(a.Date,new(2026,4,1)));
        Assert.Null(a.Recurrence.Next(a.Date,new(2026,6,1)));
        Assert.Equal(new DateOnly(2026,3,29),b.Recurrence!.Next(b.Date,new(2026,3,28)));
        Assert.Null(b.Recurrence.Next(b.Date,new(2026,3,30)));
        Assert.Equal(new DateOnly(2028,2,29),c.Recurrence!.Next(c.Date,new(2025,1,1)));
        Assert.Null(c.Recurrence.Next(c.Date,new(2028,3,1)));
        Assert.Equal(new DateOnly(2026,4,8),d.Recurrence!.Next(d.Date,new(2026,3,26)));
        Assert.Single(PersonalCalendar.DueWithin(new[]{b},new(2026,3,29),0));
        Assert.Empty(PersonalCalendar.DueWithin(new[]{b},new(2026,3,30),0));
        var store=new PersonalCalendar(Path.Combine(_root,"personal.json"),true);
        var saved=store.MergeIcs(preview,"");
        Assert.Equal(4,saved.Added);
        Assert.Throws<InvalidDataException>(()=>new PersonalCalendar(Path.Combine(_root,"personal.json")).Load());
        var full=Path.Combine(_root,"full.ics");store.WriteFullIcs(full,DateTime.UtcNow);
        Assert.Equal(saved.Snapshot.Events,PersonalIcsImport.Read(full,true,allowExtended:true).Events);
        Assert.False(PersonalRecurrence.TryParse("FREQ=DAILY;INTERVAL=0",a.Date,out _));
        Assert.False(PersonalRecurrence.TryParse("FREQ=DAILY;COUNT=1001",a.Date,out _));
        Assert.Null(new PersonalRecurrence(PersonalFrequency.Daily,2).Next(new(9999,12,30),DateOnly.MaxValue));
    }

    [Fact]
    public void DateSetsRespectCountAndExclusionsAndRoundTrip()
    {
        var input=Calendar(Event("series","DTSTART;VALUE=DATE:20260101",
            "RRULE:FREQ=DAILY;COUNT=3\r\nEXDATE;VALUE=DATE:20260102\r\nEXDATE;VALUE=DATE:20260101,20260102\r\nRDATE;VALUE=DATE:20260110,20260102\r\n"));
        Assert.Empty(PersonalIcsImport.Parse(input,true).Events);
        var preview=PersonalIcsImport.Parse(input,true,allowExtended:true);
        var e=Assert.Single(preview.Events);
        var rule=e.Recurrence!;
        Assert.Equal("20260101,20260102",rule.ExcludedDates);
        Assert.Equal(new DateOnly(2026,1,3),rule.Next(e.Date,e.Date));
        Assert.Equal(new DateOnly(2026,1,10),rule.Next(e.Date,new(2026,1,4)));
        Assert.Null(rule.Next(e.Date,new(2026,1,11)));
        var monthly=new PersonalRecurrence(PersonalFrequency.Monthly,Count:3,ExcludedDates:"20260331");
        Assert.Equal(new DateOnly(2026,5,31),monthly.Next(new(2026,1,31),new(2026,2,1)));
        Assert.Null(monthly.Next(new(2026,1,31),new(2026,6,1)));
        Assert.Empty(PersonalIcsImport.Parse(Calendar(Event("bad","DTSTART;VALUE=DATE:20260101","RRULE:FREQ=DAILY\r\nEXDATE:20260102T090000Z\r\n")),true,allowExtended:true).Events);
        Assert.Empty(PersonalIcsImport.Parse(Calendar(Event("bad","DTSTART;VALUE=DATE:20260101","RDATE;VALUE=DATE:20260102\r\n")),true,allowExtended:true).Events);
        var store=new PersonalCalendar(Path.Combine(_root,"personal.json"),true);
        var saved=store.MergeIcs(preview,"");
        using(var doc=System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(Path.Combine(_root,"personal.json"))))
            Assert.Equal(4,doc.RootElement.GetProperty("Version").GetInt32());
        var full=Path.Combine(_root,"full.ics");store.WriteFullIcs(full,DateTime.UtcNow);
        Assert.Equal(saved.Snapshot.Events,PersonalIcsImport.Read(full,true,allowExtended:true).Events);
        Assert.False(PersonalRecurrence.TryDateSet("20260230",out _));
    }

    [Fact]
    public void KnownIanaZonesRequireOptInAndRejectAmbiguousOrEmbeddedDefinitions()
    {
        var input=Calendar(
            Event("spring","DTSTART;TZID=Europe/Athens:20260325T080000","DTEND;TZID=Europe/Athens:20260325T090000\r\n"),
            Event("summer","DTSTART;TZID=Europe/Athens:20260701T010000","DTEND;TZID=Europe/Athens:20260701T020000\r\n"),
            Event("gap","DTSTART;TZID=Europe/Athens:20260329T033000"),
            Event("fold","DTSTART;TZID=Europe/Athens:20261025T033000"),
            Event("unknown","DTSTART;TZID=Custom/Unknown:20260325T080000"),
            Event("mismatch","DTSTART;TZID=Europe/Athens:20260325T080000","DTEND:20260325T090000Z\r\n"));
        Assert.Empty(PersonalIcsImport.Parse(input,allowExtended:true).Events);
        var preview=PersonalIcsImport.Parse(input,allowExtended:true,allowKnownZones:true);
        Assert.Equal(4,preview.Skipped);Assert.Equal(2,preview.Events.Count);
        Assert.Equal(new TimeOnly(6,0),preview.Events[0].Span!.StartTime);
        Assert.Equal(new DateOnly(2026,6,30),preview.Events[1].Date);
        Assert.Equal(new TimeOnly(22,0),preview.Events[1].Span!.StartTime);
        Assert.All(preview.Events,e=>Assert.True(e.Span!.Utc));
        var embedded=input.Replace("VERSION:2.0\r\n","VERSION:2.0\r\nBEGIN:VTIMEZONE\r\nTZID:Europe/Athens\r\nEND:VTIMEZONE\r\n");
        Assert.Empty(PersonalIcsImport.Parse(embedded,allowExtended:true,allowKnownZones:true).Events);
        var path=Path.Combine(_root,"personal.json");var store=new PersonalCalendar(path,true);
        var saved=store.MergeIcs(preview,"");var full=Path.Combine(_root,"full.ics");
        store.WriteFullIcs(full,DateTime.UtcNow);
        Assert.Equal(saved.Snapshot.Events,PersonalIcsImport.Read(full,allowExtended:true).Events);
    }

    [Theory]
    // Athens 2026: clocks go forward on 29 March and back on 25 October.
    [InlineData("20260328T100000", "P1D", "2026-03-29T07:00:00")]
    [InlineData("20260328T100000", "PT24H", "2026-03-29T08:00:00")]
    [InlineData("20260328T100000", "P1DT2H", "2026-03-29T09:00:00")]
    [InlineData("20261024T100000", "P1D", "2026-10-25T08:00:00")]
    [InlineData("20261024T100000", "PT24H", "2026-10-25T07:00:00")]
    [InlineData("20260325T100000", "P1W", "2026-04-01T07:00:00")]
    public void ZonedDaysAreNominalAndHoursAreElapsedAcrossClockChanges(string start, string duration, string expectedUtc)
    {
        var input=Calendar(Event("d","DTSTART;TZID=Europe/Athens:"+start,"DURATION:"+duration+"\r\n"));
        var span=Assert.Single(PersonalIcsImport.Parse(input,allowExtended:true,allowKnownZones:true).Events).Span!;
        Assert.True(span.Utc);
        Assert.Equal(DateTime.Parse(expectedUtc,System.Globalization.CultureInfo.InvariantCulture),span.EndDate.ToDateTime(span.EndTime!.Value));
    }

    [Theory]
    [InlineData("20260328T033000")] // the next day has no 03:30
    [InlineData("20261024T033000")] // the next day has 03:30 twice
    public void ZonedDayEndingOnASkippedOrRepeatedTimeIsNotGuessed(string start)
    {
        var input=Calendar(Event("d","DTSTART;TZID=Europe/Athens:"+start,"DURATION:P1D\r\n"));
        var preview=PersonalIcsImport.Parse(input,allowExtended:true,allowKnownZones:true);
        Assert.Empty(preview.Events);Assert.Equal(1,preview.Skipped);
    }

    [Fact]
    public void SelectedWeekdaysMonthDaysAndRecurringSpansRoundTrip()
    {
        var input=Calendar(
            Event("weekly","DTSTART;VALUE=DATE:20260325","RRULE:FREQ=WEEKLY;INTERVAL=2;BYDAY=MO,WE;COUNT=4\r\n"),
            Event("monthly","DTSTART;VALUE=DATE:20260131","RRULE:FREQ=MONTHLY;BYMONTHDAY=-1,15;COUNT=3\r\n"),
            Event("timed","DTSTART:20260325T090000Z","DTEND:20260325T103000Z\r\nRRULE:FREQ=WEEKLY;COUNT=3\r\n"),
            Event("span","DTSTART;VALUE=DATE:20260325","DTEND;VALUE=DATE:20260328\r\nRRULE:FREQ=WEEKLY;COUNT=2\r\n"),
            Event("bad","DTSTART;VALUE=DATE:20260325","RRULE:FREQ=WEEKLY;BYDAY=MO\r\n"));
        Assert.Empty(PersonalIcsImport.Parse(input,true).Events);
        var preview=PersonalIcsImport.Parse(input,true,allowExtended:true);
        Assert.Equal(1,preview.Skipped);Assert.Equal(4,preview.Events.Count);
        var weekly=preview.Events[0];var monthly=preview.Events[1];
        Assert.Equal(new DateOnly(2026,4,6),weekly.Recurrence!.Next(weekly.Date,new(2026,3,26)));
        Assert.Equal(new DateOnly(2026,4,20),weekly.Recurrence.Next(weekly.Date,new(2026,4,9)));
        Assert.Null(weekly.Recurrence.Next(weekly.Date,new(2026,4,21)));
        Assert.Equal(new DateOnly(2026,2,15),monthly.Recurrence!.Next(monthly.Date,new(2026,2,1)));
        Assert.Equal(new DateOnly(2026,2,28),monthly.Recurrence.Next(monthly.Date,new(2026,2,16)));
        var occurrence=Assert.Single(PersonalCalendar.DueWithin(new[]{preview.Events[3]},new(2026,4,2),0));
        Assert.Equal(new DateOnly(2026,4,1),occurrence.SeriesStart);
        var timed=Assert.Single(PersonalCalendar.Upcoming(new[]{preview.Events[2]},new(2026,3,26)));
        var concrete=PersonalCalendar.ExportIcs(new[]{timed},DateTime.UtcNow);
        Assert.Contains("DTSTART:20260401T090000Z",concrete);Assert.Contains("DTEND:20260401T103000Z",concrete);
        var store=new PersonalCalendar(Path.Combine(_root,"personal.json"),true);
        var saved=store.MergeIcs(preview,"");
        var full=Path.Combine(_root,"full.ics");store.WriteFullIcs(full,DateTime.UtcNow);
        Assert.Equal(saved.Snapshot.Events,PersonalIcsImport.Read(full,true,allowExtended:true).Events);
    }

    [Fact]
    public void DetachedAllDayCancellationBecomesAnExdateWithoutChangingCount()
    {
        var master=Event("series","DTSTART;VALUE=DATE:20260101","RRULE:FREQ=DAILY;COUNT=3\r\n");
        var cancel="BEGIN:VEVENT\r\nUID:series\r\nRECURRENCE-ID;VALUE=DATE:20260102\r\nSTATUS:CANCELLED\r\nEND:VEVENT\r\n";
        foreach(var input in new[]{Calendar(master,cancel),Calendar(cancel,master)})
        {
            var preview=PersonalIcsImport.Parse(input,true,allowExtended:true);
            var e=Assert.Single(preview.Events);Assert.Equal(0,preview.Skipped);
            Assert.Equal("20260102",e.Recurrence!.ExcludedDates);
            Assert.Equal(new DateOnly(2026,1,3),e.Recurrence.Next(e.Date,new(2026,1,2)));
            Assert.Null(e.Recurrence.Next(e.Date,new(2026,1,4)));
        }
        Assert.Empty(PersonalIcsImport.Parse(Calendar(cancel),true,allowExtended:true).Events);
        Assert.Empty(PersonalIcsImport.Parse(Calendar(master,cancel.Replace("20260102","20260109")),true,allowExtended:true).Events);
        Assert.Empty(PersonalIcsImport.Parse(Calendar(master,cancel.Replace("STATUS:CANCELLED","STATUS:CONFIRMED")),true,allowExtended:true).Events);
    }

    [Fact]
    public void FixedEmbeddedZoneUsesOnlyItsDeclaredOffset()
    {
        const string definition="BEGIN:VTIMEZONE\r\nTZID:Custom/Fixed\r\nBEGIN:STANDARD\r\nDTSTART:19700101T000000\r\nTZOFFSETFROM:+0530\r\nTZOFFSETTO:+0530\r\nEND:STANDARD\r\nEND:VTIMEZONE\r\n";
        var input=Calendar(Event("fixed","DTSTART;TZID=Custom/Fixed:20260325T020000","DTEND;TZID=Custom/Fixed:20260325T030000\r\n"))
            .Replace("VERSION:2.0\r\n","VERSION:2.0\r\n"+definition);
        Assert.Empty(PersonalIcsImport.Parse(input,allowExtended:true).Events);
        var e=Assert.Single(PersonalIcsImport.Parse(input,allowExtended:true,allowKnownZones:true).Events);
        Assert.Equal(new DateOnly(2026,3,24),e.Date);
        Assert.Equal(new TimeOnly(20,30),e.Span!.StartTime);
        Assert.Equal(new TimeOnly(21,30),e.Span.EndTime);Assert.True(e.Span.Utc);
        Assert.Empty(PersonalIcsImport.Parse(input.Replace("TZOFFSETTO:+0530","TZOFFSETTO:+0630"),allowExtended:true,allowKnownZones:true).Events);
        Assert.Empty(PersonalIcsImport.Parse(input.Replace("END:STANDARD","RRULE:FREQ=YEARLY\r\nEND:STANDARD"),allowExtended:true,allowKnownZones:true).Events);
    }

    [Fact]
    public void AdvancedSelectorsFollowPeriodPositionsAndWeekStart()
    {
        var input=Calendar(
            Event("lastwork","DTSTART;VALUE=DATE:20260130","RRULE:FREQ=MONTHLY;BYDAY=MO,TU,WE,TH,FR;BYSETPOS=-1;COUNT=3\r\n"),
            Event("ordinal","DTSTART;VALUE=DATE:20260105","RRULE:FREQ=MONTHLY;BYDAY=1MO;COUNT=3\r\n"),
            Event("month","DTSTART;VALUE=DATE:20260115","RRULE:FREQ=YEARLY;BYMONTH=1,7;COUNT=3\r\n"),
            Event("week","DTSTART;VALUE=DATE:20260329","RRULE:FREQ=WEEKLY;INTERVAL=2;BYDAY=SU,MO;WKST=SU;COUNT=4\r\n"),
            Event("yearordinal","DTSTART;VALUE=DATE:20261126","RRULE:FREQ=YEARLY;BYMONTH=11;BYDAY=4TH;COUNT=2\r\n"));
        Assert.Empty(PersonalIcsImport.Parse(input,true).Events);
        var preview=PersonalIcsImport.Parse(input,true,allowExtended:true);
        Assert.Equal(0,preview.Skipped);Assert.Equal(5,preview.Events.Count);
        DateOnly? Next(int i,DateOnly date)=>preview.Events[i].Recurrence!.Next(preview.Events[i].Date,date);
        Assert.Equal(new DateOnly(2026,2,27),Next(0,new(2026,2,1)));
        Assert.Equal(new DateOnly(2026,3,31),Next(0,new(2026,3,1)));
        Assert.Null(Next(0,new(2026,4,1)));
        Assert.Equal(new DateOnly(2026,2,2),Next(1,new(2026,1,6)));
        Assert.Equal(new DateOnly(2026,7,15),Next(2,new(2026,1,16)));
        Assert.Equal(new DateOnly(2026,3,30),Next(3,new(2026,3,30)));
        Assert.Equal(new DateOnly(2026,4,12),Next(3,new(2026,3,31)));
        Assert.Equal(new DateOnly(2027,11,25),Next(4,new(2027,1,1)));
        Assert.False(PersonalRecurrence.TryParse("FREQ=MONTHLY;BYSETPOS=-1",new(2026,1,30),out _));
        Assert.False(PersonalRecurrence.TryParse("FREQ=MONTHLY;BYDAY=1MO",new(2026,1,6),out _));
        Assert.False(PersonalRecurrence.TryParse("FREQ=DAILY;BYDAY=1MO",new(2026,1,5),out _));
        var store=new PersonalCalendar(Path.Combine(_root,"personal.json"),true);
        var saved=store.MergeIcs(preview,"");var full=Path.Combine(_root,"full.ics");
        store.WriteFullIcs(full,DateTime.UtcNow);
        Assert.Equal(saved.Snapshot.Events,PersonalIcsImport.Read(full,true,allowExtended:true).Events);
        using var doc=System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(Path.Combine(_root,"personal.json")));
        Assert.Equal(6,doc.RootElement.GetProperty("Version").GetInt32());
    }

    [Fact]
    public void YearDaysAndWeekNumbersHandleLeapAndWeekYearBoundaries()
    {
        var input=Calendar(
            Event("yearday","DTSTART;VALUE=DATE:20240229","RRULE:FREQ=YEARLY;BYYEARDAY=60,-1;COUNT=4\r\n"),
            Event("weekyear","DTSTART;VALUE=DATE:20241230","RRULE:FREQ=YEARLY;BYWEEKNO=1;BYDAY=MO;COUNT=3\r\n"),
            Event("lastweek","DTSTART;VALUE=DATE:20261228","RRULE:FREQ=YEARLY;BYWEEKNO=-1;BYDAY=MO;COUNT=2\r\n"));
        Assert.Empty(PersonalIcsImport.Parse(input,true).Events);
        var preview=PersonalIcsImport.Parse(input,true,allowExtended:true);
        Assert.Equal(0,preview.Skipped);Assert.Equal(3,preview.Events.Count);
        DateOnly? Next(int i,DateOnly date)=>preview.Events[i].Recurrence!.Next(preview.Events[i].Date,date);
        Assert.Equal(new DateOnly(2024,12,31),Next(0,new(2024,3,1)));
        Assert.Equal(new DateOnly(2025,3,1),Next(0,new(2025,1,1)));
        Assert.Equal(new DateOnly(2025,12,31),Next(0,new(2025,3,2)));
        Assert.Null(Next(0,new(2026,1,1)));
        Assert.Equal(new DateOnly(2025,12,29),Next(1,new(2025,1,1)));
        Assert.Equal(new DateOnly(2027,1,4),Next(1,new(2026,1,1)));
        Assert.Equal(new DateOnly(2027,12,27),Next(2,new(2027,1,1)));
        Assert.False(PersonalRecurrence.TryParse("FREQ=MONTHLY;BYYEARDAY=60",new(2024,2,29),out _));
        Assert.False(PersonalRecurrence.TryParse("FREQ=YEARLY;BYWEEKNO=1;BYDAY=1MO",new(2024,12,30),out _));
        var store=new PersonalCalendar(Path.Combine(_root,"personal.json"),true);
        var saved=store.MergeIcs(preview,"");var full=Path.Combine(_root,"full.ics");
        store.WriteFullIcs(full,DateTime.UtcNow);
        Assert.Equal(saved.Snapshot.Events,PersonalIcsImport.Read(full,true,allowExtended:true).Events);
        using var doc=System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(Path.Combine(_root,"personal.json")));
        Assert.Equal(7,doc.RootElement.GetProperty("Version").GetInt32());
    }

    [Fact]
    public void TimedUntilAndSameClockDateSetsPreserveExactTimestamps()
    {
        var input=Calendar(Event("timed","DTSTART:20260325T090000Z",
            "DTEND:20260325T103000Z\r\nRRULE:FREQ=DAILY;UNTIL=20260329T080000Z\r\nEXDATE:20260326T090000Z\r\nRDATE:20260401T090000Z\r\n"));
        Assert.Empty(PersonalIcsImport.Parse(input,true).Events);
        var e=Assert.Single(PersonalIcsImport.Parse(input,true,allowExtended:true).Events);
        Assert.Equal(new DateOnly(2026,3,28),e.Recurrence!.Until);
        Assert.Equal("20260329T080000Z",e.Recurrence.TimedUntil);
        Assert.Equal(new DateOnly(2026,3,27),e.Recurrence.Next(e.Date,new(2026,3,26)));
        Assert.Equal(new DateOnly(2026,4,1),e.Recurrence.Next(e.Date,new(2026,3,29)));
        Assert.Null(e.Recurrence.Next(e.Date,new(2026,4,2)));
        Assert.Empty(PersonalIcsImport.Parse(input.Replace("EXDATE:20260326T090000Z","EXDATE:20260326T100000Z"),true,allowExtended:true).Events);
        Assert.Empty(PersonalIcsImport.Parse(input.Replace("UNTIL=20260329T080000Z","UNTIL=20260329"),true,allowExtended:true).Events);
        Assert.Empty(PersonalIcsImport.Parse(input.Replace("UNTIL=20260329T080000Z","UNTIL=20260329T080000"),true,allowExtended:true).Events);
        var floating=Calendar(Event("floating","DTSTART:20260325T090000","RRULE:FREQ=DAILY;UNTIL=20260326T090000\r\n"));
        Assert.Equal(new DateOnly(2026,3,26),Assert.Single(PersonalIcsImport.Parse(floating,true,allowExtended:true).Events).Recurrence!.Until);
        var store=new PersonalCalendar(Path.Combine(_root,"personal.json"),true);
        var saved=store.MergeIcs(new PersonalIcsImport.Preview(new[]{e},0),"");
        var full=Path.Combine(_root,"full.ics");store.WriteFullIcs(full,DateTime.UtcNow);
        Assert.Contains("UNTIL=20260329T080000Z",File.ReadAllText(full));
        Assert.Contains("EXDATE:20260326T090000Z",File.ReadAllText(full));
        Assert.Equal(saved.Snapshot.Events,PersonalIcsImport.Read(full,true,allowExtended:true).Events);
        using var doc=System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(Path.Combine(_root,"personal.json")));
        Assert.Equal(8,doc.RootElement.GetProperty("Version").GetInt32());
    }

    [Fact]
    public void NotesAreOptInAndOneDayDurationIsEquivalent()
    {
        var input=Calendar(
            Event("a","DTSTART;VALUE=DATE:20260325","DURATION:P1D\r\nDESCRIPTION:line one\\nline two\\, private\r\n"),
            Event("b","DTSTART;VALUE=DATE:20260325","DURATION:P2D\r\n"),
            Event("c","DTSTART;VALUE=DATE:20260325","DURATION:PT24H\r\n"),
            Event("d","DTSTART;VALUE=DATE:20260325","DURATION:P1D\r\nDTEND;VALUE=DATE:20260326\r\n"));
        var normal=PersonalIcsImport.Parse(input);
        Assert.Equal(3,normal.Skipped);Assert.Equal("",Assert.Single(normal.Events).Notes);
        var detailed=PersonalIcsImport.Parse(input,false,true);
        Assert.Equal(3,detailed.Skipped);
        Assert.Equal("line one\nline two, private",Assert.Single(detailed.Events).Notes);
        Assert.Equal(Assert.Single(normal.Events).Id,Assert.Single(detailed.Events).Id);
        var tooLong=Calendar(Event("long","DTSTART;VALUE=DATE:20260325","DESCRIPTION:"+new string('x',PersonalCalendar.MaxNotes+1)+"\r\n"));
        Assert.Single(PersonalIcsImport.Parse(tooLong).Events);
        Assert.Empty(PersonalIcsImport.Parse(tooLong,false,true).Events);
    }
    [Fact]
    public void ExplicitOptInAcceptsOnlyEquivalentSimpleYearlyRecurrence()
    {
        var input=Calendar(
            Event("a","DTSTART;VALUE=DATE:20260325","RRULE:FREQ=YEARLY\r\n"),
            Event("b","DTSTART;VALUE=DATE:20260326","RRULE:INTERVAL=1;FREQ=YEARLY\r\n"),
            Event("c","DTSTART;VALUE=DATE:20240229","RRULE:FREQ=YEARLY\r\n"),
            Event("d","DTSTART;VALUE=DATE:20260325","RRULE:FREQ=YEARLY;COUNT=2\r\n"),
            Event("e","DTSTART;VALUE=DATE:20260325","RRULE:FREQ=YEARLY;INTERVAL=2\r\n"),
            Event("f","DTSTART;VALUE=DATE:20260325","RRULE:FREQ=YEARLY\r\nEXDATE;VALUE=DATE:20270325\r\n"),
            Event("g","DTSTART;VALUE=DATE:20260325","RRULE:FREQ=MONTHLY\r\n"));
        Assert.Empty(PersonalIcsImport.Parse(input).Events);
        var preview=PersonalIcsImport.Parse(input,true);
        Assert.Equal(5,preview.Skipped);
        Assert.Equal(2,preview.Events.Count);
        Assert.All(preview.Events,e=>Assert.True(e.Yearly));
        Assert.Equal(new DateOnly(2027,3,25),PersonalCalendar.Upcoming(preview.Events,new DateOnly(2027,1,1))[0].Date);
        var store=new PersonalCalendar(Path.Combine(_root,"personal.json"));
        var first=store.MergeIcs(preview,"");
        Assert.Equal(2,first.Added);
        var again=store.MergeIcs(preview,first.Snapshot.Revision);
        Assert.Equal(2,again.Identical);
        Assert.Equal(0,again.Added);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DetachedExceptionBlocksEntireSeriesRegardlessOfOrder(bool reverse)
    {
        var master=Event("series","DTSTART;VALUE=DATE:20260325","RRULE:FREQ=YEARLY\r\n");
        var exception=Event("series","DTSTART;VALUE=DATE:20270326","RECURRENCE-ID;VALUE=DATE:20270325\r\n");
        var independent=Event("independent","DTSTART;VALUE=DATE:20260327");
        var preview=PersonalIcsImport.Parse(reverse?Calendar(exception,master,independent):Calendar(master,exception,independent),true);
        Assert.Equal(2,preview.Skipped);
        Assert.Equal(new DateOnly(2026,3,27),Assert.Single(preview.Events).Date);
    }

    [Fact]
    public void CancelledComponentBlocksSharedUidAndDuplicateLocalIdentityIsRejected()
    {
        var input=Calendar(Event("same","DTSTART;VALUE=DATE:20260325"),Event("same","DTSTART;VALUE=DATE:20260325","STATUS:CANCELLED\r\n"));
        var result=PersonalIcsImport.Parse(input);
        Assert.Empty(result.Events);Assert.Equal(2,result.Skipped);
        var id=Guid.NewGuid().ToString("N");
        Assert.Throws<InvalidDataException>(()=>PersonalIcsImport.Parse(Calendar(
            Event(id+"-20260325@chronikologio.local","DTSTART;VALUE=DATE:20260325"),
            Event(id+"-20270325@chronikologio.local","DTSTART;VALUE=DATE:20270325"))));
    }

    [Fact]
    public void OwnExportRoundTripsWithoutDuplicatingOrReplacingExistingEntry()
    {
        var store=new PersonalCalendar(Path.Combine(_root,"personal.json"));
        var original=new PersonalEvent(Guid.NewGuid(),new(2026,3,25),"Επέτειος",PersonalEventKind.Anniversary,true,"secret");
        var snapshot=store.Save("",new[]{original});
        var ics=PersonalCalendar.ExportIcs(new[]{new PersonalOccurrence(original,original.Date)},DateTime.UtcNow);
        var preview=PersonalIcsImport.Parse(ics);
        Assert.Equal(original.Id,Assert.Single(preview.Events).Id);
        var merged=store.MergeIcs(preview,snapshot.Revision);
        Assert.Equal(0,merged.Added);
        Assert.Equal(1,merged.Conflicts);
        Assert.Equal(original,Assert.Single(merged.Snapshot.Events));
        var external=PersonalIcsImport.Parse(Calendar(Event("external","DTSTART;VALUE=DATE:20260326")));
        var added=store.MergeIcs(external,snapshot.Revision);
        Assert.Equal(1,added.Added);
        var again=store.MergeIcs(external,added.Snapshot.Revision);
        Assert.Equal(1,again.Identical);
        Assert.Equal(0,again.Added);
    }

    [Fact]
    public void InspectAndSelectImportNeverReplaceLocalData()
    {
        var store=new PersonalCalendar(Path.Combine(_root,"personal.json"));
        var a=new PersonalEvent(Guid.NewGuid(),new(2026,1,1),"Existing",PersonalEventKind.Other,false);
        var b=a with {Id=Guid.NewGuid(),Title="New"};
        var c=b with {Id=Guid.NewGuid(),Title="Unselected"};
        var d=a with {Id=Guid.NewGuid(),Title="Identical"};
        var snapshot=store.Save("",new[]{a,d});
        var preview=new PersonalIcsImport.Preview(new[]{a with {Title="Conflict"},b,c,d},0);
        var inspected=PersonalCalendar.InspectIcs(preview,snapshot);
        Assert.Equal(new[]{PersonalCalendar.ImportDisposition.Conflict,PersonalCalendar.ImportDisposition.New,PersonalCalendar.ImportDisposition.New,PersonalCalendar.ImportDisposition.Identical},inspected.Select(x=>x.Disposition));
        Assert.Equal(snapshot.Revision,store.Load().Revision);
        Assert.Throws<InvalidDataException>(()=>store.MergeIcs(preview,snapshot.Revision,new[]{Guid.NewGuid()}));
        var merged=store.MergeIcs(preview,snapshot.Revision,new[]{a.Id,b.Id,d.Id});
        Assert.Equal(1,merged.Added);Assert.Equal(1,merged.Conflicts);Assert.Equal(1,merged.Identical);
        Assert.Contains(a,merged.Snapshot.Events);Assert.Contains(b,merged.Snapshot.Events);Assert.DoesNotContain(c,merged.Snapshot.Events);
        Assert.Throws<InvalidOperationException>(()=>store.MergeIcs(preview,snapshot.Revision,new[]{c.Id}));
    }

    [Fact]
    public void FullExportRetainsNativeKindButExternalExtensionIsNotTrusted()
    {
        var store=new PersonalCalendar(Path.Combine(_root,"personal.json"));
        var a=new PersonalEvent(Guid.NewGuid(),new(2026,3,25),"Birthday",PersonalEventKind.Birthday,true);
        store.Save("",new[]{a});
        var path=Path.Combine(_root,"full.ics");
        store.WriteFullIcs(path,DateTime.UtcNow);
        Assert.Equal(a,Assert.Single(PersonalIcsImport.Read(path,true).Events));
        var input=Calendar(Event("external","DTSTART;VALUE=DATE:20260325","X-CHRONIKOLOGIO-KIND:Birthday\r\n"));
        Assert.Equal(PersonalEventKind.Other,Assert.Single(PersonalIcsImport.Parse(input).Events).Kind);
        Assert.Empty(PersonalIcsImport.Parse(File.ReadAllText(path).Replace("X-CHRONIKOLOGIO-KIND:Birthday","X-CHRONIKOLOGIO-KIND:999"),true).Events);
    }

    [Fact]
    public void RejectsMalformedStructureAndDuplicateUidAndUnfoldsText()
    {
        var e=Event("a","DTSTART;VALUE=DATE:20260228",title:"Long\r\n continuation");
        Assert.Equal("Longcontinuation",Assert.Single(PersonalIcsImport.Parse(Calendar(e)).Events).Title);
        Assert.Throws<InvalidDataException>(()=>PersonalIcsImport.Parse(Calendar(e,e)));
        Assert.Throws<InvalidDataException>(()=>PersonalIcsImport.Parse(Calendar(e).Replace("VERSION:2.0","VERSION:2.0\r\nMETHOD:CANCEL")));
        Assert.Equal(1,PersonalIcsImport.Parse(Calendar(Event("b","DTSTART;VALUE=DATE:20260228","STATUS:CANCELLED\r\n"))).Skipped);
        Assert.Single(PersonalIcsImport.Parse(Calendar(Event("b","DTSTART;VALUE=DATE:20260228","STATUS:CONFIRMED\r\n"))).Events);
        Assert.Throws<InvalidDataException>(()=>PersonalIcsImport.Parse("BEGIN:VCALENDAR\r\nBEGIN:VEVENT\r\nEND:VCALENDAR"));
        Assert.Throws<InvalidDataException>(()=>PersonalIcsImport.Parse(Calendar(Event("a","DTSTART;VALUE=DATE:20260228",title:new string('x',9000)))));
    }
}
