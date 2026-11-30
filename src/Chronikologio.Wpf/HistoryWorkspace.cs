using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Chronikologio.Core;
using static Chronikologio.Wpf.WorkspaceUi;

namespace Chronikologio.Wpf;

internal sealed class HistoryWorkspace : UserControl
{
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    private const int PageSize=100;
    private readonly HistoryCatalog _catalog;
    private readonly TextBox _query=Input(T("Αναζήτηση / ID","Search / ID"),300,220),_from=Input(T("Από έτος","From year"),6,80),_to=Input(T("Έως έτος","To year"),6,80);
    private readonly ComboBox _kind=Combo(T("Είδος","Kind"),new[]{T("Όλα","All"),T("Γεγονότα","Events"),T("Γεννήσεις","Births"),T("Θάνατοι","Deaths")}),_region;
    private readonly string[] _regions;
    private readonly CheckBox _verified=Check(T("Επαληθευμένα","Verified"));
    private readonly ListBox _list=List(T("Ιστορική βιβλιοθήκη","History library"));
    private readonly TextBlock _detail=Text(),_status=Text();
    private readonly Button _previous,_next,_copy,_sources;
    private int _offset;
    private static readonly string[] Kinds=["all","event","birth","death"];
    public HistoryWorkspace(DayStore store)
    {
        _catalog=new HistoryCatalog(store,Loc.Language);
        _regions=new[]{""}.Concat(_catalog.Regions).ToArray();_region=Combo(T("Περιοχή","Region"),_regions.Select(x=>x==""?T("Όλες οι περιοχές","All regions"):x));
        _list.DisplayMemberPath="Title";_list.SelectionChanged+=(_,_)=>ShowDetail();
        _previous=Button(T("Προηγούμενη","Previous"),()=>Refresh(Math.Max(0,_offset-PageSize)));
        _next=Button(T("Επόμενη","Next"),()=>Refresh(_offset+PageSize));
        _copy=Button(T("Αντιγραφή συνδέσμου","Copy link"),CopyLink);_sources=Button(T("Πηγές","Sources"),Sources);
        var page=Page(T("Ιστορική βιβλιοθήκη","History library"),T("Χρονολογημένα τεκμήρια από το υπάρχον DayStore · αρνητικά έτη για π.Χ. · ένδειξη επαλήθευσης όπως καταγράφεται.","Dated records from the existing DayStore · negative years for BCE · verification as recorded."),
            Row(_query,_kind,_region),Row(_from,_to,_verified,Button(T("Αναζήτηση","Search"),()=>Refresh(0),true)),
            Row(_previous,_next,_copy,_sources,Button(T("Εκκαθάριση φίλτρων","Clear filters"),Reset),Button(T("Κουίζ χρονολογιών","Year quiz"),Quiz)),_status);
        page.Children.Add(Split(_list,Card(Scroll(_detail))));Content=page;
        _query.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter)Refresh(0);};
        Refresh(0);
    }
    private void Reset(){_query.Text=_from.Text=_to.Text="";_kind.SelectedIndex=_region.SelectedIndex=0;_verified.IsChecked=false;Refresh(0);}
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
        if(!Bounds(out var a,out var b)){SetRows([],0,0);_status.Text=T("Μη έγκυρο εύρος ετών.","Invalid year range.");return;}
        var p=_catalog.Search(_query.Text,Kinds[Math.Max(0,_kind.SelectedIndex)],a,b,_verified.IsChecked==true,offset,PageSize,_regions[Math.Max(0,_region.SelectedIndex)]);
        if(offset>0&&p.Entries.Count==0){Refresh(0);return;}
        SetRows(p.Entries,p.Total,offset);
    }
    private void SetRows(IReadOnlyList<HistoryCatalog.Entry> entries,int total,int offset)
    {
        _offset=offset;_list.ItemsSource=entries;_list.SelectedIndex=entries.Count==0?-1:0;
        ShowDetail();_previous.IsEnabled=offset>0;_next.IsEnabled=offset+entries.Count<total;
        _status.Text=$"{total} {T("εγγραφές","records")} · {(total==0?0:offset+1)}–{offset+entries.Count}";
    }
    private void ShowDetail()
    {
        var selected=_list.SelectedItem as HistoryCatalog.Entry;
        _copy.IsEnabled=selected is not null&&HistoryLink.IsValidId(selected.Key);
        _sources.IsEnabled=selected is not null&&selected.Sources.Any(s=>HistoryLink.SourceUri(s.Url) is not null);
        _detail.Text=selected is HistoryCatalog.Entry e
            ?$"{e.Title}\n{e.Day:D2}/{e.Month:D2} · {e.Year?.ToString()??"—"} · {e.Region}\n{e.Status?.ToString()??T("Χωρίς ένδειξη","Not indicated")}\n\n{e.Summary}\n\n{e.Details}\n\nID: {e.Key}\n"+string.Join("\n",e.Sources.Select(s=>s.Citation+"\n"+s.Url))
            :T("Δεν επιλέχθηκε τεκμήριο.","No record selected.");
    }
    private void CopyLink()
    {
        if(_list.SelectedItem is not HistoryCatalog.Entry e||!HistoryLink.IsValidId(e.Key))return;
        try{Clipboard.SetText(HistoryLink.Create(e.Key));_status.Text=T("Ο σύνδεσμος αντιγράφηκε.","Link copied.");}
        catch(System.Runtime.InteropServices.ExternalException){_status.Text=T("Το πρόχειρο δεν είναι διαθέσιμο.","Clipboard unavailable.");}
    }
    private void Sources()
    {
        if(_list.SelectedItem is not HistoryCatalog.Entry entry)return;
        var valid=entry.Sources.Select(s=>HistoryLink.SourceUri(s.Url)).OfType<Uri>().Distinct().ToArray();
        if(valid.Length==0){_status.Text=T("Δεν υπάρχουν έγκυρες HTTPS πηγές.","No valid HTTPS sources.");return;}
        var owner=Window.GetWindow(this);var w=new Window{Title=T("Πηγές τεκμηρίου","Record sources"),Owner=owner,Width=640,Height=440,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        if(owner is not null){w.Resources.MergedDictionaries.Add(owner.Resources);w.Closed+=(_,_)=>w.Resources.MergedDictionaries.Remove(owner.Resources);}
        w.SetResourceReference(BackgroundProperty,"OpsisBackgroundBrush");w.SetResourceReference(ForegroundProperty,"OpsisTextBrush");
        var p=new StackPanel{Margin=new Thickness(16)};
        foreach(var uri in valid)
        {
            p.Children.Add(Text(uri.AbsoluteUri));p.Children.Add(Row(Button(T("Αντιγραφή","Copy"),()=>{try{Clipboard.SetText(uri.AbsoluteUri);}catch(System.Runtime.InteropServices.ExternalException){_status.Text=T("Μη διαθέσιμο πρόχειρο.","Clipboard unavailable.");}}),Button(T("Άνοιγμα","Open"),()=>{if(MessageBox.Show(w,uri.AbsoluteUri,T("Άνοιγμα εξωτερικής πηγής;","Open external source?"),MessageBoxButton.YesNo)==MessageBoxResult.Yes)try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri.AbsoluteUri){UseShellExecute=true});}catch(System.ComponentModel.Win32Exception ex){_status.Text=ex.Message;}})));
        }
        w.Content=Scroll(p);w.ShowDialog();
    }
    private void Quiz()
    {
        if(!Bounds(out var a,out var b)){_status.Text=T("Μη έγκυρο εύρος.","Invalid range.");return;}
        var questions=_catalog.CreateYearQuiz(10,Random.Shared,_regions[Math.Max(0,_region.SelectedIndex)],a,b);
        if(questions.Count==0){_status.Text=T("Δεν υπάρχουν αρκετά επαληθευμένα τεκμήρια για κουίζ.","Not enough verified records for a quiz.");return;}
        var owner=Window.GetWindow(this);var dialog=new QuizWindow(questions,owner);dialog.ShowDialog();
    }
    internal bool OpenEntry(string link)
    {
        if(!HistoryLink.TryParse(link,out var id))return false;
        _query.Text=HistoryLink.Create(id);Refresh(0);return _list.Items.Count==1;
    }
    internal bool IsEnglishUi=>_kind.Items[0]?.ToString()=="All"&&_status.Text.Contains("records");
    internal void RunSmoke()
    {
        if(_list.Items.Count==0)throw new Exception("Empty catalogue.");
        var e=(HistoryCatalog.Entry)_list.Items[0];if(!OpenEntry(e.Key))throw new Exception("Could not open history ID.");
        if(_list.Items.Count!=1||((HistoryCatalog.Entry)_list.Items[0]).Key!=e.Key)throw new Exception("Exact history link failed.");
        _query.Text="";_kind.SelectedIndex=1;Refresh(0);
        if(_list.Items.Count==0||_list.Items.Cast<HistoryCatalog.Entry>().Any(x=>x.Kind!="event"))throw new Exception("Kind filter failed.");
        _from.Text="0";Refresh(0);if(_list.Items.Count!=0||_copy.IsEnabled||_sources.IsEnabled)throw new Exception("History invalid filter state failed.");
        Reset();if(_list.Items.Count==0)throw new Exception("History reset failed.");
        var questions=_catalog.CreateYearQuiz(3,new Random(42));
        if(questions.Count==0)
        {
            // The real library is allowed to have no eligible verified questions.
            Quiz();
            if(!_status.Text.Contains(T("Δεν υπάρχουν αρκετά επαληθευμένα","Not enough verified")))throw new Exception("Empty quiz state failed.");
        }
        else if(questions.Any(q=>q.Evidence.Status!=Verification.Verified))throw new Exception("Unverified quiz evidence.");
        // UI-only synthetic fixtures, never added to DayStore or the public quiz.
        var fixtures=Enumerable.Range(1,3).Select(i=>new HistoryCatalog.QuizQuestion(
            new HistoryCatalog.Entry("synthetic-"+i,"event",1,1,1900+i,"SYNTHETIC UI TEST "+i,"Not a historical claim","",null,Array.Empty<SourceRef>(),null),
            new[]{1901,1902,1903,1904},1900+i)).ToArray();
        var quiz=new QuizWindow(fixtures,Window.GetWindow(this));try{quiz.RunSmoke();}finally{quiz.Close();}
    }
}

