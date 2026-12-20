using Chronikologio.Core;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Chronikologio.Wpf;

/// <summary>The photograph of a day record, decoded only when its (virtualized) row or card is shown.</summary>
public static class DayThumb
{
    private static readonly Dictionary<ImageRef,BitmapSource> Cache=new();
    public static Func<ImageRef,BitmapSource?>? Loader{get;set;}
    public static readonly DependencyProperty RecordProperty=DependencyProperty.RegisterAttached("Record",typeof(object),typeof(DayThumb),new PropertyMetadata(null,Changed));
    public static void SetRecord(DependencyObject target,object? value)=>target.SetValue(RecordProperty,value);
    public static object? GetRecord(DependencyObject target)=>target.GetValue(RecordProperty);
    public static void Clear()=>Cache.Clear();
    private static void Changed(DependencyObject target,DependencyPropertyChangedEventArgs e)
    {
        if(target is not Image image)return;
        image.Source=null;image.ToolTip=null;
        System.Windows.Automation.AutomationProperties.SetName(image,"");
        if(e.NewValue is DayPreviewModel.Record{Images:{Count:>0} images}&&Loader is not null)
        {
            var item=images[0];
            if(!Cache.TryGetValue(item,out var bitmap))
            {
                try{bitmap=Loader(item);}
                catch(Exception ex) when(ex is IOException or ArgumentException or InvalidOperationException or UnauthorizedAccessException or NotSupportedException){bitmap=null;}
                if(bitmap is not null){if(Cache.Count>=96)Cache.Clear();Cache[item]=bitmap;}
            }
            image.Source=bitmap;image.ToolTip=item.Caption+"\n"+item.Creator+" · "+item.License;
            System.Windows.Automation.AutomationProperties.SetName(image,item.Caption);
        }
        image.Visibility=image.Source is null?Visibility.Collapsed:Visibility.Visible;
    }
}

