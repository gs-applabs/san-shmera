using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Chronikologio.Wpf;

internal static class WorkspaceUi
{
    internal static T Style<T>(T c,string key) where T:FrameworkElement {c.SetResourceReference(FrameworkElement.StyleProperty,key);return c;}
    internal static Button Button(string text,Action action,bool primary=false)
    {
        var b=Style(new Button{Content=text,MinHeight=36,Padding=new Thickness(14,8,14,8),Margin=new Thickness(0,0,8,6)},primary?"OpsisWpfPrimaryButton":"OpsisWpfButton");
        System.Windows.Automation.AutomationProperties.SetName(b,text);
        b.Click+=(_,_)=>action();return b;
    }
    internal static TextBlock Text(string text="",double size=14)
        =>new(){Text=text,FontSize=size,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,8)};
    internal static TextBox Input(string name,int max=150,double width=160)
    {
        var b=Style(new TextBox{MinHeight=36,VerticalContentAlignment=VerticalAlignment.Center,MaxLength=max,Width=width,Margin=new Thickness(0,0,8,6)},"OpsisWpfTextBox");
        System.Windows.Automation.AutomationProperties.SetName(b,name);return b;
    }
    internal static ComboBox Combo(string name,IEnumerable<string> options,double width=150)
    {
        var c=Style(new ComboBox{MinHeight=36,MaxDropDownHeight=360,ItemsSource=options.ToArray(),SelectedIndex=0,MinWidth=width,Margin=new Thickness(0,0,8,6)},"OpsisWpfComboBox");
        System.Windows.Automation.AutomationProperties.SetName(c,name);return c;
    }
    internal static CheckBox Check(string text)=>Style(new CheckBox{Content=text,Margin=new Thickness(0,0,8,6)},"OpsisWpfCheckBox");
    internal static ListBox List(string name)
    {
        var l=Style(new ListBox{Padding=new Thickness(6),HorizontalContentAlignment=HorizontalAlignment.Stretch},"OpsisWpfListBox");
        ScrollViewer.SetHorizontalScrollBarVisibility(l,ScrollBarVisibility.Disabled);
        VirtualizingPanel.SetIsVirtualizing(l,true);
        VirtualizingPanel.SetVirtualizationMode(l,VirtualizationMode.Recycling);
        System.Windows.Automation.AutomationProperties.SetName(l,name);return l;
    }
    internal static WrapPanel Row(params UIElement[] elements)
    {
        var p=new WrapPanel{Margin=new Thickness(0,0,0,6)};foreach(var e in elements)p.Children.Add(e);return p;
    }
    internal static DockPanel Page(string title,string subtitle,params UIElement[] top)
    {
        var panel=new DockPanel { UseLayoutRounding=true, SnapsToDevicePixels=true };var head=new StackPanel();
        var heading=Text(title,26);heading.FontWeight=FontWeights.SemiBold;System.Windows.Automation.AutomationProperties.SetHeadingLevel(heading,System.Windows.Automation.AutomationHeadingLevel.Level1);heading.SetResourceReference(TextBlock.ForegroundProperty,"OpsisAccentBrush");
        var description=Text(subtitle);description.LineHeight=21;description.SetResourceReference(TextBlock.ForegroundProperty,"OpsisReadableMutedBrush");
        var calendar = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M2,6 H26 V26 H2 Z M2,12 H26 M8,2 V9 M20,2 V9 M7,17 H11 M16,17 H20 M7,21 H11"),
            StrokeThickness = 2, StrokeLineJoin = PenLineJoin.Round, IsHitTestVisible = false,
            Margin = new Thickness(0,0,14,8), VerticalAlignment = VerticalAlignment.Center
        };
        calendar.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty,"OpsisAccentBrush");
        var titleRow = new DockPanel();
        titleRow.Children.Add(calendar);
        titleRow.Children.Add(heading);
        var summary = new StackPanel();
        summary.Children.Add(titleRow);
        summary.Children.Add(description);
        var header = new Border
        {
            Child = summary, Padding = new Thickness(16, 12, 14, 4),
            BorderThickness = new Thickness(3, 0, 0, 0), CornerRadius = new CornerRadius(5),
            Margin = new Thickness(0, 0, 0, 10)
        };
        header.SetResourceReference(Border.BackgroundProperty, "OpsisSurfaceBrush");
        header.SetResourceReference(Border.BorderBrushProperty, "OpsisAccentBrush");
        head.Children.Add(header);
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
        var splitter=new GridSplitter{Width=8,Focusable=true,KeyboardIncrement=12,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Stretch,ShowsPreview=true,ResizeBehavior=GridResizeBehavior.PreviousAndNext};
        void PaintHandle() => splitter.SetResourceReference(Control.BackgroundProperty,
            splitter.IsMouseOver || splitter.IsKeyboardFocusWithin ? "OpsisAccentBrush" : "OpsisBorderBrush");
        splitter.MouseEnter += (_,_) => PaintHandle();
        splitter.MouseLeave += (_,_) => PaintHandle();
        splitter.IsKeyboardFocusWithinChanged += (_,_) => PaintHandle();
        PaintHandle();
        System.Windows.Automation.AutomationProperties.SetName(splitter,Chronikologio.Core.Loc.Language=="en"?"Resize panels":"Αλλαγή πλάτους πλαισίων");Grid.SetColumn(splitter,1);grid.Children.Add(splitter);return grid;
    }
    internal static Border Card(UIElement child)=>Style(new Border{Child=child,UseLayoutRounding=true,SnapsToDevicePixels=true},"OpsisCardStyle");
    internal static string Civil(DateOnly d)=>d.ToString("dd/MM/yyyy",System.Globalization.CultureInfo.InvariantCulture);
}
