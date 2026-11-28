using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Chronikologio.Core;
using static Chronikologio.Wpf.WorkspaceUi;

namespace Chronikologio.Wpf;

internal sealed class HistoryWorkspace : UserControl
{
    private const int PageSize=100;
    private readonly HistoryCatalog _catalog;
    private readonly TextBox _query=Input("Αναζήτηση / ID",300,220),_from=Input("Από έτος",6,80),_to=Input("Έως έτος",6,80);
    private readonly ComboBox _kind=Combo("Είδος",new[]{"Όλα","Γεγονότα","Γεννήσεις","Θάνατοι"}),_region;
    private readonly string[] _regions;
    private readonly CheckBox _verified=Check("Επαληθευμένα");
    private readonly ListBox _list=List("Ιστορική βιβλιοθήκη");
    private readonly TextBlock _detail=Text(),_status=Text();
    private readonly Button _previous,_next;
    private int _offset;
    private static readonly string[] Kinds=["all","event","birth","death"];
    public HistoryWorkspace(DayStore store)
    {
        _catalog=new HistoryCatalog(store,Loc.Language);
        _regions=new[]{""}.Concat(_catalog.Regions).ToArray();_region=Combo("Περιοχή",_regions.Select(x=>x==""?"Όλες οι περιοχές":x));
        _list.DisplayMemberPath="Title";_list.SelectionChanged+=(_,_)=>ShowDetail();
        _previous=Button("Προηγούμενη",()=>Refresh(Math.Max(0,_offset-PageSize)));
        _next=Button("Επόμενη",()=>Refresh(_offset+PageSize));
        var page=Page("Ιστορική βιβλιοθήκη","Χρονολογημένα τεκμήρια από το υπάρχον DayStore · αρνητικά έτη για π.Χ. · ένδειξη επαλήθευσης όπως καταγράφεται.",
            Row(_query,_kind,_region),Row(_from,_to,_verified,Button("Αναζήτηση",()=>Refresh(0),true)),
            Row(_previous,_next,Button("Αντιγραφή συνδέσμου",CopyLink),Button("Πηγές",Sources),Button("Κουίζ χρονολογιών",Quiz)),_status);
        page.Children.Add(Split(_list,Card(Scroll(_detail))));Content=page;
        _query.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter)Refresh(0);};
        Refresh(0);
    }
    private bool Bounds(out int? a,out int? b)
    {
        static bool Year(string s,out int? n){n=null;if(string.IsNullOrWhiteSpace(s))return true;if(!int.TryParse(s,NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out var y)||y==0||y< -99999||y>9999)return false;n=y;return true;}
        a=b=null;return Year(_from.Text,out a)&&Year(_to.Text,out b)&&!(a.HasValue&&b.HasValue&&a>b);
    }
    private void Refresh(int offset)
    {
        if(HistoryLink.TryParse(_query.Text,out var id))
        {
            var entry=_catalog.FindById(id);SetRows(entry is null?[]:new[]{entry},entry is null?0:1,0);return;
        }
        if(!Bounds(out var a,out var b)){SetRows([],0,0);_status.Text="Μη έγκυρο εύρος ετών.";return;}
        var p=_catalog.Search(_query.Text,Kinds[Math.Max(0,_kind.SelectedIndex)],a,b,_verified.IsChecked==true,offset,PageSize,_regions[Math.Max(0,_region.SelectedIndex)]);
        if(offset>0&&p.Entries.Count==0){Refresh(0);return;}
        SetRows(p.Entries,p.Total,offset);
    }
    private void SetRows(IReadOnlyList<HistoryCatalog.Entry> entries,int total,int offset)
    {
        _offset=offset;_list.ItemsSource=entries;_list.SelectedIndex=entries.Count==0?-1:0;
        _previous.IsEnabled=offset>0;_next.IsEnabled=offset+entries.Count<total;
        _status.Text=$"{total} εγγραφές · {(total==0?0:offset+1)}–{offset+entries.Count}";
    }
    private void ShowDetail()
    {
        _detail.Text=_list.SelectedItem is HistoryCatalog.Entry e
            ?$"{e.Title}\n{e.Day:D2}/{e.Month:D2} · {e.Year?.ToString()??"—"} · {e.Region}\n{e.Status?.ToString()??"Χωρίς ένδειξη"}\n\n{e.Summary}\n\n{e.Details}\n\nID: {e.Key}\n"+string.Join("\n",e.Sources.Select(s=>s.Citation+"\n"+s.Url))
            :"Δεν επιλέχθηκε τεκμήριο.";
    }
    private void CopyLink()
    {
        if(_list.SelectedItem is not HistoryCatalog.Entry e||!HistoryLink.IsValidId(e.Key))return;
        try{Clipboard.SetText(HistoryLink.Create(e.Key));_status.Text="Ο σύνδεσμος αντιγράφηκε.";}
        catch(System.Runtime.InteropServices.ExternalException){_status.Text="Το πρόχειρο δεν είναι διαθέσιμο.";}
    }
    private void Sources()
    {
        if(_list.SelectedItem is not HistoryCatalog.Entry entry)return;
        var valid=entry.Sources.Select(s=>HistoryLink.SourceUri(s.Url)).OfType<Uri>().Distinct().ToArray();
        if(valid.Length==0){_status.Text="Δεν υπάρχουν έγκυρες HTTPS πηγές.";return;}
        var owner=Window.GetWindow(this);var w=new Window{Title="Πηγές τεκμηρίου",Owner=owner,Width=640,Height=440,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        if(owner is not null){w.Resources.MergedDictionaries.Add(owner.Resources);w.Closed+=(_,_)=>w.Resources.MergedDictionaries.Remove(owner.Resources);}
        w.SetResourceReference(BackgroundProperty,"OpsisBackgroundBrush");w.SetResourceReference(ForegroundProperty,"OpsisTextBrush");
        var p=new StackPanel{Margin=new Thickness(16)};
        foreach(var uri in valid)
        {
            p.Children.Add(Text(uri.AbsoluteUri));p.Children.Add(Row(Button("Αντιγραφή",()=>{try{Clipboard.SetText(uri.AbsoluteUri);}catch(System.Runtime.InteropServices.ExternalException){_status.Text="Μη διαθέσιμο πρόχειρο.";}}),Button("Άνοιγμα",()=>{if(MessageBox.Show(w,uri.AbsoluteUri,"Άνοιγμα εξωτερικής πηγής;",MessageBoxButton.YesNo)==MessageBoxResult.Yes)try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri.AbsoluteUri){UseShellExecute=true});}catch(System.ComponentModel.Win32Exception ex){_status.Text=ex.Message;}})));
        }
        w.Content=Scroll(p);w.ShowDialog();
    }
    private void Quiz()
    {
        if(!Bounds(out var a,out var b)){_status.Text="Μη έγκυρο εύρος.";return;}
        var questions=_catalog.CreateYearQuiz(10,Random.Shared,_regions[Math.Max(0,_region.SelectedIndex)],a,b);
        if(questions.Count==0){_status.Text="Δεν υπάρχουν αρκετά επαληθευμένα τεκμήρια για κουίζ.";return;}
        var owner=Window.GetWindow(this);var dialog=new QuizWindow(questions,owner);dialog.ShowDialog();
    }
    internal bool OpenEntry(string link)
    {
        if(!HistoryLink.TryParse(link,out var id))return false;
        _query.Text=HistoryLink.Create(id);Refresh(0);return _list.Items.Count==1;
    }
    internal void RunSmoke()
    {
        if(_list.Items.Count==0)throw new Exception("Empty catalogue.");
        var e=(HistoryCatalog.Entry)_list.Items[0];if(!OpenEntry(e.Key))throw new Exception("Could not open history ID.");
        if(_list.Items.Count!=1||((HistoryCatalog.Entry)_list.Items[0]).Key!=e.Key)throw new Exception("Exact history link failed.");
        _query.Text="";_kind.SelectedIndex=1;Refresh(0);
        if(_list.Items.Count==0||_list.Items.Cast<HistoryCatalog.Entry>().Any(x=>x.Kind!="event"))throw new Exception("Kind filter failed.");
        _kind.SelectedIndex=0;Refresh(0);
    }
}