/// <summary>The line of years of the day: one dot per event, birth or death. Old centuries take less room than recent ones.</summary>
public sealed class YearAxis : FrameworkElement
{
    public static readonly DependencyProperty RecordsProperty=DependencyProperty.Register(nameof(Records),typeof(IReadOnlyList<DayPreviewModel.Record>),typeof(YearAxis),new FrameworkPropertyMetadata(null,FrameworkPropertyMetadataOptions.AffectsRender));
    public IReadOnlyList<DayPreviewModel.Record>? Records{get=>(IReadOnlyList<DayPreviewModel.Record>?)GetValue(RecordsProperty);set=>SetValue(RecordsProperty,value);}
    public event Action<DayPreviewModel.Record>? Picked;
    private readonly List<(Point At,DayPreviewModel.Record Record)> _dots=new();
    private static readonly (int Year,double At)[] Scale=[(-1000,0),(0,0.1),(1000,0.22),(1500,0.38),(1800,0.56),(1900,0.72),(2030,1)];
    private DayPreviewModel.Record? keyboardRecord;
    public YearAxis(){Height=64;Cursor=Cursors.Hand;Focusable=true;
        System.Windows.Automation.AutomationProperties.SetName(this,Loc.Language=="en"?"Timeline: arrows select records":"Χρονογραμμή: επιλογή εγγραφών με τα βέλη");}
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if(e.Key is not (Key.Left or Key.Right or Key.Home or Key.End))return;
        var ordered=(Records??[]).Where(r=>r.Year.HasValue).OrderBy(r=>r.Year).ToArray();
        if(ordered.Length==0)return;
        int current=Array.FindIndex(ordered,r=>ReferenceEquals(r,keyboardRecord));
        int next=e.Key switch{Key.Home=>0,Key.End=>ordered.Length-1,Key.Left=>current<0?ordered.Length-1:Math.Max(0,current-1),_=>Math.Min(ordered.Length-1,current+1)};
        keyboardRecord=ordered[next];Picked?.Invoke(keyboardRecord);InvalidateVisual();e.Handled=true;
    }
    private static double Position(int year)
    {
        if(year<=Scale[0].Year)return 0;
        for(var i=1;i<Scale.Length;i++)
            if(year<=Scale[i].Year)return Scale[i-1].At+(Scale[i].At-Scale[i-1].At)*(year-Scale[i-1].Year)/(Scale[i].Year-Scale[i-1].Year);
        return 1;
    }
    private Brush Theme(string key,Brush fallback)=>TryFindResource(key) as Brush??fallback;
    protected override void OnRender(DrawingContext dc)
    {
        _dots.Clear();
        double width=ActualWidth,line=ActualHeight-20,left=22,span=Math.Max(1,width-44);
        dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,width,ActualHeight));
        var muted=Theme("OpsisTextMutedBrush",Brushes.Gray);
        dc.DrawLine(new Pen(muted,1),new Point(left,line),new Point(left+span,line));
        var dpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
        foreach(var (year,at) in Scale)
        {
            var x=left+span*at;
            dc.DrawLine(new Pen(muted,1),new Point(x,line-3),new Point(x,line+3));
            var label=new FormattedText(year<0?$"{-year} "+(Loc.Language=="en"?"BC":"π.Χ."):Math.Min(year,2000).ToString(CultureInfo.InvariantCulture),CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),10,muted,dpi);
            dc.DrawText(label,new Point(Math.Max(0,Math.Min(width-label.Width,(year==2030?left+span*Position(2000):x)-label.Width/2)),line+5));
        }
        foreach(var record in Records??[])
        {
            if(record.Year is not int y)continue;
            var x=left+span*Position(y);
            var level=_dots.Count(d=>Math.Abs(d.At.X-x)<9);
            var at=new Point(x,Math.Max(5,line-12-Math.Min(level,3)*9));
            Brush colour=record.Kind switch{"birth"=>Brushes.MediumSeaGreen,"death"=>Brushes.IndianRed,"event" when record.Domestic==false=>Brushes.Goldenrod,_=>Theme("OpsisAccentBrush",Brushes.DarkCyan)};
            dc.DrawLine(new Pen(colour,1){},at,new Point(x,line));
            dc.DrawEllipse(colour,null,at,4.5,4.5);
            if(ReferenceEquals(record,keyboardRecord))dc.DrawEllipse(null,new Pen(Theme("OpsisTextBrush",Brushes.Black),2),at,7,7);
            _dots.Add((at,record));
        }
    }
    private DayPreviewModel.Record? Hit(Point point)=>_dots.Select(d=>(Distance:(d.At-point).Length,d.Record)).Where(d=>d.Distance<=9).OrderBy(d=>d.Distance).Select(d=>d.Record).FirstOrDefault();
    protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);ToolTip=Hit(e.GetPosition(this))?.Title;}
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e){base.OnMouseLeftButtonUp(e);if(Hit(e.GetPosition(this)) is { } record){Focus();keyboardRecord=record;Picked?.Invoke(record);InvalidateVisual();}}
}

