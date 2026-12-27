using System.Windows;
using System.Windows.Controls;
using Chronikologio.Core;
using static Chronikologio.Wpf.WorkspaceUi;

namespace Chronikologio.Wpf;

internal sealed class GenealogyConnectionWindow:Window
{
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    private readonly GedcomPreview.Document _document;
    private readonly GedcomPreview.Person _start;
    private readonly TextBox _query=Input(T("Όνομα / ID στόχου","Target name / ID"),GedcomPreview.MaxSearchLength,240);
    private readonly ListBox _targets=List(T("Πρόσωπα στόχου","Target people"));
    private readonly StackPanel _chain=new();
    private readonly TextBlock _status=Text();
    private readonly Action<string> _navigate;
    internal GenealogyConnectionWindow(GedcomPreview.Document document,GedcomPreview.Person start,Action<string> navigate,Window? owner)
    {
        _document=document;_start=start;_navigate=navigate;Title=T("Σύνδεση προσώπων","Person connection");
        Width=1000;Height=690;MinWidth=650;MinHeight=450;DialogChrome.Attach(this,owner);
        _query.IsUndoEnabled=false;_query.SpellCheck.IsEnabled=false;
        _targets.DisplayMemberPath=nameof(GedcomPreview.Person.DisplayLabel);
        _targets.SelectionChanged+=(_,_)=>Draw();
        var page=Page(Title,T("Συντομότερη αλυσίδα καταγεγραμμένων οικογενειακών συνδέσεων. Όχι βιολογική συγγένεια ή πιστοποιημένο βαθμό συγγένειας. Ιδιωτική προβολή στη μνήμη.","Shortest recorded family membership chain. Not biological kinship or certified degree of relationship. Private in-memory view."),
            Text(T("Αφετηρία: ","Start: ")+start.DisplayLabel),Row(_query,Button(T("Αναζήτηση","Search"),Refresh,true),Button(T("Κλείσιμο","Close"),Close)),_status);
        page.Children.Add(Split(_targets,Card(Scroll(_chain))));Content=page;
        _query.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){e.Handled=true;Refresh();}};
        Closed+=(_,_)=>{_targets.ItemsSource=null;_chain.Children.Clear();_query.Text=_status.Text="";Content=null;};
        Refresh();
    }
    private void Refresh()
    {
        if(_query.Text.Length>GedcomPreview.MaxSearchLength)return;
        var all=_document.Search(_query.Text,GedcomPreview.SearchField.NameOrId,Loc.Culture).Where(p=>p.Id!=_start.Id).ToArray();
        _targets.ItemsSource=all.Take(200).ToArray();_targets.SelectedIndex=-1;
        _status.Text=$"{Math.Min(200,all.Length)}/{all.Length} · "+T("Επίλεξε στόχο. Περιορίστε την αναζήτηση αν χρειάζεται.","Select a target. Refine the search if needed.");
        _chain.Children.Clear();
    }
    private void Draw()
    {
        _chain.Children.Clear();
        if(_targets.SelectedItem is not GedcomPreview.Person target)return;
        var result=GenealogyConnection.Find(_document,_start.Id,target.Id);
        if(!result.Found){_status.Text=T("Δεν καταγράφεται σύνδεση στο αρχείο.","No connection is recorded in this file.");return;}
        _status.Text=result.Distance+" · "+T("οικογενειακές συνδέσεις","family membership hops");
        void Person(GedcomPreview.Person p)=>_chain.Children.Add(Button(p.DisplayLabel,()=>{Close();_navigate(p.Id);}));
        Person(_start);
        string Role(bool parent)=>parent?T("γονέας/συν-γονέας","recorded parent/co-parent"):T("παιδί","recorded child");
        foreach(var hop in result.Hops)
        {
            var line=Text("↓ "+hop.FamilyId+" · "+Role(hop.FromParent)+" → "+Role(hop.ToParent),12);
            line.SetResourceReference(TextBlock.ForegroundProperty,"OpsisAccentBrush");_chain.Children.Add(line);Person(hop.To);
        }
        if(result.Distance>result.Hops.Count)
        {
            var omitted=result.Distance-result.Hops.Count;
            _chain.Children.Add(Text(T($"… {omitted} καταγεγραμμένες συνδέσεις δεν εμφανίζονται. Δεν υπονοείται απευθείας σύνδεση.",
                $"… {omitted} recorded hops omitted. No direct connection is implied.")));
            _chain.Children.Add(Text(T("Επιλεγμένος στόχος (όχι επόμενος κόμβος)","Selected target (not the next hop)"),12));
            Person(target);
        }
    }
    internal void RunSmoke(string targetId)
    {
        _query.Text=targetId;Refresh();_targets.SelectedIndex=0;
        if(_targets.Items.Count!=1||_chain.Children.Count!=3)throw new Exception("Recorded connection navigation failed.");
    }
}
