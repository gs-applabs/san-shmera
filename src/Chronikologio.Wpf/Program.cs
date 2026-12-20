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
    private static void VerifyHistoricalReview(string baseDir)
    {
        using var doc=System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(Path.Combine(baseDir,"CALENDAR-PROVENANCE.json")));
        var root=doc.RootElement;
        if(root.GetProperty("publicReleaseApproved").GetBoolean()||root.GetProperty("legacyContentIncluded").GetBoolean()||root.GetProperty("records").GetArrayLength()!=80)
            throw new InvalidDataException("Historical scope changed.");
        using var media=System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(Path.Combine(baseDir,"MEDIA-PROVENANCE.json")));
        var rows=media.RootElement.GetProperty("records").EnumerateArray().ToArray();
        if(media.RootElement.GetProperty("publicReleaseApproved").GetBoolean()||rows.Length!=5)throw new InvalidDataException("Media scope changed.");
        var ids=new HashSet<int>();
        foreach(var row in rows)
        {
            int id=row.GetProperty("id").GetInt32();
            if(id is not (145192 or 107310 or 106709 or 135909 or 171075)||!ids.Add(id)||row.GetProperty("declaredLicense").GetString()!="CC0")throw new InvalidDataException("Unexpected review media.");
            var expected=(id==145192?"data/images/icons/":"review-media/")+$"cma-{id}.webp";
            if(row.GetProperty("installedPath").GetString()!=expected)throw new InvalidDataException("Invalid media path.");
            var bytes=File.ReadAllBytes(Path.Combine(baseDir,expected));
            if(!Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).Equals(row.GetProperty("webpSha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Media digest changed.");
        }
        foreach(var region in new[]{"gr","cy"})
        {
            var store=DayStore.Load(Path.Combine(baseDir,"data"),region);
            if(store.Errors.Count!=0||store.DayCount!=80||store.AllCommemorations.Count()!=80||store.AllEvents.Any())throw new InvalidDataException("Historical calendar scope changed.");
            foreach(var r in root.GetProperty("records").EnumerateArray())
            {
                var d=r.GetProperty("date").GetString()!;int month=int.Parse(d[..2]),day=int.Parse(d[3..]);
                if(store.GetDayIn(month,day,"el").Commemorations.Count(c=>c.Title==r.GetProperty("titleEl").GetString()&&c.Summary==r.GetProperty("textEl").GetString())!=1||
                   store.GetDayIn(month,day,"en").Commemorations.Count(c=>c.Title==r.GetProperty("titleEn").GetString()&&c.Summary==r.GetProperty("textEn").GetString())!=1)
                    throw new InvalidDataException("Bilingual record mismatch.");
            }
            var cross=store.GetDayIn(9,14,"el").Commemorations.Single(c=>c.Title=="Ύψωση του Τιμίου Σταυρού");
            var image=(cross.Images??Array.Empty<ImageRef>()).Single(i=>i.File=="icons/cma-145192.webp"&&i.License=="CC0 1.0");
            if(!Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(store.ReadImageBytes(image))).Equals("cfec26fed27187e2b5bc0f8eceaa88cc380f2af0e2b79bcd4da7ce6f85d01632",StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Calendar image bytes changed.");
        }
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
                using var marker=System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"REVIEW-ONLY.json")));
                var scope=marker.RootElement;
                if(scope.GetProperty("publicReleaseApproved").GetBoolean()||scope.GetProperty("legacyContentIncluded").GetBoolean())
                    throw new InvalidDataException("Review scope changed.");
                if(scope.GetProperty("purpose").GetString()=="historical-internal-installer-test-only")
                {
                    VerifyHistoricalReview(AppContext.BaseDirectory);
                    Environment.ExitCode=0;return;
                }
                if(scope.GetProperty("purpose").GetString()!="limited-internal-installer-test-only")throw new InvalidDataException("Unknown review scope.");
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
        if(args.Length==2&&args[0]=="--installer-intro")
        {
            // Only the video window: no library, settings, scheduler or network.
            app.Run(new IntroWindow(args[1]));
            return;
        }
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
            AppMessage.Show("Chronikologio: [--data <directory>] [--entry <id>]","Chronikologio 2.0");
            return;
        }
        try
        {
            if(!smoke&&!review)PersonalMigration.Run(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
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
                IntroWindow.RunAudioSmoke();
                window.RunSmoke();window.Close();app.Shutdown();return;
            }
            if(entry is not null&&!window.OpenHistoryEntry(entry))AppMessage.Show("Δεν βρέθηκε το τεκμήριο.","Χρονικολόγιο");
            if(!review&&entry is null)window.EnableStartupIntro();
            app.Run(window);
        }
        catch(Exception ex)
        {
            if(smoke||review)throw;
            AppMessage.Show(ex.Message,"Χρονικολόγιο");
        }
    }
}
