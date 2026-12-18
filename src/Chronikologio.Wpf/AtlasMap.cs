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
    public AtlasMap(){Focusable=true; SnapsToDevicePixels=true; IsKeyboardFocusWithinChanged+=(_,_)=>InvalidateVisual();}
    internal void SetPlaces(IReadOnlyList<AtlasCatalog.Place> places){_places=places;_selected=null;InvalidateVisual();}
    internal static bool HasPoint(AtlasCatalog.Place p)=>p.Latitude is double lat&&p.Longitude is double lon&&double.IsFinite(lat)&&double.IsFinite(lon)&&Math.Abs(lat)<=90&&Math.Abs(lon)<=180;
    internal bool FitPage()
    {
        var points=_places.Where(HasPoint).ToArray();
        if(points.Length==0){Reset();return false;}
        var minX=points.Min(p=>p.Longitude!.Value);var maxX=points.Max(p=>p.Longitude!.Value);
        var minY=points.Min(p=>p.Latitude!.Value);var maxY=points.Max(p=>p.Latitude!.Value);
        // Fit using the existing world projection, not inferred geographical boundaries.
        // Wide/dateline-spanning sets deliberately keep a world view.
        if(maxX-minX>180){Reset();return true;}
        _lon=(minX+maxX)/2;_lat=(minY+maxY)/2;
        _zoom=Math.Clamp(Math.Min(324/Math.Max(1,maxX-minX),162/Math.Max(1,maxY-minY)),1,16);
        InvalidateVisual();return true;
    }
    private double Scale=>Math.Min(ActualWidth/360,ActualHeight/180)*_zoom;
    private Point Project(double x,double y)=>new(ActualWidth/2+(x-_lon)*Scale,ActualHeight/2-(y-_lat)*Scale);
    internal AtlasCatalog.Place? Pick(Point at)
    {
        if(Scale<=0)return null;
        return _places.Where(HasPoint)
            .Select(p=>(Place:p,Distance:(Project(p.Longitude!.Value,p.Latitude!.Value)-at).LengthSquared))
            .Where(p=>p.Distance<=100).OrderBy(p=>p.Distance).ThenByDescending(p=>p.Place.Id==_selected?.Id).Select(p=>p.Place).FirstOrDefault();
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
            case System.Windows.Input.Key.Add:case System.Windows.Input.Key.OemPlus:Zoom(2);break;
            case System.Windows.Input.Key.Subtract:case System.Windows.Input.Key.OemMinus:Zoom(0.5);break;
            case System.Windows.Input.Key.End:FitPage();break;
            default:return;
        }
        InvalidateVisual();e.Handled=true;
    }
    internal void RunSmoke(AtlasCatalog.Place place)
    {
        Measure(new Size(400,300));Arrange(new Rect(0,0,400,300));CenterSelected();
        if(place.Longitude is not double lon||place.Latitude is not double lat||Pick(Project(lon,lat))?.Id!=place.Id)
            throw new Exception("Atlas map hit test failed.");
        var originalPlaces=_places;var originalSelection=_selected;
        try
        {
            var overlapping=place with { Id=place.Id+"-overlap" };
            SetPlaces(new[]{overlapping,place});Select(place);
            if(Pick(Project(lon,lat))?.Id!=place.Id)throw new Exception("Overlapping map markers lost selected place.");
            var other=place with { Id=place.Id+"-far", Latitude=-20, Longitude=-40 };
            SetPlaces(new[]{place,other});if(!FitPage())throw new Exception("Atlas fit page failed.");
            var bounds=new Rect(0,0,ActualWidth,ActualHeight);
            if(!bounds.Contains(Project(lon,lat))||!bounds.Contains(Project(-40,-20)))throw new Exception("Atlas fit clipped page markers.");
            SetPlaces(new[]{place with { Latitude=null, Longitude=null }});if(FitPage())throw new Exception("Unknown coordinate was mapped.");
            SetPlaces(new[]{place with { Longitude=-179 },other with { Longitude=179 }});if(!FitPage()||_zoom!=1||_lon!=0)throw new Exception("Dateline fallback failed.");
        }
        finally {SetPlaces(originalPlaces);Select(originalSelection);Reset();}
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
        var selectedInk=B("OpsisTextBrush",Brushes.White);
        foreach(var p in _places)
        {
            if(p.Longitude is not double x||p.Latitude is not double y)continue;
            var at=P(x,y);if(!bounds.Contains(at))continue;
            if(p.Id==_selected?.Id)continue;
            bool rough=p.Precision!="precise";
            dc.DrawEllipse(rough?null:accent,new Pen(accent,1),at,3,3);
        }
        // Render selection last so neighboring sites cannot obscure it.
        if(_selected is { Longitude: double sx, Latitude: double sy } selected)
        {
            var at=P(sx,sy);
            if(bounds.Contains(at))
            {
                dc.DrawEllipse(null,new Pen(selectedInk,2),at,9,9);
                dc.DrawEllipse(selected.Precision=="precise"?accent:null,new Pen(accent,2),at,5,5);
            }
        }
        dc.Pop();
        if(IsKeyboardFocusWithin&&w>4&&h>4)
            dc.DrawRectangle(null,new Pen(selectedInk,2),new Rect(1,1,w-2,h-2));
    }
}
