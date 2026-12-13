using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Chronikologio.Core;

namespace Chronikologio.Wpf;

// The program's own message window, drawn with the live theme of its owner, in place of the Windows message box.
// Same arguments and answers as MessageBox.Show. Before there is a themed window (a start-up error) Windows draws it.
internal static class AppMessage
{
    internal static MessageBoxResult Show(string message,string title,MessageBoxButton buttons=MessageBoxButton.OK,
        MessageBoxImage image=MessageBoxImage.None,MessageBoxResult defaultResult=MessageBoxResult.None)
        =>Show(Application.Current?.Windows.OfType<Window>().FirstOrDefault(w=>w.IsActive)??Application.Current?.MainWindow,message,title,buttons,image,defaultResult);

    internal static MessageBoxResult Show(Window? owner,string message,string title,MessageBoxButton buttons=MessageBoxButton.OK,
        MessageBoxImage image=MessageBoxImage.None,MessageBoxResult defaultResult=MessageBoxResult.None)
    {
        if(owner is null||!owner.IsVisible)return MessageBox.Show(message,title,buttons,image,defaultResult);
        var (window,answer)=Create(owner,message,title,buttons,image,defaultResult);
        window.ShowDialog();
        return answer();
    }

    internal static (Window Window,Func<MessageBoxResult> Answer) Create(Window owner,string message,string title,MessageBoxButton buttons,
        MessageBoxImage image,MessageBoxResult defaultResult)
    {
        var yesNo=buttons is MessageBoxButton.YesNo or MessageBoxButton.YesNoCancel;
        var result=yesNo?MessageBoxResult.No:MessageBoxResult.OK;
        var window=new Window{Title=title,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,SizeToContent=SizeToContent.WidthAndHeight,MinWidth=360,MaxWidth=560,MaxHeight=640};
        DialogChrome.Attach(window,owner);

        var heading=new TextBlock{Text=title,FontSize=18,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,12)};
        heading.SetResourceReference(TextBlock.ForegroundProperty,"OpsisAccentBrush");
        heading.MouseLeftButtonDown+=(_,e)=>{if(e.ButtonState==MouseButtonState.Pressed)window.DragMove();};

        var body=new TextBlock{Text=message,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
        body.SetResourceReference(TextBlock.ForegroundProperty,"OpsisTextBrush");
        var row=new DockPanel();
        var sign=image==MessageBoxImage.Warning?"":image==MessageBoxImage.Question?"":image==MessageBoxImage.Error?"":image==MessageBoxImage.Information?"":null;
        if(sign is not null)
        {
            var icon=new TextBlock{Text=sign,FontFamily=new System.Windows.Media.FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),FontSize=28,Margin=new Thickness(0,0,14,0),VerticalAlignment=VerticalAlignment.Top};
            icon.SetResourceReference(TextBlock.ForegroundProperty,"OpsisAccentBrush");
            DockPanel.SetDock(icon,Dock.Left);row.Children.Add(icon);
        }
        row.Children.Add(body);

        var bar=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,20,0,0)};
        var english=Loc.Language=="en";
        Button? focus=null;
        void Add(string text,MessageBoxResult value,bool cancel)
        {
            var isDefault=defaultResult==value||defaultResult==MessageBoxResult.None&&bar.Children.Count==0;
            var button=new Button{Content=text,MinWidth=96,Margin=new Thickness(8,0,0,0),IsDefault=isDefault,IsCancel=cancel,Tag=value};
            button.SetResourceReference(FrameworkElement.StyleProperty,"OpsisWpfButton");
            button.Click+=(_,_)=>{result=value;window.Close();};
            if(isDefault)focus=button;
            bar.Children.Add(button);
        }
        if(yesNo){Add(english?"Yes":"Ναι",MessageBoxResult.Yes,false);Add(english?"No":"Όχι",MessageBoxResult.No,true);}
        else Add("OK",MessageBoxResult.OK,true);

        var panel=new DockPanel();
        DockPanel.SetDock(heading,Dock.Top);DockPanel.SetDock(bar,Dock.Bottom);
        panel.Children.Add(heading);panel.Children.Add(bar);
        panel.Children.Add(new ScrollViewer{Content=row,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        var frame=new Border{BorderThickness=new Thickness(1),Padding=new Thickness(22,18,22,18),Child=panel};
        frame.SetResourceReference(Border.BorderBrushProperty,"OpsisAccentBrush");
        frame.SetResourceReference(Border.BackgroundProperty,"OpsisSurfaceBrush");
        window.Content=frame;
        window.ContentRendered+=(_,_)=>focus?.Focus();
        return (window,()=>result);
    }
}
