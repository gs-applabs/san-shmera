using System.Windows;
using System.Windows.Controls;
using Chronikologio.Core;
using static Chronikologio.Wpf.WorkspaceUi;

namespace Chronikologio.Wpf;

internal sealed class NameSearchWorkspace : UserControl
{
    private readonly DayStore _store;
    private readonly Action<DateOnly> _open;
    private readonly int _year;
    private readonly TextBox _query=Input(T("Όνομα ή παραλλαγή","Name or variant"),120,250);
    private readonly ListBox _list=List(T("Ονομαστικές εορτές","Name days"));
    private readonly TextBlock _detail=Text(),_status=Text();
    private sealed record Hit(int Month,int Day,NameDay Name)
    {public string Label=>$"{Day:D2}/{Month:D2} · {Name.Name}";}
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    public NameSearchWorkspace(DayStore store,int year,Action<DateOnly> open)
    {
        _store=store;_year=year;_open=open;
        _list.DisplayMemberPath="Label";_list.SelectionChanged+=(_,_)=>Detail();
        var page=Page(T("Αναζήτηση ονομάτων","Name search"),
            T("Ακριβές όνομα ή παραλλαγή στο επιλεγμένο έτος, με τις κινητές και μεταφερόμενες εορτές του ημερολογίου.","Exact name or variant in the selected year, including movable and transferred feasts from the calendar."),
            Row(Text(T("Έτος: ","Year: ")+_year),_query,Button(T("Αναζήτηση","Search"),Search,true),Button(T("Άνοιγμα ημέρας","Open day"),Open)),_status);
        page.Children.Add(Split(_list,Card(Scroll(_detail))));Content=page;
        _query.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter)Search();};
        _list.MouseDoubleClick+=(_,_)=>Open();
        _list.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){Open();e.Handled=true;}};
    }
    private void Search()
    {
        var query=_query.Text.Trim();
        var compare=Loc.Culture.CompareInfo;
        bool Match(string s)=>compare.Compare(s,query,System.Globalization.CompareOptions.IgnoreCase|System.Globalization.CompareOptions.IgnoreNonSpace)==0;
        var hits=query.Length==0?Array.Empty<Hit>():Enumerable.Range(0,DateTime.IsLeapYear(_year)?366:365).Select(i=>new DateOnly(_year,1,1).AddDays(i)).SelectMany(d=>_store.GetDay(d).Names.Where(n=>Match(n.Name)||n.Variants.Any(Match)).Select(n=>new Hit(d.Month,d.Day,n))).DistinctBy(x=>(x.Month,x.Day,x.Name.Name)).ToArray();
        _list.ItemsSource=hits;_list.SelectedIndex=hits.Length==0?-1:0;
        _status.Text=T("Αποτελέσματα: ","Results: ")+hits.Length;
    }
    private void Detail()
    {
        _detail.Text=_list.SelectedItem is Hit h?h.Name.Name+"\n"+h.Name.Etymology.Origin+" · "+h.Name.Etymology.Meaning+"\n"+h.Name.Etymology.Note+"\n"+string.Join(", ",h.Name.Variants):"";
    }
    private void Open()
    {
        if(_list.SelectedItem is not Hit h)return;
        if(h.Day>DateTime.DaysInMonth(_year,h.Month)){_status.Text=T("Η ημερομηνία δεν υπάρχει στο επιλεγμένο έτος.","Date unavailable in selected year.");return;}
        _open(new DateOnly(_year,h.Month,h.Day));
    }
    internal void RunSmoke()
    {
        var sample=Enumerable.Range(0,DateTime.IsLeapYear(_year)?366:365).Select(i=>new DateOnly(_year,1,1).AddDays(i)).SelectMany(d=>_store.GetDay(d).Names.Select(n=>new Hit(d.Month,d.Day,n))).FirstOrDefault();if(sample is null)throw new Exception("No name-day fixture.");
        _query.Text=sample.Name.Name;Search();
        if(!_list.Items.Cast<Hit>().Any(x=>x.Month==sample.Month&&x.Day==sample.Day))throw new Exception("Name search failed.");
        _query.Text="";Search();if(_list.Items.Count!=0)throw new Exception("Empty query retained results.");
        _query.Text=sample.Name.Name;Search();
    }
}