/// <summary>The month of the selected day, one button per day.</summary>
public sealed class MiniMonth : StackPanel
{
    public static readonly DependencyProperty SelectedDateProperty=DependencyProperty.Register(nameof(SelectedDate),typeof(DateTime?),typeof(MiniMonth),new FrameworkPropertyMetadata(null,FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,(d,_)=>((MiniMonth)d).Build()));
    public DateTime? SelectedDate{get=>(DateTime?)GetValue(SelectedDateProperty);set=>SetValue(SelectedDateProperty,value);}
    internal static DateTime? AdjacentMonth(DateTime day,int direction)
    {
        if(direction is not (-1 or 1))return null;
        if(direction<0&&day.Year==1&&day.Month==1||direction>0&&day.Year==9999&&day.Month==12)return null;
        return day.AddMonths(direction);
    }
    // Preserve the host's TwoWay binding when a user changes the day. Restore
    // keyboard focus to the selected date after the calendar rebuild.
    internal void SelectDateFromUser(DateTime day)
    {
        bool restoreFocus=IsKeyboardFocusWithin;
        SetCurrentValue(SelectedDateProperty,(DateTime?)day);
        GetBindingExpression(SelectedDateProperty)?.UpdateSource();
        if(restoreFocus&&Children.OfType<UniformGrid>().FirstOrDefault() is { } grid)
            grid.Children.OfType<Button>().FirstOrDefault(b=>b.Tag is DateTime date&&date.Date==day.Date)?.Focus();
    }
    // Also called after a change of language: the month and day names are written here.
    internal void Build()
    {
        Children.Clear();
        if(SelectedDate is not DateTime day)return;
        var first=new DateTime(day.Year,day.Month,1);
        var header=new DockPanel{Margin=new Thickness(0,0,0,6)};
        var previous=AdjacentMonth(day,-1);var next=AdjacentMonth(day,1);
        var back=Cell("‹",Loc.Language=="en"?"Previous month":"Προηγούμενος μήνας",()=>{if(previous is DateTime value)SelectDateFromUser(value);});back.IsEnabled=previous.HasValue;DockPanel.SetDock(back,Dock.Left);
        var forward=Cell("›",Loc.Language=="en"?"Next month":"Επόμενος μήνας",()=>{if(next is DateTime value)SelectDateFromUser(value);});forward.IsEnabled=next.HasValue;DockPanel.SetDock(forward,Dock.Right);
        header.Children.Add(back);header.Children.Add(forward);
        header.Children.Add(new TextBlock{Text=day.ToString("MMMM yyyy",Loc.Culture),FontWeight=FontWeights.SemiBold,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center});
        Children.Add(header);
        var grid=new UniformGrid{Columns=7};
        for(var i=0;i<7;i++)
        {
            var name=new TextBlock{Text=Loc.Culture.DateTimeFormat.AbbreviatedDayNames[(i+1)%7],FontSize=11,HorizontalAlignment=HorizontalAlignment.Center};
            name.SetResourceReference(TextBlock.ForegroundProperty,"OpsisTextMutedBrush");grid.Children.Add(name);
        }
        for(var i=0;i<((int)first.DayOfWeek+6)%7;i++)grid.Children.Add(new Border());
        for(var d=1;d<=DateTime.DaysInMonth(day.Year,day.Month);d++)
        {
            var date=first.AddDays(d-1);
            var cell=Cell(d.ToString(CultureInfo.InvariantCulture),date.ToString("d MMMM yyyy",Loc.Culture),()=>SelectDateFromUser(date));cell.Tag=date;
            if(d==day.Day){cell.SetResourceReference(Control.BackgroundProperty,"OpsisAccentBrush");cell.SetResourceReference(Control.ForegroundProperty,"OpsisBackgroundBrush");cell.FontWeight=FontWeights.Bold;}
            grid.Children.Add(cell);
        }
        Children.Add(grid);
    }
    private static Button Cell(string text,string name,Action run)
    {
        var button=new Button{Content=text,Background=Brushes.Transparent,BorderThickness=new Thickness(0),Padding=new Thickness(0),MinWidth=28,MinHeight=26,Cursor=Cursors.Hand};
        button.SetResourceReference(Control.ForegroundProperty,"OpsisTextBrush");
        System.Windows.Automation.AutomationProperties.SetName(button,name);
        // a flat template: the default one paints a light hover over the dark themes
        var border=new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty,new CornerRadius(13));
        border.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));
        var content=new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(HorizontalAlignmentProperty,HorizontalAlignment.Center);content.SetValue(VerticalAlignmentProperty,VerticalAlignment.Center);
        border.AppendChild(content);
        button.Template=new ControlTemplate(typeof(Button)){VisualTree=border};
        button.Click+=(_,_)=>run();
        return button;
    }
}
