using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Chronikologio.Wpf;

internal static class WorkspaceUi
{
    internal static T Style<T>(T c,string key) where T:FrameworkElement {c.SetResourceReference(FrameworkElement.StyleProperty,key);return c;}
    internal static Button Button(string text,Action action,bool primary=false)
    {
        var b=Style(new Button{Content=text,Margin=new Thickness(0,0,8,6)},primary?"OpsisWpfPrimaryButton":"OpsisWpfButton");
        System.Windows.Automation.AutomationProperties.SetName(b,text);
        b.Click+=(_,_)=>action();return b;
    }
    internal static TextBlock Text(string text="",double size=14)
        =>new(){Text=text,FontSize=size,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,8)};
    internal static TextBox Input(string name,int max=150,double width=160)
    {
        var b=Style(new TextBox{MaxLength=max,Width=width,Margin=new Thickness(0,0,8,6)},"OpsisWpfTextBox");
        System.Windows.Automation.AutomationProperties.SetName(b,name);return b;
    }
    internal static ComboBox Combo(string name,IEnumerable<string> options,double width=150)
    {
        var c=Style(new ComboBox{ItemsSource=options.ToArray(),SelectedIndex=0,Width=width,Margin=new Thickness(0,0,8,6)},"OpsisWpfComboBox");
        System.Windows.Automation.AutomationProperties.SetName(c,name);return c;
    }
    internal static CheckBox Check(string text)=>Style(new CheckBox{Content=text,Margin=new Thickness(0,0,8,6)},"OpsisWpfCheckBox");
    internal static ListBox List(string name)
    {
        var l=Style(new ListBox{HorizontalContentAlignment=HorizontalAlignment.Stretch},"OpsisWpfListBox");
        System.Windows.Automation.AutomationProperties.SetName(l,name);return l;
    }
    internal static WrapPanel Row(params UIElement[] elements)
    {
        var p=new WrapPanel{Margin=new Thickness(0,0,0,6)};foreach(var e in elements)p.Children.Add(e);return p;
    }
    internal static DockPanel Page(string title,string subtitle,params UIElement[] top)
    {
        var panel=new DockPanel();var head=new StackPanel();
        var heading=Text(title,26);heading.FontWeight=FontWeights.SemiBold;heading.SetResourceReference(TextBlock.ForegroundProperty,"OpsisAccentBrush");
        var description=Text(subtitle);description.SetResourceReference(TextBlock.ForegroundProperty,"OpsisTextMutedBrush");
        head.Children.Add(heading);head.Children.Add(description);
        foreach(var e in top)head.Children.Add(e);
        DockPanel.SetDock(head,Dock.Top);panel.Children.Add(head);return panel;
    }
    internal static ScrollViewer Scroll(UIElement child)=>new(){Content=child,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    internal static Grid Split(UIElement first,UIElement second)
    {
        var grid=new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(3,GridUnitType.Star),MinWidth=110});
        grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(12)});
        grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(4,GridUnitType.Star),MinWidth=150});
        grid.Children.Add(first);Grid.SetColumn(second,2);grid.Children.Add(second);
        var splitter=new GridSplitter{Width=6,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Stretch,ShowsPreview=true,ResizeBehavior=GridResizeBehavior.PreviousAndNext};
        splitter.SetResourceReference(Control.BackgroundProperty,"OpsisBorderBrush");System.Windows.Automation.AutomationProperties.SetName(splitter,Chronikologio.Core.Loc.Language=="en"?"Resize panels":"Αλλαγή πλάτους πλαισίων");Grid.SetColumn(splitter,1);grid.Children.Add(splitter);return grid;
    }
    internal static Border Card(UIElement child)=>Style(new Border{Child=child},"OpsisCardStyle");
    internal static string Civil(DateOnly d)=>d.ToString("dd/MM/yyyy",System.Globalization.CultureInfo.InvariantCulture);
}
