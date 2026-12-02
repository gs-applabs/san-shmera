using System.Diagnostics;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Chronikologio.Core;
using Chronikologio.Ics;

internal static class Program
{
    private static readonly DateOnly Day=new(2026,3,25);
    private static readonly Guid EventId=Guid.Parse("87b8c662-890b-4000-944f-b8efbc405a01");
    private static readonly string[] Stages={"replacement-journal","replacement-new","replacement-old-removed",
        "combined-journal","combined-calendar","combined-original"};
    private const string Source="BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//Synthetic crash smoke//EN\r\nBEGIN:VEVENT\r\nUID:crash-fixture\r\nDTSTAMP:20260101T000000Z\r\nDTSTART:20260325T090000Z\r\nSUMMARY:Original\r\nEND:VEVENT\r\nEND:VCALENDAR\r\n";
    private static void Require(bool condition,string error)
    {if(!condition)throw new InvalidOperationException(error);}
    private static PersonalCalendar Calendar(string dir)=>new(Path.Combine(dir,"personal.json"),true);
    private static string ArchivePath(string dir)=>Path.Combine(dir,"archive");
    private static string Fixture(string dir)
    {
        var path=Path.Combine(dir,"source.ics");
        File.WriteAllText(path,Source,new UTF8Encoding(false));return path;
    }
    private static void Child(string dir,string stage)
    {
        var archive=new IcsArchive(ArchivePath(dir),name=>{
            if(name!=stage)return;
            using(var signal=new FileStream(Path.Combine(dir,"ready"),FileMode.CreateNew,FileAccess.Write,FileShare.Read))
            {signal.Write(Encoding.UTF8.GetBytes(name));signal.Flush(true);}
            // The parent forcibly terminates this process. No finally/dispose runs.
            Thread.Sleep(Timeout.Infinite);
        });
        if(stage.StartsWith("replacement",StringComparison.Ordinal))
        {
            var id=archive.List().Single().Id;
            archive.Replace(id,Source.Replace("SUMMARY:Original","SUMMARY:Edited"),Day,Day);
        }
        else
        {
            var calendar=Calendar(dir);
            archive.MergeCombinedBackup(calendar,Path.Combine(dir,"bundle.json"),calendar.Load().Revision);
        }
        throw new InvalidOperationException("Expected durable stage was not reached.");
    }
    private static void KillAt(string dir,string stage)
    {
        var start=new ProcessStartInfo("dotnet"){UseShellExecute=false};
        start.ArgumentList.Add(Assembly.GetExecutingAssembly().Location);
        start.ArgumentList.Add("--child");start.ArgumentList.Add(dir);start.ArgumentList.Add(stage);
        using var child=Process.Start(start)??throw new InvalidOperationException("Child not started.");
        try
        {
            var sw=Stopwatch.StartNew();
            var marker=Path.Combine(dir,"ready");
            bool ready=false;
            while(sw.Elapsed<TimeSpan.FromSeconds(45))
            {
                if(child.HasExited)throw new InvalidOperationException("Child exited before stage "+stage+": "+child.ExitCode);
                if(File.Exists(marker))
                {
                    try{ready=File.ReadAllText(marker)==stage;}catch(IOException){}
                    if(ready)break;
                }
                Thread.Sleep(25);
            }
            Require(ready,"Stage timeout: "+stage);
            child.Kill(entireProcessTree:true);
            Require(child.WaitForExit(10000),"Child did not exit.");
            Require(child.ExitCode!=0,"Child was not forcibly interrupted.");
        }
        finally{if(!child.HasExited){child.Kill(entireProcessTree:true);child.WaitForExit(10000);}}
    }
    private static void Case(string dir,string stage)
    {
        Directory.CreateDirectory(dir);
        var archive=new IcsArchive(ArchivePath(dir));
        var input=Fixture(dir);
        if(stage.StartsWith("replacement",StringComparison.Ordinal))
        {
            var original=archive.Import(input,Day,Day);
            KillAt(dir,stage);
            var reopened=new IcsArchive(ArchivePath(dir));
            var edited=reopened.List().Single();
            Require(edited.Id!=original.Id,"Replacement identity unchanged.");
            Require(reopened.ReadForEdit(edited.Id)==Source.Replace("SUMMARY:Original","SUMMARY:Edited"),"Replacement bytes differ.");
            Require(!File.Exists(Path.Combine(ArchivePath(dir),"replacement.pending.json")),"Replacement journal survived recovery.");
            Require(reopened.List().Single()==edited,"Recovery is not idempotent.");
        }
        else
        {
            var original=new IcsArchive(Path.Combine(dir,"source-archive"));
            var entry=original.Import(input,Day,Day);
            var sourceCalendar=new PersonalCalendar(Path.Combine(dir,"source-calendar.json"),true);
            var person=new PersonalEvent(EventId,Day,"Imported",PersonalEventKind.Other,false);
            sourceCalendar.Save("",new[]{person});
            var bundle=Path.Combine(dir,"bundle.json");
            original.WriteCombinedBackup(sourceCalendar,bundle);
            KillAt(dir,stage);
            File.Delete(bundle);
            var reopened=new IcsArchive(ArchivePath(dir));
            Require(reopened.HasPendingCombinedBackup,"Recovery journal missing.");
            var calendar=Calendar(dir);
            var snapshot=calendar.Load();
            // A local edit after the crash must win over the imported value.
            var local=person with{Title="Local wins"};
            snapshot=calendar.Save(snapshot.Revision,new[]{local});
            reopened.ResumeCombinedBackup(calendar,snapshot.Revision);
            Require(calendar.Load().Events.Single()==local,"Local change overwritten.");
            Require(reopened.List().Single()==entry,"Original missing or duplicated.");
            Require(reopened.ReadForEdit(entry.Id)==Source,"Original bytes changed.");
            Require(!reopened.HasPendingCombinedBackup,"Combined journal survived recovery.");
            Require(!File.Exists(Path.Combine(ArchivePath(dir),"combined-calendar.scratch")),"Private scratch survived successful recovery.");
        }
    }
    public static int Main(string[] args)
    {
        if(args.Length==3&&args[0]=="--child"){Child(args[1],args[2]);return 1;}
        if(args.Length!=1)throw new ArgumentException("Supply result JSON path.");
        var root=Path.Combine(Path.GetTempPath(),"chron-crash-smoke-"+Guid.NewGuid().ToString("N"));
        var results=new List<object>();
        try
        {
            foreach(var stage in Stages)
            {
                Case(Path.Combine(root,stage),stage);
                results.Add(new{stage,passed=true});
                Console.WriteLine("PASS "+stage);
            }
            File.WriteAllText(args[0],JsonSerializer.Serialize(new{passed=results.Count,failed=0,mode="forced-process-termination",cases=results}));
            return 0;
        }
        finally{if(Directory.Exists(root))Directory.Delete(root,true);}
    }
}
