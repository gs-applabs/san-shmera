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
    internal static string TaskName=>"GSAppLabs-Chronikologio-Heritage-Reminder-"+CurrentSid();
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
        if(!enabled){Remove(TaskName);return;}
        var exe=Environment.ProcessPath??"";
        if(!string.Equals(Path.GetFileName(exe),"Chronikologio.Wpf.Preview.exe",StringComparison.OrdinalIgnoreCase)||!File.Exists(exe))
            throw new InvalidOperationException("Use the installed Heritage executable to enable daily reminders.");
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
    internal static int CountDue(string calendarPath,DateOnly today)
        =>PersonalCalendar.DueWithin(new PersonalCalendar(calendarPath).Load().Events,today,0).Count;
    internal static void Run(Application app)
    {
        var settings=PreviewSettings.Load(PreviewSettings.DefaultPath);
        if(!settings.DailyPersonalReminder)return;
        var path=Path.Combine(Path.GetDirectoryName(PreviewSettings.DefaultPath)!,"personal-calendar.json");
        var today=DateOnly.FromDateTime(DateTime.Today);
        var count=CountDue(path,today);if(count==0)return;
        Loc.Set(settings.Language);
        string T(string el,string en)=>Loc.Language=="en"?en:el;
        var window=new Window{Title=T("Προσωπικές υπενθυμίσεις","Personal reminders"),Width=420,Height=220,WindowStartupLocation=WindowStartupLocation.CenterScreen,ResizeMode=ResizeMode.NoResize};
        var page=new StackPanel{Margin=new Thickness(24)};
        page.Children.Add(Text(T("Σημερινές προσωπικές καταχωρίσεις: ","Personal entries due today: ")+count,20));
        page.Children.Add(Text(T("Ανοίξτε το Χρονοκολόγιο για λεπτομέρειες.","Open Chronikologio for details.")));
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
