using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Chronikologio.Wpf;

// The animated icon of the program, as in 1.x: a calendar with a serif Chi whose page turns over every few seconds
// (the Chi, then the day of the month). Nothing runs between two turns, while the window is minimised,
// or when Windows has animations off or high contrast on.
public sealed class BrandMark : FrameworkElement
{
    private static readonly Color Navy=Color.FromRgb(24,52,94),Cyan=Color.FromRgb(0,184,212),Paper=Color.FromRgb(250,252,255);
    private static readonly Rect Body=new(7,8,22,22),Page=new(7,14,22,16);
    private readonly DrawingVisual _under=new(),_sheet=new(),_top=new();
    private readonly ScaleTransform _turn=new(1,1,0,14);
    private readonly DispatcherTimer _timer=new(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(4)};
    private int _index;
    public bool Animate{get;set;}=true;

    public BrandMark()
    {
        Width=Height=36;IsHitTestVisible=false;
        _sheet.Transform=_turn;
        foreach(var visual in new[]{_under,_sheet,_top})AddVisualChild(visual);
        _timer.Tick+=(_,_)=>Turn();
        Loaded+=(_,_)=>{Draw();if(Animate)_timer.Start();};
        Unloaded+=(_,_)=>_timer.Stop();
    }

    protected override int VisualChildrenCount=>3;
    protected override Visual GetVisualChild(int index)=>index switch{0=>_under,1=>_sheet,_=>_top};

    private string Text(int index)=>index%2==0?"Χ":DateTime.Today.Day.ToString(CultureInfo.InvariantCulture);

    private void Turn()
    {
        if(!Animate||!IsVisible||!SystemParameters.ClientAreaAnimation||SystemParameters.HighContrast||Window.GetWindow(this)?.WindowState==WindowState.Minimized)return;
        var flip=new DoubleAnimation(1,0.001,TimeSpan.FromMilliseconds(600)){EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut},FillBehavior=FillBehavior.Stop};
        flip.Completed+=(_,_)=>{_index++;Draw();};
        _turn.BeginAnimation(ScaleTransform.ScaleYProperty,flip);
    }

    private void Draw()
    {
        var body=new RectangleGeometry(Body,4,4);
        using(var dc=_under.RenderOpen())
        {
            dc.DrawRoundedRectangle(new SolidColorBrush(Navy),null,new Rect(1,1,34,34),9,9);
            dc.PushClip(body);
            dc.DrawRectangle(new SolidColorBrush(Paper),null,Body);
            DrawText(dc,Text(_index+1));
            dc.Pop();
        }
        using(var dc=_sheet.RenderOpen())
        {
            dc.PushClip(body);
            dc.DrawRectangle(new SolidColorBrush(Paper),null,Page);
            DrawText(dc,Text(_index));
            dc.Pop();
        }
        using(var dc=_top.RenderOpen())
        {
            dc.PushClip(body);
            dc.DrawRectangle(new SolidColorBrush(Cyan),null,new Rect(7,8,22,6));
            dc.Pop();
            var ring=new SolidColorBrush(Color.FromRgb(226,232,244));var edge=new Pen(new SolidColorBrush(Navy),0.7);
            foreach(var x in new[]{11.0,22.0})dc.DrawRoundedRectangle(ring,edge,new Rect(x,5,3,7),1,1);
        }
    }

    private void DrawText(DrawingContext dc,string text)
    {
        var formatted=new FormattedText(text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Times New Roman"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal),
            text.Length>1?11:15,new SolidColorBrush(Navy),VisualTreeHelper.GetDpi(this).PixelsPerDip);
        dc.DrawText(formatted,new Point(Page.X+(Page.Width-formatted.Width)/2,Page.Y+(Page.Height-formatted.Height)/2));
    }
}
