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
    private readonly AnnualSearchProjection _annual;
    private readonly CataloguePager _pager;
    private readonly Button _open;
    private string _activeQuery="";
    private int _activeKind;
    private readonly TextBox _query=Input(T("Αναζήτηση βιβλιοθήκης","Search library"),150,280);
    private readonly ComboBox _kind=Combo(T("Κατηγορία","Category"),new[]{T("Όλα","All"),T("Ιστορία / πρόσωπα","History / people"),T("Εορτές","Feasts"),T("Ονόματα","Names"),T("Αργίες / μνήμες","Holidays / remembrance")},190);
    private readonly ListBox _list=List(T("Αποτελέσματα","Results"));
    private readonly TextBlock _detail=Text(),_status=Text();
    private sealed record Hit(string Label,int Month,int Day,string Detail,string? Key=null);
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    public GlobalSearchWorkspace(DayStore store,int year,Action<DateOnly> openDay,Func<string,bool> openEntry)
    {
        _store=store;_year=year;_openDay=openDay;_openEntry=openEntry;_annual=new(store,year);
        _pager=new CataloguePager(RenderPage);
        _open=Button(T("Άνοιγμα","Open"),Open);_open.IsEnabled=false;
        _list.DisplayMemberPath="Label";_list.SelectionChanged+=(_,_)=>{_detail.Text=(_list.SelectedItem as Hit)?.Detail??"";_open.IsEnabled=_list.SelectedItem is Hit;};
        var page=Page(T("Καθολική αναζήτηση","Global search"),T("Δημόσια βιβλιοθήκη μόνο. Εορτές, ονόματα και αργίες για το επιλεγμένο έτος. Όλα τα αποτελέσματα σε σελίδες των 100.","Public library only. Feasts, names and holidays for the selected year. All results in pages of 100."),
            Row(Text(T("Έτος: ","Year: ")+_year),_open),_pager.View,_status);
        page.Children.Add(Split(_list,Card(Scroll(_detail))));Content=page;
        _list.MouseDoubleClick+=(_,_)=>Open();
        _list.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){Open();e.Handled=true;}};
    }
    // the query and the category come from the search bar of the window; these two controls only hold them
    internal void Search(string query,int kind){_kind.SelectedIndex=kind;_query.Text=query;Search();}
    private void Search()
    {
        _activeQuery=_query.Text.Trim();_activeKind=_kind.SelectedIndex;
        _pager.Reset();RenderPage();
    }
    private void RenderPage()
    {
        var q=_activeQuery;var hits=new List<Hit>(CataloguePager.Size);int total=0;
        if(q.Length==0)
        {
            _list.ItemsSource=null;_detail.Text="";_open.IsEnabled=false;_pager.Update(0,0);
            _status.Text=T("Εισάγετε όρο αναζήτησης.","Enter a search term.");return;
        }
        // Count every match but build display strings only for the current page.
        void Add(Func<Hit> make)
        {
            if(total>=_pager.Offset&&hits.Count<CataloguePager.Size)hits.Add(make());
            total++;
        }
        var compare=Loc.Culture.CompareInfo;
        bool Match(string? s)=>s is not null&&compare.IndexOf(s,q,CompareOptions.IgnoreCase|CompareOptions.IgnoreNonSpace)>=0;
        int kind=_activeKind;
        if(kind is 0 or 1)
        {
            _history??=new HistoryCatalog(_store,Loc.Language);
            var p=_history.Search(q,"all",null,null,false,_pager.Offset,CataloguePager.Size);
            total=p.Total;
            hits.AddRange(p.Entries.Select(e=>new Hit($"{e.Day:D2}/{e.Month:D2} · {e.Title}",e.Month,e.Day,e.Summary+"\n"+e.Details+"\n"+string.Join("\n",e.Sources.Select(s=>s.Citation+" "+s.Url)),e.Key)));
        }
        if(kind is 0 or 2 or 3)
        {
            foreach(var day in _annual.Days)
            {
                var date=day.Date;
                if(kind is 0 or 2)foreach(var c in day.Feasts.Where(c=>Match(c.Title)))
                    Add(()=>new($"{date:dd/MM} · {c.Title}",date.Month,date.Day,c.Summary+"\n"+c.Details+"\n"+string.Join("\n",c.Sources.Select(s=>s.Citation+" "+s.Url))));
                if(kind is 0 or 3)foreach(var n in day.Names.Where(n=>Match(n.Name)||n.Variants.Any(Match)||n.Originals.Any(Match)).DistinctBy(n=>n.Name))
                    Add(()=>new($"{date:dd/MM} · {n.Name}",date.Month,date.Day,n.Etymology.Origin+" · "+n.Etymology.Meaning+"\n"+n.Etymology.Note));
            }
        }
        if(kind is 0 or 4)
        {
            // found by what is shown and, in English, by the Greek text too
            foreach(var h in _store.HolidaysOfYear(_year).Zip(Holidays.ForYear(_year,_store.Region)).Where(p=>Match(p.First.Name)||Match(p.First.Place)||Match(p.First.Note)||Match(p.Second.Name)||Match(p.Second.Place)||Match(p.Second.Note)).Select(p=>p.First))
                Add(()=>new($"{h.Date:dd/MM} · {h.Name}",h.Date.Month,h.Date.Day,Holidays.Line(h)+"\n"+h.Note+"\n"+T("Εκκρεμεί πλήρης επίσημη διασταύρωση.","Full official cross-check pending.")));
        }
        _list.ItemsSource=hits;_list.SelectedIndex=hits.Count==0?-1:0;_open.IsEnabled=hits.Count>0;
        _pager.Update(total,hits.Count);
        _status.Text=T("Σύνολο αποτελεσμάτων: ","Total matches: ")+total;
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
        var snapshot=_annual.Days;var fixture=snapshot.SelectMany(d=>d.Names.Select(n=>(Date:d.Date,Name:n))).First();_kind.SelectedIndex=3;_query.Text=fixture.Name.Name;Search();
        if(!_list.Items.Cast<Hit>().Any(x=>x.Month==fixture.Date.Month&&x.Day==fixture.Date.Day))throw new Exception("Global name search failed.");
        _kind.SelectedIndex=1;_query.Text="birth:01-01:1484:8a13fb59";Search();
        if(_store.Region=="gr"&&_list.Items.Count!=1)throw new Exception("Global historical ID search failed.");
        _query.Text="";Search();if(_list.Items.Count!=0)throw new Exception("Empty global query retained results.");
        var holiday=Holidays.ForYear(_year,_store.Region).First();_kind.SelectedIndex=4;_query.Text=holiday.Name;Search();
        if(!_list.Items.Cast<Hit>().Any(x=>x.Month==holiday.Date.Month&&x.Day==holiday.Date.Day))throw new Exception("Year-specific holiday search failed.");
        _query.Text=fixture.Name.Name;_kind.SelectedIndex=0;Search();if(!ReferenceEquals(snapshot,_annual.Days))throw new Exception("Annual projection rebuilt.");
        // The real history library contains many matches for common letters.
        _kind.SelectedIndex=1;_query.Text=Loc.Language=="en"?"a":"α";Search();
        var expected=_history!.Search(_activeQuery,"all",null,null,false,0,CataloguePager.Size);
        if(expected.Total<=CataloguePager.Size||_pager.Total!=expected.Total||_list.Items.Count!=CataloguePager.Size)
            throw new Exception("Global search first page failed.");
        var first=_list.Items.Cast<Hit>().Select(h=>h.Key).ToArray();
        _query.Text="UNSUBMITTED EDIT";_kind.SelectedIndex=4;_pager.NextForSmoke();
        var second=_history.Search(_activeQuery,"all",null,null,false,CataloguePager.Size,CataloguePager.Size);
        if(_pager.Offset!=CataloguePager.Size||!_list.Items.Cast<Hit>().Select(h=>h.Key).SequenceEqual(second.Entries.Select(e=>e.Key)))
            throw new Exception("Global search next page or active filter failed.");
        _pager.PreviousForSmoke();
        if(_pager.Offset!=0||!_list.Items.Cast<Hit>().Select(h=>h.Key).SequenceEqual(first))throw new Exception("Global search previous page failed.");
        _query.Text="";Search();
        if(_pager.Total!=0||_pager.Offset!=0||_list.Items.Count!=0||_open.IsEnabled)throw new Exception("Global search clear paging failed.");
    }
}
