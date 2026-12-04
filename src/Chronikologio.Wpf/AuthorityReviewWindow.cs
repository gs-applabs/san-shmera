using System.IO;
using System.Windows;
using System.Windows.Controls;
using Chronikologio.Core;
using Microsoft.Win32;
using static Chronikologio.Wpf.WorkspaceUi;

namespace Chronikologio.Wpf;

internal sealed class AuthorityReviewWindow:Window
{
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    private readonly TextBox _query=Input(T("Όνομα ή QID","Name or QID"),300,260);
    private readonly ListBox _list=List(T("Υποψήφιες ταυτότητες","Authority candidates"));
    private readonly TextBlock _detail=Text(),_status=Text();
    private readonly Button _source;
    private AuthorityReview? _review;
    private string? _expansionWarning;
    private sealed record RowItem(AuthorityReview.Person Person){public string Label=>Person.Label(Loc.Language)+" · "+Person.Id;}
    public AuthorityReviewWindow(Window? owner,string? path,string query)
    {
        Title=T("Ιστορικές ταυτότητες — τεκμήρια","Historical identities — evidence");
        Width=850;Height=620;MinWidth=480;MinHeight=420;DialogChrome.Attach(this,owner);
        _query.Text=query;
        _source=Button(T("Πηγή και έκδοση","Source and revision"),Source);_source.IsEnabled=false;
        _list.DisplayMemberPath=nameof(RowItem.Label);_list.SelectionChanged+=(_,_)=>Detail();
        var page=Page(Title,T("Κατάλογος υποψηφίων Wikidata CC0. Οι χρονολογίες είναι δηλώσεις πηγής, όχι πιστοποιημένες ταυτίσεις. Διατηρούνται η αρχική χρονική τιμή, η ακρίβεια, το ημερολογιακό σύστημα και οι εναλλακτικές δηλώσεις.","Wikidata CC0 candidate catalogue. Dates are source statements, not verified identities. Original time, precision, calendar model and competing statements are retained."),
            Row(Button(T("Άνοιγμα τεκμηρίων JSON","Open evidence JSON"),Open),_query,Button(T("Αναζήτηση","Search"),Refresh,true),Button(T("Όλοι","All"),()=>{_query.Text="";Refresh();}),_source,Button(T("Κλείσιμο","Close"),Close)),_status);
        page.Children.Add(Split(_list,Card(Scroll(_detail))));Content=new Border{Padding=new Thickness(16),Child=page};
        _query.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter)Refresh();};
        if(path is not null&&File.Exists(path))Load(path,true);
        else _status.Text=T("Επιλέξτε το πιστοποιημένο authority-candidates.json.","Choose the pinned authority-candidates.json.");
    }
    private void Load(string path,bool defaultCatalogue=false)
    {
        try
        {
            _review=AuthorityReview.ReadPinned(path);_expansionWarning=null;
            if(defaultCatalogue)
            {
                var parent=Path.GetDirectoryName(Path.GetDirectoryName(Path.GetFullPath(path)))!;
                var extra=Path.Combine(parent,"giga2-46571820545","authority-candidates.json");
                _review=_review.WithOptionalPinnedExpansion(extra,out _expansionWarning);
            }
            Refresh();
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException){_review=null;_expansionWarning=null;Refresh();_status.Text=ex.Message;}
    }
    private void Open()
    {
        var picker=new OpenFileDialog{Filter="JSON (*.json)|*.json",CheckFileExists=true};
        if(picker.ShowDialog(this)==true)Load(picker.FileName);
    }
    private void Refresh()
    {
        var rows=(_review?.Search(_query.Text)??Array.Empty<AuthorityReview.Person>()).Select(x=>new RowItem(x)).ToArray();
        _list.ItemsSource=rows;_list.SelectedIndex=rows.Length==0?-1:0;Detail();
        _status.Text=$"{rows.Length} · "+T("Υποψήφιες ταυτότητες, όχι αυτόματες αντιστοιχίσεις","Candidate identities, not automatic matches")+(_expansionWarning is null?"":"\n"+T("Η προαιρετική επέκταση απορρίφθηκε: ","Optional expansion rejected: ")+_expansionWarning);
    }
    private void Detail()
    {
        var person=(_list.SelectedItem as RowItem)?.Person;_source.IsEnabled=person is not null;
        if(person is null){_detail.Text="";return;}
        string Label(string p)=>p switch{"P569"=>T("Γέννηση","Birth"),"P570"=>T("Θάνατος","Death"),"P106"=>T("Ιδιότητα","Occupation"),"P19"=>T("Τόπος γέννησης","Birthplace"),"P20"=>T("Τόπος θανάτου","Place of death"),_=>p};
        _detail.Text=person.Label(Loc.Language)+" · "+person.Id+"\n"+person.Greek+" / "+person.English+"\n"+T("Έκδοση","Revision")+": "+person.Revision+"\n\n"+
            string.Join("\n\n",person.Claims.Select(c=>Label(c.Property)+" · "+c.Rank+"\n"+c.Value+(c.Precision is int p?"\n"+T("Ακρίβεια","Precision")+": "+p+" · "+c.Calendar:"")+"\n"+T("Παραπομπές / ιδιότητες","References / qualifiers")+": "+c.References+" / "+c.Qualifiers));
    }
    private void Source()
    {
        if(_list.SelectedItem is RowItem row)
        {
            var p=row.Person;
            EvidenceWorkspace.ShowDialogFor(this,new[]{new SourceRef("Wikidata",p.Id,p.Url),new SourceRef("Wikidata","Revision "+p.Revision,p.RevisionUrl)});
        }
    }
    internal void RunSmoke()
    {
        var expected=Environment.GetEnvironmentVariable("CHRON_VERIFY_EXPANDED_EVIDENCE")=="1"?25:(_review?.People.Count==25?25:5);
        if(_review?.People.Count!=expected)throw new Exception("Pinned authority review failed.");
        _query.Text="Q868";Refresh();
        if(_list.Items.Count!=1||!_source.IsEnabled||!_detail.Text.Contains("Q868"))throw new Exception("Authority selection failed.");
        _query.Text="nonexistent-fixture";Refresh();
        if(_list.Items.Count!=0||_source.IsEnabled)throw new Exception("Authority empty state failed.");
    }
}
