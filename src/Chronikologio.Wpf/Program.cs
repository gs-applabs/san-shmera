using System.IO;
using System.Windows;
using Chronikologio.Core;

namespace Chronikologio.Wpf;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        var app=new Application();
        if((args.Length!=2&&args.Length!=4)||args[0] is not ("--data" or "--smoke")||
            (args.Length==4&&(args[0]!="--data"||!HistoryLink.TryParseLaunchArguments(args[2..],out _))))
        {
            MessageBox.Show("Preview: --data <existing data directory>","Chronikologio 2.0");
            return;
        }
        try
        {
            var settings=args[0]=="--smoke"?new PreviewSettings():PreviewSettings.LoadOrMigrate(PreviewSettings.DefaultPath,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Chronikologio","settings.json"));
            Loc.Set(settings.Language);
            var store=DayStore.Load(Path.GetFullPath(args[1]),settings.Region);
            if(store.DayCount==0||store.Errors.Count>0)throw new InvalidDataException("Library missing or contains load errors.");
            using var window=new PreviewWindow(store,settings,args[0]=="--smoke");
            if(args[0]=="--smoke")
            {
                window.RunSmoke();
                window.Close();
                app.Shutdown();
                return;
            }
            if(args.Length==4&&!window.OpenHistoryEntry(args[3]))MessageBox.Show("Δεν βρέθηκε το τεκμήριο.","Chronikologio preview");
            app.Run(window);
        }
        catch(Exception ex)
        {
            if(args[0]=="--smoke")throw;
            MessageBox.Show(ex.Message,"Chronikologio preview");
        }
    }
}