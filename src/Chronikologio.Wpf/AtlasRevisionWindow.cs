using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Chronikologio.Core;
using static Chronikologio.Wpf.WorkspaceUi;

namespace Chronikologio.Wpf;

internal sealed class AtlasRevisionWindow:Window
{
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    private readonly AtlasRevisionReview.Snapshot _data;
    private readonly ListBox _list=List(T("Μεταβολές πηγών","Source changes"));
    private readonly AtlasMap _map=new(){MinHeight=220};
    private readonly TextBlock _detail=Text(),_count=Text();
    private readonly CheckBox _moved=Check(T("Μόνο αλλαγές συντεταγμένων","Coordinate changes only"));
    private readonly Button _source;
    internal AtlasRevisionWindow(string? root,string? activeHash,Window? owner=null)
    {
        _data=AtlasRevisionReview.Load();
        Title=T("Επισκόπηση μεταβολών Pleiades","Pleiades revision review");
        Width=1000;Height=740;MinWidth=650;MinHeight=480;
        DialogChrome.Attach(this,owner);
        _source=Button(T("Τεκμήριο Pleiades","Pleiades record"),OpenSource);
        var provenance=Text(_data.Attribution+" · "+_data.License+"\n"+_data.Citation+"\n"+T("Αρχείο ελέγχου SHA-256: ","Review evidence SHA-256: ")+_data.RecordsSha256,12);
        var banner=Text(activeHash==_data.OldSha256
            ?T("Ο ενεργός άτλαντας συμφωνεί με τη βάση σύγκρισης.","The active atlas matches the comparison baseline.")
            :T("Ο ενεργός άτλαντας δεν έχει επιβεβαιωθεί ως η βάση σύγκρισης.","The active atlas has not been confirmed as the comparison baseline."));
        var page=Page(Title,T("31 πραγματικές μεταβολές πηγών · μόνο προς επισκόπηση. Δεν εγκρίθηκε αντικατάσταση ή νέα διανομή. Οι αντιπροσωπευτικές συντεταγμένες δεν δηλώνουν ακριβή αρχαία θέση.","31 recorded source changes · review only. No replacement or new distribution approval. Representative coordinates are not exact ancient locations."),
            Row(_moved,_source,Button(T("Κλείσιμο","Close"),Close)),banner,_count,provenance);
        _list.DisplayMemberPath=nameof(AtlasRevisionReview.Row.Label);
        _list.SelectionChanged+=(_,_)=>SelectRow();
        _moved.Checked+=(_,_)=>Refresh();_moved.Unchecked+=(_,_)=>Refresh();
        var right=new Grid();
        right.RowDefinitions.Add(new RowDefinition{Height=new GridLength(3,GridUnitType.Star)});
        right.RowDefinitions.Add(new RowDefinition{Height=new GridLength(2,GridUnitType.Star)});
        right.Children.Add(_map);
        var detail=Card(Scroll(_detail));Grid.SetRow(detail,1);right.Children.Add(detail);
        page.Children.Add(Split(_list,right));Content=page;
        if(root is not null)
        {
            try{var c=CulturalPack.Find(root,"coastline.shp",Coastline.MaxBytes);if(c is not null)_map.SetCoast(Coastline.Parse(CulturalPack.ReadVerified(c,Coastline.MaxBytes)));}
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException){banner.Text+=" · "+T("Χωρίς διαθέσιμη ακτογραμμή","Coastline unavailable");}
        }
        Refresh();
    }
    private void Refresh()
    {
        var rows=_data.Rows.Where(r=>_moved.IsChecked!=true||r.PointChanged).ToArray();
        _list.ItemsSource=rows;_list.SelectedIndex=rows.Length>0?0:-1;
        _count.Text=$"{rows.Length}/{_data.Rows.Length} · "+T("Εκκρεμεί έγκριση","Approval pending");
        SelectRow();
    }
    private static string PointLabel(double[]? point)=>point is null?"—":string.Join(", ",point.Select(v=>v.ToString("0.######",CultureInfo.InvariantCulture)));
    private void SelectRow()
    {
        if(_list.SelectedItem is not AtlasRevisionReview.Row r){_source.IsEnabled=false;_detail.Text="";_map.SetPlaces([]);return;}
        _source.IsEnabled=true;
        var points=new List<AtlasCatalog.Place>();
        void Add(string id,string label,double[]? p){if(p is not null)points.Add(new(id,label,r.Uri,"Review only","rough",p[0],p[1],null,null));}
        Add(r.Id+"-old",T("Βάση","Baseline"),r.OldPoint);Add(r.Id+"-new",T("Νέα πηγή","New source"),r.NewPoint);
        _map.SetPlaces(points);_map.FitPage();_map.Select(points.FirstOrDefault(x=>x.Id==r.Id+"-new"));
        _detail.Text=$"{r.OldTitle} → {r.NewTitle}\nID: {r.Id}\n"+
            T("Βάση WGS84 (εσωτερικό σημείο): ","Baseline WGS84 (representative point): ")+PointLabel(r.OldPoint)+"\n"+
            T("Νέα πηγή WGS84: ","New source WGS84: ")+PointLabel(r.NewPoint)+"\n"+
            T("Μετατόπιση: ","Displacement: ")+(r.DistanceKm?.ToString("0.###",CultureInfo.InvariantCulture)??"—")+" km\n"+
            T("Πεδία που άλλαξαν: ","Changed fields: ")+string.Join(", ",r.Fields)+"\n"+
            T("Κατάσταση αξιολόγησης: ","Review status: ")+r.Status+"\n"+
            T("Κύκλος: νέα θέση, εφόσον υπάρχει. Δεν μεταβάλλεται ο κατάλογος.","Ring: new position if available. The catalogue is not modified.");
    }
    internal void RunSmoke()
    {
        if(_list.Items.Count!=31||!_source.IsEnabled)throw new Exception("Retained atlas review did not load.");
        _moved.IsChecked=true;
        if(_list.Items.Count!=_data.Rows.Count(r=>r.PointChanged)||_list.Items.Count==0)throw new Exception("Coordinate review filter failed.");
        _moved.IsChecked=false;
        if(_list.Items.Count!=31)throw new Exception("Atlas review filter restore failed.");
        if(Environment.GetEnvironmentVariable("CHRON_R5_DIALOG_RENDER_DIR") is {Length:>0} dir)
        {
            _list.SelectedItem=_data.Rows.OrderByDescending(r=>r.DistanceKm??-1).First();
            DialogRenderEvidence.Capture(this,dir,"atlas-source-revisions");
            _list.SelectedIndex=0;
        }
    }
    private void OpenSource()
    {
        if(_list.SelectedItem is AtlasRevisionReview.Row r)
            EvidenceWorkspace.ShowDialogFor(this,new[]{new SourceRef("atlas-revision",r.OldTitle,r.Uri)});
    }
}
