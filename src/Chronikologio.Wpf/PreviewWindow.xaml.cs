using System.IO;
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
    private void ShowDay(){Workspace.Content=null;Workspace.Visibility=Visibility.Collapsed;DayView.Visibility=Visibility.Visible;}
    private void OpenDay(object sender,RoutedEventArgs e)=>ShowDay();
    private void DaySectionClicked(object sender,RoutedEventArgs e)=>ShowDay();
    private CalendarWorkspace ShowCalendar()
    {
        var page=new CalendarWorkspace(DateOnly.FromDateTime(_model.SelectedDate??DateTime.Today));
        DayView.Visibility=Visibility.Collapsed;Workspace.Content=page;Workspace.Visibility=Visibility.Visible;return page;
    }
    private void OpenCalendar(object sender,RoutedEventArgs e)=>ShowCalendar();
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
        ShowInTaskbar=false;WindowStartupLocation=WindowStartupLocation.Manual;Left=-30000;Top=-30000;
        Show();
        var calendar=ShowCalendar();calendar.RunSmoke();UpdateLayout();ShowDay();
        var dir=Environment.GetEnvironmentVariable("CHRON_WPF_RENDER_DIR");
        for(int i=0;i<ThemePicker.Items.Count;i++)
        {
            ThemePicker.SelectedIndex=i;
            UpdateLayout();
            if(string.IsNullOrEmpty(dir))continue;
            Directory.CreateDirectory(dir);
            var root=(FrameworkElement)Content;
            var bmp=new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth),(int)Math.Ceiling(root.ActualHeight),96,96,PixelFormats.Pbgra32);
            bmp.Render(root);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
            using(var stream=File.Create(Path.Combine(dir,$"wpf-theme-{i}.png")))encoder.Save(stream);
            ShowCalendar();UpdateLayout();
            var calendarBmp=new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth),(int)Math.Ceiling(root.ActualHeight),96,96,PixelFormats.Pbgra32);
            calendarBmp.Render(root);var calendarEncoder=new PngBitmapEncoder();calendarEncoder.Frames.Add(BitmapFrame.Create(calendarBmp));
            using(var stream=File.Create(Path.Combine(dir,$"wpf-calendar-{i}.png")))calendarEncoder.Save(stream);
            ShowDay();
        }
    }
    public void Dispose(){_theme?.Dispose();_theme=null;}
}