using System.Windows;
using System.Windows.Media;
using Chronikologio.Core;

namespace Chronikologio.Wpf;

/// <summary>Offline equirectangular view, no tiles or inferred boundaries.</summary>
internal sealed class AtlasMap:FrameworkElement
{
    private IReadOnlyList<Coastline.Point[]> _lines=[];
    private IReadOnlyList<AtlasCatalog.Place> _places=[];
    private AtlasCatalog.Place? _selected;
    private double _zoom=1,_lon=0,_lat=0;
    internal event Action<AtlasCatalog.Place>? PlacePicked;
    public AtlasMap(){Focusable=true;}
    internal void SetPlaces(IReadOnlyList<AtlasCatalog.Place> places){_places=places;_selected=null;InvalidateVisual();}
    private double Scale=>Math.Min(ActualWidth/360,ActualHeight/180)*_zoom;
    private Point Project(double x,double y)=>new(ActualWidth/2+(x-_lon)*Scale,ActualHeight/2-(y-_lat)*Scale);
    internal AtlasCatalog.Place? Pick(Point at)
    {
        if(Scale<=0)return null;
        return _places.Where(p=>p.Latitude.HasValue&&p.Longitude.HasValue)
            .Select(p=>(Place:p,Distance:(Project(p.Longitude!.Value,p.Latitude!.Value)-at).LengthSquared))
            .Where(p=>p.Distance<=100).OrderBy(p=>p.Distance).Select(p=>p.Place).FirstOrDefault();
    }
    protected override void OnMouseLeftButtonDown(System.Windows.Input.MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);Focus();
        if(Pick(e.GetPosition(this)) is { } place){PlacePicked?.Invoke(place);e.Handled=true;}
    }
    protected override void OnKeyDown(System.Windows.Input.KeyEventArgs e)
    {
        base.OnKeyDown(e);
        double step=30/_zoom;
        switch(e.Key)
        {
            case System.Windows.Input.Key.Left:_lon=Math.Clamp(_lon-step,-180,180);break;
            case System.Windows.Input.Key.Right:_lon=Math.Clamp(_lon+step,-180,180);break;
            case System.Windows.Input.Key.Up:_lat=Math.Clamp(_lat+step,-90,90);break;
            case System.Windows.Input.Key.Down:_lat=Math.Clamp(_lat-step,-90,90);break;
            case System.Windows.Input.Key.Home:Reset();break;
            default:return;
        }
        InvalidateVisual();e.Handled=true;
    }
    internal void RunSmoke(AtlasCatalog.Place place)
    {
        Measure(new Size(400,300));Arrange(new Rect(0,0,400,300));CenterSelected();
        if(place.Longitude is not double lon||place.Latitude is not double lat||Pick(Project(lon,lat))?.Id!=place.Id)
            throw new Exception("Atlas map hit test failed.");
        Reset();
    }
    internal void SetCoast(IReadOnlyList<Coastline.Point[]> lines){_lines=lines;InvalidateVisual();}
    internal void Select(AtlasCatalog.Place? p){_selected=p;InvalidateVisual();}
    internal void CenterSelected(){if(_selected?.Longitude is double x&&_selected.Latitude is double y){_lon=x;_lat=y;_zoom=Math.Max(4,_zoom);InvalidateVisual();}}
    internal void Zoom(double factor){_zoom=Math.Clamp(_zoom*factor,1,16);InvalidateVisual();}
    internal void Reset(){_zoom=1;_lon=_lat=0;InvalidateVisual();}
    private Brush B(string key,Brush fallback)=>TryFindResource(key) as Brush??fallback;
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);double w=ActualWidth,h=ActualHeight;
        if(w<1||h<1)return;
        var bounds=new Rect(0,0,w,h);
        dc.DrawRectangle(B("OpsisBackgroundBrush",Brushes.Black),null,bounds);dc.PushClip(new RectangleGeometry(bounds));
        Point P(double x,double y)=>Project(x,y);
        var grid=new Pen(B("OpsisBorderBrush",Brushes.Gray),0.7);
        for(int x=-180;x<=180;x+=30)dc.DrawLine(grid,P(x,-90),P(x,90));
        for(int y=-90;y<=90;y+=30)dc.DrawLine(grid,P(-180,y),P(180,y));
        var coast=new Pen(B("OpsisTextMutedBrush",Brushes.Gray),1);
        // Draw in one geometry; break at dateline rather than drawing across the globe.
        var geometry=new StreamGeometry();
        using(var ctx=geometry.Open())
            foreach(var line in _lines)
            {
                if(line.Length<2)continue;
                ctx.BeginFigure(P(line[0].Longitude,line[0].Latitude),false,false);
                for(int i=1;i<line.Length;i++)
                {
                    var p=P(line[i].Longitude,line[i].Latitude);
                    if(Math.Abs(line[i].Longitude-line[i-1].Longitude)>180)ctx.BeginFigure(p,false,false);
                    else ctx.LineTo(p,true,false);
                }
            }
        geometry.Freeze();dc.DrawGeometry(null,coast,geometry);
        var accent=B("OpsisAccentBrush",Brushes.DeepSkyBlue);
        foreach(var p in _places)
        {
            if(p.Longitude is not double x||p.Latitude is not double y)continue;
            var at=P(x,y);if(!bounds.Contains(at))continue;
            bool selected=p.Id==_selected?.Id;
            bool rough=p.Precision!="precise";
            dc.DrawEllipse(rough?null:accent,new Pen(accent,selected?2:1),at,selected?6:3,selected?6:3);
        }
        dc.Pop();
    }
}
