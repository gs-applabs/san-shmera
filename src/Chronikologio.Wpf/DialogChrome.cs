using System.Windows;
using System.Windows.Input;

namespace Chronikologio.Wpf;

// Share the live owner resource scope, never clone palettes or retain an owner
// resource dictionary after the dialog closes. Native window semantics remain.
internal static class DialogChrome
{
    internal static void Attach(Window window,Window? owner)
    {
        window.ShowInTaskbar=false;
        window.WindowStartupLocation=owner is null?WindowStartupLocation.CenterScreen:WindowStartupLocation.CenterOwner;
        if(owner is not null)
        {
            window.Owner=owner;
            window.Resources.MergedDictionaries.Add(owner.Resources);
            window.Closed+=(_,_)=>window.Resources.MergedDictionaries.Remove(owner.Resources);
        }
        window.SetResourceReference(Window.BackgroundProperty,"OpsisBackgroundBrush");
        window.SetResourceReference(Window.ForegroundProperty,"OpsisTextBrush");
        window.FontFamily=owner?.FontFamily??new System.Windows.Media.FontFamily("Segoe UI");
        window.FontSize=owner?.FontSize??14;
        window.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){e.Handled=true;window.Close();}};
    }
}
