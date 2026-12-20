using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;

namespace Chronikologio.Installation;

// Both Windows front ends must recognize the same installer cleanup command.
// The scheduler operation never loads the library or opens a user interface.
internal static class InstallationReminderTasks
{
    internal const string Argument="--daily-reminder";
    internal const string TaskPrefix="GSAppLabs-Chronikologio-Heritage-Reminder-";
    internal const string RemoveArgument="--remove-installation-reminder-tasks";

    internal static dynamic Connect()
    {
        var type=Type.GetTypeFromProgID("Schedule.Service")??throw new InvalidOperationException("Windows Task Scheduler unavailable.");
        dynamic service=Activator.CreateInstance(type)??throw new InvalidOperationException("Windows Task Scheduler unavailable.");
        service.Connect();return service;
    }

    // Machine-wide uninstall may remove this installation's tasks, but never
    // unrelated tasks, even if a similarly named task exists. No private files are read.
    internal static int RemoveInstallationTasks()
    {
        var exe=Environment.ProcessPath??"";
        if(!string.Equals(Path.GetFileName(exe),"Chronikologio.exe",StringComparison.OrdinalIgnoreCase)||!File.Exists(exe))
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

}
