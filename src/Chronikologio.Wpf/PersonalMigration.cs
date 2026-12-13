using System.IO;

namespace Chronikologio.Wpf;

/// <summary>Version 1.x kept the personal calendar one folder above. On the first run of 2.0 it is copied; the old file is never changed.</summary>
internal static class PersonalMigration
{
    internal static void Run(string localAppData)
    {
        try
        {
            var old=Path.Combine(localAppData,"Chronikologio","personal-calendar.json");
            var current=Path.Combine(localAppData,"Chronikologio","WpfPreview","personal-calendar.json");
            if(!File.Exists(old)||File.Exists(current))return;
            Directory.CreateDirectory(Path.GetDirectoryName(current)!);
            File.Copy(old,current,overwrite:false);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){}
    }
}
