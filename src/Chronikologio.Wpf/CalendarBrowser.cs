using System.Globalization;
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
    private DateOnly _selected;
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    public CalendarBrowser(DayStore store,DateOnly selected,Action<DateOnly> open)
    {
        _store=store;_open=open;_selected=selected;
        _calendar.Language=System.Windows.Markup.XmlLanguage.GetLanguage(Loc.Language=="en"?"en-GB":"el-GR");
        _calendar.FirstDayOfWeek=DayOfWeek.Monday;
        _calendar.SelectedDate=selected.ToDateTime(TimeOnly.MinValue);_calendar.DisplayDate=_calendar.SelectedDate.Value;
        _calendar.HorizontalAlignment=HorizontalAlignment.Center;_calendar.VerticalAlignment=VerticalAlignment.Top;
        _calendar.SelectedDatesChanged+=(_,_)=>{if(_calendar.SelectedDate is DateTime d){_selected=DateOnly.FromDateTime(d);Refresh();}};
        var page=Page(T("Ημερολόγιο","Calendar"),T("Μήνας και έτος · επιλέξτε ημερομηνία για την πλήρη ημερήσια προβολή.","Month and year · select a date to open its daily overview."),
            Row(Button(T("Μήνας","Month"),()=>_calendar.DisplayMode=CalendarMode.Month),Button(T("Έτος","Year"),()=>_calendar.DisplayMode=CalendarMode.Year),
                Button(T("Σήμερα","Today"),()=>Select(DateOnly.FromDateTime(DateTime.Today))),Button(T("Άνοιγμα ημέρας","Open day"),()=>_open(_selected),true)));
        page.Children.Add(Split(Card(_calendar),Card(Scroll(_summary))));Content=page;Refresh();
    }
    private void Select(DateOnly d)
    {
        if(d.Year<1900||d.Year>2099)return;
        _calendar.DisplayMode=CalendarMode.Month;_calendar.DisplayDate=d.ToDateTime(TimeOnly.MinValue);_calendar.SelectedDate=_calendar.DisplayDate;
    }
    private void Refresh()
    {
        var day=_store.GetDay(_selected);
        _summary.Text=_selected.ToString("D",Loc.Culture)+"\n\n"+T("Εορτές","Feasts")+": "+day.Commemorations.Count+
            "\n"+T("Ονομαστικές εορτές","Name days")+": "+string.Join(", ",day.Names.Select(n=>n.Name).Distinct())+
            "\n"+T("Αργίες","Holidays")+": "+string.Join(", ",day.HolidayList.Select(h=>h.Name))+
            "\n"+T("Γεγονότα","Events")+": "+day.Events.Count+"\n"+T("Γεννήσεις","Births")+": "+day.People.Count+
            "\n"+T("Θάνατοι","Deaths")+": "+day.DeathList.Count+"\n"+day.Fasting;
    }
    internal void RunSmoke()
    {
        Select(new DateOnly(2024,2,29));
        if(_selected!=new DateOnly(2024,2,29)||_summary.Text.Length<20)throw new Exception("Calendar leap-day selection failed.");
        _calendar.DisplayMode=CalendarMode.Year;if(_calendar.DisplayMode!=CalendarMode.Year)throw new Exception("Year mode failed.");
        _calendar.DisplayMode=CalendarMode.Month;
    }
}
