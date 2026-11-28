using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Chronikologio.Core;

namespace Chronikologio.Wpf;

public partial class CalendarWorkspace : UserControl
{
    public sealed record Row(string Name,string Value);
    public CalendarWorkspace(DateOnly date,string region="gr")
    {
        InitializeComponent();
        Civil.Text=From.Text=date.ToString("dd/MM/yyyy",CultureInfo.InvariantCulture);
        To.Text=DateOnly.FromDateTime(DateTime.Today).ToString("dd/MM/yyyy",CultureInfo.InvariantCulture);
        Region.SelectedIndex=region=="cy"?1:0;
        ReverseSystem.SelectedIndex=1;ReverseYear.Text=date.Year.ToString(CultureInfo.InvariantCulture);ReverseMonth.Text=date.Month.ToString(CultureInfo.InvariantCulture);ReverseDay.Text=date.Day.ToString(CultureInfo.InvariantCulture);
        Recalculate();
    }
    private void Calculate(object sender,RoutedEventArgs e)=>Recalculate();
    private void Recalculate()
    {
        if(CalendarTools.TryParseCivilDate(Civil.Text,out var date))
        {
            var names=new[]{"Γρηγοριανό","Ιουλιανό","Εβραϊκό","Ισλαμικό (Hijri)","Περσικό"};
            Conversions.ItemsSource=CalendarTools.Systems.Select((system,i)=>
            {
                var c=CalendarTools.Convert(date,system);
                return new Row(names[i],c is null?"Εκτός υποστηριζόμενου εύρους":$"{c.Year:D4}-{c.Month:D2}-{c.Day:D2}");
            }).ToArray();
        }
        else Conversions.ItemsSource=new[]{new Row("Ημερομηνία","Μη έγκυρη")};
        if(!CalendarTools.TryParseCivilDate(From.Text,out var from)||!CalendarTools.TryParseCivilDate(To.Text,out var to))
        {Result.Text="Μη έγκυρο διάστημα.";return;}
        var interval=CalendarTools.Between(from,to);
        var iso=CalendarTools.IsoWeek(from);
        var next=CalendarTools.TryNextAnniversary(from,to);
        var region=(Region.SelectedItem as ComboBoxItem)?.Tag as string??"gr";
        var work=WorkdayCalendar.Between(from,to,region);
        Result.Text=$"Διαφορά ημερών: {interval.TotalDays}\nΔιάστημα: {interval.Years} έτη, {interval.Months} μήνες, {interval.Days} ημέρες\nΕβδομάδα ISO (από): {iso.Year}-W{iso.Week:D2}\nΕπόμενη επέτειος: {next?.ToString("dd/MM/yyyy",CultureInfo.InvariantCulture)??"Εκτός εύρους"}\nΚαθημερινές: {CalendarTools.Weekdays(from,to)}\n"+
            (work is null?"Εργάσιμες: εκτός διαθέσιμου προφίλ":$"Εργάσιμες: {work.Workdays} (εξαιρέθηκαν {work.ExcludedHolidays} αργίες)");
    }
    private void Reverse(object sender,RoutedEventArgs e)=>CalculateReverse();
    private void CalculateReverse()
    {
        if(ReverseSystem.SelectedIndex<0||!int.TryParse(ReverseYear.Text,NumberStyles.None,CultureInfo.InvariantCulture,out var y)||
            !int.TryParse(ReverseMonth.Text,NumberStyles.None,CultureInfo.InvariantCulture,out var m)||
            !int.TryParse(ReverseDay.Text,NumberStyles.None,CultureInfo.InvariantCulture,out var d))
        {ReverseResult.Text="Μη έγκυρη ημερομηνία.";return;}
        try {ReverseResult.Text=CalendarTools.ToGregorian(CalendarTools.Systems[ReverseSystem.SelectedIndex],y,m,d).ToString("dd/MM/yyyy",CultureInfo.InvariantCulture);}
        catch(ArgumentException){ReverseResult.Text="Μη έγκυρη ημερομηνία.";}
    }
    internal void RunSmoke()
    {
        Region.SelectedIndex=0;
        Civil.Text="04/10/1582";From.Text="01/01/2026";To.Text="31/12/2026";Recalculate();
        if(Conversions.Items.Count!=5||((Row)Conversions.Items[0]).Value!="1582-10-04"||!Result.Text.Contains("Εργάσιμες: 254"))throw new Exception("Calendar conversion/workday parity failed.");
        Civil.Text="31/04/1582";From.Text="invalid";Recalculate();
        if(Conversions.Items.Count!=1||Result.Text!="Μη έγκυρο διάστημα.")throw new Exception("Invalid civil date did not clear outputs.");
        Civil.Text="31/12/9999";Recalculate();
        if(Conversions.Items.Count!=5||((Row)Conversions.Items[0]).Value!="9999-12-31")throw new Exception("Maximum civil date failed.");
        ReverseSystem.SelectedIndex=1;ReverseYear.Text="2026";ReverseMonth.Text="3";ReverseDay.Text="12";CalculateReverse();
        if(ReverseResult.Text!="25/03/2026")throw new Exception("Reverse conversion failed.");
        ReverseDay.Text="99";CalculateReverse();if(ReverseResult.Text!="Μη έγκυρη ημερομηνία.")throw new Exception("Invalid reverse conversion failed.");
        Civil.Text=From.Text="25/03/2026";To.Text="26/03/2026";Recalculate();
    }
}