internal sealed class QuizWindow : Window
{
    private readonly IReadOnlyList<HistoryCatalog.QuizQuestion> _questions;
    private readonly TextBlock _prompt=Text("",21),_feedback=Text(),_score=Text();
    private readonly StackPanel _choices=new();
    private readonly Button _next;
    private int _index,_correct;private bool _answered;
    public QuizWindow(IReadOnlyList<HistoryCatalog.QuizQuestion> questions,Window? owner)
    {
        _questions=questions;Title="Κουίζ χρονολογιών";Width=640;Height=550;MinWidth=480;MinHeight=420;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty,"OpsisBackgroundBrush");SetResourceReference(ForegroundProperty,"OpsisTextBrush");
        // A separate Window has no inherited resource scope; use the owner's existing palette.
        if(owner is not null){Owner=owner;Resources.MergedDictionaries.Add(owner.Resources);Closed+=(_,_)=>Resources.MergedDictionaries.Remove(owner.Resources); }
        _next=Button("Επόμενη",Advance,true);
        var p=new StackPanel{Margin=new Thickness(20)};
        foreach(var element in new UIElement[]{_score,_prompt,_choices,_feedback,Row(_next,Button("Κλείσιμο",Close))})p.Children.Add(element);
        Content=Scroll(p);ShowQuestion();
    }
    private void ShowQuestion()
    {
        var q=_questions[_index];_answered=false;_next.IsEnabled=false;_choices.Children.Clear();_feedback.Text="";
        _score.Text=$"{_index+1}/{_questions.Count} · Σωστές: {_correct}";_prompt.Text="Ποιο έτος;\n"+q.Evidence.Title;
        foreach(var year in q.Choices)_choices.Children.Add(Button(year.ToString(CultureInfo.InvariantCulture),()=>Answer(year)));
    }
    private void Answer(int year)
    {
        if(_answered)return;_answered=true;var q=_questions[_index];if(year==q.AnswerYear)_correct++;
        _score.Text=$"{_index+1}/{_questions.Count} · Σωστές: {_correct}";
        _feedback.Text=$"Σωστή απάντηση: {q.AnswerYear}\n{q.Evidence.Summary}\n"+string.Join("\n",q.Evidence.Sources.Select(s=>s.Citation+" "+s.Url));
        foreach(UIElement e in _choices.Children)e.IsEnabled=false;_next.IsEnabled=true;
    }
    private void Advance(){if(!_answered)return;if(++_index<_questions.Count)ShowQuestion();else{_prompt.Text="Ολοκληρώθηκε";_feedback.Text=$"{_correct}/{_questions.Count}";_choices.Children.Clear();_next.IsEnabled=false;}}
}
