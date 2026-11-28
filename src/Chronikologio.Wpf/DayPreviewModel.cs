using Chronikologio.Core;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace Chronikologio.Wpf;

public sealed class DayPreviewModel : INotifyPropertyChanged
{
    public sealed record Record(string Kind,string Title,string Detail,string Evidence);
    private readonly DayStore _store;
    private DateOnly _date;
    private Record[] _all=[];
    private string _filter="";
    private string _section="all";
    private Record? _selected;
    private static readonly DateOnly Min=new(1900,1,1),Max=new(2099,12,31);
    private readonly Command _prev,_next;
    public DayPreviewModel(DayStore store)
    {
        _store=store;
        _date=DateOnly.FromDateTime(DateTime.Today);
        _date=_date<Min?Min:_date>Max?Max:_date;
        _prev=new Command(()=>ChangeDate(-1),()=>_date>Min);
        _next=new Command(()=>ChangeDate(1),()=>_date<Max);
        Today=new Command(()=>SetDate(DateOnly.FromDateTime(DateTime.Today)));
        SelectSection=new Command(o=>{if(o is string s && s is "all" or "feast" or "event" or "birth" or "death" or "holiday" or "name"){_section=s;RefreshFilter();}});
        Reload();
    }
    public event PropertyChangedEventHandler? PropertyChanged;
    private void Notify([CallerMemberName] string? name=null)=>PropertyChanged?.Invoke(this,new(name));
    public ICommand Previous=>_prev;
    public ICommand Next=>_next;
    public ICommand Today{get;}
    public ICommand SelectSection{get;}
    public string DateTitle=>_date.ToString("dddd, d MMMM yyyy",CultureInfo.GetCultureInfo("el-GR"));
    public DateTime? SelectedDate {get=>_date.ToDateTime(TimeOnly.MinValue);set{if(value.HasValue)SetDate(DateOnly.FromDateTime(value.Value));}}
    public string Fasting{get;private set;}="";
    public IReadOnlyList<Record> Records{get;private set;}=[];
    public string CountLabel=>$"{Records.Count} καταχωρίσεις";
    public string Filter{get=>_filter;set{if(_filter==value)return;_filter=value??"";Notify();RefreshFilter();}}
    public Record? Selected{get=>_selected;set{if(ReferenceEquals(_selected,value))return;_selected=value;Notify();}}
    public void SetDate(DateOnly date)
    {
        if(date<Min||date>Max||date==_date)return;
        _date=date;Reload();_prev.Refresh();_next.Refresh();
    }
    private void ChangeDate(int days)=>SetDate(_date.AddDays(days));
    private void Reload()
    {
        var day=_store.GetDay(_date);
        var list=new List<Record>();
        static string Evidence(Verification state, IEnumerable<SourceRef> sources)=>state+"\n"+string.Join("\n",sources.Select(s=>s.Citation+(string.IsNullOrWhiteSpace(s.Url)?"":"\n"+s.Url)));
        foreach(var h in day.HolidayList)list.Add(new("holiday",h.Name,h.Note??h.Place??"", "Καταγεγραμμένη αργία/εορτή · εκκρεμεί πλήρης επίσημη διασταύρωση"));
        foreach(var c in day.Commemorations)
        {
            list.Add(new("feast",c.Title,c.Summary+"\n\n"+c.Details,Evidence(c.Status,c.Sources)));
            foreach(var n in c.Names)
                list.Add(new("name",n.Name,n.Etymology.Origin+" · "+n.Etymology.Meaning+"\n"+n.Etymology.Note+"\n"+string.Join(", ",n.Variants)+"\n"+c.Title,Evidence(c.Status,c.Sources)));
        }
        foreach(var e in day.Events)list.Add(new("event",(e.Year is int y?y.ToString(CultureInfo.InvariantCulture)+" · ":"")+e.Title,e.Summary+"\n\n"+e.Details,Evidence(e.Status,e.Sources)));
        foreach(var p in day.People)list.Add(new("birth",p.YearText+" · "+p.Name,p.Description+"\n\n"+p.Details,"Γέννηση · χωρίς ανεξάρτητη ένδειξη επαλήθευσης"));
        foreach(var p in day.DeathList)list.Add(new("death",p.YearText+" · "+p.Name,p.Description+"\n\n"+p.Details,"Θάνατος · χωρίς ανεξάρτητη ένδειξη επαλήθευσης"));
        _all=list.ToArray();Fasting=day.Fasting??"";
        Notify(nameof(Fasting));Notify(nameof(DateTitle));Notify(nameof(SelectedDate));RefreshFilter();
    }
    private void RefreshFilter()
    {
        var compare=CultureInfo.GetCultureInfo("el-GR").CompareInfo;
        Records=_all.Where(r=>(_section=="all"||r.Kind==_section)&&(_filter.Length==0||compare.IndexOf(r.Title,_filter,CompareOptions.IgnoreCase|CompareOptions.IgnoreNonSpace)>=0)).ToArray();
        Notify(nameof(Records));Selected=Records.FirstOrDefault();Notify(nameof(CountLabel));
    }
    private sealed class Command : ICommand
    {
        private readonly Action<object?> _run;private readonly Func<bool> _can;
        public Command(Action run,Func<bool>? can=null):this(_=>run(),can){}
        public Command(Action<object?> run,Func<bool>? can=null){_run=run;_can=can??(()=>true);}
        public event EventHandler? CanExecuteChanged;
        public bool CanExecute(object? parameter)=>_can();
        public void Execute(object? parameter){if(_can())_run(parameter);}
        public void Refresh()=>CanExecuteChanged?.Invoke(this,EventArgs.Empty);
    }
}