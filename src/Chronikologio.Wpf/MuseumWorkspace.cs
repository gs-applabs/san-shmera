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
    private readonly TextBox _query=Input(T("Αναζήτηση","Search"),150,240);
    private readonly ComboBox _department=Combo(T("Συλλογή","Department"),new[]{T("Όλες","All")},190);
    private readonly ListBox _list=List(T("Αντικείμενα","Objects"));
    private readonly TextBlock _detail=Text(),_status=Text();
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    public MuseumWorkspace(string? root=null)
    {
        var page=Page(T("Μουσειακή συλλογή","Museum collection"),
            T("Τοπικά μεταδεδομένα Met Open Access. Μόνο ρητά public-domain αντικείμενα. Δεν γίνεται αυτόματη λήψη εικόνων· η προέλευση τοπικού JSON χρειάζεται έλεγχο.","Local Met Open Access metadata. Explicit public-domain objects only. No automatic image download; local JSON provenance requires review."),
            Row(Button(T("Άνοιγμα JSON","Open JSON"),Open,true),_query,_department,Button(T("Αναζήτηση","Search"),Refresh),Button(T("Αντιγραφή πηγής","Copy source"),Copy),Button(T("Εκκαθάριση φίλτρων","Clear filters"),ClearFilters)),_status);
        _list.DisplayMemberPath="Title";_list.SelectionChanged+=(_,_)=>Detail();
        page.Children.Add(Split(_list,Card(Scroll(_detail))));Content=page;
        _query.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter)Refresh();};
        _status.Text=T("Δεν έχει φορτωθεί συλλογή. Ανοίξτε αρχείο JSON.","No collection loaded. Open a JSON file.");
        if(root is not null)LoadPack(root);
    }
    internal void LoadPack(string root)
    {
        try
        {
            var entry=CulturalPack.Find(root,"met.json",MuseumCatalog.MaxBytes);
            if(entry is not null){Set(MuseumCatalog.Parse(CulturalPack.ReadVerified(entry,MuseumCatalog.MaxBytes)));_status.Text+="\n"+entry.Attribution+" · "+entry.License;}
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException or InvalidOperationException or KeyNotFoundException or ArgumentException){_status.Text=ex.Message;}
    }
    private void Open()
    {
        var picker=new OpenFileDialog{Filter="Met JSON (*.json)|*.json",CheckFileExists=true};
        if(picker.ShowDialog(Window.GetWindow(this))!=true)return;
        try{Set(MuseumCatalog.Read(picker.FileName));}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException){_status.Text=ex.Message;}
    }
    private void Set(MuseumCatalog c)
    {
        _catalog=c;_department.ItemsSource=new[]{T("Όλες","All")}.Concat(c.Items.Select(x=>x.Department).Where(x=>x.Length>0).Distinct().OrderBy(x=>x)).ToArray();_department.SelectedIndex=0;Refresh();
    }
    private void ClearFilters(){_query.Text="";_department.SelectedIndex=0;Refresh();}
    private void Refresh()
    {
        if(_catalog is null)return;
        var rows=_catalog.Search(_query.Text.Trim(),_department.SelectedIndex>0?_department.SelectedItem as string??"":"");
        _list.ItemsSource=rows;_list.SelectedIndex=rows.Count==0?-1:0;
        _status.Text=$"{rows.Count}/{_catalog.Items.Count} · {T("έως 100","max 100")} · {T("Αποκλεισμένα","Excluded")}: {_catalog.Excluded}\nSHA256: {_catalog.Sha256}";
    }
    private void Detail()
    {
        _detail.Text=_list.SelectedItem is MuseumCatalog.Item p?$"{p.Title}\n{p.Department} · {p.Culture}\n{p.Date}\n{p.Medium}\n\n{p.Credit}\n{p.ObjectUrl}\n\nMet ID: {p.Id}\n{T("Δηλωμένο public domain · η προέλευση του τοπικού αρχείου δεν έχει επαληθευτεί.","Declared public domain · local file provenance not verified.")}":"";
    }
    private void Copy()
    {
        if(_list.SelectedItem is not MuseumCatalog.Item p)return;
        try{Clipboard.SetText(p.ObjectUrl);}catch(System.Runtime.InteropServices.ExternalException){_status.Text=T("Μη διαθέσιμο πρόχειρο.","Clipboard unavailable.");}
    }
    internal void AssertPackLoaded(string root)
    {
        if(CulturalPack.Find(root,"met.json",MuseumCatalog.MaxBytes) is not null &&
            (_catalog is null||_catalog.Items.Count==0||_list.Items.Count==0))
            throw new Exception("Pack museum did not load into the actual WPF view.");
    }
    internal bool IsEnglishUi=>System.Windows.Automation.AutomationProperties.GetName(_query)=="Search"&&System.Windows.Automation.AutomationProperties.GetName(_department)=="Department";
    internal void RunSmoke()
    {
        Set(MuseumCatalog.Parse(System.Text.Encoding.UTF8.GetBytes("""[{"objectID":123,"isPublicDomain":true,"title":"SYNTHETIC TEST FIXTURE","department":"Fixture","objectURL":"https://www.metmuseum.org/art/collection/search/123"}]""")));
        if(_list.Items.Count!=1||!_detail.Text.Contains("SYNTHETIC"))throw new Exception("Museum display failed.");
        _query.Text="nonexistent";Refresh();if(_list.Items.Count!=0)throw new Exception("Museum filter failed.");ClearFilters();if(_list.Items.Count!=1)throw new Exception("Museum reset failed.");
    }
}
