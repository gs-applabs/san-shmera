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
    public void CombinedBackupPreservesOriginalsAndMergesWithoutOverwrite()
    {
        var path=Source();var date=new DateOnly(2026,3,25);
        var archive=new IcsArchive(Path.Combine(_root,"a"));
        var entry=archive.Import(path,date,date);
        var store=new PersonalCalendar(Path.Combine(_root,"first.json"),true);
        var fixture=new PersonalEvent(Guid.NewGuid(),date,"Personal fixture",PersonalEventKind.Other,false,"Private");
        store.Save("",new[]{fixture});
        var backup=Path.Combine(_root,"combined.json");archive.WriteCombinedBackup(store,backup);
        Assert.Throws<IOException>(()=>archive.WriteCombinedBackup(store,backup));
        var target=new IcsArchive(Path.Combine(_root,"b"));var calendar=new PersonalCalendar(Path.Combine(_root,"second.json"),true);
        var local=fixture with {Title="Local wins"};
        var initial=calendar.Save("",new[]{local});
        Assert.Throws<InvalidOperationException>(()=>target.MergeCombinedBackup(calendar,backup,""));
        Assert.Empty(target.List());
        var result=target.MergeCombinedBackup(calendar,backup,initial.Revision);
        Assert.Equal(1,result.OriginalsAdded);Assert.Equal(1,result.Calendar.Conflicts);
        Assert.Equal(local,Assert.Single(calendar.Load().Events));
        Assert.Equal(entry,Assert.Single(target.List()));
        var copy=Path.Combine(_root,"copy.ics");target.ExportOriginal(entry.Id,copy);
        Assert.Equal(File.ReadAllBytes(path),File.ReadAllBytes(copy));
        var repeat=target.MergeCombinedBackup(calendar,backup,calendar.Load().Revision);
        Assert.Equal(0,repeat.OriginalsAdded);Assert.Equal(1,repeat.OriginalsIdentical);
        var empty=new PersonalCalendar(Path.Combine(_root,"third.json"),true);
        var restore=new IcsArchive(Path.Combine(_root,"c"));
        Assert.Equal(1,restore.MergeCombinedBackup(empty,backup,"").Calendar.Added);
        Assert.Equal(fixture,Assert.Single(empty.Load().Events));
    }
    [Fact]
    public void ArchiveReminderOptInDeduplicatesImportedEventsAndReportsTampering()
    {
        var date=new DateOnly(2026,3,25);
        var dir=Path.Combine(_root,"archive");var archive=new IcsArchive(dir);
        var entry=archive.Import(Source(),date,date);
        var empty=Array.Empty<PersonalEvent>();
        Assert.Equal(0,archive.CountDue(empty,date,0,false).Today);
        Assert.Equal(2,archive.CountDue(empty,date,0,true).Today);
        var imported=archive.Preview(entry.Id,date,date).Events;
        Assert.Equal(2,archive.CountDue(imported,date,0,true).Today);
        Assert.Equal(4,archive.CountDue(imported,date,1,true).Total);
        File.AppendAllText(Path.Combine(dir,entry.Id+".ics"),"tampered");
        var partial=archive.CountDue(imported,date,0,true);
        Assert.Equal(2,partial.Today);Assert.Equal(1,partial.Unavailable);
    }
    [Fact]
    public void EditingRequiresValidationAndPreservesOriginalOnFailure()
    {
        var path=Source();var date=new DateOnly(2026,3,25);
        var archive=new IcsArchive(Path.Combine(_root,"archive"));
        var entry=archive.Import(path,date,date);
        var original=archive.ReadForEdit(entry.Id);
        Assert.Equal(entry,archive.Replace(entry.Id,original,date,date));
        Assert.Throws<InvalidDataException>(()=>archive.Replace(entry.Id,"invalid ICS",date,date));
        Assert.Equal(original,archive.ReadForEdit(entry.Id));
        var updated=archive.Replace(entry.Id,original.Replace("Archived fixture","Edited fixture").Replace("BYHOUR=9,15","BYHOUR=9,12,15"),date,date);
        Assert.NotEqual(entry.Id,updated.Id);Assert.Equal(updated,Assert.Single(archive.List()));
        var preview=archive.Preview(updated.Id,date,date);
        Assert.Equal(3,preview.Events.Count);
        Assert.All(preview.Events,e=>Assert.Equal("Edited fixture",e.Title));
        Assert.ThrowsAny<IOException>(()=>archive.Replace(entry.Id,original,date,date));
        Assert.Equal(updated,Assert.Single(archive.List()));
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

    [Theory]
    [InlineData(false,false)]
    [InlineData(true,false)]
    [InlineData(true,true)]
    public void InterruptedReplacementRecoversAtEveryDurableStage(bool newWritten,bool oldRemoved)
    {
        var dir=Path.Combine(_root,"archive");var archive=new IcsArchive(dir);var day=new DateOnly(2026,3,25);
        var entry=archive.Import(Source(),day,day);
        var updated=System.Text.Encoding.UTF8.GetBytes(archive.ReadForEdit(entry.Id).Replace("Archived fixture","Recovered fixture"));
        var id=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(updated)).ToLowerInvariant();
        var pending=Path.Combine(dir,"replacement.pending.json");
        File.WriteAllBytes(pending,System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new{OldId=entry.Id,NewId=id,Bytes=updated}));
        if(newWritten)File.WriteAllBytes(Path.Combine(dir,id+".ics"),updated);
        if(oldRemoved)File.Delete(Path.Combine(dir,entry.Id+".ics"));
        var reopened=new IcsArchive(dir);
        Assert.Equal(id,Assert.Single(reopened.List()).Id);
        Assert.False(File.Exists(pending));
        Assert.False(File.Exists(Path.Combine(dir,entry.Id+".ics")));
        Assert.All(reopened.Preview(id,day,day).Events,e=>Assert.Equal("Recovered fixture",e.Title));
    }
    [Fact]
    public void CorruptReplacementJournalPreservesOriginal()
    {
        var dir=Path.Combine(_root,"archive");var archive=new IcsArchive(dir);var day=new DateOnly(2026,3,25);
        var entry=archive.Import(Source(),day,day);
        File.WriteAllText(Path.Combine(dir,"replacement.pending.json"),"{}");
        Assert.Throws<InvalidDataException>(()=>archive.List());
        Assert.True(File.Exists(Path.Combine(dir,entry.Id+".ics")));
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InterruptedCombinedBackupResumesWithoutOverwriting(bool archiveAlreadyWritten)
    {
        var day=new DateOnly(2026,3,25);var path=Source();
        var sourceArchive=new IcsArchive(Path.Combine(_root,"source"));
        var entry=sourceArchive.Import(path,day,day);
        var sourceCalendar=new PersonalCalendar(Path.Combine(_root,"source.json"),true);
        var fixture=new PersonalEvent(Guid.NewGuid(),day,"Original",PersonalEventKind.Other,false);
        sourceCalendar.Save("",new[]{fixture});
        var backup=Path.Combine(_root,"full.json");sourceArchive.WriteCombinedBackup(sourceCalendar,backup);
        var dir=Path.Combine(_root,"target");Directory.CreateDirectory(dir);
        var localCalendar=new PersonalCalendar(Path.Combine(_root,"target.json"),true);
        var local=fixture with {Title="Local edit"};
        var revision=localCalendar.Save("",new[]{local}).Revision;
        File.Copy(backup,Path.Combine(dir,"combined.pending.json"));
        if(archiveAlreadyWritten)File.Copy(path,Path.Combine(dir,entry.Id+".ics"));
        File.Delete(backup);
        var reopened=new IcsArchive(dir);
        Assert.True(reopened.HasPendingCombinedBackup);
        Assert.Throws<InvalidOperationException>(()=>reopened.List());
        Assert.Throws<InvalidOperationException>(()=>reopened.ResumeCombinedBackup(localCalendar,"stale"));
        var result=reopened.ResumeCombinedBackup(localCalendar,revision);
        Assert.Equal(archiveAlreadyWritten?0:1,result.OriginalsAdded);
        Assert.Equal(local,Assert.Single(localCalendar.Load().Events));
        Assert.Equal(entry,Assert.Single(reopened.List()));
        Assert.False(reopened.HasPendingCombinedBackup);
    }
    [Fact]
    public void ArchiveRejectsLinkedAncestorBeforeCreatingPrivateDirectory()
    {
        var actual=Path.Combine(_root,"actual");
        var link=Path.Combine(_root,"alias");
        Directory.CreateDirectory(actual);
        try
        {
            if(OperatingSystem.IsWindows())
            {
                var start=new System.Diagnostics.ProcessStartInfo("cmd.exe"){UseShellExecute=false,CreateNoWindow=true};
                start.ArgumentList.Add("/d");start.ArgumentList.Add("/c");start.ArgumentList.Add("mklink");
                start.ArgumentList.Add("/J");start.ArgumentList.Add(link);start.ArgumentList.Add(actual);
                using var process=System.Diagnostics.Process.Start(start)!;
                Assert.True(process.WaitForExit(10000));Assert.Equal(0,process.ExitCode);
            }
            else Directory.CreateSymbolicLink(link,actual);
            var archive=new IcsArchive(Path.Combine(link,"private"));
            var date=new DateOnly(2026,3,25);
            Assert.Throws<InvalidDataException>(()=>archive.Import(Source(),date,date));
            Assert.False(Directory.Exists(Path.Combine(actual,"private")));
        }
        finally{if(Directory.Exists(link))Directory.Delete(link);}
    }
}
