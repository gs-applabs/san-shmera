using System.Windows;
using System.Windows.Controls;
using Chronikologio.Core;
using static Chronikologio.Wpf.WorkspaceUi;

namespace Chronikologio.Wpf;

internal sealed class HistoryJourneyWindow:Window
{
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    private readonly HistoryCatalog _catalog;
    private readonly string _query,_region;
    private readonly int? _from,_to;
    private readonly Action<string> _openEntry;
    private readonly ComboBox _themes=Combo(T("Θέμα","Topic"),HistoryCatalog.Themes.Select(t=>T(t.Greek,t.English)),260);
    private readonly ListBox _stops=List(T("Στάσεις ανάγνωσης","Reading stops"));
    private readonly TextBlock _count=Text(),_detail=Text();
    private readonly StackPanel _gaps=new(){Margin=new Thickness(10)};
    private readonly List<Button> _gapButtons=new();
    private readonly ProgressBar _progress=new(){Minimum=0,Height=8,Margin=new Thickness(0,4,0,8)};
    private readonly Button _previous,_next,_sources,_open;
    private HistoryCatalog.Journey? _journey;
    internal HistoryJourneyWindow(HistoryCatalog catalog,string query,int? from,int? to,string region,string theme,Action<string> openEntry,Window? owner)
    {
        _catalog=catalog;_query=query;_from=from;_to=to;_region=region;_openEntry=openEntry;
        Title=T("Θεματικές ιστορικές διαδρομές","Thematic history journeys");
        Width=1040;Height=740;MinWidth=650;MinHeight=480;DialogChrome.Attach(this,owner);
        _previous=Button(T("Προηγούμενη στάση","Previous stop"),()=>_stops.SelectedIndex--);
        _next=Button(T("Επόμενη στάση","Next stop"),()=>_stops.SelectedIndex++);
        _sources=Button(T("Πηγές","Sources"),()=>{if(Selected is {} s)EvidenceWorkspace.ShowDialogFor(this,s.Record.Sources);});
        _open=Button(T("Άνοιγμα πλήρους εγγραφής","Open full record"),()=>{if(Selected is not {} s)return;_openEntry(s.Record.Key);Close();},true);
        _stops.DisplayMemberPath=nameof(HistoryCatalog.JourneyStop.Label);
        _stops.SelectionChanged+=(_,_)=>Detail();
        var page=Page(Title,T("Διαδρομή ανάγνωσης έως 12 χρονολογημένων και επαληθευμένων γεγονότων. Επιλογή βάσει καταγεγραμμένων λέξεων και χρονικής σειράς· όχι ιστορική αιτιότητα ή γεωγραφική διαδρομή.","Reading route of up to 12 dated, verified events. Selected by recorded keywords and chronological order, not causal history or a geographic route."),
            Row(_themes,_previous,_next,_sources,_open,Button(T("Κλείσιμο","Close"),Close)),_count,_progress);
        var right=new StackPanel();
        right.Children.Add(_detail);
        right.Children.Add(Text(T("Χρονικά διαστήματα μεταξύ στάσεων","Year gaps between stops"),18));
        right.Children.Add(Text(T("Μήκος ράβδου: διαφορά καταγεγραμμένων ετών, όχι ακριβής διάρκεια ούτε ιστορική αιτιότητα. Επιλέξτε διάστημα για μετάβαση στη δεύτερη στάση.",
            "Bar length: difference between recorded year labels, not exact elapsed time or historical causation. Select an interval to jump to its second stop."),12));
        right.Children.Add(_gaps);
        page.Children.Add(Split(_stops,Card(Scroll(right))));Content=page;
        _themes.SelectedIndex=Math.Max(0,HistoryCatalog.Themes.ToList().FindIndex(t=>t.Id==theme));
        _themes.SelectionChanged+=(_,_)=>Refresh();
        Refresh();
    }
    private HistoryCatalog.JourneyStop? Selected=>_stops.SelectedItem as HistoryCatalog.JourneyStop;
    private void Refresh()
    {
        if(_themes.SelectedIndex<0)return;
        _journey=_catalog.BuildJourney(HistoryCatalog.Themes[_themes.SelectedIndex].Id,_query,_from,_to,_region);
        _stops.ItemsSource=_journey.Stops;_stops.SelectedIndex=_journey.Stops.Count>0?0:-1;
        DrawGaps();Detail();
    }
    private void DrawGaps()
    {
        _gaps.Children.Clear();_gapButtons.Clear();
        if(_journey is null||_journey.Stops.Count<2)return;
        var stops=_journey.Stops;
        var values=Enumerable.Range(1,stops.Count-1)
            .Select(i=>HistoryCatalog.JourneyYearGap(stops[i-1].Record.Year!.Value,stops[i].Record.Year!.Value)).ToArray();
        long maximum=Math.Max(1L,values.Max());
        for(int i=1;i<stops.Count;i++)
        {
            int index=i;
            var caption=$"{i} → {i+1} · {values[i-1]} "+T("έτη","years");
            var button=Button(caption,()=>{_stops.SelectedIndex=index;_stops.ScrollIntoView(stops[index]);});
            button.HorizontalAlignment=HorizontalAlignment.Stretch;
            _gapButtons.Add(button);_gaps.Children.Add(button);
            var bar=new ProgressBar{Minimum=0,Maximum=maximum,Value=values[i-1],Height=8,Margin=new Thickness(0,0,0,7)};
            bar.SetResourceReference(Control.ForegroundProperty,"OpsisAccentBrush");
            System.Windows.Automation.AutomationProperties.SetName(bar,caption);
            _gaps.Children.Add(bar);
        }
    }

