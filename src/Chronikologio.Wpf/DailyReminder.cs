using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Chronikologio.Core;
using static Chronikologio.Wpf.WorkspaceUi;

namespace Chronikologio.Wpf;

// An opt-in Windows Task Scheduler action, not a resident process or service.
internal static class DailyReminder
{
    internal const string Argument="--daily-reminder";
    internal const string TaskPrefix="GSAppLabs-Chronikologio-Heritage-Reminder-";
    internal static string TaskName=>TaskPrefix+CurrentSid();
    private static string CurrentSid()
    {
        using var identity=WindowsIdentity.GetCurrent();
        return identity.User?.Value??throw new InvalidOperationException("Windows user SID unavailable.");
    }
    private static dynamic Connect()
    {
        var type=Type.GetTypeFromProgID("Schedule.Service")??throw new InvalidOperationException("Windows Task Scheduler unavailable.");
        dynamic service=Activator.CreateInstance(type)??throw new InvalidOperationException("Windows Task Scheduler unavailable.");
        service.Connect();return service;
    }
    internal static void Configure(bool enabled)
    {
        var exe=Environment.ProcessPath??"";
        if(!string.Equals(Path.GetFileName(exe),"Chronikologio.Wpf.Preview.exe",StringComparison.OrdinalIgnoreCase)||!File.Exists(exe))
            throw new InvalidOperationException("Use the installed Heritage executable to configure daily reminders.");
        dynamic service=Connect();dynamic folder=service.GetFolder(@"\");
        try
        {
            dynamic task=folder.GetTask(TaskName);
            if(!MatchesAction(task,exe))throw new InvalidOperationException("A task with the same name belongs to another action or installation.");
        }
        catch(COMException ex) when((uint)ex.HResult==0x80070002u){}
        if(!enabled){Remove(TaskName);return;}
        Register(TaskName,exe);
    }
    private static void Register(string name,string exe)
    {
        dynamic service=Connect();dynamic folder=service.GetFolder(@"\");
        dynamic task=service.NewTask(0);
        string sid=CurrentSid();
        task.RegistrationInfo.Description="Chronikologio Heritage private daily reminder (count only)";
        task.Principal.UserId=sid;task.Principal.LogonType=3;task.Principal.RunLevel=0;
        task.Settings.Enabled=true;task.Settings.StartWhenAvailable=true;
        task.Settings.DisallowStartIfOnBatteries=false;task.Settings.StopIfGoingOnBatteries=false;
        task.Settings.WakeToRun=false;task.Settings.ExecutionTimeLimit="PT5M";task.Settings.MultipleInstances=2;
        dynamic trigger=task.Triggers.Create(2);
        trigger.StartBoundary=DateTime.Today.AddHours(9).ToString("yyyy-MM-dd'T'HH:mm:ss",CultureInfo.InvariantCulture);
        trigger.DaysInterval=1;trigger.Enabled=true;
        dynamic action=task.Actions.Create(0);
        action.Path=exe;action.Arguments=Argument;action.WorkingDirectory=Path.GetDirectoryName(exe)!;
        folder.RegisterTaskDefinition(name,task,6,sid,null,3,null);
    }
    private static void Remove(string name)
    {
        dynamic service=Connect();dynamic folder=service.GetFolder(@"\");
        try{folder.DeleteTask(name,0);}
        catch(COMException ex) when((uint)ex.HResult==0x80070002u){}
    }
    // Machine-wide uninstall may remove this installation's tasks, but never
    // unrelated tasks, even if a similarly named task exists. No private files are read.
    internal static int RemoveInstallationTasks()
    {
        var exe=Environment.ProcessPath??"";
        if(!string.Equals(Path.GetFileName(exe),"Chronikologio.Wpf.Preview.exe",StringComparison.OrdinalIgnoreCase)||!File.Exists(exe))
            return 2;
        dynamic service=Connect();dynamic folder=service.GetFolder(@"\");
        dynamic tasks=folder.GetTasks(1);
        var names=new List<string>();
        int failures=0;
        for(int i=1;i<=(int)tasks.Count;i++)
        {
            dynamic task=tasks.Item(i);string name=task.Name;
            if(!name.StartsWith(TaskPrefix,StringComparison.Ordinal))continue;
            try
            {
                var sid=new SecurityIdentifier(name[TaskPrefix.Length..]);
                dynamic definition=task.Definition;
                dynamic actions=definition.Actions;
                if((int)actions.Count!=1)continue;
                dynamic action=actions.Item(1);
                if((int)action.Type!=0||(string)action.Arguments!=Argument||
                    !string.Equals((string)action.Path,exe,StringComparison.OrdinalIgnoreCase))continue;
                // Task names include the owning user's SID; validate it against the principal.
                string principal=definition.Principal.UserId;
                SecurityIdentifier owner;
                try{owner=new SecurityIdentifier(principal);}
                catch(ArgumentException){owner=(SecurityIdentifier)new NTAccount(principal).Translate(typeof(SecurityIdentifier));}
                if(!sid.Equals(owner))continue;
                names.Add(name);
            }
            catch(Exception ex) when(ex is ArgumentException or IdentityNotMappedException or COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException){failures++;}
        }
        foreach(var name in names)
            try{folder.DeleteTask(name,0);}
            catch(COMException ex) when((uint)ex.HResult==0x80070002u){}
            catch(COMException){failures++;}
        return failures==0?0:1;
    }
    private static bool MatchesAction(dynamic task,string exe)
    {
        dynamic actions=task.Definition.Actions;
        if((int)actions.Count!=1)return false;
        dynamic action=actions.Item(1);
        return (int)action.Type==0&&(string)action.Arguments==Argument&&
            string.Equals((string)action.Path,exe,StringComparison.OrdinalIgnoreCase);
    }
    internal static bool IsConfigured()
    {
        dynamic service=Connect();dynamic folder=service.GetFolder(@"\");
        try
        {
            dynamic task=folder.GetTask(TaskName);
            return (bool)task.Enabled&&MatchesAction(task,Environment.ProcessPath??"");
        }
        catch(COMException ex) when((uint)ex.HResult==0x80070002u){return false;}
    }
    internal static Chronikologio.Ics.IcsArchive.ReminderSummary Summary(string calendarPath,DateOnly today,int daysAhead,bool includeArchive)
    {
        var archive=new Chronikologio.Ics.IcsArchive(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(calendarPath))!,"ics-series-archive"));
        return archive.CountDue(new PersonalCalendar(calendarPath,true).Load().Events,today,daysAhead,includeArchive);
    }
    internal static int CountDue(string calendarPath,DateOnly today)=>Summary(calendarPath,today,0,false).Today;
    internal static void Run(Application app)
    {
        var settings=PreviewSettings.Load(PreviewSettings.DefaultPath);
        if(!settings.DailyPersonalReminder)return;
        var path=Path.Combine(Path.GetDirectoryName(PreviewSettings.DefaultPath)!,"personal-calendar.json");
        var today=DateOnly.FromDateTime(DateTime.Today);
        var due=Summary(path,today,0,settings.ArchivePersonalReminder);var count=due.Today;if(count==0&&due.Unavailable==0)return;
        Loc.Set(Countries.Resolve(settings.Language,settings.Region));
        string T(string el,string en)=>Loc.Language=="en"?en:el;
        var window=new Window{Title=T("Προσωπικές υπενθυμίσεις","Personal reminders"),Width=420,Height=220,WindowStartupLocation=WindowStartupLocation.CenterScreen,ResizeMode=ResizeMode.NoResize};
        var page=new StackPanel{Margin=new Thickness(24)};
        page.Children.Add(Text(T("Σημερινές προσωπικές καταχωρίσεις: ","Personal entries due today: ")+count,20));
        page.Children.Add(Text(T("Ανοίξτε το Χρονοκολόγιο για λεπτομέρειες.","Open Chronikologio for details.")));
        if(due.Unavailable>0)page.Children.Add(Text(T("Μερικά πρωτότυπα ICS δεν αξιολογήθηκαν.","Some ICS originals could not be evaluated.")));
        var close=new Button{Content=T("Κλείσιμο","Close"),Margin=new Thickness(0,12,0,0),Padding=new Thickness(12,6,12,6)};
        close.Click+=(_,_)=>window.Close();page.Children.Add(close);window.Content=page;
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMinutes(1)};
        timer.Tick+=(_,_)=>{timer.Stop();window.Close();};
        window.Closed+=(_,_)=>timer.Stop();timer.Start();app.Run(window);
    }
    // Isolated scheduler smoke: never touch the user's actual reminder task.
    internal static void RunTaskSmoke()
    {
        var name="GSAppLabs-Chronikologio-Heritage-Test-"+Guid.NewGuid().ToString("N");
        var exe=Path.Combine(AppContext.BaseDirectory,"Chronikologio.Wpf.Preview.exe");
        if(!File.Exists(exe))throw new InvalidOperationException("Reminder task smoke requires apphost.");
        try
        {
            Register(name,exe);
            dynamic service=Connect();dynamic folder=service.GetFolder(@"\");dynamic task=folder.GetTask(name);
            dynamic definition=task.Definition;dynamic action=definition.Actions.Item(1);
            if((string)action.Path!=exe||(string)action.Arguments!=Argument||(int)definition.Principal.LogonType!=3||
                (int)definition.Principal.RunLevel!=0||(int)definition.Triggers.Count!=1)
                throw new InvalidOperationException("Reminder task definition mismatch.");
        }
        finally{Remove(name);}
    }
}
