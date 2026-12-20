using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Chronikologio.Core;

namespace Chronikologio.Wpf;

public partial class CalendarWorkspace : UserControl
{
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    public static readonly DependencyProperty ResultColumnsProperty=DependencyProperty.Register(
        nameof(ResultColumns),typeof(int),typeof(CalendarWorkspace),new PropertyMetadata(1));
    public int ResultColumns {get=>(int)GetValue(ResultColumnsProperty);private set=>SetValue(ResultColumnsProperty,value);}
    private static int ColumnsFor(double width)=>width>=690?2:1;
    private void UpdateResultColumns()=>ResultColumns=ColumnsFor(ToolsScroll.ViewportWidth);

    private static readonly Dictionary<string,string> English=new()
    {
        ["Εργαλεία ημερολογίου"]="Calendar tools",
        ["Αναδρομικές ημερολογιακές μετατροπές — όχι ιστορικές ημερομηνίες υιοθέτησης. Μόνο μ.Χ."]="Proleptic calendar conversions, not historical adoption dates. CE only.",
        ["Γρηγοριανή ημερομηνία (ηη/μμ/εεεε ή yyyy-MM-dd)"]="Gregorian date (dd/MM/yyyy or yyyy-MM-dd)",
        ["Γρηγοριανή ημερομηνία"]="Gregorian date",
        ["Μετατροπή"]="Convert",
        ["Μετατροπή Γρηγοριανής ημερομηνίας"]="Convert Gregorian date",
        ["Υπολογισμός διαστήματος"]="Calculate interval",
        ["Αντίστροφη μετατροπή ημερομηνίας"]="Reverse date conversion",
        ["Διάστημα, επέτειος και εργάσιμες"]="Interval, anniversary and workdays",
        ["Από"]="From",
        ["Από ημερομηνία"]="From date",
        ["Έως / αναφορά"]="To / reference",
        ["Έως ημερομηνία"]="To date",
        ["Προφίλ"]="Profile",
        ["Προφίλ αργιών"]="Holiday profile",
        ["Ελλάδα"]="Greece",
        ["Κύπρος (τράπεζες)"]="Cyprus (banks)",
        ["Υπολογισμός"]="Calculate",
        ["Οι καθημερινές και οι εργάσιμες είναι συμπεριληπτικές. Εργάσιμες μόνο για τα διαθέσιμα προφίλ ετών· όχι ατομική εργασιακή ή μισθολογική συμβουλή."]="Weekdays and workdays are inclusive. Workdays cover available year profiles only; not individual employment or payroll advice.",
        ["Αντίστροφη μετατροπή προς Γρηγοριανό"]="Reverse conversion to Gregorian",
        ["Ημερολογιακό σύστημα"]="Calendar system",
        ["Γρηγοριανό"]="Gregorian",
        ["Ιουλιανό"]="Julian",
        ["Εβραϊκό"]="Hebrew",
        ["Ισλαμικό (Hijri)"]="Islamic (Hijri)",
        ["Περσικό"]="Persian",
        ["Έτος"]="Year",
        ["Μήνας"]="Month",
        ["Ημέρα"]="Day",
        ["Το αριθμητικό ισλαμικό ημερολόγιο μπορεί να διαφέρει από τη σεληνιακή παρατήρηση. Για επέτειο 29/2 σε κοινό έτος χρησιμοποιείται η 28/2."]="The arithmetic Islamic calendar may differ from lunar observation. A 29 February anniversary uses 28 February in a common year.",
        ["Εκτός υποστηριζόμενου εύρους"]="Outside supported range",
        ["Ημερομηνία"]="Date",
        ["Μη έγκυρη"]="Invalid",
        ["Μη έγκυρο διάστημα."]="Invalid interval.",
        ["Μη έγκυρη ημερομηνία."]="Invalid date.",
        ["Εκτός εύρους"]="Out of range",
        ["Εργάσιμες: εκτός διαθέσιμου προφίλ"]="Workdays: outside available profile",
        ["Εργάσιμες: 254"]="Workdays: 254",
    };
    private void ApplyLanguage()=>UiLanguage.Apply(this,value=>Loc.Language=="en"&&English.TryGetValue(value,out var translated)?translated:value);
    public sealed record Row(string Name,string Value);
    public CalendarWorkspace(DateOnly date,string region="gr")
    {
        InitializeComponent();ApplyLanguage();
        ToolsScroll.ScrollChanged+=(_,e)=>{if(e.ViewportWidthChange!=0)UpdateResultColumns();};
        Loaded+=(_,_)=>UpdateResultColumns();
        Civil.Text=From.Text=date.ToString("dd/MM/yyyy",CultureInfo.InvariantCulture);
        To.Text=DateOnly.FromDateTime(DateTime.Today).ToString("dd/MM/yyyy",CultureInfo.InvariantCulture);
        Region.SelectedIndex=region=="cy"?1:0;
        ReverseSystem.SelectedIndex=1;ReverseYear.Text=date.Year.ToString(CultureInfo.InvariantCulture);ReverseMonth.Text=date.Month.ToString(CultureInfo.InvariantCulture);ReverseDay.Text=date.Day.ToString(CultureInfo.InvariantCulture);
        Recalculate();CalculateReverse();
        Civil.TextChanged+=(_,_)=>Conversions.ItemsSource=null;
        From.TextChanged+=(_,_)=>Result.Text="";
        To.TextChanged+=(_,_)=>Result.Text="";
        Region.SelectionChanged+=(_,_)=>Result.Text="";
        ReverseSystem.SelectionChanged+=(_,_)=>ReverseResult.Text="";
        ReverseYear.TextChanged+=(_,_)=>ReverseResult.Text="";
        ReverseMonth.TextChanged+=(_,_)=>ReverseResult.Text="";
        ReverseDay.TextChanged+=(_,_)=>ReverseResult.Text="";
    }
    private void CalculateCivil(object sender,RoutedEventArgs e)=>RecalculateCivil();
    private void CalculateInterval(object sender,RoutedEventArgs e)=>RecalculateInterval();
    private void Recalculate(){RecalculateCivil();RecalculateInterval();}
    private void RecalculateCivil()
    {
        if(CalendarTools.TryParseCivilDate(Civil.Text,out var date))
        {
            var names=new[]{T("Γρηγοριανό","Gregorian"),T("Ιουλιανό","Julian"),T("Εβραϊκό","Hebrew"),T("Ισλαμικό (Hijri)","Islamic (Hijri)"),T("Περσικό","Persian")};
            Conversions.ItemsSource=CalendarTools.Systems.Select((system,i)=>
            {
                var c=CalendarTools.Convert(date,system);
                return new Row(names[i],c is null?T("Εκτός υποστηριζόμενου εύρους","Outside supported range"):$"{c.Year:D4}-{c.Month:D2}-{c.Day:D2}");
            }).ToArray();
        }
        else Conversions.ItemsSource=new[]{new Row(T("Ημερομηνία","Date"),T("Μη έγκυρη","Invalid"))};
    }
    private void RecalculateInterval()
    {
        if(!CalendarTools.TryParseCivilDate(From.Text,out var from)||!CalendarTools.TryParseCivilDate(To.Text,out var to))
        {Result.Text=T("Μη έγκυρο διάστημα.","Invalid interval.");return;}
        var interval=CalendarTools.Between(from,to);
        var iso=CalendarTools.IsoWeek(from);
        var next=CalendarTools.TryNextAnniversary(from,to);
        var region=(Region.SelectedItem as ComboBoxItem)?.Tag as string??"gr";
        var work=WorkdayCalendar.Between(from,to,region);
        Result.Text=$"{T("Διαφορά ημερών","Day difference")}: {interval.TotalDays}\n{T("Διάστημα","Interval")}: {interval.Years} {T("έτη","years")}, {interval.Months} {T("μήνες","months")}, {interval.Days} {T("ημέρες","days")}\n{T("Εβδομάδα ISO (από)","ISO week (from)")}: {iso.Year}-W{iso.Week:D2}\n{T("Επόμενη επέτειος","Next anniversary")}: {next?.ToString("dd/MM/yyyy",CultureInfo.InvariantCulture)??T("Εκτός εύρους","Out of range")}\n{T("Καθημερινές","Weekdays")}: {CalendarTools.Weekdays(from,to)}\n"+
            (work is null?T("Εργάσιμες: εκτός διαθέσιμου προφίλ","Workdays: outside available profile"):$"{T("Εργάσιμες","Workdays")}: {work.Workdays} ({T("εξαιρέθηκαν","excluded")} {work.ExcludedHolidays} {T("αργίες","holidays")})");
    }
    private void Reverse(object sender,RoutedEventArgs e)=>CalculateReverse();
    private void CalculateReverse()
    {
        if(ReverseSystem.SelectedIndex<0||!int.TryParse(ReverseYear.Text,NumberStyles.None,CultureInfo.InvariantCulture,out var y)||
            !int.TryParse(ReverseMonth.Text,NumberStyles.None,CultureInfo.InvariantCulture,out var m)||
            !int.TryParse(ReverseDay.Text,NumberStyles.None,CultureInfo.InvariantCulture,out var d))
        {ReverseResult.Text=T("Μη έγκυρη ημερομηνία.","Invalid date.");return;}
        try {ReverseResult.Text=CalendarTools.ToGregorian(CalendarTools.Systems[ReverseSystem.SelectedIndex],y,m,d).ToString("dd/MM/yyyy",CultureInfo.InvariantCulture);}
        catch(ArgumentException){ReverseResult.Text=T("Μη έγκυρη ημερομηνία.","Invalid date.");}
    }
    internal bool IsEnglishUi=>((ComboBoxItem)ReverseSystem.Items[0]).Content?.ToString()=="Gregorian"&&Result.Text.Contains("Day difference:");
    // Real laid-out controls, not only screenshot dimensions. Vertical scroll is
    // intentional; every input/action must fit the horizontal viewport.
    internal void AssertResponsiveLayout()
    {
        UpdateLayout();UpdateResultColumns();UpdateLayout();
        var viewport=ToolsScroll.ViewportWidth;
        if(!double.IsFinite(viewport)||viewport<=0||ResultColumns!=ColumnsFor(viewport)||
            ToolsScroll.ExtentWidth>viewport+1||ToolsContent.ActualWidth>viewport+1)
            throw new Exception($"Calendar tools viewport mismatch: {viewport}, {ToolsScroll.ExtentWidth}, {ResultColumns}");
        foreach(var element in new FrameworkElement[]{Civil,CivilAction,From,To,Region,IntervalAction,ReverseSystem,ReverseYear,ReverseMonth,ReverseDay,ReverseAction})
        {
            var bounds=element.TransformToAncestor(ToolsContent).TransformBounds(new Rect(element.RenderSize));
            if(bounds.Width<=0||bounds.Height<=0||bounds.Left< -1||bounds.Right>ToolsContent.ActualWidth+1)
                throw new Exception($"Calendar tool outside horizontal viewport: {element.Name} {bounds}");
        }
        var names=new[]{CivilAction,IntervalAction,ReverseAction}.Select(System.Windows.Automation.AutomationProperties.GetName).ToArray();
        if(names.Any(string.IsNullOrWhiteSpace)||names.Distinct().Count()!=3)
            throw new Exception("Calendar actions lack distinct accessible names.");
        Console.WriteLine($"PASS Calendar tools layout: {viewport:F0} DIPs, {ResultColumns} column(s)");
    }
    internal void ScrollToSection(bool reverse)
    {
        UpdateLayout();
        if(reverse)ToolsScroll.ScrollToEnd();else ToolsScroll.ScrollToHome();
        UpdateLayout();
    }
    internal void RunSmoke()
    {
        Region.SelectedIndex=0;
        Civil.Text="04/10/1582";From.Text="01/01/2026";To.Text="31/12/2026";Recalculate();
        if(Conversions.Items.Count!=5||((Row)Conversions.Items[0]).Value!="1582-10-04"||!Result.Text.Contains(T("Εργάσιμες: 254","Workdays: 254")))throw new Exception("Calendar conversion/workday parity failed.");
        var intervalBefore=Result.Text;
        Civil.Text="31/04/1582";RecalculateCivil();
        if(Result.Text!=intervalBefore)throw new Exception("Civil conversion changed independent interval.");
        From.Text="invalid";RecalculateInterval();
        if(Conversions.Items.Count!=1||Result.Text!=T("Μη έγκυρο διάστημα.","Invalid interval."))throw new Exception("Invalid civil date did not clear outputs.");
        Civil.Text="31/12/9999";Recalculate();
        if(Conversions.Items.Count!=5||((Row)Conversions.Items[0]).Value!="9999-12-31")throw new Exception("Maximum civil date failed.");
        ReverseSystem.SelectedIndex=1;ReverseYear.Text="2026";ReverseMonth.Text="3";ReverseDay.Text="12";CalculateReverse();
        if(ReverseResult.Text!="25/03/2026")throw new Exception("Reverse conversion failed.");
        ReverseDay.Text="99";if(ReverseResult.Text.Length!=0)throw new Exception("Edited reverse date retained stale output.");
        CalculateReverse();if(ReverseResult.Text!=T("Μη έγκυρη ημερομηνία.","Invalid date."))throw new Exception("Invalid reverse conversion failed.");
        Civil.Text=From.Text="25/03/2026";To.Text="26/03/2026";Recalculate();
    }
}