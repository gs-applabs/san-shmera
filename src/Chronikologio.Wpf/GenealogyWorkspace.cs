using System.IO;
using System.Windows;
using System.Windows.Controls;
using Chronikologio.Core;
using Microsoft.Win32;
using static Chronikologio.Wpf.WorkspaceUi;

namespace Chronikologio.Wpf;

internal sealed class GenealogyWorkspace : UserControl
{
    private GedcomPreview.Document? _document;
    private readonly TextBox _search=Input(T("Όνομα","Name"),160,240);
    private readonly ListBox _people=List(T("Πρόσωπα","People"));
    private readonly TextBlock _detail=Text(),_status=Text();
    private readonly StackPanel _relations=new();
    private readonly Stack<string> _back=new();
    private readonly Button _backButton=new();
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    public GenealogyWorkspace()
    {
        _backButton.Content=T("Προηγούμενο πρόσωπο","Previous person");_backButton.IsEnabled=false;_backButton.SetResourceReference(StyleProperty,"OpsisWpfButton");_backButton.Click+=(_,_)=>GoBack();
        var page=Page(T("Ιδιωτική γενεαλογία","Private genealogy"),
            T("Προεπισκόπηση GEDCOM UTF-8: πρόσωπα, ημερομηνίες ως έχουν και ρητές οικογενειακές σχέσεις. Δεν αποθηκεύονται, δεν δημοσιεύονται και δεν φορτώνονται συνημμένα.","UTF-8 GEDCOM preview: people, literal dates and explicit family relationships. No persistence, public feed or attachment loading."),
            Row(Button(T("Άνοιγμα GEDCOM","Open GEDCOM"),Open,true),_search,Button(T("Αναζήτηση","Search"),Refresh),Button(T("Εκκαθάριση","Clear"),Clear),_backButton),_status);
        _people.DisplayMemberPath="Name";_people.SelectionChanged+=(_,_)=>Detail();
        var right=new StackPanel();right.Children.Add(_detail);right.Children.Add(_relations);page.Children.Add(Split(_people,Card(Scroll(right))));Content=page;
        _search.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter)Refresh();};
    }
    private void Open()
    {
        var picker=new OpenFileDialog{Filter="GEDCOM (*.ged)|*.ged",CheckFileExists=true,Multiselect=false};
        if(picker.ShowDialog(Window.GetWindow(this))!=true)return;
        try{var doc=GedcomPreview.Read(picker.FileName);_document=doc;_back.Clear();_backButton.IsEnabled=false;_search.Text="";Refresh();}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidDataException)
        {_status.Text=T("Δεν φορτώθηκε: ","Not loaded: ")+ex.Message;}
    }
    private void Refresh()
    {
        if(_document is null)return;
        var q=_search.Text.Trim();
        var compare=Loc.Culture.CompareInfo;
        var hits=_document.People.Where(p=>q.Length==0||compare.IndexOf(p.Name,q,System.Globalization.CompareOptions.IgnoreCase|System.Globalization.CompareOptions.IgnoreNonSpace)>=0||p.Id==q).ToArray();
        _people.ItemsSource=hits;_people.SelectedIndex=hits.Length==0?-1:0;
        _status.Text=$"{hits.Length}/{_document.People.Count} · "+T("Οικογένειες: ","Families: ")+_document.Families.Count+" · "+T("Παραλειφθείσες γραμμές: ","Ignored lines: ")+_document.IgnoredLines;
    }
    private void Detail()
    {
        _relations.Children.Clear();
        if(_document is null||_people.SelectedItem is not GedcomPreview.Person p){_detail.Text="";return;}
        string Names(IEnumerable<GedcomPreview.Person> items)=>string.Join("\n",items.Select(x=>x.Name+" ("+x.Id+")"));
        _detail.Text=p.Name+" ("+p.Id+")\n"+T("Γέννηση: ","Birth: ")+p.Birth+"\n"+T("Θάνατος: ","Death: ")+p.Death+
            "\n\n"+T("Γονείς","Parents")+"\n"+Names(_document.ParentsOf(p.Id))+
            "\n\n"+T("Σύντροφοι / συν-γονείς","Partners / co-parents")+"\n"+Names(_document.PartnersOf(p.Id))+
            "\n\n"+T("Παιδιά","Children")+"\n"+Names(_document.ChildrenOf(p.Id))+
            "\n\n"+T("Μέλη ίδιας οικογένειας (αδέλφια)","Shared-family siblings")+"\n"+Names(_document.SiblingsOf(p.Id));
        Group(T("Γονείς","Parents"),_document.ParentsOf(p.Id));
        Group(T("Επιλεγμένο πρόσωπο","Selected person"),new[]{p});
        Group(T("Συν-γονείς","Co-parents"),_document.PartnersOf(p.Id));
        Group(T("Παιδιά","Children"),_document.ChildrenOf(p.Id));
        Group(T("Μέλη ίδιας οικογένειας (αδέλφια)","Shared-family siblings"),_document.SiblingsOf(p.Id));
    }
    private void Group(string title,IReadOnlyList<GedcomPreview.Person> people)
    {
        if(people.Count==0)return;
        _relations.Children.Add(Text(title,16));var row=new WrapPanel();
        foreach(var person in people.Take(50))row.Children.Add(Button(person.Name.Length==0?person.Id:person.Name,()=>Navigate(person.Id)));
        _relations.Children.Add(Card(row));
        if(people.Count>50)_relations.Children.Add(Text(T("Περισσότερα στη λίστα σχέσεων.","More in relationship list.")));
    }
    private void Navigate(string id,bool remember=true)
    {
        if(_document is null)return;
        var person=_document.People.FirstOrDefault(x=>x.Id==id);if(person is null)return;
        if(_people.SelectedItem is GedcomPreview.Person selected)
        {
            if(selected.Id==id)return;
            if(remember&&_back.Count<100)_back.Push(selected.Id);
        }
        _search.Text="";Refresh();_people.SelectedItem=person;_people.ScrollIntoView(person);
        _backButton.IsEnabled=_back.Count>0;
    }
    private void GoBack(){if(_back.TryPop(out var id))Navigate(id,false);_backButton.IsEnabled=_back.Count>0;}
    private void Clear(){_back.Clear();_backButton.IsEnabled=false;_document=null;_people.ItemsSource=null;_relations.Children.Clear();_detail.Text=_status.Text=_search.Text="";}
    internal bool IsEnglishUi=>System.Windows.Automation.AutomationProperties.GetName(_search)=="Name";
    internal void RunSmoke()
    {
        _document=GedcomPreview.Parse("0 HEAD\n1 GEDC\n2 VERS 7.0\n0 @I1@ INDI\n1 NAME Fictional /Fixture/\n0 @I2@ INDI\n1 NAME Child /Fixture/\n0 @F1@ FAM\n1 HUSB @I1@\n1 CHIL @I2@\n0 TRLR\n");
        Refresh();if(_people.Items.Count!=2||!_detail.Text.Contains("Child"))throw new Exception("Genealogy preview failed.");
        _search.Text="Child";Refresh();if(_people.Items.Count!=1||!_detail.Text.Contains("Fictional"))throw new Exception("Genealogy search failed.");
        _search.Text="";Refresh();
        Navigate("@I2@");if((_people.SelectedItem as GedcomPreview.Person)?.Id!="@I2@")throw new Exception("Relationship navigation failed.");
        GoBack();if((_people.SelectedItem as GedcomPreview.Person)?.Id!="@I1@"||_backButton.IsEnabled)throw new Exception("Genealogy back navigation failed.");
        Clear();if(_document is not null||_people.Items.Count!=0||_relations.Children.Count!=0||_detail.Text.Length!=0)throw new Exception("Private genealogy clear failed.");
    }
}
