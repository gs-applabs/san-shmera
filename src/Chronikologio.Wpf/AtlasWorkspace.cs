using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Chronikologio.Core;
using Microsoft.Win32;
using static Chronikologio.Wpf.WorkspaceUi;

namespace Chronikologio.Wpf;
internal sealed class AtlasWorkspace:UserControl
{
    private AtlasCatalog? _catalog;
    private string? _packRoot;
    // Distinct built-in modern reference layer; never admitted as a Pleiades record.
    private sealed record LiteraryRow(AtlasCatalog.Place Point,string Author,string Birthplace,string[] Aliases);
    private static readonly LiteraryRow[] LiteraryRows=[
        new(new AtlasCatalog.Place("literary-1","Victor Hugo — Μπεζανσόν","https://maisonvictorhugo.besancon.fr/en/maison-victor-hugo-2/","PGK author birthplace; approximate modern city coordinates; source review pending","approximate",47.24,6.02,null,null),"Victor Hugo","Μπεζανσόν",["Victor Hugo","Ουγκώ","Βίκτωρ Ουγκώ","Βικτόρ Ουγκώ","Βίκτορ Ουγκώ","Hugo, Victor"]),
        new(new AtlasCatalog.Place("literary-2","Honoré de Balzac — Τουρ","https://www.maisondebalzac.paris.fr/vocabulaire/furne/biographie.htm","PGK author birthplace; approximate modern city coordinates; source review pending","approximate",47.39,.69,null,null),"Honoré de Balzac","Τουρ",["Honoré de Balzac","Balzac, Honoré de","Ονορέ ντε Μπαλζάκ","Ονορέ Μπαλζάκ","Μπαλζάκ"]),
        new(new AtlasCatalog.Place("literary-3","Émile Zola — Παρίσι","https://www.emilezolasocietylondon.org.uk/about-zola/biography.html","PGK author birthplace; approximate modern city coordinates; source review pending","approximate",48.86,2.35,null,null),"Émile Zola","Παρίσι",["Émile Zola","Zola, Émile","Εμίλ Ζολά","Αιμίλιος Ζολά","Ζολά"]),
        new(new AtlasCatalog.Place("literary-4","William Wordsworth — Κόκερμαουθ","https://www.poetryfoundation.org/poets/william-wordsworth","PGK author birthplace; approximate modern city coordinates; source review pending","approximate",54.66,-3.36,null,null),"William Wordsworth","Κόκερμαουθ",["William Wordsworth","Γουίλιαμ Γουόρντσγουορθ","Wordsworth, William"]),
        new(new AtlasCatalog.Place("literary-5","Lord Byron — Λονδίνο","https://www.poetryfoundation.org/poets/lord-byron","PGK author birthplace; approximate modern city coordinates; source review pending","approximate",51.51,-.13,null,null),"Lord Byron","Λονδίνο",["Lord Byron","George Gordon Byron","Λόρδος Βύρων","Λόρδος Μπάιρον","Βύρων"]),
        new(new AtlasCatalog.Place("literary-6","John Keats — Λονδίνο","https://keatsfoundation.com/about-keats/","PGK author birthplace; approximate modern city coordinates; source review pending","approximate",51.51,-.13,null,null),"John Keats","Λονδίνο",["John Keats","Keats, John","Τζον Κητς","Τζον Κιτς"]),
        new(new AtlasCatalog.Place("literary-7","Percy Bysshe Shelley — Χόρσαμ (περιοχή)","https://poets.org/poet/percy-bysshe-shelley","PGK author birthplace; approximate modern city coordinates; source review pending","approximate",51.06,-.33,null,null),"Percy Bysshe Shelley","Χόρσαμ (περιοχή)",["Percy Bysshe Shelley","Shelley, Percy Bysshe","Πέρσι Μπις Σέλεϊ"]),
        new(new AtlasCatalog.Place("literary-8","Edgar Allan Poe — Βοστώνη","https://www.poetryfoundation.org/articles/69390/the-philosophy-of-composition","PGK author birthplace; approximate modern city coordinates; source review pending","approximate",42.36,-71.06,null,null),"Edgar Allan Poe","Βοστώνη",["Edgar Allan Poe","Poe, Edgar Allan","Έντγκαρ Άλαν Πόε","Έντγκαρ Άλλαν Πόε","Εντγκαρ Αλαν Ποε"]),
        new(new AtlasCatalog.Place("literary-9","Emily Dickinson — Άμχερστ","https://www.emilydickinsonmuseum.org/emily-dickinson/biography/emily-dickinson-her-childhood-and-youth-1830-1855/","PGK author birthplace; approximate modern city coordinates; source review pending","approximate",42.37,-72.52,null,null),"Emily Dickinson","Άμχερστ",["Emily Dickinson","Dickinson, Emily","Έμιλι Ντίκινσον","Έμιλυ Ντίκινσον"]),
        new(new AtlasCatalog.Place("literary-10","Franz Kafka — Πράγα","https://kafkamuseum.cz/en/timeline","PGK author birthplace; approximate modern city coordinates; source review pending","approximate",50.08,14.44,null,null),"Franz Kafka","Πράγα",["Franz Kafka","Kafka, Franz","Φραντς Κάφκα","Φραντς Κάφκα"]),
        new(new AtlasCatalog.Place("literary-11","Arthur Conan Doyle — Εδιμβούργο","https://www.english-heritage.org.uk/visit/blue-plaques/arthur-conan-doyle/","PGK author birthplace; approximate modern city coordinates; source review pending","approximate",55.95,-3.19,null,null),"Arthur Conan Doyle","Εδιμβούργο",["Arthur Conan Doyle","Sir Arthur Conan Doyle","Doyle, Arthur Conan","Άρθουρ Κόναν Ντόιλ","Αρθούρος Κόναν Ντόιλ","Άρθουρ Κόναν Ντόυλ","Arthur Ignatius Conan Doyle"]),
        new(new AtlasCatalog.Place("literary-12","Maurice Leblanc — Ρουέν","https://catalogue.bnf.fr/ark%3A/12148/cb11911878f","PGK author birthplace; approximate modern city coordinates; source review pending","approximate",49.44,1.10,null,null),"Maurice Leblanc","Ρουέν",["Maurice Leblanc","Leblanc, Maurice","Μωρίς Λεμπλάν","Μορίς Λεμπλάν","Μωρίς Λεμπλάνκ"]),
        new(new AtlasCatalog.Place("literary-13","G. K. Chesterton — Κένσινγκτον (Λονδίνο)","https://www.rlf.org.uk/estate/gilbert-keith-g-k-chesterton/","PGK author birthplace; approximate modern city coordinates; source review pending","approximate",51.50,-.19,null,null),"G. K. Chesterton","Κένσινγκτον (Λονδίνο)",["G. K. Chesterton","G.K. Chesterton","Gilbert Keith Chesterton","Chesterton, G. K.","Γκίλμπερτ Κιθ Τσέστερτον","Γ. Κ. Τσέστερτον"]),
        new(new AtlasCatalog.Place("literary-14","H. G. Wells — Μπρόμλεϊ","https://www.penguinrandomhouse.com/authors/2140115/h-g-wells/","PGK author birthplace; approximate modern city coordinates; source review pending","approximate",51.40,.02,null,null),"H. G. Wells","Μπρόμλεϊ",["H. G. Wells","H.G. Wells","Herbert George Wells","Wells, H. G.","Χέρμπερτ Τζορτζ Γουέλς","Χ. Τζ. Γουέλς","Χ. Γ. Γουέλς"]),
        new(new AtlasCatalog.Place("literary-15","Jules Verne — Νάντη","https://www.mopop.org/sffhof/jules-verne","PGK author birthplace; approximate modern city coordinates; source review pending","approximate",47.22,-1.55,null,null),"Jules Verne","Νάντη",["Jules Verne","Verne, Jules","Ιούλιος Βερν","Ιούλιος Βερνέ","Ιούλιος Βέρνη","Ιούλιος Βέρν"]),
        new(new AtlasCatalog.Place("literary-16","Alexandre Dumas — Βιλέ-Κοτερέ","https://jacksonbibliography.library.utoronto.ca/author/details/dumas-alexander/4387","PGK author birthplace; approximate modern city coordinates; source review pending","approximate",49.25,3.09,null,null),"Alexandre Dumas","Βιλέ-Κοτερέ",["Alexandre Dumas","Alexandre Dumas père","Dumas, Alexandre","Alexandre Davy de la Pailleterie","Αλέξανδρος Δουμάς","Αλέξανδρος Δουμάς (πατήρ)","Αλέξανδρος Δουμάς (πατέρας)"])
    ];
    // Keep ancient and literary catalogue queries separate; switching layers
    // must not discard the user's search or silently apply an ancient date.
    private string _ancientQuery="",_ancientYear="",_literaryQuery="";
    private bool _lastLiteraryMode;
    private readonly ComboBox _layer=new(){MinWidth=180};
    private bool LiteraryMode=>_layer.SelectedIndex==1;
    private LiteraryRow? SelectedLiterary=>_list.SelectedItem is AtlasCatalog.Place p?LiteraryRows.FirstOrDefault(r=>r.Point.Id==p.Id):null;
    private static Uri? LiterarySource(LiteraryRow? row)=>row is not null&&Uri.TryCreate(row.Point.Uri,UriKind.Absolute,out var uri)&&uri.Scheme=="https"&&uri.IsDefaultPort&&uri.UserInfo.Length==0?uri:null;
    private const int MaxQueryLength=2048;
    private string _attribution="";
    private bool _verifiedPack;
    private readonly CataloguePager _pager;
    private readonly Button _evidence,_history,_historySource;
    private readonly Action<string>? _searchHistory;
    private string _activeQuery="";private int? _activeYear;
    private readonly TextBox _query=Input(T("Τόπος","Place"),150,220),_year=Input(T("Έτος","Year"),7,90);
    private readonly ListBox _list=List(T("Τόποι","Places"));
    private readonly TextBlock _detail=Text(),_status=Text(),_source=Text();
    private readonly Slider _timeSlider=new(){MinWidth=180,Width=240,IsSnapToTickEnabled=true,TickFrequency=1,SmallChange=1,LargeChange=10};
    private readonly TextBlock _temporalCoverage=Text(),_sliderLabel=Text();
    private bool _syncTimeSlider;
    private readonly AtlasMap _map=new(){MinHeight=240};
    private readonly TextBlock _mapStatus=Text(),_mapPageStatus=Text();
    private readonly Button _fitPage,_centerPlace,_copyPoint;
    private void SetMapPage(IReadOnlyList<AtlasCatalog.Place> rows)
    {
        _map.SetPlaces(rows);
        int mapped=rows.Count(AtlasMap.HasPoint);
        _fitPage.IsEnabled=mapped>0;
        _mapPageStatus.Text=T("Τρέχουσα σελίδα: ","Current page: ")+mapped+" / "+rows.Count+T(" με συντεταγμένες · "," with coordinates · ")+(rows.Count-mapped)+T(" χωρίς θέση"," without location");
        _map.FitPage();
    }
    private void CopyPoint()
    {
        if(_list.SelectedItem is not AtlasCatalog.Place p||!AtlasMap.HasPoint(p))return;
        try{Clipboard.SetText(p.Latitude!.Value.ToString("R",CultureInfo.InvariantCulture)+", "+p.Longitude!.Value.ToString("R",CultureInfo.InvariantCulture));_status.Text=T("Αντιγράφηκαν οι συντεταγμένες WGS84.","WGS84 coordinates copied.");}
        catch(System.Runtime.InteropServices.ExternalException){_status.Text=T("Μη διαθέσιμο πρόχειρο.","Clipboard unavailable.");}
    }
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    public AtlasWorkspace(string? root=null,Action<string>? searchHistory=null)
    {
        _searchHistory=searchHistory;
        _fitPage=Button(T("Όλα τα σημεία σελίδας","Fit page points"),()=>_map.FitPage());_fitPage.IsEnabled=false;
        _centerPlace=Button(T("Εστίαση επιλογής","Center selection"),_map.CenterSelected);_centerPlace.IsEnabled=false;
        _copyPoint=Button(T("Αντιγραφή WGS84","Copy WGS84"),CopyPoint);_copyPoint.IsEnabled=false;
        _history=Button(T("Αναζήτηση στην ιστορία","Search history"),SearchHistory);_history.IsEnabled=false;
        _history.ToolTip=T("Αναζήτηση του τίτλου του τόπου ως κείμενο, όχι τεκμηριωμένη ιστορική σύνδεση.","Search the place title as text, not a verified historical link.");
        _historySource=Button(T("Ιστορία με κοινή πηγή","History by shared source"),SearchHistorySource);
        _historySource.IsEnabled=false;
        _historySource.ToolTip=T("Μόνο εγγραφές που παραπέμπουν στην ίδια ακριβώς διεύθυνση HTTPS. Δεν αποδεικνύεται ιστορική σχέση.",
            "Only records citing the exact same HTTPS address. No historical relationship is proven.");
        _pager=new CataloguePager(RenderPage);_evidence=Button(T("Πηγή τόπου","Place source"),OpenEvidence);_evidence.IsEnabled=false;
        _layer.ItemsSource=new[]{T("Αρχαίοι τόποι","Ancient places"),T("Τόποι γέννησης συγγραφέων","Authors’ birthplaces")};_layer.SelectedIndex=0;
        System.Windows.Automation.AutomationProperties.SetName(_layer,T("Θεματικό επίπεδο άτλαντα","Atlas layer"));
        System.Windows.Automation.AutomationProperties.SetName(_timeSlider,T("Χρονικό φίλτρο έτους","Historical year filter"));
        System.Windows.Automation.AutomationProperties.SetHelpText(_timeSlider,T("Επιλέξτε έτος και πατήστε Αναζήτηση. Δεν υπάρχει έτος μηδέν.","Choose a year, then press Search. There is no year zero."));
        _timeSlider.IsEnabled=false;
        _timeSlider.ValueChanged+=(_,_)=>SelectSliderYear();
        var page=Page(T("Ιστορικός και πολιτιστικός άτλας","Historical and cultural atlas"),T("Τοπικό Pleiades GIS places.csv. Σημεία αναφοράς, όχι ακριβή αρχαία σύνορα. Αυτόματη φόρτωση διαθέσιμου πακέτου δεδομένων. Προαιρετική εισαγωγή WGS84.","Local Pleiades GIS places.csv. Representative points, not exact ancient boundaries. Loads the available data pack. Optional WGS84 import."),
            Row(_layer,Button(T("Άνοιγμα CSV","Open CSV"),Open,true),_query,_year,Button(T("Αναζήτηση","Search"),Refresh),_evidence,Button(T("Εκκαθάριση φίλτρων","Clear filters"),ClearFilters)),Row(_history,_historySource,Button(T("Μεταβολές πηγών","Source revisions"),OpenRevisions)),Row(_timeSlider,_sliderLabel),_temporalCoverage,_pager.View,_source,_status);
        _source.SetResourceReference(TextBlock.ForegroundProperty,"OpsisTextMutedBrush");
        _list.DisplayMemberPath="Title";_list.SelectionChanged+=(_,_)=>Detail();
        System.Windows.Automation.AutomationProperties.SetName(_map,T("Χάρτης τόπων","Places map"));
        System.Windows.Automation.AutomationProperties.SetHelpText(_map,T("Κλικ σε σημείο ή επιλογή στη λίστα. Βέλη: μετακίνηση, +/−: ζουμ, Home: κόσμος, End: σημεία σελίδας.","Click a point or select from the list. Arrows: pan, +/−: zoom, Home: world, End: fit page."));
        _map.PlacePicked+=place=>{_list.SelectedItem=place;_list.ScrollIntoView(place);};
        var right=new Grid();
        right.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        right.RowDefinitions.Add(new RowDefinition{Height=new GridLength(3,GridUnitType.Star)});
        right.RowDefinitions.Add(new RowDefinition{Height=new GridLength(2,GridUnitType.Star)});
        var toolbar=new StackPanel();
        var zoomIn=Button("+",()=>_map.Zoom(2));var zoomOut=Button("−",()=>_map.Zoom(0.5));
        System.Windows.Automation.AutomationProperties.SetName(zoomIn,T("Μεγέθυνση χάρτη","Zoom map in"));
        System.Windows.Automation.AutomationProperties.SetName(zoomOut,T("Σμίκρυνση χάρτη","Zoom map out"));
        toolbar.Children.Add(Row(Button(T("Ακτογραμμή","Coastline"),OpenCoast),zoomIn,zoomOut,_centerPlace,_fitPage,Button(T("Επαναφορά","Reset"),_map.Reset),_copyPoint));
        System.Windows.Automation.AutomationProperties.SetLiveSetting(_mapPageStatus,System.Windows.Automation.AutomationLiveSetting.Polite);
        toolbar.Children.Add(_mapPageStatus);
        _mapStatus.Text=T("Χωρίς ακτογραμμή · κύκλοι: αβέβαιη θέση","No coastline · hollow points: uncertain location");toolbar.Children.Add(_mapStatus);
        right.Children.Add(toolbar);Grid.SetRow(_map,1);right.Children.Add(_map);
        var detail=Card(Scroll(_detail));Grid.SetRow(detail,2);right.Children.Add(detail);
        page.Children.Add(Split(_list,right));Content=page;
        _query.MaxLength=MaxQueryLength;
        _year.MaxLength=11;
        _query.ToolTip=T("Όνομα χωρίς τόνους, ακριβές ID ή πλήρης διεύθυνση Pleiades.","Accent-insensitive name, exact ID or full Pleiades URL.");
        _query.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter)Refresh();};
        _year.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter)Refresh();};
        _status.Text=T("Δεν έχει φορτωθεί κατάλογος τόπων. Ανοίξτε αρχείο CSV.","No places catalogue loaded. Open a CSV file.");
        _layer.SelectionChanged+=(_,_)=>{
            if(_lastLiteraryMode)_literaryQuery=_query.Text;
            else{_ancientQuery=_query.Text;_ancientYear=_year.Text;}
            _lastLiteraryMode=LiteraryMode;
            _query.Text=LiteraryMode?_literaryQuery:_ancientQuery;
            _year.Text=LiteraryMode?"":_ancientYear;
            _query.ToolTip=LiteraryMode?T("Συγγραφέας, τόπος γέννησης, ακριβές ID ή διεύθυνση πηγής.","Author, birthplace, exact ID or source URL."):T("Όνομα χωρίς τόνους, ακριβές ID ή πλήρης διεύθυνση Pleiades.","Accent-insensitive name, exact ID or full Pleiades URL.");
            _map.Reset();Refresh();
        };
        if(root is not null)LoadPack(root);
    }
    private void OpenRevisions()
    {
        try{new AtlasRevisionWindow(_packRoot,_catalog?.Sha256,Window.GetWindow(this)).ShowDialog();}
        catch(Exception ex) when(ex is IOException or InvalidDataException or System.Text.Json.JsonException){_status.Text=ex.Message;}
    }
    internal void LoadPack(string root)
    {
        _packRoot=root;
        try
        {
            var c=CulturalPack.Find(root,"coastline.shp",Coastline.MaxBytes);
            if(c is not null)
            {
                _map.SetCoast(Coastline.Parse(CulturalPack.ReadVerified(c,Coastline.MaxBytes)));
                _mapStatus.Text=c.Attribution+" · "+c.License;
            }
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException or InvalidOperationException or KeyNotFoundException or ArgumentException){_status.Text=T("Αποτυχία φόρτωσης ακτογραμμής: ","Coastline load failed: ")+ex.Message;}
        try
        {
            var p=CulturalPack.Find(root,"places.csv",AtlasCatalog.MaxBytes);
            if(p is not null){_catalog=AtlasCatalog.Parse(CulturalPack.ReadVerified(p,AtlasCatalog.MaxBytes));_attribution=p.Attribution+" · "+p.License;_verifiedPack=true;Refresh();}
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException or InvalidOperationException or KeyNotFoundException or ArgumentException){_status.Text=ex.Message;}
    }
    private void Open()
    {
        var picker=new OpenFileDialog{Filter="CSV (*.csv)|*.csv",CheckFileExists=true};
        if(picker.ShowDialog(Window.GetWindow(this))!=true)return;
        try{_catalog=AtlasCatalog.Read(picker.FileName);_attribution=T("Τοπικό αρχείο · εκκρεμεί έλεγχος προέλευσης","Local file · provenance review pending");_verifiedPack=false;Refresh();}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException){_status.Text=ex.Message;}
    }
    private void OpenCoast()
    {
        var picker=new OpenFileDialog{Filter="WGS84 PolyLine (*.shp)|*.shp",CheckFileExists=true};
        if(picker.ShowDialog(Window.GetWindow(this))!=true)return;
        if(AppMessage.Show(T("Επιβεβαιώνετε ότι το αρχείο είναι ακτογραμμή WGS84 σε μοίρες;","Confirm this is a WGS84 coastline in degrees?"),"Atlas",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
        try{var lines=Coastline.Read(picker.FileName);_map.SetCoast(lines);_mapStatus.Text=T("Τοπική σύγχρονη ακτογραμμή — όχι αρχαία σύνορα.","Local modern coastline — not ancient borders.");}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidDataException){_status.Text=ex.Message;}
    }
    internal string QueryText=>_query.Text;
    internal void SearchForTerm(string term)
    {
        _query.Text=term.Trim();_year.Text="";
        if(_query.Text.Length>MaxQueryLength){Refresh();return;}
        if(_catalog is null&&!LiteraryMode)
        {
            _status.Text=T("Ανοίξτε κατάλογο CSV για αναζήτηση του όρου: ","Open a CSV catalogue to search for: ")+_query.Text;
            return;
        }
        Refresh();
    }
    private Uri? SelectedSource()=>LiteraryMode?LiterarySource(SelectedLiterary):
        _list.SelectedItem is AtlasCatalog.Place p?AtlasCatalog.SourceUri(p):null;
    private void SearchHistorySource()
    {
        if(_searchHistory is not null&&SelectedSource() is Uri uri)
            _searchHistory(HistoryCatalog.SourceQueryPrefix+uri.AbsoluteUri);
    }
    private void SearchHistory()
    {
        if(LiteraryMode){if(_searchHistory is not null&&SelectedLiterary is { } row)_searchHistory(row.Author);return;}
        if(_searchHistory is not null&&_list.SelectedItem is AtlasCatalog.Place p&&!string.IsNullOrWhiteSpace(p.Title))
            _searchHistory(p.Title);
    }
    internal void SearchHistoryForSmoke()=>_history.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
    private static string HistoricalYear(int year)=>year<0
        ?(-(long)year).ToString(CultureInfo.InvariantCulture)+" "+T("π.Χ.","BCE")
        :year.ToString(CultureInfo.InvariantCulture)+" "+T("μ.Χ.","CE");

    private void SelectSliderYear()
    {
        if(_syncTimeSlider||!_timeSlider.IsEnabled||LiteraryMode)return;
        var year=AtlasCatalog.YearAtOrdinal((long)Math.Round(_timeSlider.Value));
        _year.Text=year.ToString(CultureInfo.InvariantCulture);
        _sliderLabel.Text=HistoricalYear(year)+" · "+T("Πατήστε Αναζήτηση","Press Search");
    }

    private void UpdateTemporalControls(AtlasCatalog.TemporalCoverage? coverage,int? year)
    {
        _syncTimeSlider=true;
        try
        {
            _timeSlider.IsEnabled=coverage is {Earliest:int first,Latest:int last}&&first<last;
            if(coverage is null)
            {
                _temporalCoverage.Text="";_sliderLabel.Text="";
                _timeSlider.Visibility=Visibility.Collapsed;return;
            }
            _temporalCoverage.Text=T("Χρονολόγηση αποτελεσμάτων κειμένου: ","Date coverage of text matches: ")+
                T("πλήρης ","complete ")+coverage.Complete+" · "+T("μερική ","partial ")+coverage.Partial+
                " · "+T("άγνωστη ","unknown ")+coverage.Unknown;
            if(coverage.Earliest is not int lo||coverage.Latest is not int hi)
            {
                _timeSlider.Visibility=Visibility.Collapsed;
                _sliderLabel.Text=T("Χωρίς πλήρες χρονικό διάστημα","No complete date interval");return;
            }
            _timeSlider.Visibility=Visibility.Visible;
            double min=AtlasCatalog.YearOrdinal(lo),max=AtlasCatalog.YearOrdinal(hi);
            // Set a safe intermediate range before narrowing either end.
            _timeSlider.Minimum=Math.Min(_timeSlider.Minimum,min);
            _timeSlider.Maximum=Math.Max(_timeSlider.Maximum,max);
            _timeSlider.Minimum=min;_timeSlider.Maximum=max;
            _timeSlider.Value=year is int selected?Math.Clamp(AtlasCatalog.YearOrdinal(selected),min,max):min;
            _sliderLabel.Text=HistoricalYear(lo)+" — "+HistoricalYear(hi)+" · "+
                (year is int y?HistoricalYear(y):T("Χωρίς φίλτρο έτους","No year filter"));
        }
        finally{_syncTimeSlider=false;}
    }

    private void ClearFilters(){_query.Text="";_year.Text="";Refresh();}
    private void Refresh()
    {
        if(_query.Text.Length>MaxQueryLength)
        {
            _pager.Reset();_pager.Update(0,0);_list.ItemsSource=null;SetMapPage([]);Detail();UpdateTemporalControls(null,null);
            _status.Text=T("Η αναζήτηση υπερβαίνει το όριο των 2048 χαρακτήρων.","The search exceeds the 2048-character limit.");return;
        }
        if(LiteraryMode){UpdateTemporalControls(null,null);_year.IsEnabled=false;_year.Text="";_year.ToolTip=T("Δεν καταχωρίζονται έτη για αυτό το επίπεδο.","This layer has no recorded years.");_activeQuery=_query.Text.Trim();_activeYear=null;_pager.Reset();RenderPage();return;}
        if(_catalog is null){UpdateTemporalControls(null,null);_year.IsEnabled=false;_list.ItemsSource=null;SetMapPage([]);_pager.Reset();_pager.Update(0,0);_source.Text="";Detail();_status.Text=T("Δεν έχει φορτωθεί κατάλογος τόπων.","No places catalogue loaded.");return;}UpdateSource();int? year=null;
        _year.IsEnabled=_catalog.HasTemporalBounds;
        _year.ToolTip=_catalog.HasTemporalBounds?null:T("Δεν υπάρχουν τεκμηριωμένα χρονολογικά διαστήματα στον κατάλογο.","The catalogue contains no documented date ranges.");
        if(!_year.IsEnabled)_year.Text="";
        if(_year.Text.Trim().Length>0){if(!int.TryParse(_year.Text,NumberStyles.Integer,CultureInfo.InvariantCulture,out var y)||y==0){_pager.Reset();_pager.Update(0,0);_list.ItemsSource=null;SetMapPage([]);Detail();_status.Text=T("Μη έγκυρο έτος.","Invalid year.");UpdateTemporalControls(null,null);return;}year=y;}
        _activeQuery=_query.Text.Trim();_activeYear=year;
        UpdateTemporalControls(_catalog.DescribeTemporalCoverage(_activeQuery),year);
        _pager.Reset();RenderPage();
    }
    private void RenderPage()
    {
        if(LiteraryMode)
        {
            var words=TextNorm.Fold(_activeQuery).Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);
            var matched=LiteraryRows.Where(r=>r.Point.Id.Equals(_activeQuery,StringComparison.OrdinalIgnoreCase)||
                r.Point.Uri.Equals(_activeQuery,StringComparison.Ordinal)||
                (_activeQuery.Length==0||words.Length>0&&words.Any(q=>q.Any(char.IsLetterOrDigit))&&words.All(q=>TextNorm.Fold(r.Author+" "+r.Birthplace+" "+string.Join(" ",r.Aliases)).Contains(q,StringComparison.Ordinal)))).ToArray();
            var points=matched.Skip(_pager.Offset).Take(100).Select(r=>r.Point).ToArray();
            SetMapPage(points);_list.ItemsSource=points;_list.SelectedIndex=points.Length==0?-1:0;Detail();_pager.Update(matched.Length,points.Length);
            _source.Text=T("Μεταφορά από Παγκόσμια Λογοτεχνία · βιβλιογραφικές παραπομπές, όχι Pleiades. Εκκρεμεί ανεξάρτητος έλεγχος πηγών.","Transferred from World Literature · bibliographic references, not Pleiades. Independent source review pending.");
            _status.Text=$"{T("Συγγραφείς","Authors")}: {matched.Length}/{LiteraryRows.Length}";return;
        }
        if(_catalog is null)return;
        var (rows,total)=_catalog.SearchPage(_activeQuery,_activeYear,_pager.Offset);
        SetMapPage(rows);_list.ItemsSource=rows;_list.SelectedIndex=rows.Count==0?-1:0;Detail();_pager.Update(total,rows.Count);
        _status.Text=$"{T("Αποτελέσματα","Matches")}: {total}/{_catalog.Places.Count}"+(_catalog.HasTemporalBounds?"":" · "+T("Χωρίς διαθέσιμα χρονολογικά διαστήματα","No available date ranges"));
    }
    private void UpdateSource(){_source.Text=_catalog is null?"":_attribution+" · SHA256: "+_catalog.Sha256;}
    private void OpenEvidence(){if(LiteraryMode){if(SelectedLiterary is { } row&&LiterarySource(row) is Uri literaryUri)EvidenceWorkspace.ShowDialogFor(Window.GetWindow(this),new[]{new SourceRef("literary-atlas",row.Author+" · "+row.Birthplace,literaryUri.AbsoluteUri)});return;}if(_list.SelectedItem is AtlasCatalog.Place p&&AtlasCatalog.SourceUri(p) is Uri uri)EvidenceWorkspace.ShowDialogFor(Window.GetWindow(this),new[]{new SourceRef("atlas",p.Title+" · "+_attribution,uri.AbsoluteUri)});}
    private void Detail()
    {
        _historySource.IsEnabled=_searchHistory is not null&&SelectedSource() is Uri source&&
            source.AbsoluteUri.Length+HistoryCatalog.SourceQueryPrefix.Length<=300;
        _centerPlace.IsEnabled=_copyPoint.IsEnabled=_list.SelectedItem is AtlasCatalog.Place point&&AtlasMap.HasPoint(point);
        if(LiteraryMode){var row=SelectedLiterary;_history.IsEnabled=_searchHistory is not null&&row is not null;_evidence.IsEnabled=LiterarySource(row) is not null;_map.Select(row?.Point);_detail.Text=row is null?"":$"{row.Author}\n{T("Τόπος γέννησης","Birthplace")}: {row.Birthplace}\nWGS84: {row.Point.Latitude?.ToString(CultureInfo.InvariantCulture)??"—"}, {row.Point.Longitude?.ToString(CultureInfo.InvariantCulture)??"—"}\n{T("Ενδεικτικές σύγχρονες συντεταγμένες πόλης, όχι ακριβής θέση γέννησης.","Approximate modern city coordinates, not the exact birthplace.")}\n{row.Point.Uri}";return;}
        _history.IsEnabled=_searchHistory is not null&&_list.SelectedItem is AtlasCatalog.Place place&&!string.IsNullOrWhiteSpace(place.Title);
        _evidence.IsEnabled=_list.SelectedItem is AtlasCatalog.Place selected&&AtlasCatalog.SourceUri(selected) is not null;
        _map.Select(_list.SelectedItem as AtlasCatalog.Place);
        _detail.Text=_list.SelectedItem is AtlasCatalog.Place p?$"{p.Title}\n{p.Uri}\n\n{p.Provenance}\n\n{T("Ακρίβεια","Precision")}: {p.Precision}\nWGS84: {p.Latitude?.ToString(CultureInfo.InvariantCulture)??"—"}, {p.Longitude?.ToString(CultureInfo.InvariantCulture)??"—"}\n{p.After?.ToString()??"—"} — {p.Before?.ToString()??"—"}\n\n{_attribution}\n{(_verifiedPack?T("Το SHA-256 συμφωνεί με το manifest του πακέτου· δεν αποτελεί ανεξάρτητη πιστοποίηση ιστορικής ακρίβειας.","SHA-256 matches the pack manifest; this is not independent historical verification."):T("Η προέλευση και η άδεια του τοπικού αρχείου χρειάζονται έλεγχο.","Local file provenance and license need review."))}":"";
    }
    internal void AssertPackLoaded(string root)
    {
        if(CulturalPack.Find(root,"places.csv",AtlasCatalog.MaxBytes) is not null &&
            (_catalog is null||_catalog.Places.Count==0||_list.Items.Count==0))
            throw new Exception("Pack atlas did not load into the actual WPF view.");
        if(CulturalPack.Find(root,"coastline.shp",Coastline.MaxBytes) is not null &&
            !_mapStatus.Text.Contains("Natural Earth",StringComparison.Ordinal))
            throw new Exception("Pack coastline did not load into the actual WPF view.");
    }
    internal void PrepareTemporalRenderFixture()
    {
        // Isolated smoke only; not a new atlas source or installed content.
        _layer.SelectedIndex=0;
        var header="id,title,uri,provenance,location_precision,representative_latitude,representative_longitude,year_after_which,year_before_which\n";
        _catalog=AtlasCatalog.Parse(System.Text.Encoding.UTF8.GetBytes(header+
            "901,SYNTHETIC FULL A,https://pleiades.stoa.org/places/901,synthetic,rough,37,23,-500,100\n"+
            "902,SYNTHETIC FULL B,https://pleiades.stoa.org/places/902,synthetic,rough,39,25,-20,300\n"+
            "903,SYNTHETIC PARTIAL,https://pleiades.stoa.org/places/903,synthetic,rough,36,22,-700,\n"+
            "904,SYNTHETIC UNKNOWN,https://pleiades.stoa.org/places/904,synthetic,rough,38,24,,\n"));
        _attribution="SYNTHETIC TEST FIXTURE";_verifiedPack=false;
        _query.Text="";_year.Text="-1";Refresh();
        if(!_timeSlider.IsEnabled||_list.Items.Count!=2||_pager.Total!=2||_catalog.DescribeTemporalCoverage("").Total!=4)
            throw new InvalidOperationException("Temporal render fixture did not load.");
    }
    internal bool IsEnglishUi=>System.Windows.Automation.AutomationProperties.GetName(_query)=="Place"&&System.Windows.Automation.AutomationProperties.GetName(_year)=="Year";
    internal void RunSmoke()
    {
        var review=new AtlasRevisionWindow(_packRoot,_catalog?.Sha256,Window.GetWindow(this));
        try{review.RunSmoke();}finally{review.Close();}
        _layer.SelectedIndex=1;_query.Text="Ιούλιος Βερν";Refresh();if(_list.Items.Count!=1||SelectedLiterary?.Author!="Jules Verne"||_year.IsEnabled||!_evidence.IsEnabled)throw new Exception("Literary atlas alias/source contract failed.");
        _query.Text="\u0301";Refresh();if(_list.Items.Count!=0||_evidence.IsEnabled)throw new Exception("Empty normalized literary query matched all rows.");
        _query.Text=new string('x',MaxQueryLength+1);Refresh();if(_list.Items.Count!=0||_evidence.IsEnabled)throw new Exception("Oversized literary query was accepted.");
        _query.Text="";Refresh();if(_list.Items.Count!=16||_pager.Total!=16)throw new Exception("Literary atlas transfer count failed.");
        _layer.SelectedIndex=0;
        _catalog=AtlasCatalog.Parse(System.Text.Encoding.UTF8.GetBytes("id,title,uri,provenance,location_precision,representative_latitude,representative_longitude,year_after_which,year_before_which\n123,TEST FIXTURE,https://pleiades.stoa.org/places/123,synthetic,rough,37,23,-500,100\n"));
        _attribution="SYNTHETIC PROVENANCE";_verifiedPack=false;_year.Text="-100";Refresh();if(_list.Items.Count!=1||!_detail.Text.Contains("rough")||!_evidence.IsEnabled)throw new Exception("Atlas preview smoke failed.");
        if(!_timeSlider.IsEnabled||_timeSlider.Minimum!=-499||_timeSlider.Maximum!=100||!_temporalCoverage.Text.Contains("1"))
            throw new Exception("Atlas actual temporal coverage failed.");
        _timeSlider.Value=0;if(_year.Text!="-1")throw new Exception("Atlas historical slider admitted year zero.");
        _timeSlider.Value=1;if(_year.Text!="1")throw new Exception("Atlas historical slider failed BCE/CE transition.");
        Refresh();if(_activeYear!=1||_list.Items.Count!=1)throw new Exception("Atlas slider did not apply exact year.");
        var source=_source.Text;_year.Text="0";Refresh();if(_source.Text!=source||_list.Items.Count!=0||_evidence.IsEnabled)throw new Exception("Atlas provenance lost on invalid year.");
        _year.Text="101";Refresh();if(_list.Items.Count!=0)throw new Exception("Atlas year filter failed.");
        ClearFilters();if(_list.Items.Count!=1||!_fitPage.IsEnabled||!_centerPlace.IsEnabled||!_copyPoint.IsEnabled||!_mapPageStatus.Text.Contains("1 / 1"))throw new Exception("Atlas reset or page map summary failed.");_map.CenterSelected();_map.RunSmoke((AtlasCatalog.Place)_list.Items[0]);
        var header="id,title,uri,provenance,location_precision,representative_latitude,representative_longitude,year_after_which,year_before_which\n";
        _catalog=AtlasCatalog.Parse(System.Text.Encoding.UTF8.GetBytes(header+string.Join("\n",Enumerable.Range(1,205).Select(i=>$"{i},SYNTHETIC {i},https://pleiades.stoa.org/places/{i},synthetic,rough,37,23,-500,100"))));
        ClearFilters();if(_pager.Total!=205||_list.Items.Count!=100)throw new Exception("Atlas first page failed.");
        _pager.NextForSmoke();_pager.NextForSmoke();if(_list.Items.Count!=5||((AtlasCatalog.Place)_list.Items[0]).Id!="201")throw new Exception("Atlas last page failed.");
        _pager.PreviousForSmoke();if(_list.Items.Count!=100||_pager.Offset!=100)throw new Exception("Atlas previous page failed.");
        _pager.FirstForSmoke();if(_pager.Offset!=0||_list.Items.Count!=100)throw new Exception("Atlas first-page shortcut failed.");
        _pager.LastForSmoke();if(_pager.Offset!=200||_list.Items.Count!=5)throw new Exception("Atlas last-page shortcut failed.");
        if(!_pager.JumpForSmoke("2")||_pager.Offset!=100||_list.Items.Count!=100)throw new Exception("Atlas direct page jump failed.");
        if(_pager.JumpForSmoke("4")||_pager.Offset!=100||_list.Items.Count!=100)throw new Exception("Atlas out-of-range jump changed page.");
        if(_pager.JumpForSmoke("-1")||_pager.JumpForSmoke("9999999999"))throw new Exception("Atlas invalid page accepted.");
        ClearFilters();if(_pager.Offset!=0||_pager.PageCount!=3)throw new Exception("Atlas page reset failed.");
        _catalog=AtlasCatalog.Parse(System.Text.Encoding.UTF8.GetBytes("id,title,uri,provenance,location_precision,representative_latitude,representative_longitude\n123,SYNTHETIC UNKNOWN DATE,https://pleiades.stoa.org/places/123,synthetic,rough,37,23\n"));
        _year.Text="-100";Refresh();
        if(_year.IsEnabled||_timeSlider.IsEnabled||_timeSlider.Visibility!=Visibility.Collapsed||_year.Text.Length!=0||_list.Items.Count!=1||_catalog.HasTemporalBounds)throw new Exception("Atlas unknown temporal range failed.");
        var crossNavigationFixture=_catalog;
        try
        {
            _catalog=AtlasCatalog.Parse(System.Text.Encoding.UTF8.GetBytes("id,title,uri,provenance,location_precision,representative_latitude,representative_longitude\n124,SYNTHETIC UNKNOWN POSITION,https://pleiades.stoa.org/places/124,synthetic,rough,,\n"));
            ClearFilters();if(_list.Items.Count!=1||_fitPage.IsEnabled||_centerPlace.IsEnabled||_copyPoint.IsEnabled||!_mapPageStatus.Text.Contains("0 / 1"))throw new Exception("Atlas unmapped record controls failed.");
            if(!_history.IsEnabled)throw new Exception("Unknown coordinates must not disable literal history search.");
        }
        finally
        {
            _catalog=crossNavigationFixture;ClearFilters();
        }
        if(_list.SelectedItem is not AtlasCatalog.Place {Id:"123",Title:"SYNTHETIC UNKNOWN DATE"}||!_centerPlace.IsEnabled||!_history.IsEnabled||!_historySource.IsEnabled)
            throw new Exception("Atlas smoke fixture restoration failed.");
    }
}
