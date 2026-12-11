using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Chronikologio.Core;
using SkiaSharp;
using static Chronikologio.Wpf.WorkspaceUi;

namespace Chronikologio.Wpf;

// Decode only the selected image on demand; no persistent cache or file extraction.
internal sealed class SelectedImageWindow : Window
{
    private readonly DayStore _store;
    private readonly IReadOnlyList<ImageRef> _images;
    private readonly Image _image=new(){Stretch=Stretch.Uniform};
    private readonly TextBlock _credits=Text(),_status=Text();
    private readonly Button _previous,_next,_copy;
    private readonly ScaleTransform _scale=new(1,1);
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    private int _index;
    public SelectedImageWindow(Window owner,DayStore store,IReadOnlyList<ImageRef> images)
    {
        _store=store;_images=images;Title=Loc.Language=="en"?"Recorded images":"Καταγεγραμμένες εικόνες";
        Width=850;Height=740;MinWidth=440;MinHeight=400;DialogChrome.Attach(this,owner);
        var dock=new DockPanel{Margin=new Thickness(16)};
        var info=new StackPanel();
        info.Children.Add(_credits);info.Children.Add(_status);
        _previous=Button(T("Προηγούμενη","Previous"),()=>ShowAt(_index-1));_next=Button(T("Επόμενη","Next"),()=>ShowAt(_index+1));
        _copy=Button(T("Αντιγραφή πηγής","Copy source"),CopySource);
        info.Children.Add(Row(_previous,_next,Button("−",()=>Zoom(_scale.ScaleX/1.25)),Button("+",()=>Zoom(_scale.ScaleX*1.25)),Button(T("Προσαρμογή","Fit"),()=>Zoom(1)),_copy,Button(T("Κλείσιμο","Close"),Close)));
        _image.LayoutTransform=_scale;_image.HorizontalAlignment=HorizontalAlignment.Center;_image.VerticalAlignment=VerticalAlignment.Center;
        System.Windows.Automation.AutomationProperties.SetName(_image,T("Εικόνα τεκμηρίου","Record image"));
        PreviewKeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Left){ShowAt(_index-1);e.Handled=true;}else if(e.Key==System.Windows.Input.Key.Right){ShowAt(_index+1);e.Handled=true;}};
        DockPanel.SetDock(info,Dock.Bottom);dock.Children.Add(info);var viewer=new ScrollViewer{Content=_image,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};dock.Children.Add(viewer);Content=dock;
        // the picture fills the window; the wheel zooms
        viewer.SizeChanged+=(_,_)=>{_image.MaxWidth=Math.Max(100,viewer.ActualWidth-8);_image.MaxHeight=Math.Max(100,viewer.ActualHeight-8);};
        viewer.PreviewMouseWheel+=(_,e)=>{e.Handled=true;Zoom(e.Delta>0?_scale.ScaleX*1.25:_scale.ScaleX/1.25);};
        Loaded+=(_,_)=>WindowState=WindowState.Maximized;
        PreviewKeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Escape){e.Handled=true;Close();}};
        Closed+=(_,_)=>_image.Source=null;
        ShowAt(0);
    }
    internal static BitmapSource Decode(byte[] encoded,int maxEdge=0)
    {
        if(encoded.Length==0||encoded.Length>32*1024*1024)throw new InvalidDataException("Invalid image length.");
        using var data=SKData.CreateCopy(encoded);
        using var codec=SKCodec.Create(data)??throw new InvalidDataException("Invalid image codec.");
        var info=codec.Info;
        if(info.Width<=0||info.Height<=0||(long)info.Width*info.Height>16_000_000)throw new InvalidDataException("Image dimensions exceed limits.");
        using var bitmap=SKBitmap.Decode(codec,new SKImageInfo(info.Width,info.Height,SKColorType.Bgra8888,SKAlphaType.Premul))??throw new InvalidDataException("Image decode failed.");
        using var thumbnail=maxEdge>0&&Math.Max(bitmap.Width,bitmap.Height)>maxEdge?bitmap.Resize(new SKImageInfo(Math.Max(1,(int)((long)bitmap.Width*maxEdge/Math.Max(bitmap.Width,bitmap.Height))),Math.Max(1,(int)((long)bitmap.Height*maxEdge/Math.Max(bitmap.Width,bitmap.Height))),SKColorType.Bgra8888,SKAlphaType.Premul),new SKSamplingOptions(SKFilterMode.Linear)):null;
        if(maxEdge>0&&Math.Max(bitmap.Width,bitmap.Height)>maxEdge&&thumbnail is null)throw new InvalidDataException("Thumbnail resize failed.");
        var pixels=thumbnail??bitmap;
        var width=pixels.Width;var height=pixels.Height;
        var source=BitmapSource.Create(width,height,96,96,PixelFormats.Pbgra32,null,pixels.GetPixels(),checked(pixels.RowBytes*height),pixels.RowBytes);
        // BitmapSource.Create copies the pixels before native bitmap disposal.
        source.Freeze();return source;
    }
    private void Zoom(double scale){_scale.ScaleX=_scale.ScaleY=Math.Clamp(scale,1,3);}
    private void CopySource()
    {
        if(_images.Count==0||HistoryLink.SourceUri(_images[_index].SourceUrl) is not Uri uri)return;
        try{Clipboard.SetText(uri.AbsoluteUri);_status.Text=T("Η πηγή αντιγράφηκε.","Source copied.");}
        catch(System.Runtime.InteropServices.ExternalException){_status.Text=T("Μη διαθέσιμο πρόχειρο.","Clipboard unavailable.");}
    }
    internal void RunSmoke()
    {
        if(_images.Count!=2||_previous.IsEnabled||!_next.IsEnabled||_image.Source is null)throw new Exception("Image viewer initial state failed.");
        var image=_image.Source;Zoom(10);if(_scale.ScaleX!=3||!ReferenceEquals(image,_image.Source))throw new Exception("Image zoom failed.");
        ShowAt(1);if(!_previous.IsEnabled||_next.IsEnabled||_scale.ScaleX!=1)throw new Exception("Image navigation failed.");
        ShowAt(2);if(_index!=1)throw new Exception("Image bounds failed.");
        ShowAt(0);if(_previous.IsEnabled||!_next.IsEnabled)throw new Exception("Image navigation restore failed.");
    }
    private void ShowAt(int index)
    {
        if(index<0||index>=_images.Count)return;
        _index=index;_image.Source=null;Zoom(1);var item=_images[index];
        _previous.IsEnabled=index>0;_next.IsEnabled=index+1<_images.Count;_copy.IsEnabled=HistoryLink.SourceUri(item.SourceUrl) is not null;
        _credits.Text=item.Caption+"\n"+item.Creator+" · "+item.License+"\n"+item.SourceUrl;
        _status.Text=$"{index+1}/{_images.Count} · "+(Loc.Language=="en"?"Recorded attribution; rights review pending.":"Καταγεγραμμένη απόδοση· εκκρεμεί έλεγχος δικαιωμάτων.");
        try{_image.Source=Decode(_store.ReadImageBytes(item));}
        catch(Exception ex) when(ex is IOException or ArgumentException or InvalidOperationException or UnauthorizedAccessException or NotSupportedException)
        {_status.Text=ex.Message;}
    }
}
