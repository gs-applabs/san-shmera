using System.Windows;
using System.Windows.Controls;
using Chronikologio.Core;
using static Chronikologio.Wpf.WorkspaceUi;

namespace Chronikologio.Wpf;

internal sealed class CalendarBrowser : UserControl
{
    private readonly DayStore _store;
    private readonly Action<DateOnly> _open;
    private readonly Calendar _calendar=new(){DisplayDateStart=new DateTime(1900,1,1),DisplayDateEnd=new DateTime(2099,12,31)};
    private readonly TextBlock _summary=Text();
    private readonly ListBox _holidays=List(T("Αργίες και μνήμες έτους","Annual holidays and remembrance"));
    private readonly ContentControl _left=new();
    private readonly ComboBox _holidayYear=Combo(T("Έτος αργιών","Holiday year"),Enumerable.Range(1900,200).Select(y=>y.ToString(System.Globalization.CultureInfo.InvariantCulture)),100);
    private bool _changingYear;
    private static readonly DateOnly FirstDate=new(1900,1,1),LastDate=new(2099,12,31);
    private static DateOnly Supported(DateOnly date)=>date<FirstDate?FirstDate:date>LastDate?LastDate:date;
    private sealed record HolidayRow(Holiday Holiday,string Region)
    {
        public string Label=>Civil(Holiday.Date)+" · "+Holiday.Name+" · "+HolidayEvidence.For(Holiday,Region).Label(Loc.Language=="en");
    }
    private DateOnly _selected;
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    public CalendarBrowser(DayStore store,DateOnly selected,Action<DateOnly> open)
    {
        _store=store;_open=open;selected=Supported(selected);_selected=selected;
        _holidayYear.SelectedIndex=selected.Year-1900;
        _holidayYear.Visibility=Visibility.Collapsed;
        _holidayYear.SelectionChanged+=(_,_)=>{if(!_changingYear&&ReferenceEquals(_left.Content,_holidays))RefreshHolidays();};
        Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("/Chronikologio;component/CalendarTheme.xaml",UriKind.Relative)});
        _calendar.SetResourceReference(FrameworkElement.StyleProperty,"ChronNativeCalendar");
        _calendar.Language=UiLanguage.Current;
        System.Windows.Automation.AutomationProperties.SetName(_calendar,T("Ημερολόγιο μήνα ή έτους","Month or year calendar"));
        System.Windows.Automation.AutomationProperties.SetName(_summary,T("Σύνοψη επιλεγμένης ημέρας","Selected day summary"));
        System.Windows.Automation.AutomationProperties.SetLiveSetting(_summary,System.Windows.Automation.AutomationLiveSetting.Polite);
        _calendar.FirstDayOfWeek=DayOfWeek.Monday;
        _calendar.SelectedDate=selected.ToDateTime(TimeOnly.MinValue);_calendar.DisplayDate=_calendar.SelectedDate.Value;
        _calendar.HorizontalAlignment=HorizontalAlignment.Stretch;_calendar.MaxWidth=460;_calendar.VerticalAlignment=VerticalAlignment.Top;
        _calendar.SelectedDatesChanged+=(_,_)=>{if(_calendar.SelectedDate is DateTime d){_selected=DateOnly.FromDateTime(d);Refresh();}};
        var page=Page(T("Ημερολόγιο","Calendar"),T("Μήνας και έτος · επιλέξτε ημερομηνία για την πλήρη ημερήσια προβολή.","Month and year · select a date to open its daily overview."),
            Row(Button(T("Μήνας","Month"),()=>ShowCalendar(CalendarMode.Month)),Button(T("Έτος","Year"),()=>ShowCalendar(CalendarMode.Year)),Button(T("Αργίες έτους","Annual holidays"),ShowHolidays),_holidayYear,
                Button(T("Σήμερα","Today"),()=>Select(DateOnly.FromDateTime(DateTime.Today))),Button(T("Άνοιγμα ημέρας","Open day"),()=>_open(_selected),true)));
        _holidays.DisplayMemberPath="Label";_holidays.SelectionChanged+=(_,_)=>{if(_holidays.SelectedItem is HolidayRow row){_selected=row.Holiday.Date;Refresh();}};
        _holidays.MouseDoubleClick+=(_,e)=>{if(e.OriginalSource is DependencyObject source&&ItemsControl.ContainerFromElement(_holidays,source) is ListBoxItem item&&item.DataContext is HolidayRow row){e.Handled=true;_open(row.Holiday.Date);}};
        _holidays.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter&&_holidays.SelectedItem is HolidayRow){e.Handled=true;_open(_selected);}};
        _left.Content=_calendar;page.Children.Add(Split(Card(_left),Card(Scroll(_summary))));Content=page;Refresh();
    }
    private void ShowCalendar(CalendarMode mode){_holidayYear.Visibility=Visibility.Collapsed;_left.Content=_calendar;_calendar.DisplayDate=_selected.ToDateTime(TimeOnly.MinValue);_calendar.SelectedDate=_calendar.DisplayDate;_calendar.DisplayMode=mode;}
    private void ShowHolidays()
    {
        _changingYear=true;try{_holidayYear.SelectedIndex=_selected.Year-1900;}finally{_changingYear=false;}
        _holidayYear.Visibility=Visibility.Visible;_left.Content=_holidays;RefreshHolidays();
    }
    private void RefreshHolidays()
    {
        if(_holidayYear.SelectedIndex<0)return;
        int year=1900+_holidayYear.SelectedIndex;
        _holidays.ItemsSource=_store.HolidaysOfYear(year).Select(h=>new HolidayRow(h,_store.Region)).ToArray();
        _holidays.SelectedIndex=_holidays.Items.Count>0?0:-1;
    }
    private void Select(DateOnly d)
    {
        if(d<FirstDate||d>LastDate)return;
        _holidayYear.Visibility=Visibility.Collapsed;_left.Content=_calendar;_calendar.DisplayMode=CalendarMode.Month;_calendar.DisplayDate=d.ToDateTime(TimeOnly.MinValue);_calendar.SelectedDate=_calendar.DisplayDate;
        // SelectedDatesChanged does not fire if the calendar already holds d,
        // e.g. after selecting a different date in the annual holiday list.
        if(_selected!=d){_selected=d;Refresh();}
    }
    private void Refresh()
    {
        var day=_store.GetDay(_selected);
        _summary.Text=_selected.ToString("D",Loc.Culture)+"\n\n"+T("Εορτές","Feasts")+": "+day.Commemorations.Count+
            "\n"+T("Ονομαστικές εορτές","Name days")+": "+string.Join(", ",day.Names.Select(n=>n.Name).Distinct())+
            "\n"+T("Αργίες","Holidays")+": "+string.Join("\n",day.HolidayList.Select(h=>h.Name+" · "+HolidayEvidence.For(h,_store.Region).Label(Loc.Language=="en")+(HolidayEvidence.For(h,_store.Region).Url is string url?"\n"+url:"")))+
            "\n"+T("Γεγονότα","Events")+": "+day.Events.Count+"\n"+T("Γεννήσεις","Births")+": "+day.People.Count+
            "\n"+T("Θάνατοι","Deaths")+": "+day.DeathList.Count+"\n"+day.Fasting;
    }
    internal void RunSmoke()
    {
        Select(new DateOnly(2024,2,29));
        if(_selected!=new DateOnly(2024,2,29)||_summary.Text.Length<20)throw new Exception("Calendar leap-day selection failed.");
        // Exercise the applied native template, not only the data model.
        _calendar.ApplyTemplate();_calendar.UpdateLayout();
        if(_calendar.Template.FindName("PART_CalendarItem",_calendar) is not System.Windows.Controls.Primitives.CalendarItem item)
            throw new Exception("Native calendar template missing.");
        item.ApplyTemplate();item.UpdateLayout();
        if(item.Template.FindName("CalendarSurface",item) is not Border surface||
            surface.Background is not System.Windows.Media.Brush||
            !Equals(surface.Background,_calendar.FindResource("OpsisSurfaceBrush")))
            throw new Exception("Calendar surface did not adopt the active palette.");
        if(item.Template.FindName("PART_MonthView",item) is not Grid month||
            month.Children.OfType<System.Windows.Controls.Primitives.CalendarDayButton>().Count()!=42||
            !month.Children.OfType<System.Windows.Controls.Primitives.CalendarDayButton>().Any(b=>b.IsSelected))
            throw new Exception("Native month day generation or selection failed.");
        _calendar.DisplayMode=CalendarMode.Year;item.UpdateLayout();
        if(_calendar.DisplayMode!=CalendarMode.Year||item.Template.FindName("PART_YearView",item) is not Grid year||
            year.Children.OfType<System.Windows.Controls.Primitives.CalendarButton>().Count()!=12||year.Visibility!=Visibility.Visible||month.Visibility!=Visibility.Collapsed)
            throw new Exception("Native year mode failed.");
        _calendar.DisplayMode=CalendarMode.Decade;item.UpdateLayout();
        if(year.Visibility!=Visibility.Visible||month.Visibility!=Visibility.Collapsed||year.Children.OfType<System.Windows.Controls.Primitives.CalendarButton>().Count()!=12)
            throw new Exception("Native decade mode failed.");
        _calendar.DisplayMode=CalendarMode.Month;item.UpdateLayout();
        if(month.Visibility!=Visibility.Visible||year.Visibility!=Visibility.Collapsed)
            throw new Exception("Native month mode did not return.");
        ShowHolidays();if(_holidays.Items.Count!=Holidays.ForYear(2024,_store.Region).Count)throw new Exception("Annual holidays list failed.");
        _holidays.SelectedIndex=0;if(_holidays.SelectedItem is not HolidayRow row||_selected!=row.Holiday.Date)throw new Exception("Annual holiday selection failed.");
        _holidayYear.SelectedIndex=2025-1900;if(_holidays.Items.Count!=Holidays.ForYear(2025,_store.Region).Count||_holidays.Items.Cast<HolidayRow>().Any(r=>r.Holiday.Date.Year!=2025)||_selected.Year!=2025)throw new Exception("Annual holiday year selection failed.");
        Select(new DateOnly(2024,2,29));if(_selected!=new DateOnly(2024,2,29)||_summary.Text.Length<20)throw new Exception("Returning to same calendar date left stale holiday summary.");
        if(Supported(new DateOnly(1,1,1))!=FirstDate||Supported(new DateOnly(9999,12,31))!=LastDate)throw new Exception("Calendar initial date bounds failed.");
        ShowCalendar(CalendarMode.Month);if(_holidayYear.Visibility!=Visibility.Collapsed)throw new Exception("Holiday year control remained visible.");
    }
}