    private void Detail()
    {
        var selected=Selected;int total=_journey?.Stops.Count??0;
        _count.Text=$"{total} "+T("στάσεις από","stops from")+" "+(_journey?.Eligible??0)+" "+T("επιλέξιμες εγγραφές","eligible records");
        _progress.Maximum=Math.Max(1,total);_progress.Value=_stops.SelectedIndex+1;
        _previous.IsEnabled=_stops.SelectedIndex>0;_next.IsEnabled=selected!=null&&_stops.SelectedIndex<total-1;
        _sources.IsEnabled=_open.IsEnabled=selected!=null;
        for(int i=0;i<_gapButtons.Count;i++)
            _gapButtons[i].FontWeight=_stops.SelectedIndex==i+1?FontWeights.SemiBold:FontWeights.Normal;
        if(selected==null){_detail.Text=T("Δεν υπάρχουν επαρκή επαληθευμένα τεκμήρια για τα φίλτρα.","No eligible verified evidence for these filters.");return;}
        var e=selected.Record;
        _detail.Text=$"{_stops.SelectedIndex+1}/{total} · {e.TimelineDateLabel}\n\n{e.Title}\n\n{e.Summary}\n\n"+
            T("Περιοχή: ","Region: ")+e.Region+"\n"+
            T("Λέξεις αντιστοίχισης: ","Matched terms: ")+string.Join(", ",selected.MatchedTerms)+"\n\n"+
            T("Πηγές της καταγεγραμμένης εγγραφής:","Sources of the recorded entry:")+"\n"+string.Join("\n",e.Sources.Select(s=>s.Url));
    }
    internal void RunSmoke(string renderName="history-journey",bool requirePopulated=false)
    {
        if(_journey is null||_stops.Items.Count!=_journey.Stops.Count)throw new Exception("Journey not loaded.");
        if(_journey.Stops.Count==0)
        {
            if(requirePopulated||_open.IsEnabled||_sources.IsEnabled||_next.IsEnabled||_previous.IsEnabled||_progress.Value!=0)
                throw new Exception("Empty journey state failed.");
            // The real empty state is valid evidence, not a populated route.
        }
        else
        {
            _stops.SelectedIndex=_journey.Stops.Count-1;
            if(_next.IsEnabled||!_sources.IsEnabled||_progress.Value!=_journey.Stops.Count)throw new Exception("Journey navigation failed.");
            _stops.SelectedIndex=0;
            if(_previous.IsEnabled)throw new Exception("Journey start failed.");
            if(_gapButtons.Count!=_journey.Stops.Count-1)throw new Exception("Journey gap chart mismatch.");
            if(_gapButtons.Count>0)
            {
                _gapButtons[^1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if(_stops.SelectedIndex!=_journey.Stops.Count-1)throw new Exception("Journey interval navigation failed.");
                _stops.SelectedIndex=0;
            }
        }
        if(Environment.GetEnvironmentVariable("CHRON_R5_DIALOG_RENDER_DIR") is {Length:>0} dir)
            DialogRenderEvidence.Capture(this,dir,renderName);
    }
}
