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
    private readonly TextBox _query=Input("Place / Τόπος",150,220),_year=Input("Year / Έτος",7,90);
    private readonly ListBox _list=List("Places / Τόποι");
    private readonly TextBlock _detail=Text(),_status=Text();
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    public AtlasWorkspace()
    {
        var page=Page(T("Αρχαίος άτλας — προεπισκόπηση","Ancient atlas — preview"),T("Τοπικό Pleiades GIS places.csv. Σημεία αναφοράς, όχι ακριβή αρχαία σύνορα. Δεν περιλαμβάνονται ακόμη εγκεκριμένα δεδομένα ή χάρτης.","Local Pleiades GIS places.csv. Representative points, not exact ancient boundaries. Approved data and map not bundled yet."),
            Row(Button(T("Άνοιγμα CSV","Open CSV"),Open,true),_query,_year,Button(T("Αναζήτηση","Search"),Refresh)),_status);
        _list.DisplayMemberPath="Title";_list.SelectionChanged+=(_,_)=>Detail();
        page.Children.Add(Split(_list,Card(Scroll(_detail))));Content=page;
    }
    private void Open()
    {
        var picker=new OpenFileDialog{Filter="CSV (*.csv)|*.csv",CheckFileExists=true};
        if(picker.ShowDialog(Window.GetWindow(this))!=true)return;
        try{_catalog=AtlasCatalog.Read(picker.FileName);Refresh();}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException){_status.Text=ex.Message;}
    }
    private void Refresh()
    {
        if(_catalog is null)return;int? year=null;
        if(_year.Text.Trim().Length>0){if(!int.TryParse(_year.Text,NumberStyles.Integer,CultureInfo.InvariantCulture,out var y)||y==0){_list.ItemsSource=null;_detail.Text="";_status.Text=T("Μη έγκυρο έτος.","Invalid year.");return;}year=y;}
        var rows=_catalog.Search(_query.Text.Trim(),year);_list.ItemsSource=rows;_list.SelectedIndex=rows.Count==0?-1:0;
        _status.Text=$"{rows.Count}/{_catalog.Places.Count} · max 100 · SHA256: "+_catalog.Sha256;
    }
    private void Detail()
    {
        _detail.Text=_list.SelectedItem is AtlasCatalog.Place p?$"{p.Title}\n{p.Uri}\n\n{p.Provenance}\n\n{T("Ακρίβεια","Precision")}: {p.Precision}\nWGS84: {p.Latitude?.ToString(CultureInfo.InvariantCulture)??"—"}, {p.Longitude?.ToString(CultureInfo.InvariantCulture)??"—"}\n{p.After?.ToString()??"—"} — {p.Before?.ToString()??"—"}\n\nPleiades · CC BY 3.0 (official dataset terms; local file provenance not verified).":"";
    }
    internal void RunSmoke()
    {
        _catalog=AtlasCatalog.Parse(System.Text.Encoding.UTF8.GetBytes("id,title,uri,provenance,location_precision,representative_latitude,representative_longitude,year_after_which,year_before_which\n123,TEST FIXTURE,https://pleiades.stoa.org/places/123,synthetic,rough,37,23,-500,100\n"));
        _year.Text="-100";Refresh();if(_list.Items.Count!=1||!_detail.Text.Contains("rough"))throw new Exception("Atlas preview smoke failed.");
        _year.Text="101";Refresh();if(_list.Items.Count!=0)throw new Exception("Atlas year filter failed.");
        _year.Text="";Refresh();
    }
}
