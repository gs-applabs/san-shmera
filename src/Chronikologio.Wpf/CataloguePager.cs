using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Chronikologio.Core;
using static Chronikologio.Wpf.WorkspaceUi;

namespace Chronikologio.Wpf;

// Only one page of records is materialized in controls and on the map.
internal sealed class CataloguePager
{
    internal const int Size=100;
    private readonly Button _first,_previous,_next,_last,_go;
    private readonly TextBlock _label=Text(),_error=Text();
    private readonly TextBox _page=Input(T("Αριθμός σελίδας","Page number"),10,72);
    private readonly Action _changed;
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    internal int Offset{get;private set;}
    internal int Total{get;private set;}
    internal int PageCount=>Total==0?0:(Total-1)/Size+1;
    internal WrapPanel View{get;}
    internal CataloguePager(Action changed)
    {
        _changed=changed;
        _first=Button(T("Πρώτη","First"),()=>GoTo(1));
        _previous=Button(T("Προηγούμενη σελίδα","Previous page"),()=>GoTo(Offset/Size));
        _next=Button(T("Επόμενη σελίδα","Next page"),()=>GoTo(Offset/Size+2));
        _last=Button(T("Τελευταία","Last"),()=>GoTo(PageCount));
        _go=Button(T("Μετάβαση","Go"),Submit);
        _page.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){e.Handled=true;Submit();}};
        _error.SetResourceReference(TextBlock.ForegroundProperty,"OpsisTextMutedBrush");
        System.Windows.Automation.AutomationProperties.SetLiveSetting(_error,System.Windows.Automation.AutomationLiveSetting.Polite);
        View=Row(_first,_previous,_label,_next,_last,_page,_go,_error);Update(0,0);
    }
    private void Submit()
    {
        if(!int.TryParse(_page.Text.Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out var page)||page<1||page>PageCount)
        {
            _error.Text=T("Μη έγκυρη σελίδα.","Invalid page.");return;
        }
        GoTo(page);
    }
    private void GoTo(int page)
    {
        if(page<1||page>PageCount)return;
        var target=(page-1)*Size;
        _error.Text="";
        if(target==Offset){_page.Text=page.ToString(CultureInfo.InvariantCulture);return;}
        Offset=target;_changed();
    }
    internal void Reset(){Offset=0;}
    internal void Locate(int index,int total){if(index<0||index>=total)throw new ArgumentOutOfRangeException(nameof(index));Offset=index/Size*Size;}
    internal void Update(int total,int count)
    {
        Total=total;_first.IsEnabled=_previous.IsEnabled=Offset>0;_next.IsEnabled=_last.IsEnabled=Offset+Size<total;
        _page.IsEnabled=_go.IsEnabled=PageCount>1;
        _page.Text=total==0?"":(Offset/Size+1).ToString(CultureInfo.InvariantCulture);
        _error.Text="";
        _label.Text=count==0?$"0 / {total}":$"{Offset+1}–{Offset+count} / {total} · "+T("Σελίδα","Page")+$" {Offset/Size+1}/{PageCount}";
    }
    internal void NextForSmoke()=>_next.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
    internal void PreviousForSmoke()=>_previous.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
    internal void FirstForSmoke()=>_first.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
    internal void LastForSmoke()=>_last.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
    internal bool JumpForSmoke(string value){_page.Text=value;_go.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));return _error.Text.Length==0;}
}
