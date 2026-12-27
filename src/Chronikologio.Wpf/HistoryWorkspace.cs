using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Chronikologio.Core;
using static Chronikologio.Wpf.WorkspaceUi;

namespace Chronikologio.Wpf;

internal sealed class HistoryWorkspace : UserControl
{
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    private const int MaxQueryLength=300;
    private readonly HistoryCatalog _catalog;
    private readonly TextBox _query=Input(T("Αναζήτηση / ID","Search / ID"),MaxQueryLength,220),_from=Input(T("Από έτος","From year"),6,80),_to=Input(T("Έως έτος","To year"),6,80);
    private readonly ComboBox _kind=Combo(T("Είδος","Kind"),new[]{T("Όλα","All"),T("Γεγονότα","Events"),T("Γεννήσεις","Births"),T("Θάνατοι","Deaths")}),_region;
    private readonly string[] _regions;
    private readonly CheckBox _verified=Check(T("Επαληθευμένα","Verified"));
    private readonly ListBox _list=List(T("Ιστορική βιβλιοθήκη","History library"));
    private readonly TextBlock _detail=Text(),_status=Text();
    private readonly Button _copy,_sources,_sameYear,_sameName,_atlas,_sameSource;
    private readonly Action<string>? _searchAtlas;
    private readonly string? _authorityPath;
    private readonly CataloguePager _pager;
    private readonly ComboBox _period=Combo(T("Χρονολογικό διάστημα","Date range"),new[]{T("Επιλέξτε διάστημα","Choose range"),T("Προ Χριστού","BCE"),"1–499","500–1499","1500–1799","1800–1899","1900–1999","2000–9999"},160);
    private static readonly (int From,int To)[] Periods=[(-99999,-1),(1,499),(500,1499),(1500,1799),(1800,1899),(1900,1999),(2000,9999)];
    private readonly ComboBox _theme=Combo(T("Θεματική αναζήτηση","Topic search"),new[]{T("Όλα τα θέματα","All topics")}.Concat(HistoryCatalog.Themes.Select(x=>T(x.Greek,x.English))),220);
    private readonly CheckBox _timeline=Check(T("Χρονολόγιο","Timeline"));
    private readonly DataTemplate _timelineTemplate=BuildTimelineTemplate();
    private static DataTemplate BuildTimelineTemplate()
    {
        var frame=new FrameworkElementFactory(typeof(Border));
        frame.SetValue(Border.PaddingProperty,new Thickness(10,6,8,6));
        frame.SetValue(Border.BorderThicknessProperty,new Thickness(2,0,0,0));
        frame.SetValue(Border.MarginProperty,new Thickness(2,2,2,2));
        frame.SetResourceReference(Border.BorderBrushProperty,"OpsisAccentBrush");
        frame.SetBinding(System.Windows.Automation.AutomationProperties.NameProperty,new Binding(nameof(HistoryCatalog.Entry.ChronologyLabel)));
        var stack=new FrameworkElementFactory(typeof(StackPanel));
        FrameworkElementFactory Line(string path,double size,bool bold,string? brush=null)
        {
            var t=new FrameworkElementFactory(typeof(TextBlock));
            t.SetBinding(TextBlock.TextProperty,new Binding(path));
            t.SetValue(TextBlock.TextWrappingProperty,TextWrapping.Wrap);
            t.SetValue(TextBlock.FontSizeProperty,size);
            if(bold)t.SetValue(TextBlock.FontWeightProperty,FontWeights.SemiBold);
            if(brush is not null)t.SetResourceReference(TextBlock.ForegroundProperty,brush);
            return t;
        }
        stack.AppendChild(Line(nameof(HistoryCatalog.Entry.TimelineDateLabel),12,true,"OpsisAccentBrush"));
        stack.AppendChild(Line(nameof(HistoryCatalog.Entry.Title),15,true));
        stack.AppendChild(Line(nameof(HistoryCatalog.Entry.Region),12,false,"OpsisReadableMutedBrush"));
        frame.AppendChild(stack);
        var template=new DataTemplate(typeof(HistoryCatalog.Entry)){VisualTree=frame};
        template.Seal(); // WPF requires sealed FrameworkElementFactory before LoadContent (including smoke).
        return template;
    }
    private void SetTimelineMode(bool enabled)
    {
        var selected=_list.SelectedItem;
        if(enabled){_list.DisplayMemberPath="";_list.ItemTemplate=_timelineTemplate;}
        else{_list.ItemTemplate=null;_list.DisplayMemberPath=nameof(HistoryCatalog.Entry.Title);}
        if(selected is not null&&_list.Items.Contains(selected))_list.SelectedItem=selected;
    }
    private sealed record Filters(string Query,string Kind,int? From,int? To,bool Verified,string Region,string Theme="");
    private Filters? _active;
    private static readonly string[] Kinds=["all","event","birth","death"];
    public HistoryWorkspace(DayStore store,Action<string>? searchAtlas=null,string? authorityPath=null)
    {
        _searchAtlas=searchAtlas;_authorityPath=authorityPath;
        _atlas=Button(T("Αναζήτηση στον άτλαντα","Search atlas"),SearchAtlas);_atlas.IsEnabled=false;
        _atlas.ToolTip=T("Αναζήτηση του ενεργού όρου ως ονόματος τόπου, όχι πιστοποιημένη γεωγραφική σύνδεση.","Search the submitted term as a place name, not a verified geographic link.");
        _catalog=new HistoryCatalog(store,Loc.Language);
        _regions=new[]{""}.Concat(_catalog.Regions).ToArray();_region=Combo(T("Περιοχή","Region"),_regions.Select(x=>x==""?T("Όλες οι περιοχές","All regions"):x));
        _list.DisplayMemberPath="Title";_list.SelectionChanged+=(_,_)=>ShowDetail();
        _pager=new CataloguePager(RenderPage);
        _timeline.Checked+=(_,_)=>SetTimelineMode(true);
        _timeline.Unchecked+=(_,_)=>SetTimelineMode(false);
        _copy=Button(T("Αντιγραφή συνδέσμου","Copy link"),CopyLink);_sources=Button(T("Πηγές","Sources"),Sources);
        _sameYear=Button(T("Ίδιο έτος","Same year"),SameYear);
        _sameName=Button(T("Ίδιο όνομα","Same recorded name"),SameName);
        _sameSource=Button(T("Κοινή πηγή","Shared source"),SameSource);
        var page=Page(T("Ιστορική βιβλιοθήκη","History library"),T("Χρονολογημένα τεκμήρια από το υπάρχον DayStore · αρνητικά έτη για π.Χ. · ένδειξη επαλήθευσης όπως καταγράφεται.","Dated records from the existing DayStore · negative years for BCE · verification as recorded."),
            Row(_query,_kind,_region),Row(_from,_to,_verified,Button(T("Αναζήτηση","Search"),()=>Refresh(),true)),
            Row(_copy,_sources,_timeline,Button(T("Εκκαθάριση φίλτρων","Clear filters"),Reset),Button(T("Κουίζ χρονολογιών","Year quiz"),Quiz)),Row(_sameYear,_sameName,_sameSource,_atlas,Button(T("Ιστορικές ταυτότητες","Historical identities"),ShowAuthority)),Row(_period,Button(T("Εφαρμογή διαστήματος","Apply range"),ApplyPeriod)),Row(_theme,Button(T("Θεματικό χρονολόγιο","Topic timeline"),ApplyTheme),Button(T("Χρονική κατανομή","Chronology overview"),ShowChronology),Button(T("Ιστορική διαδρομή","Reading journey"),ShowJourney)),_pager.View,_status);
        page.Children.Add(Split(_list,Card(Scroll(_detail))));Content=page;
        System.Windows.Automation.AutomationProperties.SetLiveSetting(_status,System.Windows.Automation.AutomationLiveSetting.Polite);
        _query.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter&&System.Windows.Input.Keyboard.Modifiers==System.Windows.Input.ModifierKeys.None&&!e.IsRepeat){e.Handled=true;Refresh();}};
        foreach(var yearInput in new[]{_from,_to})
            yearInput.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter&&System.Windows.Input.Keyboard.Modifiers==System.Windows.Input.ModifierKeys.None&&!e.IsRepeat){e.Handled=true;Refresh();}};
        Refresh();
    }
    private void Reset(){_query.Text=_from.Text=_to.Text="";_kind.SelectedIndex=_region.SelectedIndex=_period.SelectedIndex=_theme.SelectedIndex=0;_verified.IsChecked=false;Refresh();}
    private void ShowJourney()
    {
        if(_active is not { } f){_status.Text=T("Εφαρμόστε πρώτα φίλτρα.","Apply filters first.");return;}
        var dialog=new HistoryJourneyWindow(_catalog,f.Query,f.From,f.To,f.Region,f.Theme,
            id=>OpenEntry(id),Window.GetWindow(this));
        dialog.ShowDialog();
    }
    private void ShowChronology()
    {
        if(_active is not { } f){_status.Text=T("Εφαρμόστε πρώτα φίλτρα αναζήτησης.","Apply search filters first.");return;}
        var profile=_catalog.Chronology(f.Query,f.Kind,f.From,f.To,f.Verified,f.Region,f.Theme);
        var dialog=new ChronologyWindow(profile,year=>{
            _query.Text=f.Query;_from.Text=_to.Text=year.ToString(CultureInfo.InvariantCulture);
            _kind.SelectedIndex=Array.IndexOf(Kinds,f.Kind);_region.SelectedIndex=Array.IndexOf(_regions,f.Region);
            _verified.IsChecked=f.Verified;_theme.SelectedIndex=f.Theme.Length==0?0:1+HistoryCatalog.Themes.ToList().FindIndex(t=>t.Id==f.Theme);
            _timeline.IsChecked=true;Refresh();
        },Window.GetWindow(this));
        dialog.ShowDialog();
    }
    private void ApplyTheme()
    {
        if(HistoryLink.TryParse(_query.Text,out _))_query.Text="";
        _timeline.IsChecked=true;Refresh();
    }
    private void ApplyPeriod()
    {
        if(_period.SelectedIndex<1||_period.SelectedIndex>Periods.Length)return;
        var (from,to)=Periods[_period.SelectedIndex-1];
        // Numeric date ranges, not inferred cultural classifications.
        if(HistoryLink.TryParse(_query.Text,out _))_query.Text="";
        _from.Text=from.ToString(CultureInfo.InvariantCulture);_to.Text=to.ToString(CultureInfo.InvariantCulture);
        _timeline.IsChecked=true;Refresh();
    }
    private bool Bounds(out int? a,out int? b)
    {
        static bool Year(string s,out int? n){n=null;if(string.IsNullOrWhiteSpace(s))return true;if(!int.TryParse(s,NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out var y)||y==0||y< -99999||y>9999)return false;n=y;return true;}
        a=b=null;return Year(_from.Text,out a)&&Year(_to.Text,out b)&&!(a.HasValue&&b.HasValue&&a>b);
    }
    private void Refresh()
    {
        _pager.Reset();_active=null;_atlas.IsEnabled=false;
        if(RejectOversizedQuery())return;
        if(HistoryLink.TryParse(_query.Text,out var id))
        {
            var entry=_catalog.FindById(id);SetRows(entry is null?[]:new[]{entry},entry is null?0:1);return;
        }
        if(!Bounds(out var a,out var b)){SetRows([],0);_status.Text=T("Μη έγκυρο εύρος ετών.","Invalid year range.");return;}
        _active=new(_query.Text,Kinds[Math.Max(0,_kind.SelectedIndex)],a,b,_verified.IsChecked==true,_regions[Math.Max(0,_region.SelectedIndex)],_theme.SelectedIndex>0?HistoryCatalog.Themes[_theme.SelectedIndex-1].Id:"");
        RenderPage();
    }
    private bool RejectOversizedQuery()
    {
        if(_query.Text.Length<=MaxQueryLength)return false;
        _active=null;_atlas.IsEnabled=false;SetRows([],0);
        _status.Text=T("Η αναζήτηση υπερβαίνει το επιτρεπόμενο μήκος.","Search exceeds the permitted length.");
        return true;
    }
    private void RenderPage()
    {
        if(_active is not { } f)return;
        bool bySource=HistoryCatalog.IsSourceQuery(f.Query);
        _atlas.IsEnabled=_searchAtlas is not null&&!string.IsNullOrWhiteSpace(f.Query)&&
            (!bySource||HistoryCatalog.SourceQueryUri(f.Query) is not null);
        var p=_catalog.Search(f.Query,f.Kind,f.From,f.To,f.Verified,_pager.Offset,CataloguePager.Size,f.Region,f.Theme);
        SetRows(p.Entries,p.Total);
        if(bySource)_status.Text+=" · "+(HistoryCatalog.SourceQueryUri(f.Query) is null
            ?T("Μη έγκυρη διεύθυνση HTTPS","Invalid HTTPS address")
            :T("Ακριβής κοινή πηγή · όχι απόδειξη ιστορικής σχέσης","Exact shared source · not proof of a historical relationship"));
        if(f.Theme.Length>0)_status.Text+=" · "+T("Αντιστοίχιση λέξεων, όχι πιστοποιημένη θεματική ταξινόμηση","Keyword matches, not verified topic classification");
    }
    private void SetRows(IReadOnlyList<HistoryCatalog.Entry> entries,int total)
    {
        _list.ItemsSource=entries;_list.SelectedIndex=entries.Count==0?-1:0;ShowDetail();_pager.Update(total,entries.Count);
        _status.Text=$"{total} {T("εγγραφές","records")}";
    }
    private void ShowDetail()
    {
        var selected=_list.SelectedItem as HistoryCatalog.Entry;
        _sameYear.IsEnabled=selected?.Year is int year&&year!=0&&year>=-99999&&year<=9999;
        _sameName.IsEnabled=selected is not null&&(selected.Kind is "birth" or "death");
        _copy.IsEnabled=selected is not null&&HistoryLink.IsValidId(selected.Key);
        _sources.IsEnabled=selected is not null&&selected.Sources.Any(s=>HistoryLink.SourceUri(s.Url) is not null);
        _sameSource.IsEnabled=_sources.IsEnabled;
        _detail.Text=selected is HistoryCatalog.Entry e
            ?$"{e.Title}\n{e.Day:D2}/{e.Month:D2} · {e.Year?.ToString()??"—"} · {e.Region}\n{e.Status?.ToString()??T("Χωρίς ένδειξη","Not indicated")}\n\n{e.Summary}\n\n{e.Details}\n\nID: {e.Key}\n"+string.Join("\n",e.Sources.Select(s=>s.Citation+"\n"+s.Url))
            :T("Δεν επιλέχθηκε τεκμήριο.","No record selected.");
        if(selected is not null&&_active is {Theme.Length:>0} f)
            _detail.Text+="\n\n"+T("Λέξεις θεματικής αντιστοίχισης: ","Matched topic keywords: ")+string.Join(", ",HistoryCatalog.ThemeMatches(selected,f.Theme));
    }
    internal string QueryText=>_query.Text;
    internal void SearchForTerm(string term)
    {
        // Literal cross-catalogue query, never interpret a place title as a deep link.
        _query.Text=term.Trim();_from.Text=_to.Text="";
        _kind.SelectedIndex=_region.SelectedIndex=_theme.SelectedIndex=_period.SelectedIndex=0;_verified.IsChecked=false;
        _pager.Reset();
        if(RejectOversizedQuery())return;
        _active=new(_query.Text,"all",null,null,false,"");RenderPage();
        if(!HistoryCatalog.IsSourceQuery(term))
            _status.Text+=" · "+T("Αντιστοιχίσεις κειμένου, όχι τεκμηριωμένες συνδέσεις","Text matches, not verified links");
    }
    private void SearchAtlas()
    {
        if(_searchAtlas is not null&&_active is { } f&&!string.IsNullOrWhiteSpace(f.Query))
        {
            if(HistoryCatalog.IsSourceQuery(f.Query))
            {
                if(HistoryCatalog.SourceQueryUri(f.Query) is Uri uri)_searchAtlas(uri.AbsoluteUri);
            }
            else _searchAtlas(f.Query.Trim());
        }
    }
    internal void SearchAtlasForSmoke()=>_atlas.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
    private void SameYear()
    {
        if(_list.SelectedItem is not HistoryCatalog.Entry e||e.Year is not int year||year==0||year< -99999||year>9999)return;
        _query.Text="";_from.Text=_to.Text=year.ToString(CultureInfo.InvariantCulture);
        _kind.SelectedIndex=_region.SelectedIndex=_theme.SelectedIndex=_period.SelectedIndex=0;_verified.IsChecked=false;
        _timeline.IsChecked=true;Refresh();
    }
    private void ShowAuthority()
    {
        var entry=_list.SelectedItem as HistoryCatalog.Entry;
        var query=entry?.Kind is "birth" or "death"?entry.Title:"";
        var dialog=new AuthorityReviewWindow(Window.GetWindow(this),_authorityPath,query);
        dialog.ShowDialog();
    }
    private void SameName()=>ShowReferences(false);
    private void SameSource()=>ShowReferences(true);
    private void ShowReferences(bool bySource)
    {
        if(_list.SelectedItem is not HistoryCatalog.Entry e)return;
        if(bySource?!e.Sources.Any(s=>HistoryLink.SourceUri(s.Url) is not null):e.Kind is not ("birth" or "death"))return;
        var list=List(bySource?T("Εγγραφές με κοινή πηγή","Shared-source records"):T("Εγγραφές με ίδιο όνομα","Same-name records"));
        list.DisplayMemberPath=nameof(HistoryCatalog.Entry.ChronologyLabel);
        var status=Text();
        var nodes=List(T("Κόμβοι κοινών πηγών","Shared source nodes"));
        nodes.DisplayMemberPath=nameof(HistoryCatalog.CitationNode.Label);
        var dialog=new Window{Title=bySource?T("Γράφος κοινών τεκμηρίων","Shared citation graph"):T("Συσχετίσεις ονόματος","Name references"),Width=bySource?1100:720,Height=650,MinWidth=500,MinHeight=360};
        DialogChrome.Attach(dialog,Window.GetWindow(this));
        var open=Button(T("Άνοιγμα τεκμηρίου","Open record"),()=>{if(list.SelectedItem is HistoryCatalog.Entry entry){dialog.Close();OpenEntry(entry.Key);}},true);
        open.IsEnabled=false;
        var evidence=Text();
        list.SelectionChanged+=(_,_)=>{open.IsEnabled=list.SelectedItem is HistoryCatalog.Entry;evidence.Text=bySource&&list.SelectedItem is HistoryCatalog.Entry other?string.Join("\n",HistoryCatalog.SharedSourceUrls(e,other)):"";};
        nodes.SelectionChanged+=(_,_)=>{
            list.ItemsSource=nodes.SelectedItem is HistoryCatalog.CitationNode node?node.Records:Array.Empty<HistoryCatalog.Entry>();
            list.SelectedIndex=list.Items.Count>0?0:-1;
            open.IsEnabled=list.SelectedIndex>=0;
        };
        CataloguePager? pager=null;
        void Render()
        {
            if(bySource)
            {
                var graph=_catalog.BuildCitationGraph(e.Key,pager!.Offset,CataloguePager.Size);
                nodes.ItemsSource=graph.Sources;nodes.SelectedIndex=graph.Sources.Count>0?0:-1;
                if(graph.Sources.Count==0){list.ItemsSource=Array.Empty<HistoryCatalog.Entry>();open.IsEnabled=false;evidence.Text="";}
                pager.Update(graph.Total,graph.PageRecords.Count);
                status.Text=$"{graph.PageRecords.Count}/{graph.Total} · "+graph.Sources.Count+" "+T("κοινές πηγές στη σελίδα","shared sources on this page");
                return;
            }
            var result=_catalog.SameRecordedName(e.Key,pager!.Offset,CataloguePager.Size);
            list.ItemsSource=result.Entries;list.SelectedIndex=result.Entries.Count==0?-1:0;
            open.IsEnabled=result.Entries.Count>0;
            pager.Update(result.Total,result.Entries.Count);
            status.Text=result.Total==0?T("Δεν βρέθηκαν άλλες εγγραφές.","No other records found."):$"{result.Total} · "+(bySource?T("Κοινές διευθύνσεις πηγής","Shared source URLs"):T("Πιθανές συσχετίσεις ονόματος","Candidate name references"));
        }
        pager=new CataloguePager(Render);
        var page=Page(dialog.Title,bySource?T("Κοινή διεύθυνση HTTPS, όχι απόδειξη ιστορικής σχέσης. Η πηγή μπορεί να περιλαμβάνει διαφορετικά τεκμήρια.","Shared HTTPS URL, not proof of a historical relationship. A source may cover unrelated records."):T("Ακριβής αντιστοίχιση καταγεγραμμένου ονόματος, όχι πιστοποίηση ταυτότητας. Ελέγξτε τις χρονολογίες και τις πηγές.","Exact recorded-name match, not identity verification. Check dates and sources."),Row(open,Button(T("Κλείσιμο","Close"),dialog.Close)),pager.View,status,evidence);
        if(bySource)
        {
            var root=new StackPanel();
            root.Children.Add(Text(T("Αρχική εγγραφή","Root record"),15));
            root.Children.Add(Text(e.ChronologyLabel,19));
            root.Children.Add(Text(e.Region));
            var graphBody=new DockPanel();
            var card=Card(root);DockPanel.SetDock(card,Dock.Top);graphBody.Children.Add(card);
            var legend=Text(T("Αρχική εγγραφή → κοινή πηγή HTTPS → συνδεδεμένες εγγραφές","Root record → shared HTTPS source → connected records"),16);
            legend.FontWeight=FontWeights.SemiBold;DockPanel.SetDock(legend,Dock.Top);graphBody.Children.Add(legend);
            graphBody.Children.Add(Split(nodes,list));page.Children.Add(graphBody);
        }
        else page.Children.Add(list);
        dialog.Content=new Border{Padding=new Thickness(16),Child=page};Render();
        dialog.ShowDialog();
    }
    private void CopyLink()
    {
        if(_list.SelectedItem is not HistoryCatalog.Entry e||!HistoryLink.IsValidId(e.Key))return;
        try{Clipboard.SetText(HistoryLink.Create(e.Key));_status.Text=T("Ο σύνδεσμος αντιγράφηκε.","Link copied.");}
        catch(System.Runtime.InteropServices.ExternalException){_status.Text=T("Το πρόχειρο δεν είναι διαθέσιμο.","Clipboard unavailable.");}
    }
    private void Sources()
    {
        if(_list.SelectedItem is not HistoryCatalog.Entry entry)return;
        if(!entry.Sources.Any(s=>HistoryLink.SourceUri(s.Url) is not null)){_status.Text=T("Δεν υπάρχουν έγκυρες HTTPS πηγές.","No valid HTTPS sources.");return;}
        EvidenceWorkspace.ShowDialogFor(Window.GetWindow(this),entry.Sources);
    }
    private void Quiz()
    {
        if(!Bounds(out var a,out var b)){_status.Text=T("Μη έγκυρο εύρος.","Invalid range.");return;}
        var questions=_catalog.CreateYearQuiz(10,Random.Shared,_regions[Math.Max(0,_region.SelectedIndex)],a,b);
        if(questions.Count==0){_status.Text=T("Δεν υπάρχουν αρκετά επαληθευμένα τεκμήρια για κουίζ.","Not enough verified records for a quiz.");return;}
        var owner=Window.GetWindow(this);var dialog=new QuizWindow(questions,owner);dialog.ShowDialog();
    }
    internal bool OpenEntry(string link)
    {
        if(!HistoryLink.TryParse(link,out var id))return false;
        _query.Text=HistoryLink.Create(id);Refresh();return _list.Items.Count==1;
    }
    private void RunJourneyFixtureSmoke()
    {
        // Explicitly synthetic UI-only catalogue in an isolated temporary directory.
        // Never installed, merged into the library or presented as historical evidence.
        var root=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"chron-journey-smoke-"+Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(root);
        try
        {
            var events=Enumerable.Range(1,3).Select(i=>new HistoricalEvent(1900+i,
                "SYNTHETIC UI TEST "+i,"Astronomy — test fixture, not a historical claim",null,
                "Fixture",Verification.Verified,new[]{new SourceRef("test","Synthetic only","https://example.invalid/fixture/"+i)})).ToArray();
            System.IO.File.WriteAllText(System.IO.Path.Combine(root,"01.json"),
                System.Text.Json.JsonSerializer.Serialize(new MonthFile("history","gregorian",1,new[]{new DayRecord(1,Events:events)})));
            var store=DayStore.Load(root);
            if(store.Errors.Count!=0)throw new Exception("Journey fixture catalogue failed.");
            var catalogue=new HistoryCatalog(store,Loc.Language);
            if(catalogue.BuildJourney("science").Stops.Count!=3)throw new Exception("Journey fixture must have three stops.");
            var dialog=new HistoryJourneyWindow(catalogue,"",null,null,"","science",_=>{},Window.GetWindow(this));
            try{dialog.RunSmoke("history-journey-fixture",true);}finally{dialog.Close();}
        }
        finally{System.IO.Directory.Delete(root,true);}
    }
    internal bool IsEnglishUi=>_kind.Items[0]?.ToString()=="All"&&_status.Text.Contains("records");
    internal void RunSmoke()
    {
        if(_list.Items.Count==0)throw new Exception("Empty catalogue.");
        var e=(HistoryCatalog.Entry)_list.Items[0];if(!OpenEntry(e.Key))throw new Exception("Could not open history ID.");
        if(_list.Items.Count!=1||((HistoryCatalog.Entry)_list.Items[0]).Key!=e.Key)throw new Exception("Exact history link failed.");
        _query.Text="";_kind.SelectedIndex=1;Refresh();
        if(_list.Items.Count==0||_list.Items.Cast<HistoryCatalog.Entry>().Any(x=>x.Kind!="event"))throw new Exception("Kind filter failed.");
        _from.Text="0";Refresh();if(_list.Items.Count!=0||_copy.IsEnabled||_sources.IsEnabled||_sameSource.IsEnabled)throw new Exception("History invalid filter state failed.");
        Reset();if(_list.Items.Count==0)throw new Exception("History reset failed.");
        SearchForTerm(new string('x',MaxQueryLength+1));
        if(_pager.Total!=0||_list.Items.Count!=0||_atlas.IsEnabled||_copy.IsEnabled||_sources.IsEnabled||_active is not null)
            throw new Exception("Oversized history cross-search admitted a query.");
        Reset();
        _query.Text=new string('x',MaxQueryLength+1);Refresh();
        if(_list.Items.Count!=0||_active is not null||_status.Text.Contains(_query.Text))
            throw new Exception("Oversized history input admitted a query.");
        Reset();
        var timelineSelection=_list.SelectedItem;
        _timeline.IsChecked=true;if(_list.ItemTemplate!=_timelineTemplate||_list.DisplayMemberPath!=""||!ReferenceEquals(_list.SelectedItem,timelineSelection))throw new Exception("Timeline display or selection failed.");
        if(_timelineTemplate.LoadContent() is not Border {Child:StackPanel stack}||stack.Children.Count!=3)throw new Exception("Timeline visual structure failed.");
        var first=(HistoryCatalog.Entry)_list.Items[0];
        if(!first.ChronologyLabel.StartsWith(first.TimelineDateLabel+" · ",StringComparison.Ordinal))throw new Exception("Timeline date label mismatch.");
        _timeline.IsChecked=false;if(_list.ItemTemplate is not null||_list.DisplayMemberPath!=nameof(HistoryCatalog.Entry.Title)||!ReferenceEquals(_list.SelectedItem,timelineSelection))throw new Exception("Timeline restore failed.");
        var dated=_catalog.Search("","all",1900,1999,false).Entries.FirstOrDefault();
        if(dated is not null)
        {
            if(!OpenEntry(dated.Key)||!_sameYear.IsEnabled)throw new Exception("Same-year action unavailable.");
            SameYear();
            if(!_timeline.IsChecked.GetValueOrDefault()||_list.Items.Count==0||_list.Items.Cast<HistoryCatalog.Entry>().Any(x=>x.Year!=dated.Year))
                throw new Exception("Same-year historical context failed.");
            _timeline.IsChecked=false;Reset();
        }
        _period.SelectedIndex=6;ApplyPeriod();
        if(_active is not {From:1900,To:1999}||_list.Items.Cast<HistoryCatalog.Entry>().Any(x=>x.Year is null||x.Year<1900||x.Year>1999))
            throw new Exception("History date range preset failed.");
        _timeline.IsChecked=false;Reset();
        var chronology=_catalog.Chronology("","all",null,null,false);
        if(chronology.Total!=_pager.Total||chronology.Years.Sum(y=>y.Total)+chronology.Unknown!=chronology.Total)throw new Exception("Chronology projection lost records.");
        // Use the most populated eligible real route, rather than assuming a
        // specific topic has verified dated records. Never promote source status.
        var actualTheme=HistoryCatalog.Themes.Select(t=>_catalog.BuildJourney(t.Id))
            .OrderByDescending(j=>j.Eligible).First();
        Console.WriteLine($"Journey real library: {actualTheme.ThemeId}, eligible={actualTheme.Eligible}, stops={actualTheme.Stops.Count}");
        var journey=new HistoryJourneyWindow(_catalog,"",null,null,"",actualTheme.ThemeId,_=>{},Window.GetWindow(this));
        try{journey.RunSmoke();}finally{journey.Close();}
        RunJourneyFixtureSmoke();
        var chart=new ChronologyWindow(chronology,_=>{},Window.GetWindow(this));
        try{chart.RunSmoke();}finally{chart.Close();}
        _theme.SelectedIndex=1;ApplyTheme();
        var topicExpected=_catalog.Search("","all",null,null,false,themeId:"science");
        if(_pager.Total!=topicExpected.Total||_active?.Theme!="science"||!_timeline.IsChecked.GetValueOrDefault()||
            !_list.Items.Cast<HistoryCatalog.Entry>().Select(x=>x.Key).SequenceEqual(topicExpected.Entries.Select(x=>x.Key)))
            throw new Exception("Topic timeline failed.");
        if(_list.Items.Count>0&&!_detail.Text.Contains(T("Λέξεις θεματικής αντιστοίχισης:","Matched topic keywords:")))throw new Exception("Topic evidence missing.");
        _timeline.IsChecked=false;Reset();
        var person=_catalog.Search("","birth",null,null,false).Entries.FirstOrDefault();
        if(person is not null)
        {
            if(!OpenEntry(person.Key)||!_sameName.IsEnabled)throw new Exception("Same-name action unavailable.");
            Reset();
        }
        if(_pager.Total>CataloguePager.Size)
        {
            int total=_pager.Total;
            _query.Text="nonexistent-fixture-query";_pager.NextForSmoke();
            if(_pager.Offset!=CataloguePager.Size||_pager.Total!=total||_list.Items.Count==0)throw new Exception("History page lost active filters.");
            _pager.PreviousForSmoke();if(_pager.Offset!=0)throw new Exception("History previous page failed.");
            Refresh();if(_pager.Total!=0||_list.Items.Count!=0)throw new Exception("New filter did not reset page.");
            Reset();
        }
        if(_authorityPath is not null&&System.IO.File.Exists(_authorityPath))
        {
            var authority=new AuthorityReviewWindow(Window.GetWindow(this),_authorityPath,"");
            try{authority.RunSmoke();}finally{authority.Close();}
        }
        var questions=_catalog.CreateYearQuiz(3,new Random(42));
        if(questions.Count==0)
        {
            // The real library is allowed to have no eligible verified questions.
            Quiz();
            if(!_status.Text.Contains(T("Δεν υπάρχουν αρκετά επαληθευμένα","Not enough verified")))throw new Exception("Empty quiz state failed.");
        }
        else if(questions.Any(q=>q.Evidence.Status!=Verification.Verified))throw new Exception("Unverified quiz evidence.");
        // UI-only synthetic fixtures, never added to DayStore or the public quiz.
        var fixtures=Enumerable.Range(1,3).Select(i=>new HistoryCatalog.QuizQuestion(
            new HistoryCatalog.Entry("synthetic-"+i,"event",1,1,1900+i,"SYNTHETIC UI TEST "+i,"Not a historical claim","",null,Array.Empty<SourceRef>(),null),
            new[]{1901,1902,1903,1904},1900+i)).ToArray();
        var quiz=new QuizWindow(fixtures,Window.GetWindow(this));try{quiz.RunSmoke();}finally{quiz.Close();}
    }
}

