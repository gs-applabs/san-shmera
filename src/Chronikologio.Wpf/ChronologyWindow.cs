using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Chronikologio.Core;
using static Chronikologio.Wpf.WorkspaceUi;

namespace Chronikologio.Wpf;

internal sealed class ChronologyWindow:Window
{
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    private readonly HistoryCatalog.ChronologyProfile _profile;
    private readonly Slider _year=new(){Minimum=0,TickFrequency=1,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,Margin=new Thickness(0,8,0,10)};
    private readonly TextBlock _caption=Text("",22),_coverage=Text();
    private readonly StackPanel _bars=new();
    private readonly Button _open;
    private readonly Action<int> _apply;
    private static string Label(int year)=>year<0?(-((long)year)).ToString(CultureInfo.InvariantCulture)+" "+T("π.Χ.","BCE"):year.ToString(CultureInfo.InvariantCulture)+" "+T("μ.Χ.","CE");
    internal ChronologyWindow(HistoryCatalog.ChronologyProfile profile,Action<int> apply,Window? owner)
    {
        _profile=profile;_apply=apply;Title=T("Χρονική κατανομή","Chronology overview");
        Width=760;Height=570;MinWidth=480;MinHeight=400;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        DialogChrome.Attach(this,owner);
        _open=Button(T("Άνοιγμα έτους στη βιβλιοθήκη","Open year in history library"),()=>{
            if(Selected is not { } value)return;
            _apply(value.Year);Close();
        },true);
        var content=new StackPanel{Margin=new Thickness(20),Orientation=Orientation.Vertical};
        content.Children.Add(Text(T("Χρονολογημένες εγγραφές του ενεργού φίλτρου. Μετράμε εγγραφές του καταλόγου, όχι την ιστορική συχνότητα γεγονότων. Χωρίς εικασίες για άγνωστα έτη.","Dated records of the active filter. Counts describe the catalogue, not historical event frequency. Unknown years are never inferred.")));
        content.Children.Add(Text($"{profile.Total} "+T("εγγραφές","records")+" · "+profile.Years.Count+" "+T("καταγεγραμμένα έτη","recorded years")+" · "+profile.Unknown+" "+T("άγνωστα έτη","unknown years")));
        content.Children.Add(_caption);content.Children.Add(_year);
        System.Windows.Automation.AutomationProperties.SetName(_year,T("Επιλογή καταγεγραμμένου έτους","Select a recorded year"));
        content.Children.Add(_bars);content.Children.Add(_coverage);
        content.Children.Add(Row(Button(T("Προηγούμενο","Previous"),()=>_year.Value=Math.Max(0,_year.Value-1)),Button(T("Επόμενο","Next"),()=>_year.Value=Math.Min(_year.Maximum,_year.Value+1)),_open,Button(T("Κλείσιμο","Close"),Close)));
        Content=Scroll(content);
        _year.Maximum=Math.Max(0,profile.Years.Count-1);_year.IsEnabled=profile.Years.Count>1;
        _year.ValueChanged+=(_,_)=>Draw();
        Draw();
    }
    private HistoryCatalog.YearCount? Selected=>_profile.Years.Count==0?null:_profile.Years[(int)Math.Clamp(Math.Round(_year.Value),0,_profile.Years.Count-1)];
    private void Draw()
    {
        _bars.Children.Clear();var y=Selected;_open.IsEnabled=y is not null;
        if(y is null){_caption.Text=T("Δεν υπάρχουν καταγεγραμμένα έτη.","No recorded years.");_coverage.Text="";return;}
        _caption.Text=Label(y.Year)+" · "+y.Total+" "+T("εγγραφές","records");
        System.Windows.Automation.AutomationProperties.SetHelpText(_year,Label(y.Year));
        int max=Math.Max(1,Math.Max(y.Events,Math.Max(y.Births,y.Deaths)));
        void Bar(string label,int value)
        {
            _bars.Children.Add(Text(label+" · "+value));
            var bar=new ProgressBar{Minimum=0,Maximum=max,Value=value,Height=16,Margin=new Thickness(0,0,0,10)};
            bar.SetResourceReference(Control.ForegroundProperty,"OpsisAccentBrush");
            System.Windows.Automation.AutomationProperties.SetName(bar,label+" "+value);
            _bars.Children.Add(bar);
        }
        Bar(T("Γεγονότα","Events"),y.Events);Bar(T("Γεννήσεις","Births"),y.Births);Bar(T("Θάνατοι","Deaths"),y.Deaths);
        _coverage.Text=T("Επαληθευμένες εγγραφές: ","Recorded as verified: ")+y.Verified+" / "+y.Total+"\n"+
            T("Με ασφαλή σύνδεσμο πηγής: ","With an admissible source link: ")+y.WithSources+" / "+y.Total;
    }
    internal void RunSmoke()
    {
        if(_profile.Years.Count==0){if(_open.IsEnabled||_year.IsEnabled)throw new Exception("Empty chronology enabled unavailable action.");return;}
        _year.Value=_year.Maximum;
        if(Selected?.Year!=_profile.Years[^1].Year||_bars.Children.Count!=6||!_open.IsEnabled)throw new Exception("Chronology slider failed.");
        _year.Value=0;
        if(Selected?.Year!=_profile.Years[0].Year)throw new Exception("Chronology slider restore failed.");
        if(Environment.GetEnvironmentVariable("CHRON_R5_DIALOG_RENDER_DIR") is {Length:>0} dir)
        {
            _year.Value=Enumerable.Range(0,_profile.Years.Count).OrderByDescending(i=>_profile.Years[i].Total).First();
            DialogRenderEvidence.Capture(this,dir,"history-chronology");
            _year.Value=0;
        }
    }
}
