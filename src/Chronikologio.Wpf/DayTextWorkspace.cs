using System.Windows;
using System.Windows.Controls;
using Chronikologio.Core;
using static Chronikologio.Wpf.WorkspaceUi;

namespace Chronikologio.Wpf;
internal sealed class DayTextWorkspace : UserControl
{
    internal int RecordCount{get;}
    internal int GroupedRecordCount{get;}
    private readonly Dictionary<string,TextBlock> _headings=new(StringComparer.Ordinal);
    internal int SectionCount=>_headings.Count;
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    internal static string Format(DayPreviewModel.Record r)=>r.Title+"\n\n"+r.Detail+"\n\n"+r.Evidence;
    internal static string GroupKey(DayPreviewModel.Record r)=>r.Kind switch
    {
        "event"=>"event","birth"=>"birth","death"=>"death","feast" or "holiday"=>"celebration","name"=>"name",_=>"other"
    };
    internal bool JumpToSection(string key)
    {
        if(!_headings.TryGetValue(key,out var heading))return false;
        heading.BringIntoView();
        heading.Focus();
        return true;
    }
    public DayTextWorkspace(string date,string fasting,IReadOnlyList<DayPreviewModel.Record> records,int size,DateOnly? selectedDate=null)
    {
        RecordCount=records.Count;
        var snapshot=records.ToArray();
        var status=Text();
        System.Windows.Automation.AutomationProperties.SetLiveSetting(status,System.Windows.Automation.AutomationLiveSetting.Polite);
        void Copy(string value)
        {
            try{Clipboard.SetText(value);status.Text=T("Αντιγράφηκε.","Copied.");}
            catch(System.Runtime.InteropServices.ExternalException){status.Text=T("Μη διαθέσιμο πρόχειρο.","Clipboard unavailable.");}
        }
        var copy=Button(T("Αντιγραφή ολόκληρης ημέρας","Copy entire day"),()=>Copy(date+"\n"+fasting+"\n\n"+string.Join("\n\n",snapshot.Select(Format))),true);
        var page=Page(date,T("Πλήρες δημόσιο περιεχόμενο της ημέρας, ανεξάρτητα από το ενεργό φίλτρο.","Full public content of the day, independent of the active filter."),Row(copy),status);
        var body=new StackPanel();
        var intro=new StackPanel();
        var total=Text(T("Σύνολο καταχωρίσεων: ","Total records: ")+RecordCount,size+2);
        total.FontWeight=FontWeights.SemiBold;
        System.Windows.Automation.AutomationProperties.SetName(total,T("Σύνοψη ημέρας ανά κατηγορία","Daily category summary"));
        intro.Children.Add(total);
        if(!string.IsNullOrWhiteSpace(fasting))intro.Children.Add(Text(fasting,size));
        var nav=Row();
        var groups=new[]{("event",T("Γεγονότα","Events")),("birth",T("Γεννήσεις","Births")),("death",T("Θάνατοι","Deaths")),
            ("celebration",T("Εορτές / αργίες","Feasts / holidays")),("name",T("Ονομαστικές εορτές","Name days")),("other",T("Λοιπά","Other"))};
        intro.Children.Add(nav);
        if(selectedDate is DateOnly selected)
        {
            var references=MsoeReadingLinks.ForDate(selected);
            intro.Children.Add(Row(Button(T("Μέγας Συναξαριστής (διαδίκτυο)","Great Synaxarion (online)"),()=>EvidenceWorkspace.ShowDialogFor(Window.GetWindow(this),references))));
            intro.Children.Add(Text(T("Εξωτερική βιβλιοθήκη ανά μήνα και, όπου επιβεβαιώθηκε, ανά ημέρα. Οι σύνδεσμοι δεν πιστοποιούν τις τοπικές εγγραφές. Απαιτείται σύνδεση στο διαδίκτυο.","External reading by month and, where confirmed, by day. Links do not verify local records. Internet access required.")));
        }
        body.Children.Add(Card(intro));
        int grouped=0;
        foreach(var (key,label) in groups)
        {
            var entries=snapshot.Where(r=>GroupKey(r)==key).ToArray();
            if(entries.Length==0)continue;
            grouped+=entries.Length;
            var caption=label+" · "+entries.Length;
            nav.Children.Add(Button(caption,()=>JumpToSection(key)));
            var section=new StackPanel();
            var heading=Text(caption,size+5);
            heading.FontWeight=FontWeights.SemiBold;heading.Focusable=true;
            heading.SetResourceReference(TextBlock.ForegroundProperty,"OpsisAccentBrush");
            System.Windows.Automation.AutomationProperties.SetHeadingLevel(heading,System.Windows.Automation.AutomationHeadingLevel.Level2);
            _headings.Add(key,heading);section.Children.Add(heading);
            foreach(var record in entries)
            {
                var item=new StackPanel();
                var title=Text(record.Title,size+2);title.FontWeight=FontWeights.SemiBold;
                System.Windows.Automation.AutomationProperties.SetHeadingLevel(title,System.Windows.Automation.AutomationHeadingLevel.Level3);
                item.Children.Add(title);
                var detail=Text(record.Detail,size);detail.LineHeight=Math.Ceiling(size*1.7);item.Children.Add(detail);
                if(!string.IsNullOrWhiteSpace(record.Evidence))
                {
                    var evidence=Text(record.Evidence,size);evidence.SetResourceReference(TextBlock.ForegroundProperty,"OpsisReadableMutedBrush");
                    var expander=new Expander{Header=T("Τεκμηρίωση και πηγές","Evidence and sources"),Content=evidence,IsExpanded=false,Margin=new Thickness(0,0,0,8)};
                    System.Windows.Automation.AutomationProperties.SetName(expander,T("Τεκμηρίωση: ","Evidence: ")+record.Title);
                    item.Children.Add(expander);
                }
                var actions=Row(Button(T("Αντιγραφή εγγραφής","Copy record"),()=>Copy(Format(record))));
                if(record.Sources is {Count:>0} sources)
                    actions.Children.Add(Button(T("Πηγές","Sources"),()=>EvidenceWorkspace.ShowDialogFor(Window.GetWindow(this),sources)));
                item.Children.Add(actions);
                var frame=new Border{Child=item,Padding=new Thickness(0,10,0,6),BorderThickness=new Thickness(0,1,0,0)};
                frame.SetResourceReference(Border.BorderBrushProperty,"OpsisBorderBrush");
                section.Children.Add(frame);
            }
            body.Children.Add(Card(section));
        }
        GroupedRecordCount=grouped;
        if(snapshot.Length==0)body.Children.Add(Card(Text(T("Δεν υπάρχουν καταχωρίσεις για την ημέρα.","No records are available for this day."),size)));
        var scroller=Scroll(body);scroller.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;
        System.Windows.Automation.AutomationProperties.SetName(scroller,T("Πλήρες κείμενο ημέρας","Full daily text"));
        page.Children.Add(scroller);Content=page;
    }
}
internal sealed class EvidenceWorkspace : UserControl
{
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    internal static void ShowDialogFor(Window? owner,IReadOnlyList<SourceRef> sources)
    {
        var w=new Window{Title=T("Πηγές τεκμηρίου","Record sources"),Width=680,Height=480,MinWidth=400,MinHeight=300};
        DialogChrome.Attach(w,owner);w.Content=new Border{Padding=new Thickness(16),Child=new EvidenceWorkspace(sources)};w.ShowDialog();
    }
    public EvidenceWorkspace(IReadOnlyList<SourceRef> sources)
    {
        var status=Text();var list=new StackPanel();
        foreach(var source in sources)
        {
            list.Children.Add(Text(source.Citation));
            if(HistoryLink.SourceUri(source.Url) is not Uri uri)continue;
            list.Children.Add(Text(uri.AbsoluteUri));
            list.Children.Add(Row(Button(T("Αντιγραφή","Copy"),()=>{try{Clipboard.SetText(uri.AbsoluteUri);status.Text=T("Αντιγράφηκε.","Copied.");}catch(System.Runtime.InteropServices.ExternalException){status.Text=T("Μη διαθέσιμο πρόχειρο.","Clipboard unavailable.");}}),Button(T("Άνοιγμα","Open"),()=>{if(AppMessage.Show(Window.GetWindow(this),uri.AbsoluteUri,T("Άνοιγμα εξωτερικής πηγής;","Open external source?"),MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes)try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri.AbsoluteUri){UseShellExecute=true});}catch(System.ComponentModel.Win32Exception){status.Text=T("Αδυναμία ανοίγματος.","Unable to open source.");}})));
        }
        var page=Page(T("Πηγές τεκμηρίου","Record sources"),T("Καταγεγραμμένες πηγές. Μόνο έγκυροι σύνδεσμοι HTTPS ανοίγουν με επιβεβαίωση.","Recorded sources. Only valid HTTPS links open with confirmation."),status);
        page.Children.Add(Card(Scroll(list)));Content=page;
    }
}
