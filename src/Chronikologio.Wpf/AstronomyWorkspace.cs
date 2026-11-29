using System.Windows;
using System.Windows.Controls;
using Chronikologio.Core;
using static Chronikologio.Wpf.WorkspaceUi;

namespace Chronikologio.Wpf;

internal sealed class AstronomyWorkspace : UserControl,IDisposable
{
    private static readonly SemaphoreSlim AnnualGate=new(1,1);
    private readonly TextBox _date=Input("Ημερομηνία",10);
    private readonly ComboBox _site=Combo("Τοποθεσία",new[]{"Αθήνα","Θεσσαλονίκη","Πάτρα","Ηράκλειο","Λευκωσία","Λεμεσός"});
    private readonly TextBlock _daily=Text(),_status=Text();
    private readonly ListBox _annual=List("Ετήσια αστρονομικά φαινόμενα");
    private CancellationTokenSource? _work;
    private bool _disposed;
    private readonly Action<string>? _siteChanged;
    public AstronomyWorkspace(DateOnly date,string siteId="athens",Action<string>? siteChanged=null)
    {
        _siteChanged=siteChanged;_date.Text=Civil(date);
        _site.SelectedIndex=Math.Max(0,Array.FindIndex(SkyCalendar.Sites.ToArray(),s=>s.Id==siteId));
        var page=Page("Αστρονομικό ημερολόγιο","Τοπικοί υπολογισμοί 1800–2100 · ενδεικτικές θέσεις στο επίπεδο της θάλασσας. Όχι πρόγνωση καιρού ή βοήθημα ναυσιπλοΐας.",
            Row(_date,_site,Button("Ημέρα",Refresh,true),Button("Έτος",()=>_ = CalculateYearAsync()),Button("Ακύρωση",Cancel)),_status);
        page.Children.Add(Split(Card(Scroll(_daily)),_annual));Content=page;
        _date.TextChanged+=(_,_)=>Reset();_site.SelectionChanged+=(_,_)=>{Reset();if(_site.SelectedIndex>=0)_siteChanged?.Invoke(SkyCalendar.Sites[_site.SelectedIndex].Id);};Refresh();
    }
    private bool Inputs(out DateOnly date,out SkyCalendar.Site site)
    {
        site=SkyCalendar.Sites[Math.Max(0,_site.SelectedIndex)];
        if(CalendarTools.TryParseCivilDate(_date.Text,out date)&&date.Year>=SkyCalendar.MinYear&&date.Year<=SkyCalendar.MaxYear)return true;
        _status.Text="Μη έγκυρη ημερομηνία ή εκτός 1800–2100.";return false;
    }
    private void Cancel(){var old=_work;_work=null;old?.Cancel();_status.Text="Ο υπολογισμός ακυρώθηκε.";}
    private void Reset(){Cancel();_annual.ItemsSource=null;_daily.Text="";_status.Text="Επιλέξτε υπολογισμό.";}
    private void Refresh()
    {
        Reset();if(!Inputs(out var d,out var site))return;
        try{
            var day=SkyCalendar.ForDay(d,site);
            string Local(DateTime? t)=>t is DateTime value?SkyCalendar.Local(value,site).ToString("HH:mm"):"—";
            _daily.Text=$"{Civil(d)} · {site.Zone}\n\nΑνατολή Ηλίου: {Local(day.SunriseUtc)}\nΔύση Ηλίου: {Local(day.SunsetUtc)}\nΑνατολή Σελήνης: {Local(day.MoonriseUtc)}\nΔύση Σελήνης: {Local(day.MoonsetUtc)}\nΦωτισμός Σελήνης: {day.IlluminatedFraction:P1}\nΦάση: {day.MoonPhaseDegrees:F1}°\nΔιάρκεια ημέρας: {day.Daylight?.ToString(@"hh\:mm")??"—"}";
            _status.Text="Τοπική ώρα · υπολογισμός από Astronomy Engine.";
        }catch(Exception ex) when(ex is ArgumentException or InvalidOperationException or TimeZoneNotFoundException){_status.Text=ex.Message;}
    }
    private static string Utc(DateTime t)=>t.ToString("yyyy-MM-dd HH:mm")+" UTC";
    private static string[] Annual(int year,SkyCalendar.Site site,CancellationToken ct)
    {
        var rows=new List<(DateTime At,string Text)>();
        foreach(var e in SkyCalendar.ForYear(year,ct))
            rows.Add((e.Utc,$"{Utc(e.Utc)} · {e.Kind} {e.Detail}"));
        foreach(var e in SkyCalendar.LocalSolarForYear(year,site,ct))
            rows.Add((e.Peak.Utc,$"{Utc(e.Peak.Utc)} · Τοπική ηλιακή έκλειψη {e.Kind}, κάλυψη {e.ObscuredFraction:P1}\n{Utc(e.Begin.Utc)} → {Utc(e.End.Utc)} · ύψος μεγίστου {e.Peak.AltitudeDegrees:F1}°"));
        foreach(var e in SkyCalendar.LocalLunarForYear(year,site,ct))
            foreach(var p in e.Phases)
                rows.Add((p.BeginUtc,$"{Utc(e.PeakUtc)} · Σεληνιακή {p.Kind}\n"+(p.AboveHorizon.Count==0?"Κάτω από ορίζοντα":string.Join("; ",p.AboveHorizon.Select(w=>$"{Utc(w.BeginUtc)} → {Utc(w.EndUtc)}")))));
        return rows.OrderBy(x=>x.At).Select(x=>x.Text).ToArray();
    }
    private async Task CalculateYearAsync()
    {
        Cancel();_annual.ItemsSource=null;if(!Inputs(out var date,out var site))return;
        var cts=new CancellationTokenSource();_work=cts;_status.Text="Υπολογισμός ετήσιων φαινομένων…";
        try
        {
            await AnnualGate.WaitAsync(cts.Token);
            string[] rows;
            try{rows=await Task.Run(()=>Annual(date.Year,site,cts.Token),cts.Token);}
            finally{AnnualGate.Release();}
            if(_disposed||!ReferenceEquals(_work,cts))return;
            _annual.ItemsSource=rows;_status.Text=$"{rows.Length} γραμμές · UTC · γεωμετρικός ορίζοντας, χωρίς έδαφος/καιρό.";
        }
        catch(OperationCanceledException){}
        catch(Exception ex){if(!_disposed&&ReferenceEquals(_work,cts))_status.Text=ex.Message;}
        finally{if(ReferenceEquals(_work,cts))_work=null;cts.Dispose();}
    }
    internal void RunSmoke()
    {
        _date.Text="21/06/2026";Refresh();
        if(!_daily.Text.Contains("Ανατολή Ηλίου:")||!_daily.Text.Contains("Φωτισμός"))throw new Exception("Daily astronomy failed.");
        var rows=Annual(2026,SkyCalendar.Sites[0],CancellationToken.None);
        if(rows.Length<50||!rows.Any(x=>x.Contains("moon-")))throw new Exception("Annual astronomy failed.");
        _annual.ItemsSource=rows;
    }
    public void Dispose(){_disposed=true;Cancel();}
}
