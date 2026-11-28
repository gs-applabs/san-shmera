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
            T("Ακριβές όνομα ή παραλλαγή σε όλη τη βιβλιοθήκη. Οι σταθερές ημερομηνίες είναι ενδεικτικές· οι κινητές εορτές διασταυρώνονται στην ημερήσια προβολή.","Exact name or variant across the library. Fixed calendar entries are indicative; movable feasts are checked in the daily view."),
            Row(_query,Button(T("Αναζήτηση","Search"),Search,true),Button(T("Άνοιγμα ημέρας","Open day"),Open)),_status);
        page.Children.Add(Split(_list,Card(Scroll(_detail))));Content=page;
        _query.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter)Search();};
    }
    private void Search()
    {
        var query=_query.Text.Trim();
        var hits=query.Length==0?Array.Empty<Hit>():_store.FindName(query).Select(x=>new Hit(x.Month,x.Day,x.Name)).DistinctBy(x=>(x.Month,x.Day,x.Name.Name)).ToArray();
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
        var sample=_store.AllNames().FirstOrDefault();if(sample.Name is null)throw new Exception("No name-day fixture.");
        _query.Text=sample.Name.Name;Search();
        if(!_list.Items.Cast<Hit>().Any(x=>x.Month==sample.Month&&x.Day==sample.Day))throw new Exception("Name search failed.");
        _query.Text="";Search();if(_list.Items.Count!=0)throw new Exception("Empty query retained results.");
        _query.Text=sample.Name.Name;Search();
    }
}
