using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Markup;
using Chronikologio.Core;

namespace Chronikologio.Wpf;

// Translate only known static chrome strings, never data-bound or generated
// historical/private text. Do not traverse active workspace content on shell changes.
internal static class UiLanguage
{
    internal static XmlLanguage Current=>XmlLanguage.GetLanguage(Loc.Language=="en"?"en-GB":"el-GR");
    internal static void Apply(FrameworkElement root,Func<string,string> translate,DependencyObject? skip=null)
    {
        void Change(DependencyObject node,DependencyProperty property)
        {
            if(BindingOperations.IsDataBound(node,property)||node.ReadLocalValue(property) is not string||node.GetValue(property) is not string value)return;
            var translated=translate(value);
            if(!string.Equals(value,translated,StringComparison.Ordinal))node.SetValue(property,translated);
        }
        void Walk(DependencyObject node)
        {
            if(ReferenceEquals(node,skip))return;
            if(node is TextBlock)Change(node,TextBlock.TextProperty);
            if(node is HeaderedContentControl)Change(node,HeaderedContentControl.HeaderProperty);
            if(node is ContentControl)Change(node,ContentControl.ContentProperty);
            if(node is FrameworkElement)Change(node,FrameworkElement.ToolTipProperty);
            Change(node,AutomationProperties.NameProperty);
            Change(node,AutomationProperties.HelpTextProperty);
            foreach(var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())Walk(child);
        }
        root.Language=Current;Walk(root);
    }
}
