using Chronikologio.Ics;
using Xunit;
namespace Chronikologio.Core.Tests;
public sealed class IcsExceptionEditorTests
{
    private const string Source="BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//Synthetic//EN\r\nBEGIN:VEVENT\r\nUID:one\r\nDTSTAMP:20260101T000000Z\r\nDTSTART:20260325T090000Z\r\nSUMMARY:Master\r\nRRULE:FREQ=DAILY;COUNT=3\r\nEND:VEVENT\r\nBEGIN:VEVENT\r\nUID:one\r\nDTSTAMP:20260101T000000Z\r\nRECURRENCE-ID:20260326T090000Z\r\nDTSTART:20260326T100000Z\r\nDTEND:20260326T110000Z\r\nSUMMARY:Moved\r\nDESCRIPTION:keep\r\nEND:VEVENT\r\nEND:VCALENDAR\r\n";
    private static DateOnly Day=>new(2026,3,25);
    [Fact]
    public void EditsOnlyExistingDetachedEndpointsAndKeepsIdentity()
    {
        var t=Assert.Single(IcsRuleEditor.FindExceptions(Source));
        Assert.Equal(Source,IcsRuleEditor.ReplaceException(Source,t,t.Start,t.End,t.Status));
        var changed=IcsRuleEditor.ReplaceException(Source,t,"20260326T120000Z","20260326T130000Z","");
        Assert.Equal(Source.Replace("20260326T100000Z","20260326T120000Z").Replace("20260326T110000Z","20260326T130000Z"),changed);
        var original=AdvancedIcsImport.Parse(Source,Day,Day.AddDays(2)).Events;
        var rows=AdvancedIcsImport.Parse(changed,Day,Day.AddDays(2)).Events;
        Assert.Equal(original.Select(e=>e.Id),rows.Select(e=>e.Id));
        Assert.Equal(new TimeOnly(12,0),rows[1].Span!.StartTime);
        Assert.Throws<InvalidOperationException>(()=>IcsRuleEditor.ReplaceException(changed,t,t.Start,t.End,"CANCELLED"));
    }
    [Fact]
    public void CancelsAndRestoresWithoutRemovingOtherProperties()
    {
        var t=Assert.Single(IcsRuleEditor.FindExceptions(Source));
        var cancelled=IcsRuleEditor.ReplaceException(Source,t,t.Start,t.End,"CANCELLED");
        Assert.Equal(2,AdvancedIcsImport.Parse(cancelled,Day,Day.AddDays(2)).Events.Count);
        var updated=Assert.Single(IcsRuleEditor.FindExceptions(cancelled));
        Assert.Equal(Source,IcsRuleEditor.ReplaceException(cancelled,updated,updated.Start,updated.End,""));
    }
    [Theory]
    [InlineData("20260326T100000")]
    [InlineData("20260230T100000Z")]
    [InlineData("20260326T100000Z\r\nSTATUS:CANCELLED")]
    public void RejectsTimestampKindChangeAndInjection(string start)
    {
        var t=Assert.Single(IcsRuleEditor.FindExceptions(Source));
        Assert.Throws<InvalidDataException>(()=>IcsRuleEditor.ReplaceException(Source,t,start,t.End,""));
    }
    [Fact]
    public void DoesNotAddMissingEndProperty()
    {
        var text=Source.Replace("DTEND:20260326T110000Z\r\n","");
        var t=Assert.Single(IcsRuleEditor.FindExceptions(text));
        Assert.False(t.HasEnd);
        Assert.Throws<InvalidDataException>(()=>IcsRuleEditor.ReplaceException(text,t,t.Start,"20260326T110000Z",""));
    }

    private static readonly DateTime Now=new(2026,1,1,0,0,0,DateTimeKind.Utc);
    private static string MasterOnly=>Source[..Source.IndexOf("BEGIN:VEVENT\r\nUID:one\r\nDTSTAMP:20260101T000000Z\r\nRECURRENCE-ID",StringComparison.Ordinal)]+"END:VCALENDAR\r\n";
    [Fact]
    public void AddsPointExceptionAndRetainsOtherBytesAndIds()
    {
        var master=Assert.Single(IcsRuleEditor.FindExceptionMasters(MasterOnly));
        var candidate=IcsRuleEditor.AddException(MasterOnly,master,"20260326T090000Z","20260326T120000Z","","",false,Now,Day,Day.AddDays(2));
        var target=Assert.Single(IcsRuleEditor.FindExceptions(candidate));
        Assert.Equal("RECURRENCE-ID:20260326T090000Z",target.RecurrenceId);
        var original=AdvancedIcsImport.Parse(MasterOnly,Day,Day.AddDays(2)).Events;
        var rows=AdvancedIcsImport.Parse(candidate,Day,Day.AddDays(2)).Events;
        Assert.Equal(original.Select(e=>e.Id),rows.Select(e=>e.Id));
        Assert.Equal(new TimeOnly(12,0),rows[1].Span!.StartTime);
        Assert.StartsWith(MasterOnly[..^"END:VCALENDAR\r\n".Length],candidate);
        Assert.Throws<InvalidOperationException>(()=>IcsRuleEditor.AddException(candidate,master,"20260327T090000Z","20260327T120000Z","","",false,Now,Day,Day.AddDays(2)));
    }
    [Theory]
    [InlineData(false,2)]
    [InlineData(true,1)]
    public void CreatesPointOrFutureCancellation(bool future,int remaining)
    {
        var master=Assert.Single(IcsRuleEditor.FindExceptionMasters(MasterOnly));
        var candidate=IcsRuleEditor.AddException(MasterOnly,master,"20260326T090000Z","20260326T090000Z","","CANCELLED",future,Now,Day,Day.AddDays(2));
        Assert.Equal(remaining,AdvancedIcsImport.Parse(candidate,Day,Day.AddDays(2)).Events.Count);
    }
    [Theory]
    [InlineData("20260330T090000Z")]
    [InlineData("20260326T090000")]
    [InlineData("20260326T090000Z\r\nSTATUS:CANCELLED")]
    public void RejectsUnknownIdentityAndInvalidTimestamp(string rid)
    {
        var master=Assert.Single(IcsRuleEditor.FindExceptionMasters(MasterOnly));
        Assert.Throws<InvalidDataException>(()=>IcsRuleEditor.AddException(MasterOnly,master,rid,"20260326T120000Z","","",false,Now,Day,Day.AddDays(2)));
    }
    [Fact]
    public void CreatesAllDayExceptionWithInheritedDateKind()
    {
        var source=MasterOnly.Replace("DTSTART:20260325T090000Z","DTSTART;VALUE=DATE:20260325");
        var master=Assert.Single(IcsRuleEditor.FindExceptionMasters(source));
        var candidate=IcsRuleEditor.AddException(source,master,"20260326","20260329","","",false,Now,Day,Day.AddDays(5));
        Assert.Contains("RECURRENCE-ID;VALUE=DATE:20260326",candidate);
        Assert.Contains(AdvancedIcsImport.Parse(candidate,Day,Day.AddDays(5)).Events,e=>e.Date==Day.AddDays(4));
    }
    [Fact]
    public void RejectsDuplicateExceptionIdentity()
    {
        var master=Assert.Single(IcsRuleEditor.FindExceptionMasters(Source));
        Assert.Throws<InvalidDataException>(()=>IcsRuleEditor.AddException(Source,master,"20260326T090000Z","20260326T120000Z","","",false,Now,Day,Day.AddDays(2)));
    }
}
