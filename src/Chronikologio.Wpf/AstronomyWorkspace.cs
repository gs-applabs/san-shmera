using System.Windows;
using System.Windows.Controls;
using Chronikologio.Core;
using static Chronikologio.Wpf.WorkspaceUi;

namespace Chronikologio.Wpf;

internal sealed class AstronomyWorkspace : UserControl,IDisposable
{
    private static readonly SemaphoreSlim AnnualGate=new(1,1);
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    private readonly TextBox _date=Input(T("Ημερομηνία","Date"),10);
    internal static string SiteName(string id)=>id switch
    {
        "athens"=>T("Αθήνα","Athens"),"thessaloniki"=>T("Θεσσαλονίκη","Thessaloniki"),
        "patras"=>T("Πάτρα","Patras"),"heraklion"=>T("Ηράκλειο","Heraklion"),
        "nicosia"=>T("Λευκωσία","Nicosia"),"limassol"=>T("Λεμεσός","Limassol"),
        "auto"=>T("Ανά χώρα","By country"),_=>id
    };
    private readonly ComboBox _site=Combo(T("Τοποθεσία","Location"),SkyCalendar.Sites.Select(s=>SiteName(s.Id)).ToArray());
    internal string SelectedSiteId=>SkyCalendar.Sites[Math.Max(0,_site.SelectedIndex)].Id;
    internal void SelectSiteForSmoke(string id)=>_site.SelectedIndex=Array.FindIndex(SkyCalendar.Sites.ToArray(),s=>s.Id==id);
    private readonly TextBlock _daily=Text(),_status=Text();
    private readonly CheckBox _localAnnual=Check(T("Τοπική ώρα έτους","Annual local time"));
    private readonly MoonPhaseGraphic _moon=new();
    private readonly ListBox _annual=List(T("Ετήσια αστρονομικά φαινόμενα","Annual astronomical events"));
    private CancellationTokenSource? _work;
    private bool _disposed;
    private readonly Action<string>? _siteChanged;
    public AstronomyWorkspace(DateOnly date,string siteId="athens",Action<string>? siteChanged=null)
    {
        _siteChanged=siteChanged;_date.Text=Civil(date);
        _site.SelectedIndex=Math.Max(0,Array.FindIndex(SkyCalendar.Sites.ToArray(),s=>s.Id==siteId));
        var page=Page(T("Αστρονομικό ημερολόγιο","Astronomical calendar"),T("Τοπικοί υπολογισμοί 1800–2100 · ενδεικτικές θέσεις στο επίπεδο της θάλασσας. Όχι πρόγνωση καιρού ή βοήθημα ναυσιπλοΐας.","Local calculations 1800–2100 · approximate sea-level positions. Not a weather forecast or navigational aid."),
            Row(_date,_site,Button(T("Ημέρα","Day"),Refresh,true),Button(T("Έτος","Year"),()=>_ = CalculateYearAsync()),Button(T("Ακύρωση","Cancel"),Cancel),_localAnnual),_status);
        var dailyPanel=new StackPanel();dailyPanel.Children.Add(_moon);dailyPanel.Children.Add(_daily);
        page.Children.Add(Split(Card(Scroll(dailyPanel)),_annual));Content=page;
        _localAnnual.Checked+=(_,_)=>Reset();_localAnnual.Unchecked+=(_,_)=>Reset();
        _date.TextChanged+=(_,_)=>Reset();_site.SelectionChanged+=(_,_)=>{Reset();if(_site.SelectedIndex>=0)_siteChanged?.Invoke(SkyCalendar.Sites[_site.SelectedIndex].Id);};Refresh();
    }
    private bool Inputs(out DateOnly date,out SkyCalendar.Site site)
    {
        site=SkyCalendar.Sites[Math.Max(0,_site.SelectedIndex)];
        if(CalendarTools.TryParseCivilDate(_date.Text,out date)&&date.Year>=SkyCalendar.MinYear&&date.Year<=SkyCalendar.MaxYear)return true;
        _status.Text=T("Μη έγκυρη ημερομηνία ή εκτός 1800–2100.","Invalid date or outside 1800–2100.");return false;
    }
    private void Cancel(){var old=_work;_work=null;old?.Cancel();_status.Text=T("Ο υπολογισμός ακυρώθηκε.","Calculation cancelled.");}
    private void Reset(){Cancel();_annual.ItemsSource=null;_daily.Text="";_moon.Clear();_status.Text=T("Επιλέξτε υπολογισμό.","Choose a calculation.");}
    private void Refresh()
    {
        Reset();if(!Inputs(out var d,out var site))return;
        try{
            var day=SkyCalendar.ForDay(d,site);_moon.SetPhase(day.MoonPhaseDegrees,day.IlluminatedFraction);
            string Local(DateTime? t)=>t is DateTime value?SkyCalendar.Local(value,site).ToString("HH:mm"):"—";
            _daily.Text=$"{Civil(d)} · {site.Zone}\n\n{T("Ανατολή Ηλίου","Sunrise")}: {Local(day.SunriseUtc)}\n{T("Δύση Ηλίου","Sunset")}: {Local(day.SunsetUtc)}\n{T("Ανατολή Σελήνης","Moonrise")}: {Local(day.MoonriseUtc)}\n{T("Δύση Σελήνης","Moonset")}: {Local(day.MoonsetUtc)}\n{T("Φωτισμός Σελήνης","Moon illumination")}: {day.IlluminatedFraction:P1}\n{T("Φάση","Phase")}: {day.MoonPhaseDegrees:F1}°\n{T("Διάρκεια ημέρας","Day length")}: {day.Daylight?.ToString(@"hh\:mm")??"—"}";
            _status.Text=T("Τοπική ώρα · υπολογισμός από Astronomy Engine.","Local time · calculated by Astronomy Engine.");
        }catch(Exception ex) when(ex is ArgumentException or InvalidOperationException or TimeZoneNotFoundException){_status.Text=ex.Message;}
    }
    private static string FormatTime(DateTime t,SkyCalendar.Site site,bool local)
        =>local?SkyCalendar.Local(t,site).ToString("yyyy-MM-dd HH:mm")+" · "+site.Zone:t.ToString("yyyy-MM-dd HH:mm")+" UTC";
    private static string Kind(string kind)=>kind switch
    {
        "march"=>T("Εαρινή ισημερία","March equinox"),
        "june"=>T("Θερινό ηλιοστάσιο","June solstice"),
        "september"=>T("Φθινοπωρινή ισημερία","September equinox"),
        "december"=>T("Χειμερινό ηλιοστάσιο","December solstice"),
        "moon-0"=>T("Νέα Σελήνη","New moon"),
        "moon-1"=>T("Πρώτο τέταρτο","First quarter"),
        "moon-2"=>T("Πανσέληνος","Full moon"),
        "moon-3"=>T("Τελευταίο τέταρτο","Last quarter"),
        "solar-eclipse"=>T("Παγκόσμια ηλιακή έκλειψη","Global solar eclipse"),
        "lunar-eclipse"=>T("Παγκόσμια σεληνιακή έκλειψη","Global lunar eclipse"),
        "inferior-conjunction"=>T("Κατώτερη σύνοδος","Inferior conjunction"),
        "superior-conjunction"=>T("Ανώτερη σύνοδος","Superior conjunction"),
        "solar-conjunction"=>T("Σύνοδος με Ήλιο","Solar conjunction"),
        "opposition"=>T("Αντίθεση","Opposition"),
        _=>kind
    };
    private static string Detail(string value)=>value switch
    {
        "Total" or "total"=>T("Ολική","Total"),
        "Partial" or "partial"=>T("Μερική","Partial"),
        "Annular"=>T("Δακτυλιοειδής","Annular"),
        "Penumbral" or "penumbral"=>T("Παρασκιάς","Penumbral"),
        "Hybrid"=>T("Υβριδική","Hybrid"),
        "Mercury"=>T("Ερμής","Mercury"),"Venus"=>T("Αφροδίτη","Venus"),"Mars"=>T("Άρης","Mars"),
        "Jupiter"=>T("Δίας","Jupiter"),"Saturn"=>T("Κρόνος","Saturn"),"Uranus"=>T("Ουρανός","Uranus"),
        "Neptune"=>T("Ποσειδώνας","Neptune"),_=>value
    };
    private static string[] Annual(int year,SkyCalendar.Site site,CancellationToken ct,bool local=false)
    {
        var rows=new List<(DateTime At,string Text)>();
        string At(DateTime t)=>FormatTime(t,site,local);
        foreach(var e in SkyCalendar.ForYear(year,ct))
            rows.Add((e.Utc,$"{At(e.Utc)} · {Kind(e.Kind)} {Detail(e.Detail)}"));
        foreach(var e in SkyCalendar.LocalSolarForYear(year,site,ct))
            rows.Add((e.Peak.Utc,$"{At(e.Peak.Utc)} · {T("Τοπική ηλιακή έκλειψη","Local solar eclipse")} {Detail(e.Kind)}, {T("κάλυψη","obscuration")} {e.ObscuredFraction:P1}\n{At(e.Begin.Utc)} → {At(e.End.Utc)} · {T("ύψος μεγίστου","peak altitude")} {e.Peak.AltitudeDegrees:F1}°"));
        foreach(var e in SkyCalendar.LocalLunarForYear(year,site,ct))
            foreach(var p in e.Phases)
                {
                var visible=p.AboveHorizon.Count==0?T("Κάτω από ορίζοντα","Below horizon"):
                    string.Join("; ",p.AboveHorizon.Select(window=>$"{At(window.BeginUtc)} → {At(window.EndUtc)}"));
                rows.Add((p.BeginUtc,$"{At(e.PeakUtc)} · {T("Σεληνιακή","Lunar")} {Detail(p.Kind)}\n"+visible));
            }
        return rows.OrderBy(x=>x.At).Select(x=>x.Text).ToArray();
    }
    private async Task CalculateYearAsync()
    {
        Cancel();_annual.ItemsSource=null;if(!Inputs(out var date,out var site))return;
        var local=_localAnnual.IsChecked==true;var cts=new CancellationTokenSource();_work=cts;_status.Text=T("Υπολογισμός ετήσιων φαινομένων…","Calculating annual events…");
        try
        {
            await AnnualGate.WaitAsync(cts.Token);
            string[] rows;
            try{rows=await Task.Run(()=>Annual(date.Year,site,cts.Token,local),cts.Token);}
            finally{AnnualGate.Release();}
            if(_disposed||!ReferenceEquals(_work,cts))return;
            _annual.ItemsSource=rows;_status.Text=$"{rows.Length} {T("γραμμές","rows")} · {(local?site.Zone:"UTC")} · {T("Έτος επιλογής σε UTC · γεωμετρικός ορίζοντας, χωρίς έδαφος/καιρό.","Year selected in UTC · geometric horizon, no terrain/weather.")}";
        }
        catch(OperationCanceledException){}
        catch(Exception ex){if(!_disposed&&ReferenceEquals(_work,cts))_status.Text=ex.Message;}
        finally{if(ReferenceEquals(_work,cts))_work=null;cts.Dispose();}
    }
    internal bool IsEnglishUi=>_site.Items[0]?.ToString()=="Athens" && _daily.Text.Contains("Sunrise:");
    internal void RunSmoke()
    {
        _date.Text="21/06/2026";Refresh();
        if(!_daily.Text.Contains(T("Ανατολή Ηλίου:","Sunrise:"))||!_daily.Text.Contains(T("Φωτισμός","Moon illumination")))throw new Exception("Daily astronomy failed.");
        if(_moon.Visibility!=Visibility.Visible||_moon.Fraction<0||_moon.Fraction>1)throw new Exception("Moon schematic failed.");
        _date.Text="invalid";if(_moon.Visibility!=Visibility.Collapsed)throw new Exception("Stale moon schematic.");
        _date.Text="21/06/2026";Refresh();
        var rows=Annual(2026,SkyCalendar.Sites[0],CancellationToken.None);
        if(rows.Length<50||!rows.Any(x=>x.Contains(T("Πανσέληνος","Full moon"))))throw new Exception("Annual astronomy failed.");
        _annual.ItemsSource=rows;
        var local=FormatTime(new DateTime(2026,6,21,8,24,0,DateTimeKind.Utc),SkyCalendar.Sites[0],true);
        if(!local.Contains("11:24")||!local.Contains("Europe/Athens"))throw new Exception("Annual local time failed.");
        _localAnnual.IsChecked=true;if(_annual.ItemsSource is not null)throw new Exception("Stale annual time mode.");
        _localAnnual.IsChecked=false;
    }
    public void Dispose(){_disposed=true;Cancel();}
}
