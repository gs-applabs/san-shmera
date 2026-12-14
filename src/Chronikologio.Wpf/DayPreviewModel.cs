using Chronikologio.Core;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace Chronikologio.Wpf;

public sealed class DayPreviewModel : INotifyPropertyChanged
{
    public sealed record Record(string Kind,string Title,string Detail,string Evidence,IReadOnlyList<ImageRef>? Images=null,IReadOnlyList<SourceRef>? Sources=null,bool? Domestic=null,int? Year=null)
    {
        public string YearLabel=>Year is int y?y.ToString(CultureInfo.InvariantCulture):"—";
        public string CardLabel=>Year is int y&&y!=0?YearLabel:Kind switch{"holiday"=>Loc.Language=="en"?"Holiday":"Αργία","name"=>Loc.Language=="en"?"Name day":"Ονομαστική εορτή","feast"=>Loc.Language=="en"?"Commemoration":"Μνήμη",_=>""};
        // the calendar lists open with the same note about their source: the card shows what follows it
        public string Snippet{get{var text=Detail.Trim();if(!text.StartsWith("Η μνήμη αναφέρεται",StringComparison.Ordinal)&&!text.StartsWith("The commemoration is ",StringComparison.Ordinal))return text;var next=text.IndexOf('\n');var rest=next<0?"":text[next..].Trim();return rest.Length>0?rest:Loc.Language=="en"?"No life has been written for this commemoration yet.":"Δεν έχει γραφτεί ακόμη βίος για αυτή τη μνήμη.";}}
    }
    private DayStore _store;
    private DateOnly _date;
    private Record[] _all=[];
    private Record[] _featured=[];
    private int _featuredIndex;
    private readonly Command _featuredPrevious,_featuredNext;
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
        SelectSection=new Command(o=>{if(o is string s && s is "all" or "feast" or "event" or "birth" or "death" or "holiday" or "name" or "celebrations" or "people" or "domestic" or "world"){_section=s;RefreshFilter();}});
        _featuredPrevious=new Command(()=>MoveFeatured(-1),()=>_featured.Length>1);
        _featuredNext=new Command(()=>MoveFeatured(1),()=>_featured.Length>1);
        Reload();
    }
    public event PropertyChangedEventHandler? PropertyChanged;
    private void Notify([CallerMemberName] string? name=null)=>PropertyChanged?.Invoke(this,new(name));
    public ICommand Previous=>_prev;
    public ICommand Next=>_next;
    public ICommand Today{get;}
    public ICommand SelectSection{get;}
    public string ActiveSection=>_section;
    public string SectionTitle=>_section switch { "domestic"=>DomesticLabel,"world"=>WorldLabel, "event"=>Loc.Language=="en"?"Events":"Γεγονότα", "feast"=>Loc.Language=="en"?"Feasts":"Εορτές", "holiday"=>Loc.Language=="en"?"Holidays":"Αργίες", "name"=>Loc.Language=="en"?"Name days":"Ονομαστικές εορτές", "birth"=>Loc.Language=="en"?"Births":"Γεννήσεις", "death"=>Loc.Language=="en"?"Deaths":"Θάνατοι", "celebrations"=>Loc.Language=="en"?"Feasts / Holidays":"Εορτές / Αργίες", "people"=>Loc.Language=="en"?"People":"Πρόσωπα", _=>Loc.Language=="en"?"All daily records":"Όλες οι καταχωρίσεις ημέρας" };
    public string DateTitle=>_date.ToString("dddd, d MMMM yyyy",Loc.Culture);
    public DateTime? SelectedDate {get=>_date.ToDateTime(TimeOnly.MinValue);set{if(value.HasValue)SetDate(DateOnly.FromDateTime(value.Value));}}
    public string Fasting{get;private set;}="";
    public IReadOnlyList<Record> Records{get;private set;}=[];
    public IReadOnlyList<Record> TimelineRecords{get;private set;}=[];
    public bool HasTimeline=>TimelineRecords.Count>0;
    public bool SelectTimelineRecord(Record record)
    {
        if(!TimelineRecords.Any(r=>ReferenceEquals(r,record)))return false;
        Selected=record;return true;
    }
    public string DomesticLabel=>Loc.TR("chip.domestic",_store.Region);
    public string WorldLabel=>Loc.T("chip.world");
    public int DomesticCount=>_all.Count(r=>r.Kind=="event"&&r.Domestic==true);
    public int WorldCount=>_all.Count(r=>r.Kind=="event"&&r.Domestic==false);
    public string DomesticCaption=>$"{DomesticLabel} · {DomesticCount}";
    public string WorldCaption=>$"{WorldLabel} · {WorldCount}";
    public string BirthCaption=>$"{(Loc.Language=="en"?"Births":"Γεννήσεις")} · {_all.Count(r=>r.Kind=="birth")}";
    public string DeathCaption=>$"{(Loc.Language=="en"?"Deaths":"Θάνατοι")} · {_all.Count(r=>r.Kind=="death")}";
    public string NamesSummary{get;private set;}="";
    public bool HasNames=>NamesSummary.Length>0;
    public int EventCount=>_all.Count(r=>r.Kind=="event");
    public int FeastCount=>_all.Count(r=>r.Kind=="feast"||r.Kind=="holiday");
    public int PeopleCount=>_all.Count(r=>r.Kind=="birth"||r.Kind=="death");
    public ICommand FeaturedPrevious=>_featuredPrevious;
    public ICommand FeaturedNext=>_featuredNext;
    public bool HasMultipleFeatured=>_featured.Length>1;
    public string FeaturedPosition=>_featured.Length==0?"":$"{_featuredIndex+1} / {_featured.Length}";
    public Record? FeaturedRecord=>_featured.Length==0?null:_featured[_featuredIndex];
    private void MoveFeatured(int step)
    {
        if(_featured.Length<2)return;
        _featuredIndex=(_featuredIndex+step+_featured.Length)%_featured.Length;
        Notify(nameof(FeaturedRecord));Notify(nameof(FeaturedTitle));Notify(nameof(FeaturedPosition));Notify(nameof(FeaturedLabel));Notify(nameof(FeaturedText));
    }
    public string FeaturedTitle=>FeaturedRecord?.Title ?? (Loc.Language=="en"?"No entries for this date":"Δεν υπάρχουν καταχωρίσεις για την ημέρα");
    public string FeaturedLabel=>FeaturedRecord?.Kind=="feast"?(Loc.Language=="en"?"Saint of the day":"Άγιος της ημέρας"):(Loc.Language=="en"?"On this day":"Σαν σήμερα");
    public string FeaturedText=>(FeaturedRecord?.Detail??"").Trim();
    public string FeaturedMore=>Loc.Language=="en"?"Read the full text →":"Διαβάστε όλο το κείμενο →";
    public string CountLabel=>Loc.Language=="en"?$"{Records.Count} records":$"{Records.Count} καταχωρίσεις";
    public string Filter{get=>_filter;set{if(_filter==value)return;_filter=value??"";Notify();RefreshFilter();}}
    public bool HasSelectedRecord=>Selected is not null;
    public bool HasSelectedSources=>Selected?.Sources?.Any(s=>HistoryLink.SourceUri(s.Url) is not null)==true;
    public IReadOnlyList<Record> AllRecords=>Array.AsReadOnly(_all);
    public bool HasSelectedImages=>Selected?.Images is {Count:>0};
    public string EmptyMessage=>Records.Count==0?(Loc.Language=="en"?"No matching daily records. Change the search or category.":"Δεν βρέθηκαν καταχωρίσεις. Αλλάξτε την αναζήτηση ή την κατηγορία."):"";
    public Record? Selected{get=>_selected;set{if(ReferenceEquals(_selected,value))return;_selected=value;Notify();Notify(nameof(HasSelectedImages));Notify(nameof(HasSelectedRecord));Notify(nameof(HasSelectedSources));}}
    public void SetDate(DateOnly date)
    {
        if(date<Min||date>Max||date==_date)return;
        _date=date;Reload();_prev.Refresh();_next.Refresh();
    }
    public void ChangeStore(DayStore store){_store=store;Reload();}
    private void ChangeDate(int days)=>SetDate(_date.AddDays(days));
    private void Reload()
    {
        var day=_store.GetDay(_date);
        var list=new List<Record>();
        static string Evidence(Verification state, IEnumerable<SourceRef> sources)=>state+"\n"+string.Join("\n",sources.Select(s=>s.Citation+(string.IsNullOrWhiteSpace(s.Url)?"":"\n"+s.Url)));
        foreach(var h in day.HolidayList)list.Add(new("holiday",h.Name,h.Note??h.Place??"", Loc.Language=="en"?"Recorded holiday · official cross-check pending":"Καταγεγραμμένη αργία/εορτή · εκκρεμεί πλήρης επίσημη διασταύρωση"));
        foreach(var c in day.Commemorations)
        {
            list.Add(new("feast",c.Title,c.Summary+"\n\n"+c.Details,Evidence(c.Status,c.Sources),c.Images,c.Sources));
            foreach(var n in c.Names)
                list.Add(new("name",n.Name,n.Etymology.Origin+" · "+n.Etymology.Meaning+"\n"+n.Etymology.Note+"\n"+string.Join(", ",n.Variants)+"\n"+c.Title,Evidence(c.Status,c.Sources),Sources:c.Sources));
        }
        foreach(var e in day.Events)list.Add(new("event",(e.Year is int y?y.ToString(CultureInfo.InvariantCulture)+" · ":"")+e.Title,e.Summary+"\n\n"+e.Details,Evidence(e.Status,e.Sources),e.Images,e.Sources,Countries.IsDomestic(_store.Region,e),e.Year));
        foreach(var p in day.People)list.Add(new("birth",p.YearText+" · "+p.Name,p.Description+"\n\n"+p.Details,Loc.Language=="en"?"Birth · no separate verification flag":"Γέννηση · χωρίς ανεξάρτητη ένδειξη επαλήθευσης",p.Images,Year:p.Year));
        foreach(var p in day.DeathList)list.Add(new("death",p.YearText+" · "+p.Name,p.Description+"\n\n"+p.Details,Loc.Language=="en"?"Death · no separate verification flag":"Θάνατος · χωρίς ανεξάρτητη ένδειξη επαλήθευσης",p.Images,Year:p.Year));
        _all=list.ToArray();Fasting=day.Fasting??"";
        NamesSummary=string.Join(" · ",day.Names.GroupBy(n=>n.Name).Select(g=>{var variants=g.SelectMany(n=>n.Variants).Where(v=>!string.IsNullOrWhiteSpace(v)).Distinct().ToArray();return variants.Length==0?g.Key:g.Key+" ("+string.Join(", ",variants)+")";}));
        Notify(nameof(NamesSummary));Notify(nameof(HasNames));Notify(nameof(DomesticCaption));Notify(nameof(WorldCaption));Notify(nameof(BirthCaption));Notify(nameof(DeathCaption));Notify(nameof(DomesticCount));Notify(nameof(WorldCount));
        _featured=_all.Where(r=>r.Kind=="feast").OrderByDescending(r=>r.Images is {Count:>0}).ToArray();
        if(_featured.Length==0)_featured=_all.Take(1).ToArray();
        _featuredIndex=0;Notify(nameof(FeaturedPosition));Notify(nameof(HasMultipleFeatured));_featuredPrevious.Refresh();_featuredNext.Refresh();
        Notify(nameof(EventCount));Notify(nameof(FeastCount));Notify(nameof(PeopleCount));Notify(nameof(FeaturedRecord));Notify(nameof(FeaturedTitle));Notify(nameof(FeaturedLabel));Notify(nameof(FeaturedText));Notify(nameof(FeaturedMore));Notify(nameof(Fasting));Notify(nameof(DateTitle));Notify(nameof(SelectedDate));RefreshFilter();
    }
    private void RefreshFilter()
    {
        var compare=Loc.Culture.CompareInfo;
        var previous=Selected;
        Notify(nameof(ActiveSection));Notify(nameof(SectionTitle));
        Records=_all.Where(r=>(_section=="all"||r.Kind==_section||(_section=="celebrations"&&r.Kind is "feast" or "holiday")||(_section=="people"&&r.Kind is "birth" or "death")||(_section=="domestic"&&r.Kind=="event"&&r.Domestic==true)||(_section=="world"&&r.Kind=="event"&&r.Domestic==false))&&(_filter.Length==0||compare.IndexOf(r.Title,_filter,CompareOptions.IgnoreCase|CompareOptions.IgnoreNonSpace)>=0)).ToArray();
        TimelineRecords=Records.Where(r=>r.Year.HasValue&&r.Year.Value!=0).OrderBy(r=>r.Year).ToArray();
        if(_section=="all"&&_filter.Trim().Length==0)Records=Records.Where(r=>r.Kind!="name"&&!(r.Year.HasValue&&r.Year.Value!=0)).ToArray();
        else if(_section=="celebrations")Records=Records.Where(r=>r.Kind!="name").ToArray();
        Notify(nameof(TimelineRecords));Notify(nameof(HasTimeline));
        Notify(nameof(Records));Selected=previous is not null&&Records.Any(r=>ReferenceEquals(r,previous))?previous:Records.FirstOrDefault();Notify(nameof(CountLabel));Notify(nameof(EmptyMessage));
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