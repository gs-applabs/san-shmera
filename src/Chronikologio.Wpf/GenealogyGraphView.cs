using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Chronikologio.Core;
using static Chronikologio.Wpf.WorkspaceUi;

namespace Chronikologio.Wpf;

internal sealed class GenealogyGraphView : UserControl
{
    private const double NodeWidth=210,NodeHeight=76,ColumnPitch=258,RowPitch=94,PaddingSize=20;
    private readonly GedcomPreview.Document _document;
    private readonly ComboBox _direction,_depth;
    private readonly TextBlock _status=Text();
    private readonly Canvas _canvas=new();
    private readonly ScaleTransform _scale=new(1,1);
    private readonly ScrollViewer _scroll;
    private readonly Dictionary<string,Button> _buttons=new(StringComparer.Ordinal);
    private string _rootId;
    private GenealogyGraph.Projection? _projection;
    private readonly Action<string> _open;
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    internal GenealogyGraphView(GedcomPreview.Document document,string rootId,Action<string> open)
    {
        _document=document;_rootId=rootId;_open=open;
        _direction=Combo(T("Κατεύθυνση","Direction"),new[]{T("Πρόγονοι","Ancestors"),T("Απόγονοι","Descendants")},170);
        _depth=Combo(T("Γενεές","Generations"),new[]{"1","2","3","4"},74);_depth.SelectedIndex=2;
        var zoom=new Slider{Minimum=.6,Maximum=1.4,Value=1,Width=110,TickFrequency=.1,IsSnapToTickEnabled=true,Margin=new Thickness(0,0,8,6)};
        System.Windows.Automation.AutomationProperties.SetName(zoom,T("Μεγέθυνση διαγράμματος","Diagram zoom"));
        zoom.ValueChanged+=(_,_)=>{_scale.ScaleX=_scale.ScaleY=zoom.Value;};
        _canvas.LayoutTransform=_scale;
        _scroll=new ScrollViewer{Content=_canvas,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var page=Page(T("Γενεαλογικό διάγραμμα","Family relationship diagram"),T("Ρητές σχέσεις GEDCOM, όχι βιολογική πιστοποίηση. Κάθε πρόσωπο εμφανίζεται μία φορά στην ελάχιστη απόσταση. Επιλέξτε κόμβο για μετάβαση, ή εστιάστε στο πρόσωπο από την κύρια λίστα.","Explicit GEDCOM relationships, not biological verification. Each person appears once at minimum distance. Select a node to open the person, or refocus from the main list."),
            Row(_direction,_depth,Text(T("Μεγέθυνση","Zoom")),zoom,Button(T("Επαναφορά","Reset"),()=>{zoom.Value=1;_scroll.ScrollToHome();})),_status);
        page.Children.Add(Card(_scroll));Content=page;
        _direction.SelectionChanged+=(_,_)=>Render();_depth.SelectionChanged+=(_,_)=>Render();
        Render();
    }
    private void Render()
    {
        if(_direction.SelectedIndex<0||_depth.SelectedIndex<0)return;
        var graph=GenealogyGraph.Build(_document,_rootId,_direction.SelectedIndex==0,_depth.SelectedIndex+1);
        _projection=graph;_buttons.Clear();_canvas.Children.Clear();
        var positions=new Dictionary<string,Point>(StringComparer.Ordinal);
        var layers=graph.Nodes.GroupBy(n=>n.Generation).OrderBy(g=>g.Key).Select(g=>g.ToArray()).ToArray();
        int maxRows=layers.Max(g=>g.Length);
        int last=graph.Nodes.Max(n=>n.Generation);
        _canvas.Width=2*PaddingSize+last*ColumnPitch+NodeWidth;
        _canvas.Height=2*PaddingSize+44+maxRows*RowPitch;
        foreach(var layer in layers)
        {
            int generation=layer[0].Generation;
            // Root on left for descendants, root on right for ancestors.
            double x=PaddingSize+(graph.Ancestors?last-generation:generation)*ColumnPitch;
            var caption=Text(generation==0?T("Επιλεγμένο πρόσωπο","Selected person"):T("Γενεά ","Generation ")+generation,13);
            caption.Width=NodeWidth;caption.SetResourceReference(TextBlock.ForegroundProperty,"OpsisTextMutedBrush");
            Canvas.SetLeft(caption,x);Canvas.SetTop(caption,PaddingSize);_canvas.Children.Add(caption);
            double y=PaddingSize+44+(maxRows-layer.Length)*RowPitch/2;
            foreach(var n in layer)
            {
                positions.Add(n.Person.Id,new Point(x,y));y+=RowPitch;
            }
        }
        foreach(var edge in graph.Edges)
        {
            var a=positions[edge.ParentId];var b=positions[edge.ChildId];
            // Edges always represent parent -> child; same-layer edges are possible
            // when multiple explicit paths have different lengths.
            double ax=a.X+NodeWidth,ay=a.Y+NodeHeight/2,bx=b.X,by=b.Y+NodeHeight/2;
            if(a.X>b.X){ax=a.X;bx=b.X+NodeWidth;}
            if(a.X==b.X){ax=a.X+NodeWidth;bx=b.X+NodeWidth;}
            double mid=a.X==b.X?ax+15:(ax+bx)/2;
            var path=new Polyline{Points=new PointCollection{new(ax,ay),new(mid,ay),new(mid,by),new(bx,by)},StrokeThickness=1.5,IsHitTestVisible=false};
            path.SetResourceReference(Shape.StrokeProperty,"OpsisBorderBrush");_canvas.Children.Add(path);
        }
        foreach(var n in graph.Nodes)
        {
            var p=n.Person;var pos=positions[p.Id];
            var label=Text(p.DisplayLabel,13);label.Margin=new Thickness(0);label.MaxHeight=36;label.TextTrimming=TextTrimming.CharacterEllipsis;
            var dates=Text(string.Join(" · ",new[]{p.Birth,p.Death}.Where(d=>!string.IsNullOrWhiteSpace(d))),11);dates.Margin=new Thickness(0);dates.TextTrimming=TextTrimming.CharacterEllipsis;dates.TextWrapping=TextWrapping.NoWrap;
            var body=new StackPanel{Children={label,dates}};
            var button=Button(p.DisplayLabel,()=>_open(p.Id),n.Generation==0);button.Content=body;button.Margin=new Thickness(0);button.Width=NodeWidth;button.Height=NodeHeight;
            button.ToolTip=p.DisplayLabel+"\n"+T("Γέννηση: ","Birth: ")+p.Birth+"\n"+T("Θάνατος: ","Death: ")+p.Death;
            System.Windows.Automation.AutomationProperties.SetName(button,p.DisplayLabel);
            Canvas.SetLeft(button,pos.X);Canvas.SetTop(button,pos.Y);_canvas.Children.Add(button);_buttons.Add(p.Id,button);
        }
        _status.Text=T("Εμφανίζονται ","Showing ")+graph.Nodes.Count+"/"+graph.ReachablePeople+T(" πρόσωπα · ρητές σχέσεις: "," people · explicit relationships: ")+graph.Edges.Count+
            (graph.OmittedPeople>0?T(" · εκτός διαγράμματος: "," · outside diagram: ")+graph.OmittedPeople+T(" (πλήρης λίστα προγόνων/απογόνων στην κύρια σελίδα)"," (complete generation list on the main page)"):"");
        _scroll.ScrollToHome();
    }
    internal void RunSmoke()
    {
        _direction.SelectedIndex=1;
        if(_projection is null||_projection.Nodes.Count!=2||_projection.Edges.Count!=1||_buttons.Count!=2)throw new Exception("Genealogy diagram projection failed.");
        Measure(new Size(900,600));Arrange(new Rect(0,0,900,600));UpdateLayout();
        var target=_projection.Nodes.Single(n=>n.Generation==1).Person.Id;
        _buttons[target].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
    }
}
