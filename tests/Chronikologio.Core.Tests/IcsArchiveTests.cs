using Chronikologio.Ics;
using Chronikologio.Core;
using Xunit;
namespace Chronikologio.Core.Tests;
public sealed class IcsArchiveTests:IDisposable
{
    private readonly string _root=Path.Combine(Path.GetTempPath(),"chron-ics-archive-"+Guid.NewGuid().ToString("N"));
    public IcsArchiveTests()=>Directory.CreateDirectory(_root);
    public void Dispose()=>Directory.Delete(_root,true);
    private string Source()
    {
        var path=Path.Combine(_root,"input.ics");
        File.WriteAllText(path,"BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//Synthetic//EN\r\nBEGIN:VEVENT\r\nUID:archive-fixture\r\nDTSTAMP:20260101T000000Z\r\nDTSTART:20260325T090000Z\r\nRRULE:FREQ=DAILY;BYHOUR=9,15\r\nSUMMARY:Archived fixture\r\nDESCRIPTION:Private fixture\r\nEND:VEVENT\r\nEND:VCALENDAR\r\n");
        return path;
    }
    [Fact]
    public void ExactOriginalSurvivesRestartAndDifferentWindows()
    {
        var path=Source();var bytes=File.ReadAllBytes(path);
        var directory=Path.Combine(_root,"archive");var archive=new IcsArchive(directory);
        var from=new DateOnly(2026,3,25);
        var entry=archive.Import(path,from,from);
        Assert.Equal(entry,archive.Import(path,from,from));
        Assert.Single(archive.List());
        File.Delete(path);
        var reopened=new IcsArchive(directory);
        Assert.Equal(entry,Assert.Single(reopened.List()));
        var first=reopened.Preview(entry.Id,from,from);
        var later=reopened.Preview(entry.Id,from.AddDays(10),from.AddDays(10),true);
        Assert.Equal(2,first.Events.Count);Assert.Equal(2,later.Events.Count);
        Assert.All(first.Events,e=>Assert.Empty(e.Notes));Assert.All(later.Events,e=>Assert.Equal("Private fixture",e.Notes));
        Assert.All(later.Events,e=>Assert.Equal(from.AddDays(10),e.Date));
        var exported=Path.Combine(_root,"export.ics");reopened.ExportOriginal(entry.Id,exported);
        Assert.Equal(bytes,File.ReadAllBytes(exported));
        Assert.Throws<IOException>(()=>reopened.ExportOriginal(entry.Id,exported));
        reopened.Remove(entry.Id);Assert.Empty(reopened.List());Assert.Equal(bytes,File.ReadAllBytes(exported));
    }
    [Fact]
    public void RejectsTamperingTraversalAndInvalidInput()
    {
        var path=Source();var directory=Path.Combine(_root,"archive");var archive=new IcsArchive(directory);
        var day=new DateOnly(2026,3,25);
        var entry=archive.Import(path,day,day);
        Assert.Throws<ArgumentException>(()=>archive.Preview("../outside",day,day));
        File.AppendAllText(Path.Combine(directory,entry.Id+".ics"),"tampered");
        Assert.Throws<InvalidDataException>(()=>archive.Preview(entry.Id,day,day));
        Assert.Throws<InvalidDataException>(()=>archive.List());
        Assert.Throws<InvalidDataException>(()=>archive.Remove(entry.Id));
        File.WriteAllText(path,"not a calendar");
        var fresh=new IcsArchive(Path.Combine(_root,"fresh"));
        Assert.Throws<InvalidDataException>(()=>fresh.Import(path,day,day));
        Assert.Empty(fresh.List());
    }
}
