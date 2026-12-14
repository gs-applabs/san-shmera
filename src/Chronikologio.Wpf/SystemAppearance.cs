using System.IO;
using Microsoft.Win32;

namespace Chronikologio.Wpf;

// Resolve on selection or return to the window. No polling or global subscription.
internal static class SystemAppearance
{
    internal static string Resolve(string preference,Func<bool>? prefersDark=null)
        =>preference=="system"?((prefersDark??PrefersDark)()?"dark":"light"):preference;
    private static bool PrefersDark()
    {
        try
        {
            using var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is not int light||light==0;
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Security.SecurityException){return true;}
    }
}
