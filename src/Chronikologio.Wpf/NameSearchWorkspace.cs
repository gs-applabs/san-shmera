using System.Windows;
using System.Windows.Controls;
using Chronikologio.Core;
using static Chronikologio.Wpf.WorkspaceUi;

namespace Chronikologio.Wpf;

internal sealed class NameSearchWorkspace : UserControl
{
    private readonly Action<DateOnly> _open;
    private readonly int _year;
    private readonly AnnualSearchProjection _annual;
    private readonly CataloguePager _pager;
    private readonly Button _openButton;
    private readonly CheckBox _partial=Check(T("Μερική αντιστοίχιση","Partial match"));
    private string _activeQuery="";
    private bool _activePartial;
    private readonly TextBox _query=Input(T("Όνομα ή παραλλαγή","Name or variant"),120,250);
    private readonly ListBox _list=List(T("Ονομαστικές εορτές","Name days"));
    private readonly TextBlock _detail=Text(),_status=Text();
    private sealed record Hit(int Month,int Day,NameDay Name)
    {public string Label=>$"{Day:D2}/{Month:D2} · {Name.Name}";}
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    public NameSearchWorkspace(DayStore store,int year,Action<DateOnly> open)
    {
        _year=year;_open=open;_annual=new(store,year);
        _pager=new CataloguePager(RenderPage);
        _openButton=Button(T("Άνοιγμα ημέρας","Open day"),Open);_openButton.IsEnabled=false;
        _list.DisplayMemberPath="Label";_list.SelectionChanged+=(_,_)=>Detail();
        var page=Page(T("Αναζήτηση ονομάτων","Name search"),
            T("Ακριβές όνομα ή παραλλαγή, προαιρετικά μέρος του ονόματος. Περιλαμβάνονται οι κινητές και μεταφερόμενες εορτές του επιλεγμένου έτους.","Exact name or variant, optionally part of a name. Includes movable and transferred feasts in the selected year."),
            Row(Text(T("Έτος: ","Year: ")+_year),_query,_partial),
            Row(Button(T("Αναζήτηση","Search"),Search,true),_openButton,Button(T("Εκκαθάριση","Clear"),Clear)),_pager.View,_status);
        page.Children.Add(Split(_list,Card(Scroll(_detail))));Content=page;
        _query.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter)Search();};
        _list.MouseDoubleClick+=(_,_)=>Open();
        _list.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){Open();e.Handled=true;}};
    }
    private void Clear()
    {
        _query.Text="";_partial.IsChecked=false;Search();_query.Focus();
    }
    private void Search()
    {
        _activeQuery=_query.Text.Trim();_activePartial=_partial.IsChecked==true;
        _pager.Reset();RenderPage();
    }
    private void RenderPage()
    {
        var query=_activeQuery;
        var compare=Loc.Culture.CompareInfo;
        const System.Globalization.CompareOptions options=System.Globalization.CompareOptions.IgnoreCase|System.Globalization.CompareOptions.IgnoreNonSpace;
        bool Match(string s)=>_activePartial?compare.IndexOf(s,query,options)>=0:compare.Compare(s,query,options)==0;
        var hits=new List<Hit>(CataloguePager.Size);
        int total=0;
        if(query.Length>0)
        {
            foreach(var d in _annual.Days)
            {
                foreach(var n in d.Names.Where(n=>Match(n.Name)||n.Variants.Any(Match)||n.Originals.Any(Match)).DistinctBy(n=>n.Name))
                {
                    if(total>=_pager.Offset&&hits.Count<CataloguePager.Size)hits.Add(new Hit(d.Date.Month,d.Date.Day,n));
                    total++;
                }
            }
        }
        _list.ItemsSource=hits;_list.SelectedIndex=hits.Count==0?-1:0;Detail();
        _pager.Update(total,hits.Count);
        _status.Text=T("Αποτελέσματα: ","Results: ")+total;
    }
    private void Detail()
    {
        _openButton.IsEnabled=_list.SelectedItem is Hit;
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
        var snapshot=_annual.Days;var sample=snapshot.SelectMany(d=>d.Names.Select(n=>new Hit(d.Date.Month,d.Date.Day,n))).FirstOrDefault();if(sample is null)throw new Exception("No name-day fixture.");
        _query.Text=sample.Name.Name;Search();
        if(!_list.Items.Cast<Hit>().Any(x=>x.Month==sample.Month&&x.Day==sample.Day))throw new Exception("Name search failed.");
        _query.Text="";Search();if(_list.Items.Count!=0)throw new Exception("Empty query retained results.");
        _query.Text=sample.Name.Name;Search();if(!ReferenceEquals(snapshot,_annual.Days))throw new Exception("Annual projection rebuilt.");
        var variant=snapshot.SelectMany(d=>d.Names.Select(n=>(Date:d.Date,Name:n))).FirstOrDefault(x=>x.Name.Variants.Any(v=>!string.IsNullOrWhiteSpace(v)));
        if(variant.Name is not null)
        {
            _query.Text=variant.Name.Variants.First(v=>!string.IsNullOrWhiteSpace(v));Search();
            if(!_list.Items.Cast<Hit>().Any(x=>x.Month==variant.Date.Month&&x.Day==variant.Date.Day&&x.Name.Name==variant.Name.Name))
                throw new Exception("Name variant search failed.");
        }
        // Select a real common letter, independently enumerate expected matches and compare pages.
        const string common="αεηιοωaeiou";
        var compare=Loc.Culture.CompareInfo;
        const System.Globalization.CompareOptions options=System.Globalization.CompareOptions.IgnoreCase|System.Globalization.CompareOptions.IgnoreNonSpace;
        Hit[] Expected(string q)=>snapshot.SelectMany(d=>d.Names.Where(n=>compare.IndexOf(n.Name,q,options)>=0||n.Variants.Any(v=>compare.IndexOf(v,q,options)>=0)).DistinctBy(n=>n.Name).Select(n=>new Hit(d.Date.Month,d.Date.Day,n))).ToArray();
        var best=common.Select(ch=>(Query:ch.ToString(),Rows:Expected(ch.ToString()))).OrderByDescending(x=>x.Rows.Length).First();
        if(best.Rows.Length==0)throw new Exception("Missing real partial name fixture.");
        _partial.IsChecked=true;_query.Text=best.Query;Search();
        if(_pager.Total!=best.Rows.Length||!_list.Items.Cast<Hit>().SequenceEqual(best.Rows.Take(CataloguePager.Size)))throw new Exception("Partial name first page failed.");
        if(best.Rows.Length>CataloguePager.Size)
        {
            _query.Text="UNSUBMITTED EDIT";_partial.IsChecked=false;_pager.NextForSmoke();
            if(_pager.Offset!=CataloguePager.Size||!_list.Items.Cast<Hit>().SequenceEqual(best.Rows.Skip(CataloguePager.Size).Take(CataloguePager.Size)))throw new Exception("Partial name next page failed.");
            _pager.PreviousForSmoke();
            if(_pager.Offset!=0||!_list.Items.Cast<Hit>().SequenceEqual(best.Rows.Take(CataloguePager.Size)))throw new Exception("Partial name previous page failed.");
        }
        Clear();if(_pager.Total!=0||_pager.Offset!=0||_list.Items.Count!=0||_openButton.IsEnabled||_partial.IsChecked==true)throw new Exception("Name clear failed.");
    }
}
