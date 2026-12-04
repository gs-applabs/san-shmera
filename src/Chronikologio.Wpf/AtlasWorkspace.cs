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
    private string _attribution="";
    private bool _verifiedPack;
    private readonly CataloguePager _pager;
    private readonly Button _evidence,_history;
    private readonly Action<string>? _searchHistory;
    private string _activeQuery="";private int? _activeYear;
    private readonly TextBox _query=Input(T("Τόπος","Place"),150,220),_year=Input(T("Έτος","Year"),7,90);
    private readonly ListBox _list=List(T("Τόποι","Places"));
    private readonly TextBlock _detail=Text(),_status=Text(),_source=Text();
    private readonly AtlasMap _map=new(){MinHeight=240};
    private readonly TextBlock _mapStatus=Text();
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    public AtlasWorkspace(string? root=null,Action<string>? searchHistory=null)
    {
        _searchHistory=searchHistory;
        _history=Button(T("Αναζήτηση στην ιστορία","Search history"),SearchHistory);_history.IsEnabled=false;
        _history.ToolTip=T("Αναζήτηση του τίτλου του τόπου ως κείμενο, όχι τεκμηριωμένη ιστορική σύνδεση.","Search the place title as text, not a verified historical link.");
        _pager=new CataloguePager(RenderPage);_evidence=Button(T("Πηγή τόπου","Place source"),OpenEvidence);_evidence.IsEnabled=false;
        var page=Page(T("Αρχαίος άτλας — προεπισκόπηση","Ancient atlas — preview"),T("Τοπικό Pleiades GIS places.csv. Σημεία αναφοράς, όχι ακριβή αρχαία σύνορα. Αυτόματη φόρτωση διαθέσιμου πακέτου ανάπτυξης. Προαιρετική εισαγωγή WGS84.","Local Pleiades GIS places.csv. Representative points, not exact ancient boundaries. Loads available development pack. Optional WGS84 import."),
            Row(Button(T("Άνοιγμα CSV","Open CSV"),Open,true),_query,_year,Button(T("Αναζήτηση","Search"),Refresh),_evidence,Button(T("Εκκαθάριση φίλτρων","Clear filters"),ClearFilters)),Row(_history),_pager.View,_source,_status);
        _source.SetResourceReference(TextBlock.ForegroundProperty,"OpsisTextMutedBrush");
        _list.DisplayMemberPath="Title";_list.SelectionChanged+=(_,_)=>Detail();
        System.Windows.Automation.AutomationProperties.SetName(_map,T("Χάρτης τόπων","Places map"));
        System.Windows.Automation.AutomationProperties.SetHelpText(_map,T("Κλικ σε σημείο για επιλογή. Βέλη για μετακίνηση, Home για επαναφορά.","Click a point to select. Arrow keys pan, Home resets."));
        _map.PlacePicked+=place=>{_list.SelectedItem=place;_list.ScrollIntoView(place);};
        var right=new Grid();
        right.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        right.RowDefinitions.Add(new RowDefinition{Height=new GridLength(3,GridUnitType.Star)});
        right.RowDefinitions.Add(new RowDefinition{Height=new GridLength(2,GridUnitType.Star)});
        var toolbar=new StackPanel();
        toolbar.Children.Add(Row(Button(T("Ακτογραμμή","Coastline"),OpenCoast),Button("+",()=>_map.Zoom(2)),Button("−",()=>_map.Zoom(0.5)),Button(T("Εστίαση","Center"),_map.CenterSelected),Button(T("Επαναφορά","Reset"),_map.Reset)));
        _mapStatus.Text=T("Χωρίς ακτογραμμή · κύκλοι: αβέβαιη θέση","No coastline · hollow points: uncertain location");toolbar.Children.Add(_mapStatus);
        right.Children.Add(toolbar);Grid.SetRow(_map,1);right.Children.Add(_map);
        var detail=Card(Scroll(_detail));Grid.SetRow(detail,2);right.Children.Add(detail);
        page.Children.Add(Split(_list,right));Content=page;
        _query.ToolTip=T("Όνομα χωρίς τόνους, ακριβές ID ή πλήρης διεύθυνση Pleiades.","Accent-insensitive name, exact ID or full Pleiades URL.");
        _query.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter)Refresh();};
        _year.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter)Refresh();};
        _status.Text=T("Δεν έχει φορτωθεί κατάλογος τόπων. Ανοίξτε αρχείο CSV.","No places catalogue loaded. Open a CSV file.");
        if(root is not null)LoadPack(root);
    }
    internal void LoadPack(string root)
    {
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
        if(MessageBox.Show(T("Επιβεβαιώνετε ότι το αρχείο είναι ακτογραμμή WGS84 σε μοίρες;","Confirm this is a WGS84 coastline in degrees?"),"Atlas",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
        try{var lines=Coastline.Read(picker.FileName);_map.SetCoast(lines);_mapStatus.Text=T("Τοπική σύγχρονη ακτογραμμή — όχι αρχαία σύνορα.","Local modern coastline — not ancient borders.");}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidDataException){_status.Text=ex.Message;}
    }
    internal string QueryText=>_query.Text;
    internal void SearchForTerm(string term)
    {
        _query.Text=term.Trim();_year.Text="";
        if(_catalog is null)
        {
            _status.Text=T("Ανοίξτε κατάλογο CSV για αναζήτηση του όρου: ","Open a CSV catalogue to search for: ")+_query.Text;
            return;
        }
        Refresh();
    }
    private void SearchHistory()
    {
        if(_searchHistory is not null&&_list.SelectedItem is AtlasCatalog.Place p&&!string.IsNullOrWhiteSpace(p.Title))
            _searchHistory(p.Title);
    }
    internal void SearchHistoryForSmoke()=>_history.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
    private void ClearFilters(){_query.Text="";_year.Text="";Refresh();}
    private void Refresh()
    {
        if(_catalog is null)return;UpdateSource();int? year=null;
        _year.IsEnabled=_catalog.HasTemporalBounds;
        _year.ToolTip=_catalog.HasTemporalBounds?null:T("Δεν υπάρχουν τεκμηριωμένα χρονολογικά διαστήματα στον κατάλογο.","The catalogue contains no documented date ranges.");
        if(!_year.IsEnabled)_year.Text="";
        if(_year.Text.Trim().Length>0){if(!int.TryParse(_year.Text,NumberStyles.Integer,CultureInfo.InvariantCulture,out var y)||y==0){_pager.Reset();_pager.Update(0,0);_list.ItemsSource=null;_map.SetPlaces([]);Detail();_status.Text=T("Μη έγκυρο έτος.","Invalid year.");return;}year=y;}
        _activeQuery=_query.Text.Trim();_activeYear=year;_pager.Reset();RenderPage();
    }
    private void RenderPage()
    {
        if(_catalog is null)return;
        var (rows,total)=_catalog.SearchPage(_activeQuery,_activeYear,_pager.Offset);
        _map.SetPlaces(rows);_list.ItemsSource=rows;_list.SelectedIndex=rows.Count==0?-1:0;Detail();_pager.Update(total,rows.Count);
        _status.Text=$"{T("Αποτελέσματα","Matches")}: {total}/{_catalog.Places.Count}"+(_catalog.HasTemporalBounds?"":" · "+T("Χωρίς διαθέσιμα χρονολογικά διαστήματα","No available date ranges"));
    }
    private void UpdateSource(){_source.Text=_catalog is null?"":_attribution+" · SHA256: "+_catalog.Sha256;}
    private void OpenEvidence(){if(_list.SelectedItem is AtlasCatalog.Place p&&AtlasCatalog.SourceUri(p) is Uri uri)EvidenceWorkspace.ShowDialogFor(Window.GetWindow(this),new[]{new SourceRef("atlas",p.Title+" · "+_attribution,uri.AbsoluteUri)});}
    private void Detail()
    {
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
    internal bool IsEnglishUi=>System.Windows.Automation.AutomationProperties.GetName(_query)=="Place"&&System.Windows.Automation.AutomationProperties.GetName(_year)=="Year";
    internal void RunSmoke()
    {
        _catalog=AtlasCatalog.Parse(System.Text.Encoding.UTF8.GetBytes("id,title,uri,provenance,location_precision,representative_latitude,representative_longitude,year_after_which,year_before_which\n123,TEST FIXTURE,https://pleiades.stoa.org/places/123,synthetic,rough,37,23,-500,100\n"));
        _attribution="SYNTHETIC PROVENANCE";_verifiedPack=false;_year.Text="-100";Refresh();if(_list.Items.Count!=1||!_detail.Text.Contains("rough")||!_evidence.IsEnabled)throw new Exception("Atlas preview smoke failed.");
        var source=_source.Text;_year.Text="0";Refresh();if(_source.Text!=source||_list.Items.Count!=0||_evidence.IsEnabled)throw new Exception("Atlas provenance lost on invalid year.");
        _year.Text="101";Refresh();if(_list.Items.Count!=0)throw new Exception("Atlas year filter failed.");
        ClearFilters();if(_list.Items.Count!=1)throw new Exception("Atlas reset failed.");_map.CenterSelected();_map.RunSmoke((AtlasCatalog.Place)_list.Items[0]);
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
        if(_year.IsEnabled||_year.Text.Length!=0||_list.Items.Count!=1||_catalog.HasTemporalBounds)throw new Exception("Atlas unknown temporal range failed.");
    }
}
