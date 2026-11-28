using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Animation;
using Chronikologio.Core;
using Opsis.UI.Wpf;

namespace Chronikologio.Wpf;

public partial class PreviewWindow : Window,IDisposable
{
    private ThemeScope? _theme;
    private readonly DayPreviewModel _model;
    private readonly DayStore _store;
    private readonly string _privatePath;
    private readonly string? _smokeRoot;
    public PreviewWindow(DayStore store,bool smoke=false)
    {
        _store=store;
        _smokeRoot=smoke?Path.Combine(Path.GetTempPath(),"chron-wpf-smoke-"+Guid.NewGuid().ToString("N")):null;
        _privatePath=Path.Combine(_smokeRoot??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Chronikologio","WpfPreview"),"personal-calendar.json");
        InitializeComponent();
        _theme=new ThemeScope(this);
        _model=new DayPreviewModel(store);
        DataContext=_model;
        ThemePicker.SelectedIndex=0;
        InputBindings.Add(new KeyBinding(_model.Today,Key.Home,ModifierKeys.Control));
        PreviewKeyDown+=(_,e)=>{if(e.Key==Key.K&&Keyboard.Modifiers==ModifierKeys.Control){ShowDay();Search.Focus();e.Handled=true;}};
    }
    private void ClearWorkspace()
    {
        if(Workspace.Content is IDisposable disposable)disposable.Dispose();
        Workspace.Content=null;
        Workspace.BeginAnimation(OpacityProperty,null);
        Workspace.Opacity=1;
    }
    private void ShowDay(){ClearWorkspace();Workspace.Visibility=Visibility.Collapsed;DayView.Visibility=Visibility.Visible;}
    private void OpenDay(object sender,RoutedEventArgs e)=>ShowDay();
    private void DaySectionClicked(object sender,RoutedEventArgs e)=>ShowDay();
    private DateOnly CurrentDate=>DateOnly.FromDateTime(_model.SelectedDate??DateTime.Today);
    private T ShowWorkspace<T>(T page) where T:UserControl
    {
        ClearWorkspace();DayView.Visibility=Visibility.Collapsed;Workspace.Content=page;Workspace.Visibility=Visibility.Visible;
        if(Motion.IsChecked==true&&SystemParameters.ClientAreaAnimation&&!SystemParameters.HighContrast)
        {
            var animation=new DoubleAnimation(0.65,1,TimeSpan.FromMilliseconds(160)){FillBehavior=FillBehavior.Stop};
            Workspace.BeginAnimation(OpacityProperty,animation);
        }
        return page;
    }
    private CalendarWorkspace ShowCalendar()=>ShowWorkspace(new CalendarWorkspace(CurrentDate));
    private AstronomyWorkspace ShowAstronomy()=>ShowWorkspace(new AstronomyWorkspace(CurrentDate));
    private HistoryWorkspace ShowHistory()=>ShowWorkspace(new HistoryWorkspace(_store));
    private PersonalWorkspace ShowPersonal()=>ShowWorkspace(new PersonalWorkspace(_privatePath));
    public bool OpenHistoryEntry(string link)=>HistoryLink.TryParse(link,out var id)&&ShowHistory().OpenEntry(id);
    private void OpenCalendar(object sender,RoutedEventArgs e)=>ShowCalendar();
    private void OpenAstronomy(object sender,RoutedEventArgs e)=>ShowAstronomy();
    private void OpenHistory(object sender,RoutedEventArgs e)=>ShowHistory();
    private void OpenPersonal(object sender,RoutedEventArgs e)=>ShowPersonal();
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
        var astronomy=ShowAstronomy();astronomy.RunSmoke();ShowDay();
        var history=ShowHistory();history.RunSmoke();ShowDay();
        if(OpenHistoryEntry("file:///C:/Windows"))throw new Exception("Unsafe history link accepted.");
        if(!OpenHistoryEntry("birth:01-01:1484:8a13fb59"))throw new Exception("Known historical link failed.");ShowDay();
        var personal=ShowPersonal();personal.RunSmoke();ShowDay();
        var dir=Environment.GetEnvironmentVariable("CHRON_WPF_RENDER_DIR");
        for(int i=0;i<ThemePicker.Items.Count;i++)
        {
            ThemePicker.SelectedIndex=i;
            UpdateLayout();
            if(string.IsNullOrEmpty(dir))continue;
            Directory.CreateDirectory(dir);
            Capture(dir,$"wpf-theme-{i}.png");
            ShowCalendar();Capture(dir,$"wpf-calendar-{i}.png");
            if(i==0)
            {
                ShowAstronomy().RunSmoke();Capture(dir,"wpf-astronomy.png");
                ShowHistory();Capture(dir,"wpf-history.png");
                ShowPersonal();Capture(dir,"wpf-personal.png");
            }
            ShowDay();
        }
    }
    private void Capture(string dir,string name)
    {
        UpdateLayout();var root=(FrameworkElement)Content;
        var bmp=new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth),(int)Math.Ceiling(root.ActualHeight),96,96,PixelFormats.Pbgra32);
        bmp.Render(root);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
        using var stream=File.Create(Path.Combine(dir,name));encoder.Save(stream);
    }
    public void Dispose(){ClearWorkspace();_theme?.Dispose();_theme=null;if(_smokeRoot is not null&&Directory.Exists(_smokeRoot))Directory.Delete(_smokeRoot,true);}
}