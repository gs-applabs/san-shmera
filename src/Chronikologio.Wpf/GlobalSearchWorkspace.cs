using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Chronikologio.Core;
using static Chronikologio.Wpf.WorkspaceUi;

namespace Chronikologio.Wpf;

internal sealed class GlobalSearchWorkspace : UserControl
{
    private readonly DayStore _store;
    private readonly Action<DateOnly> _openDay;
    private readonly Func<string,bool> _openEntry;
    private readonly int _year;
    private HistoryCatalog? _history;
    private readonly TextBox _query=Input(T("Αναζήτηση βιβλιοθήκης","Search library"),150,280);
    private readonly ComboBox _kind=Combo(T("Κατηγορία","Category"),new[]{T("Όλα","All"),T("Ιστορία / πρόσωπα","History / people"),T("Εορτές","Feasts"),T("Ονόματα","Names")},170);
    private readonly ListBox _list=List(T("Αποτελέσματα","Results"));
    private readonly TextBlock _detail=Text(),_status=Text();
    private sealed record Hit(string Label,int Month,int Day,string Detail,string? Key=null);
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    public GlobalSearchWorkspace(DayStore store,int year,Action<DateOnly> openDay,Func<string,bool> openEntry)
    {
        _store=store;_year=year;_openDay=openDay;_openEntry=openEntry;
        _list.DisplayMemberPath="Label";_list.SelectionChanged+=(_,_)=>_detail.Text=(_list.SelectedItem as Hit)?.Detail??"";
        var page=Page(T("Καθολική αναζήτηση","Global search"),T("Δημόσια βιβλιοθήκη μόνο. Έως 100 αποτελέσματα ανά κατηγορία· περιορίστε την αναζήτηση για περισσότερη ακρίβεια.","Public library only. Up to 100 results per category; refine your query for greater precision."),
            Row(_query,_kind,Button(T("Αναζήτηση","Search"),Search,true),Button(T("Άνοιγμα","Open"),Open)),_status);
        page.Children.Add(Split(_list,Card(Scroll(_detail))));Content=page;
        _query.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter)Search();};
        _list.MouseDoubleClick+=(_,_)=>Open();
    }
    internal void FocusQuery()=>_query.Focus();
    private void Search()
    {
        var q=_query.Text.Trim();var hits=new List<Hit>();int total=0;
        if(q.Length==0){_list.ItemsSource=null;_detail.Text="";_status.Text=T("Εισάγετε όρο αναζήτησης.","Enter a search term.");return;}
        var compare=Loc.Culture.CompareInfo;
        bool Match(string? s)=>s is not null&&compare.IndexOf(s,q,CompareOptions.IgnoreCase|CompareOptions.IgnoreNonSpace)>=0;
        int kind=_kind.SelectedIndex;
        if(kind is 0 or 1)
        {
            _history??=new HistoryCatalog(_store,Loc.Language);
            var p=_history.Search(q,"all",null,null,false,0,100);
            total+=p.Total;
            hits.AddRange(p.Entries.Select(e=>new Hit($"{e.Day:D2}/{e.Month:D2} · {e.Title}",e.Month,e.Day,e.Summary+"\n"+e.Details+"\n"+string.Join("\n",e.Sources.Select(s=>s.Citation+" "+s.Url)),e.Key)));
        }
        if(kind is 0 or 2)
        {
            int count=0;
            for(var date=new DateOnly(2000,1,1);date.Year==2000;date=date.AddDays(1))
                foreach(var c in _store.GetDayIn(date.Month,date.Day,Loc.Language).Commemorations.Where(c=>Match(c.Title)))
                {
                    if(count++<100)hits.Add(new($"{date:dd/MM} · {c.Title}",date.Month,date.Day,c.Summary+"\n"+c.Details+"\n"+string.Join("\n",c.Sources.Select(s=>s.Citation+" "+s.Url))));
                }
            total+=count;
        }
        if(kind is 0 or 3)
        {
            int count=0;
            foreach(var n in _store.AllNames().Where(n=>Match(n.Name.Name)||n.Name.Variants.Any(Match)).DistinctBy(n=>(n.Month,n.Day,n.Name.Name)))
            {
                if(count++<100)hits.Add(new($"{n.Day:D2}/{n.Month:D2} · {n.Name.Name}",n.Month,n.Day,n.Name.Etymology.Origin+" · "+n.Name.Etymology.Meaning+"\n"+n.Name.Etymology.Note));
            }
            total+=count;
        }
        _list.ItemsSource=hits;_list.SelectedIndex=hits.Count==0?-1:0;
        _status.Text=T("Εμφανίζονται ","Showing ")+hits.Count+"/"+total;
    }
    private void Open()
    {
        if(_list.SelectedItem is not Hit h)return;
        if(h.Key is not null&&_openEntry(h.Key))return;
        if(h.Day>DateTime.DaysInMonth(_year,h.Month)){_status.Text=T("Η ημέρα δεν υπάρχει στο έτος.","Date unavailable in selected year.");return;}
        _openDay(new DateOnly(_year,h.Month,h.Day));
    }
    internal void RunSmoke()
    {
        var n=_store.AllNames().First();_kind.SelectedIndex=3;_query.Text=n.Name.Name;Search();
        if(!_list.Items.Cast<Hit>().Any(x=>x.Month==n.Month&&x.Day==n.Day))throw new Exception("Global name search failed.");
        _kind.SelectedIndex=1;_query.Text="birth:01-01:1484:8a13fb59";Search();
        if(_store.Region=="gr"&&_list.Items.Count!=1)throw new Exception("Global historical ID search failed.");
        _query.Text="";Search();if(_list.Items.Count!=0)throw new Exception("Empty global query retained results.");
        _query.Text=n.Name.Name;_kind.SelectedIndex=0;Search();
    }
}
