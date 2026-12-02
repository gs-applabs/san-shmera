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
}
