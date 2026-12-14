using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Chronikologio.Core;

namespace Chronikologio.Wpf;

// Four short pages shown on the first start (and again from Help). The choices on them are the controls of the
// settings page, so they are saved and applied by the same code; nothing here turns anything on by itself.
internal sealed class WelcomeWorkspace:UserControl
{
    internal const int Pages=4;
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    private readonly ComboBox _theme,_language,_region;
    private readonly CheckBox _updates,_reminder;
    private readonly Action _done;
    internal int Page{get;private set;}

    internal WelcomeWorkspace(ComboBox theme,ComboBox language,ComboBox region,CheckBox updates,CheckBox reminder,Action done)
    {
        _theme=theme;_language=language;_region=region;_updates=updates;_reminder=reminder;_done=done;
        Refresh();
    }

    internal void Next(){if(Page<Pages-1){Page++;Refresh();}else _done();}
    internal void Previous(){if(Page>0){Page--;Refresh();}}

    // Rebuilt for every page and after a change of language.
    internal void Refresh()
    {
        var panel=new StackPanel{Margin=new Thickness(24),MaxWidth=680,HorizontalAlignment=HorizontalAlignment.Left};
        var count=new TextBlock{Text=T("Καλώς ορίσατε · βήμα ","Welcome · step ")+(Page+1)+T(" από "," of ")+Pages};
        count.SetResourceReference(TextBlock.ForegroundProperty,"OpsisTextMutedBrush");
        panel.Children.Add(count);
        var heading=new TextBlock{FontSize=26,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,6,0,10),TextWrapping=TextWrapping.Wrap};
        heading.SetResourceReference(TextBlock.ForegroundProperty,"OpsisAccentBrush");
        panel.Children.Add(heading);
        void Body(string text)=>panel.Children.Add(new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,LineHeight=24,Margin=new Thickness(0,0,0,10)});
        switch(Page)
        {
            case 0:
                heading.Text=T("Κάθε ημέρα έχει τη δική της ιστορία","Every day has its own story");
                Body(T("Η αρχική δείχνει τη σημερινή ημέρα: ποιοι εορτάζουν, γεγονότα, γεννήσεις και θανάτους, με καρτέλες, γραμμή ετών και κάρτες.","The home page shows today: who is celebrated, events, births and deaths, with tabs, a year timeline and cards."));
                Body(T("Πατήστε μια κάρτα για να διαβάσετε τις λεπτομέρειες και την πηγή στο πλαϊνό πάνελ. Ο μήνας δίπλα αλλάζει ημέρα.","Select a card to read the details and the source in the side panel. The month beside it changes the day."));
                break;
            case 1:
                heading.Text=T("Αναζήτηση και πλοήγηση","Search and navigation");
                Body(T("Το πεδίο επάνω αναζητά σε όλη τη βιβλιοθήκη (Ctrl+K). Το μικρό βέλος δίπλα του διαλέγει κατηγορία.","The field at the top searches the whole library (Ctrl+K). The small arrow beside it picks a category."));
                Body(T("Το «Πίσω» σας γυρίζει από όπου ήρθατε και το Esc στην αρχική. Το «?» ανοίγει τη Βοήθεια.","“Back” returns you to where you came from and Esc to the home page. “?” opens Help."));
                break;
            case 2:
                heading.Text=T("Όπως σας βολεύει","Make it yours");
                Choice(panel,T("Θέμα εμφάνισης","Theme"),_theme);
                Choice(panel,T("Γλώσσα","Language"),_language);
                Choice(panel,T("Χώρα","Country"),_region);
                break;
            default:
                heading.Text=T("Υπενθυμίσεις και ενημερώσεις","Reminders and updates");
                Body(T("Είναι κλειστές μέχρι να τις επιλέξετε.","They stay off until you choose them."));
                Option(panel,_reminder);
                Option(panel,_updates);
                Body(T("Όλα αλλάζουν αργότερα από τις Ρυθμίσεις (το γρανάζι).","Everything can be changed later in Settings (the gear)."));
                break;
        }
        var row=new WrapPanel{Margin=new Thickness(0,16,0,0)};
        Button Add(string text,string id,Action action)
        {
            var button=new Button{Content=text,Margin=new Thickness(0,0,8,6)};
            button.SetResourceReference(StyleProperty,"OpsisWpfButton");AutomationProperties.SetAutomationId(button,id);
            button.Click+=(_,_)=>action();row.Children.Add(button);return button;
        }
        if(Page>0)Add(T("Προηγούμενο","Previous"),"welcome.previous",Previous);
        Add(Page<Pages-1?T("Επόμενο","Next"):T("Ξεκινήστε","Start"),"welcome.next",Next);
        if(Page<Pages-1)Add(T("Παράλειψη","Skip"),"welcome.skip",_done);
        panel.Children.Add(row);
        Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    }

    private void Choice(Panel panel,string label,ComboBox source)
    {
        var picker=new ComboBox{Width=260,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,0,0,10)};
        picker.SetResourceReference(StyleProperty,"OpsisWpfComboBox");AutomationProperties.SetName(picker,label);
        foreach(var item in source.Items.OfType<ComboBoxItem>())picker.Items.Add(new ComboBoxItem{Content=item.Content});
        picker.SelectedIndex=source.SelectedIndex;
        // A language change rebuilds this page: let the drop-down finish first.
        picker.SelectionChanged+=(_,_)=>{var index=picker.SelectedIndex;Dispatcher.BeginInvoke(()=>source.SelectedIndex=index);};
        panel.Children.Add(new TextBlock{Text=label,Margin=new Thickness(0,6,0,4)});
        panel.Children.Add(picker);
    }

    private static void Option(Panel panel,CheckBox source)
    {
        var box=new CheckBox{Content=source.Content,IsChecked=source.IsChecked,Margin=new Thickness(0,0,0,10)};
        box.SetResourceReference(StyleProperty,"OpsisWpfCheckBox");
        box.Click+=(_,_)=>source.IsChecked=box.IsChecked;
        panel.Children.Add(box);
    }
}
