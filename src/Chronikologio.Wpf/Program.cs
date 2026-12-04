using System.IO;
using System.Windows;
using Chronikologio.Core;

namespace Chronikologio.Wpf;

internal static class Program
{
    internal static bool TryResolveLaunch(string[] args,string baseDir,out string root,out bool smoke,out string? entry)
    {
        root=Path.Combine(baseDir,"data");smoke=false;entry=null;
        if(args.Length==0)return true;
        if(args.Length==1&&args[0]=="--smoke-installed"){smoke=true;return true;}
        if(HistoryLink.TryParseLaunchArguments(args,out var id)){entry=id;return true;}
        if(args.Length is not (2 or 4)||args[0] is not ("--data" or "--smoke"))return false;
        smoke=args[0]=="--smoke";root=args[1];
        if(args.Length==2)return true;
        if(smoke||!HistoryLink.TryParseLaunchArguments(args[2..],out id))return false;
        entry=id;return true;
    }
    [STAThread]
    public static void Main(string[] args)
    {
        // A limited review installer is never permitted to launch the normal application,
        // updater, scheduler or access the normal user settings.
        if(File.Exists(Path.Combine(AppContext.BaseDirectory,"REVIEW-ONLY.json")))
        {
            if(args.Length!=1||args[0]!="--smoke-limited-data"){Environment.ExitCode=2;return;}
            try
            {
                var limitedRoot=Path.Combine(AppContext.BaseDirectory,"data");
                foreach(var region in new[]{"gr","cy"})
                {
                    var store=DayStore.Load(limitedRoot,region);
                    if(store.Errors.Count!=0||store.DayCount!=9||store.AllCommemorations.Count()!=9||store.AllEvents.Any())
                        throw new InvalidDataException("Unexpected limited calendar scope.");
                }
                Environment.ExitCode=0;
            }
            catch(Exception){Environment.ExitCode=1;}
            return;
        }
        var app=new Application();
        if(args.Length==1&&args[0]=="--remove-installation-reminder-tasks")
        {
            try{Environment.ExitCode=DailyReminder.RemoveInstallationTasks();}
            catch(Exception){Environment.ExitCode=1;}
            return;
        }
        if(args.Length==1&&args[0]==DailyReminder.Argument)
        {
            try{DailyReminder.Run(app);}
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException){}
            return;
        }
        if(args.Length==1&&args[0]=="--smoke-reminder-task"){DailyReminder.RunTaskSmoke();return;}
        bool review=args.Length==1&&args[0]=="--review-ui";
        if(review)args=[];
        if(!TryResolveLaunch(args,AppContext.BaseDirectory,out var root,out var smoke,out var entry))
        {
            MessageBox.Show("Chronikologio: [--data <directory>] [--entry <id>]","Chronikologio 2.0");
            return;
        }
        try
        {
            var settings=smoke||review?new PreviewSettings():PreviewSettings.LoadOrMigrate(PreviewSettings.DefaultPath,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Chronikologio","settings.json"));
            Loc.Set(Countries.Resolve(settings.Language,settings.Region));
            var store=DayStore.Load(Path.GetFullPath(root),settings.Region);
            if(store.DayCount==0||store.Errors.Count>0)throw new InvalidDataException("Library missing or contains load errors.");
            using var window=new PreviewWindow(store,settings,smoke||review);
            if(review)window.Title+=" — ISOLATED UI REVIEW";
            if(smoke)
            {
                if(!TryResolveLaunch([],AppContext.BaseDirectory,out var defaultRoot,out var defaultSmoke,out _)||defaultSmoke||defaultRoot!=Path.Combine(AppContext.BaseDirectory,"data"))throw new Exception("Default launch failed.");
                if(!TryResolveLaunch(["--entry","birth:01-01:1484:8a13fb59"],AppContext.BaseDirectory,out _,out _,out var id)||id is null||TryResolveLaunch(["--entry","file:///C:/Windows"],AppContext.BaseDirectory,out _,out _,out _))throw new Exception("Entry launch validation failed.");
                window.RunSmoke();window.Close();app.Shutdown();return;
            }
            if(entry is not null&&!window.OpenHistoryEntry(entry))MessageBox.Show("Δεν βρέθηκε το τεκμήριο.","Chronikologio preview");
            app.Run(window);
        }
        catch(Exception ex)
        {
            if(smoke||review)throw;
            MessageBox.Show(ex.Message,"Chronikologio preview");
        }
    }
}