internal sealed class QuizWindow : Window
{
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    private readonly IReadOnlyList<HistoryCatalog.QuizQuestion> _questions;
    private readonly TextBlock _prompt=Text("",21),_feedback=Text(),_score=Text();
    private readonly StackPanel _choices=new();
    private readonly Button _next;
    private int _index,_correct;private bool _answered,_finished;
    public QuizWindow(IReadOnlyList<HistoryCatalog.QuizQuestion> questions,Window? owner)
    {
        _questions=questions;Title=T("Κουίζ χρονολογιών","Year quiz");Width=640;Height=550;MinWidth=480;MinHeight=420;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty,"OpsisBackgroundBrush");SetResourceReference(ForegroundProperty,"OpsisTextBrush");
        // A separate Window has no inherited resource scope; use the owner's existing palette.
        if(owner is not null){Owner=owner;Resources.MergedDictionaries.Add(owner.Resources);Closed+=(_,_)=>Resources.MergedDictionaries.Remove(owner.Resources); }
        _next=Button(T("Επόμενη","Next"),Advance,true);
        var p=new StackPanel{Margin=new Thickness(20)};
        foreach(var element in new UIElement[]{_score,_prompt,_choices,_feedback,Row(_next,Button(T("Κλείσιμο","Close"),Close))})p.Children.Add(element);
        Content=Scroll(p);ShowQuestion();
    }
    private void ShowQuestion()
    {
        var q=_questions[_index];_answered=false;_next.IsEnabled=false;_choices.Children.Clear();_feedback.Text="";
        _score.Text=$"{_index+1}/{_questions.Count} · {T("Σωστές","Correct")}: {_correct}";_prompt.Text=T("Ποιο έτος;\n","Which year?\n")+q.Evidence.Title;
        foreach(var year in q.Choices)_choices.Children.Add(Button(year.ToString(CultureInfo.InvariantCulture),()=>Answer(year)));
    }
    private void Answer(int year)
    {
        if(_answered||_finished)return;_answered=true;var q=_questions[_index];if(year==q.AnswerYear)_correct++;
        _score.Text=$"{_index+1}/{_questions.Count} · {T("Σωστές","Correct")}: {_correct}";
        _feedback.Text=(year==q.AnswerYear?T("Σωστά!","Correct!"):T("Λάθος επιλογή.","Incorrect choice."))+"\n"+$"{T("Σωστή απάντηση","Correct answer")}: {q.AnswerYear}\n{q.Evidence.Summary}\n"+string.Join("\n",q.Evidence.Sources.Select(s=>s.Citation+" "+s.Url));
        foreach(UIElement e in _choices.Children)e.IsEnabled=false;_next.IsEnabled=true;
    }
    private void Advance(){if(!_answered||_finished)return;if(++_index<_questions.Count)ShowQuestion();else{_finished=true;_prompt.Text=T("Ολοκληρώθηκε","Completed");_feedback.Text=$"{_correct}/{_questions.Count}";_choices.Children.Clear();_next.IsEnabled=false;}}
    internal void RunSmoke()
    {
        Advance();if(_index!=0||_next.IsEnabled)throw new Exception("Quiz advanced before answer.");
        for(int i=0;i<_questions.Count;i++){var q=_questions[i];Answer(i==0?q.Choices.First(y=>y!=q.AnswerYear):q.AnswerYear);Answer(q.AnswerYear);if(_correct!=i||!_next.IsEnabled)throw new Exception("Quiz scoring failed.");Advance();}
        Advance();Answer(0);if(!_finished||_index!=_questions.Count||_correct!=_questions.Count-1||_next.IsEnabled)throw new Exception("Quiz completion failed.");
    }
}
