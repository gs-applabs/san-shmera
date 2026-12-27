using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Chronikologio.Core;

namespace Chronikologio.Wpf;

// Evidence from the actual dialog control tree, not a mockup or a physical-screen claim.
internal static class DialogRenderEvidence
{
    internal static void Capture(Window dialog,string dir,string name)
    {
        Directory.CreateDirectory(dir);
        dialog.Show();dialog.UpdateLayout();
        var root=(FrameworkElement)dialog.Content;
        if(root.ActualWidth<300||root.ActualHeight<200)throw new InvalidOperationException("Dialog did not render.");
        var bitmap=new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth),(int)Math.Ceiling(root.ActualHeight),96,96,PixelFormats.Pbgra32);
        bitmap.Render(root);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
        using var output=File.Create(Path.Combine(dir,name+"-"+Loc.Language+".png"));png.Save(output);
        dialog.Hide();
    }
}
