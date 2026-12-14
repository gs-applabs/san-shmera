using Chronikologio.Ics;
using Xunit;
namespace Chronikologio.Core.Tests;
public sealed class IcsRuleEditorTests
{
    private const string Source="BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//Synthetic//EN\r\nBEGIN:VEVENT\r\nUID:one\r\nDTSTAMP:20260101T000000Z\r\nDTSTART:20260325T090000Z\r\nSUMMARY:First\r\nRRULE:FREQ=DAILY;\r\n COUNT=3\r\nDESCRIPTION:Keep me\r\nEND:VEVENT\r\nBEGIN:VEVENT\r\nUID:two\r\nDTSTAMP:20260101T000000Z\r\nDTSTART:20260325T110000Z\r\nSUMMARY:Second\r\nEND:VEVENT\r\nEND:VCALENDAR\r\n";
    [Fact]
    public void EditsOnlySelectedRuleAndPreservesUnrelatedSource()
    {
        var targets=IcsRuleEditor.Find(Source);
        Assert.Equal(2,targets.Count);
        Assert.Equal("FREQ=DAILY;COUNT=3",targets[0].Rule);
        Assert.Equal(Source,IcsRuleEditor.Replace(Source,targets[0],IcsRuleEditor.ReadFields(targets[0].Rule)));
        var fields=new Dictionary<string,string>{{"FREQ","HOURLY"},{"COUNT","4"}};
        var changed=IcsRuleEditor.Replace(Source,targets[0],fields);
        Assert.Equal(Source.Replace("RRULE:FREQ=DAILY;\r\n COUNT=3\r\n","RRULE:FREQ=HOURLY;COUNT=4\r\n"),changed);
        var date=new DateOnly(2026,3,25);
        Assert.Equal(5,AdvancedIcsImport.Parse(changed,date,date).Events.Count);
        Assert.Throws<InvalidOperationException>(()=>IcsRuleEditor.Replace(changed,targets[0],fields));
        var added=IcsRuleEditor.Replace(Source,targets[1],fields);
        Assert.Contains("SUMMARY:Second\r\nRRULE:FREQ=HOURLY;COUNT=4\r\nEND:VEVENT",added);
        Assert.Equal(Source.Replace("RRULE:FREQ=DAILY;\r\n COUNT=3\r\n",""),IcsRuleEditor.Replace(Source,targets[0],new Dictionary<string,string>()));
    }
    [Fact]
    public void ValidatesFieldsAndExcludesDetachedComponents()
    {
        var fields=new Dictionary<string,string>{{"FREQ","MONTHLY"},{"BYDAY","-1MO"},{"BYMONTHDAY","0"}};
        Assert.Throws<InvalidDataException>(()=>IcsRuleEditor.Compose(fields));
        fields.Remove("BYMONTHDAY");fields["COUNT"]="3";fields["UNTIL"]="20261231";
        Assert.Throws<InvalidDataException>(()=>IcsRuleEditor.Compose(fields));
        fields.Remove("UNTIL");Assert.Equal("FREQ=MONTHLY;COUNT=3;BYDAY=-1MO",IcsRuleEditor.Compose(fields));
        var detached=Source.Replace("UID:two\r\n","UID:one\r\nRECURRENCE-ID:20260326T090000Z\r\n");
        Assert.Single(IcsRuleEditor.Find(detached));
    }
}
