using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Chronikologio.Core;

namespace Chronikologio.Wpf;

// Static north-up schematic, not a local sky photograph or orientation simulation.
internal sealed class MoonPhaseGraphic : UserControl
{
    private readonly System.Windows.Shapes.Path _lit=new();
    private readonly TextBlock _label=new(){TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
    private readonly Canvas _canvas=new(){Width=84,Height=84};
    internal double Fraction{get;private set;}
    public MoonPhaseGraphic()
    {
        var disk=new Ellipse{Width=76,Height=76,StrokeThickness=1};
        disk.SetResourceReference(Shape.FillProperty,"OpsisBackgroundBrush");disk.SetResourceReference(Shape.StrokeProperty,"OpsisBorderBrush");
        Canvas.SetLeft(disk,4);Canvas.SetTop(disk,4);_canvas.Children.Add(disk);
        _lit.SetResourceReference(Shape.FillProperty,"OpsisAccentBrush");_canvas.Children.Add(_lit);
        var row=new DockPanel{Margin=new Thickness(0,0,0,12)};
        DockPanel.SetDock(_canvas,Dock.Left);row.Children.Add(_canvas);_label.Margin=new Thickness(12,0,0,0);row.Children.Add(_label);Content=row;
        Visibility=Visibility.Collapsed;
    }
    internal void SetPhase(double angle,double fraction)
    {
        Fraction=Math.Clamp(fraction,0,1);
        var sign=angle<=180?1d:-1d;var cosine=Math.Cos(angle*Math.PI/180);
        var points=new Point[66];
        const double r=37;
        for(int i=0;i<=32;i++)
        {
            double y=-r+2*r*i/32,x=Math.Sqrt(Math.Max(0,r*r-y*y));
            points[i]=new Point(42+sign*x,42+y);
            points[65-i]=new Point(42+sign*cosine*x,42+y);
        }
        var geometry=new StreamGeometry();
        using(var ctx=geometry.Open()){ctx.BeginFigure(points[0],true,true);ctx.PolyLineTo(points.Skip(1).ToArray(),true,false);}
        geometry.Freeze();_lit.Data=geometry;
        var en=Loc.Language=="en";
        _label.Text=(en?"Moon illumination":"Φωτισμός Σελήνης")+" · "+Fraction.ToString("P1",Loc.Culture)+"\n"+(en?"Schematic · northern orientation":"Σχηματική απεικόνιση · βόρειος προσανατολισμός");
        System.Windows.Automation.AutomationProperties.SetName(this,_label.Text);
        Visibility=Visibility.Visible;
    }
    internal void Clear(){_lit.Data=null;_label.Text="";Fraction=0;Visibility=Visibility.Collapsed;}
}
