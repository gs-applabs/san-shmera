using System.Windows.Controls;
using Chronikologio.Core;
using static Chronikologio.Wpf.WorkspaceUi;

namespace Chronikologio.Wpf;

// Only one page of records is materialized in controls and on the map.
internal sealed class CataloguePager
{
    internal const int Size=100;
    private readonly Button _previous,_next;
    private readonly TextBlock _label=Text();
    internal int Offset{get;private set;}
    internal int Total{get;private set;}
    internal WrapPanel View{get;}
    internal CataloguePager(Action changed)
    {
        _previous=Button(Loc.Language=="en"?"Previous page":"Προηγούμενη σελίδα",()=>{if(Offset>0){Offset-=Size;changed();}});
        _next=Button(Loc.Language=="en"?"Next page":"Επόμενη σελίδα",()=>{if(Offset+Size<Total){Offset+=Size;changed();}});
        View=Row(_previous,_label,_next);Update(0,0);
    }
    internal void Reset(){Offset=0;}
    internal void Locate(int index,int total){if(index<0||index>=total)throw new ArgumentOutOfRangeException(nameof(index));Offset=index/Size*Size;}
    internal void Update(int total,int count)
    {
        Total=total;_previous.IsEnabled=Offset>0;_next.IsEnabled=Offset+Size<total;
        _label.Text=count==0?$"0 / {total}":$"{Offset+1}–{Offset+count} / {total}";
    }
    internal void NextForSmoke()=>_next.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
    internal void PreviousForSmoke()=>_previous.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
}
