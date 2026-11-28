using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Chronikologio.Core;
using Opsis.UI.Wpf;

namespace Chronikologio.Wpf;

public partial class PreviewWindow : Window,IDisposable
{
    private ThemeScope? _theme;
    private readonly DayPreviewModel _model;
    public PreviewWindow(DayStore store)
    {
        InitializeComponent();
        _theme=new ThemeScope(this);
        _model=new DayPreviewModel(store);
        DataContext=_model;
        ThemePicker.SelectedIndex=0;
        InputBindings.Add(new KeyBinding(_model.Today,Key.Home,ModifierKeys.Control));
        PreviewKeyDown+=(_,e)=>{if(e.Key==Key.K&&Keyboard.Modifiers==ModifierKeys.Control){Search.Focus();e.Handled=true;}};
    }
    private void ThemeChanged(object sender,SelectionChangedEventArgs e)
    {
        if(_theme is not null&&ThemePicker.SelectedItem is ComboBoxItem {Tag:string name})_theme.Apply(name);
    }
    public void RunSmoke()
    {
        _model.SetDate(new DateOnly(2026,3,25));
        if(_model.Records.Count==0)throw new Exception("No records on fixture date.");
        _model.SelectSection.Execute("event");
        if(_model.Records.Count==0||_model.Records.Any(x=>x.Kind!="event"))throw new Exception("Event filter failed.");
        _model.Filter="unlikely-no-match-1";
        if(_model.Records.Count!=0)throw new Exception("Search filter failed.");
        _model.Filter="";_model.SelectSection.Execute("all");
        _model.Next.Execute(null);_model.Previous.Execute(null);
        if(_model.SelectedDate!=new DateTime(2026,3,25))throw new Exception("Date navigation failed.");
        var dir=Environment.GetEnvironmentVariable("CHRON_WPF_RENDER_DIR");
        for(int i=0;i<ThemePicker.Items.Count;i++)
        {
            ThemePicker.SelectedIndex=i;
            Measure(new Size(1280,820));Arrange(new Rect(0,0,1280,820));UpdateLayout();
            if(string.IsNullOrEmpty(dir))continue;
            Directory.CreateDirectory(dir);
            var bmp=new RenderTargetBitmap(1280,820,96,96,PixelFormats.Pbgra32);
            bmp.Render(this);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
            using var stream=File.Create(Path.Combine(dir,$"wpf-theme-{i}.png"));encoder.Save(stream);
        }
    }
    public void Dispose(){_theme?.Dispose();_theme=null;}
}