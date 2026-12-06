using System.IO;
using System.Windows;
using System.Windows.Controls;
using Chronikologio.Core;
using Microsoft.Win32;
using static Chronikologio.Wpf.WorkspaceUi;

namespace Chronikologio.Wpf;
internal sealed class MuseumWorkspace:UserControl
{
    private MuseumCatalog? _catalog;
    private string _attribution="";
    private bool _verifiedPack;
    private bool _combinedReview;
    private string? _expansionWarning;
    private readonly string? _expansionPath;
    private readonly CataloguePager _pager;
    private string _activeQuery="",_activeDepartment="",_activeCulture="",_activeMedium="";
    private bool _changing;
    private readonly Button _copy=new(),_evidence;
    private readonly TextBox _query=Input(T("Αναζήτηση","Search"),150,240);
    private readonly ComboBox _department=Combo(T("Συλλογή","Department"),new[]{T("Όλες","All")},190);
    private readonly ComboBox _culture=Combo(T("Πολιτισμός","Culture"),new[]{T("Όλοι","All")},160),
        _medium=Combo(T("Υλικό","Medium"),new[]{T("Όλα","All")},160);
    private readonly ListBox _list=List(T("Αντικείμενα","Objects"));
    private readonly TextBlock _detail=Text(),_status=Text(),_source=Text();
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    public MuseumWorkspace(string? root=null,string? expansionPath=null)
    {
        _expansionPath=expansionPath;
        _pager=new CataloguePager(RenderPage);_evidence=Button(T("Πηγή αντικειμένου","Object source"),OpenEvidence);_evidence.IsEnabled=false;
        _copy.Content=T("Αντιγραφή πηγής","Copy source");_copy.IsEnabled=false;_copy.SetResourceReference(StyleProperty,"OpsisWpfButton");_copy.Click+=(_,_)=>Copy();
        var page=Page(T("Μουσειακή συλλογή","Museum collection"),
            T("Τοπικά μεταδεδομένα Met Open Access. Μόνο ρητά public-domain αντικείμενα. Δεν γίνεται αυτόματη λήψη εικόνων· η προέλευση τοπικού JSON χρειάζεται έλεγχο.","Local Met Open Access metadata. Explicit public-domain objects only. No automatic image download; local JSON provenance requires review."),
            Row(Button(T("Άνοιγμα JSON","Open JSON"),Open,true),_query,_department,Button(T("Αναζήτηση","Search"),Refresh),_copy,_evidence,Button(T("Εκκαθάριση φίλτρων","Clear filters"),ClearFilters)),Row(_culture,_medium),_pager.View,_source,_status);
        _source.SetResourceReference(TextBlock.ForegroundProperty,"OpsisTextMutedBrush");
        _list.DisplayMemberPath="Title";_list.SelectionChanged+=(_,_)=>Detail();
        page.Children.Add(Split(_list,Card(Scroll(_detail))));Content=page;
        _department.SelectionChanged+=(_,_)=>{if(!_changing)Refresh();};
        _culture.SelectionChanged+=(_,_)=>{if(!_changing)Refresh();};
        _medium.SelectionChanged+=(_,_)=>{if(!_changing)Refresh();};
        _query.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter)Refresh();};
        _status.Text=T("Δεν έχει φορτωθεί συλλογή. Ανοίξτε αρχείο JSON.","No collection loaded. Open a JSON file.");
        if(root is not null)LoadPack(root);
    }
    internal void LoadPack(string root)
    {
        try
        {
            var entry=CulturalPack.Find(root,"met.json",MuseumCatalog.MaxBytes);
            if(entry is not null)
            {
                var catalog=MuseumCatalog.Parse(CulturalPack.ReadVerified(entry,MuseumCatalog.MaxBytes));
                _attribution=entry.Attribution+" · "+entry.License;_verifiedPack=true;_combinedReview=false;
                _expansionWarning=null;
                if(catalog.Sha256==MuseumCatalog.BaseReviewSha)
                {
                    var expanded=catalog.WithOptionalPinnedExpansion(_expansionPath,out _expansionWarning);
                    _combinedReview=!ReferenceEquals(expanded,catalog);catalog=expanded;
                    if(_combinedReview)_attribution+=" · "+T("Επέκταση Met 31 εγγραφών · τεκμήρια υπό αξιολόγηση","Met 31-record expansion · review evidence only");
                }
                Set(catalog);
            }
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException or InvalidOperationException or KeyNotFoundException or ArgumentException){_status.Text=ex.Message;}
    }
    private void Open()
    {
        var picker=new OpenFileDialog{Filter="Met JSON (*.json)|*.json",CheckFileExists=true};
        if(picker.ShowDialog(Window.GetWindow(this))!=true)return;
        try{var catalog=MuseumCatalog.Read(picker.FileName);_attribution=T("Τοπικό αρχείο · εκκρεμεί έλεγχος προέλευσης","Local file · provenance review pending");_verifiedPack=false;_combinedReview=false;_expansionWarning=null;Set(catalog); }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException){_status.Text=ex.Message;}
    }
    private void Set(MuseumCatalog c)
    {
        _changing=true;try{_catalog=c;_department.ItemsSource=new[]{T("Όλες","All")}.Concat(c.Items.Select(x=>x.Department).Where(x=>x.Length>0).Distinct().OrderBy(x=>x)).ToArray();_department.SelectedIndex=0;_culture.ItemsSource=new[]{T("Όλοι","All")}.Concat(c.Items.Select(x=>x.Culture).Where(x=>x.Length>0).Distinct().OrderBy(x=>x)).ToArray();_medium.ItemsSource=new[]{T("Όλα","All")}.Concat(c.Items.Select(x=>x.Medium).Where(x=>x.Length>0).Distinct().OrderBy(x=>x)).ToArray();_culture.SelectedIndex=_medium.SelectedIndex=0;}finally{_changing=false;}Refresh();
    }
    private void ClearFilters(){_changing=true;try{_query.Text="";_department.SelectedIndex=_culture.SelectedIndex=_medium.SelectedIndex=0;}finally{_changing=false;}Refresh();}
    private void Refresh()
    {
        if(_catalog is null)return;
        _source.Text=_attribution+(_combinedReview?" · Combined SHA256: ":" · SHA256: ")+_catalog.Sha256+(_expansionWarning is null?"":"\n"+T("Η προαιρετική επέκταση απορρίφθηκε: ","Optional expansion rejected: ")+_expansionWarning);
        _activeQuery=_query.Text.Trim();_activeDepartment=_department.SelectedIndex>0?_department.SelectedItem as string??"":"";
        _activeCulture=_culture.SelectedIndex>0?_culture.SelectedItem as string??"":"";
        _activeMedium=_medium.SelectedIndex>0?_medium.SelectedItem as string??"":"";
        _pager.Reset();RenderPage();
    }
    private void RenderPage()
    {
        if(_catalog is null)return;
        var (rows,total)=_catalog.SearchPage(_activeQuery,_activeDepartment,_pager.Offset,CataloguePager.Size,_activeCulture,_activeMedium);
        _list.ItemsSource=rows;_list.SelectedIndex=rows.Count==0?-1:0;Detail();_pager.Update(total,rows.Count);
        _status.Text=$"{T("Αποτελέσματα","Matches")}: {total}/{_catalog.Items.Count} · {T("Αποκλεισμένα","Excluded")}: {_catalog.Excluded}";
    }
    private void OpenEvidence(){if(_list.SelectedItem is MuseumCatalog.Item p&&HistoryLink.SourceUri(p.ObjectUrl) is not null)EvidenceWorkspace.ShowDialogFor(Window.GetWindow(this),new[]{new SourceRef("museum",p.Title+" · "+_attribution,p.ObjectUrl)});}
    private void Detail()
    {
        _evidence.IsEnabled=_copy.IsEnabled=_list.SelectedItem is MuseumCatalog.Item item&&HistoryLink.SourceUri(item.ObjectUrl) is not null;
        _detail.Text=_list.SelectedItem is MuseumCatalog.Item p?$"{p.Title}\n{p.Department} · {p.Culture}\n{p.Date}\n{p.Medium}\n\n{p.Credit}\n{p.ObjectUrl}\n\nMet ID: {p.Id}\n{_attribution}\n{(_combinedReview?T("Δύο ακριβή στιγμιότυπα Met · όχι έγκριση διανομής.","Two pinned Met snapshots · not distribution approval."):_verifiedPack?T("Δηλωμένο public domain · SHA-256 συμφωνεί με το manifest, όχι ανεξάρτητη πιστοποίηση δικαιωμάτων.","Declared public domain · SHA-256 matches manifest, not independent rights certification."):T("Δηλωμένο public domain · η προέλευση του τοπικού αρχείου δεν έχει επαληθευτεί.","Declared public domain · local file provenance not verified."))}":"";
    }
    private void Copy()
    {
        if(_list.SelectedItem is not MuseumCatalog.Item p||HistoryLink.SourceUri(p.ObjectUrl) is not Uri uri)return;
        try{Clipboard.SetText(uri.AbsoluteUri);_status.Text=T("Η πηγή αντιγράφηκε.","Source copied.");}catch(System.Runtime.InteropServices.ExternalException){_status.Text=T("Μη διαθέσιμο πρόχειρο.","Clipboard unavailable.");}
    }
    internal void AssertPackLoaded(string root)
    {
        if(Environment.GetEnvironmentVariable("CHRON_VERIFY_EXPANDED_EVIDENCE")=="1"&&(!_combinedReview||_catalog?.Items.Count!=39))throw new Exception("Expanded museum review not loaded.");
        if(CulturalPack.Find(root,"met.json",MuseumCatalog.MaxBytes) is not null &&
            (_catalog is null||_catalog.Items.Count==0||_list.Items.Count==0))
            throw new Exception("Pack museum did not load into the actual WPF view.");
    }
    internal bool IsEnglishUi=>System.Windows.Automation.AutomationProperties.GetName(_query)=="Search"&&System.Windows.Automation.AutomationProperties.GetName(_department)=="Department";
    internal void RunSmoke()
    {
        _attribution="SYNTHETIC PROVENANCE";_verifiedPack=false;_combinedReview=false;Set(MuseumCatalog.Parse(System.Text.Encoding.UTF8.GetBytes("""[{"objectID":123,"isPublicDomain":true,"title":"SYNTHETIC TEST FIXTURE","department":"Fixture","objectURL":"https://www.metmuseum.org/art/collection/search/123"}]""")));
        if(_list.Items.Count!=1||!_detail.Text.Contains("SYNTHETIC")||!_copy.IsEnabled||!_evidence.IsEnabled)throw new Exception("Museum display failed.");
        var source=_source.Text;_status.Text="SYNTHETIC ACTION STATUS";if(_source.Text!=source||!source.Contains("SYNTHETIC PROVENANCE"))throw new Exception("Museum provenance lost on action.");
        _query.Text="nonexistent";Refresh();if(_source.Text!=source)throw new Exception("Museum provenance lost on empty filter.");if(_list.Items.Count!=0||_copy.IsEnabled||_evidence.IsEnabled)throw new Exception("Museum filter failed.");ClearFilters();if(_list.Items.Count!=1)throw new Exception("Museum reset failed.");
        Set(MuseumCatalog.Parse(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(Enumerable.Range(1,205).Select(i=>new{objectID=i,isPublicDomain=true,title="SYNTHETIC "+i,department=i<=105?"A":"B",culture=i%2==0?"Greek":"Roman",medium=i%3==0?"Marble":"Bronze",objectURL="https://www.metmuseum.org/art/collection/search/"+i}))));
        if(_pager.Total!=205||_list.Items.Count!=100)throw new Exception("Museum first page failed.");
        _pager.NextForSmoke();_pager.NextForSmoke();if(_list.Items.Count!=5||((MuseumCatalog.Item)_list.Items[0]).Id!=201)throw new Exception("Museum last page failed.");
        _department.SelectedIndex=1;if(_pager.Offset!=0||_pager.Total!=105||_list.Items.Count!=100)throw new Exception("Museum filtered paging failed.");
        _pager.NextForSmoke();if(_list.Items.Count!=5)throw new Exception("Museum filtered last page failed.");ClearFilters();
        _culture.SelectedItem="Greek";_medium.SelectedItem="Marble";
        if(_pager.Total!=34||_list.Items.Cast<MuseumCatalog.Item>().Any(x=>x.Culture!="Greek"||x.Medium!="Marble"))throw new Exception("Museum combined facets failed.");
        _department.SelectedItem="A";if(_pager.Total!=17)throw new Exception("Museum department facet failed.");ClearFilters();
    }
}