internal sealed class QuizWindow : Window
{
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    private readonly IReadOnlyList<HistoryCatalog.QuizQuestion> _questions;
    private readonly TextBlock _prompt=Text("",21),_feedback=Text(),_score=Text();
    private readonly StackPanel _choices=new();
    private readonly Button _next;
    private int _index,_correct;private bool _answered,_finished;
    public QuizWindow(IReadOnlyList<HistoryCatalog.QuizQuestion> questions,Window? owner)
    {
        _questions=questions;Title=T("Κουίζ χρονολογιών","Year quiz");Width=640;Height=550;MinWidth=480;MinHeight=420;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        DialogChrome.Attach(this,owner);
        _next=Button(T("Επόμενη","Next"),Advance,true);
        var p=new StackPanel{Margin=new Thickness(20)};
        foreach(var element in new UIElement[]{_score,_prompt,_choices,_feedback,Row(_next,Button(T("Κλείσιμο","Close"),Close))})p.Children.Add(element);
        Content=Scroll(p);ShowQuestion();
    }
    private void ShowQuestion()
    {
        var q=_questions[_index];_answered=false;_next.IsEnabled=false;_choices.Children.Clear();_feedback.Text="";
        _score.Text=$"{_index+1}/{_questions.Count} · {T("Σωστές","Correct")}: {_correct}";_prompt.Text=T("Ποιο έτος;\n","Which year?\n")+q.Evidence.Title;
        foreach(var year in q.Choices)_choices.Children.Add(Button(year.ToString(CultureInfo.InvariantCulture),()=>Answer(year)));
    }
    private void Answer(int year)
    {
        if(_answered||_finished)return;_answered=true;var q=_questions[_index];if(year==q.AnswerYear)_correct++;
        _score.Text=$"{_index+1}/{_questions.Count} · {T("Σωστές","Correct")}: {_correct}";
        _feedback.Text=(year==q.AnswerYear?T("Σωστά!","Correct!"):T("Λάθος επιλογή.","Incorrect choice."))+"\n"+$"{T("Σωστή απάντηση","Correct answer")}: {q.AnswerYear}\n{q.Evidence.Summary}\n"+string.Join("\n",q.Evidence.Sources.Select(s=>s.Citation+" "+s.Url));
        foreach(UIElement e in _choices.Children)e.IsEnabled=false;_next.IsEnabled=true;
    }
    private void Advance(){if(!_answered||_finished)return;if(++_index<_questions.Count)ShowQuestion();else{_finished=true;_prompt.Text=T("Ολοκληρώθηκε","Completed");_feedback.Text=$"{_correct}/{_questions.Count}";_choices.Children.Clear();_next.IsEnabled=false;}}
    internal void RunSmoke()
    {
        Advance();if(_index!=0||_next.IsEnabled)throw new Exception("Quiz advanced before answer.");
        for(int i=0;i<_questions.Count;i++){var q=_questions[i];Answer(i==0?q.Choices.First(y=>y!=q.AnswerYear):q.AnswerYear);Answer(q.AnswerYear);if(_correct!=i||!_next.IsEnabled)throw new Exception("Quiz scoring failed.");Advance();}
        Advance();Answer(0);if(!_finished||_index!=_questions.Count||_correct!=_questions.Count-1||_next.IsEnabled)throw new Exception("Quiz completion failed.");
    }
}
