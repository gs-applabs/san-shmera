using System.Windows;
using System.Windows.Controls;
using Chronikologio.Core;
using static Chronikologio.Wpf.WorkspaceUi;

namespace Chronikologio.Wpf;
internal sealed class DayTextWorkspace : UserControl
{
    internal int RecordCount{get;}
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    internal static string Format(DayPreviewModel.Record r)=>r.Title+"\n\n"+r.Detail+"\n\n"+r.Evidence;
    public DayTextWorkspace(string date,string fasting,IReadOnlyList<DayPreviewModel.Record> records,int size,DateOnly? selectedDate=null)
    {
        RecordCount=records.Count;
        var status=Text();
        System.Windows.Automation.AutomationProperties.SetLiveSetting(status,System.Windows.Automation.AutomationLiveSetting.Polite);
        var body=new StackPanel();
        body.Children.Add(Text(fasting,size));
        foreach(var record in records)
        {
            var title=Text(record.Title,size+3);title.FontWeight=FontWeights.SemiBold;title.SetResourceReference(TextBlock.ForegroundProperty,"OpsisAccentBrush");
            body.Children.Add(title);
            var detail=Text(record.Detail,size);detail.LineHeight=Math.Ceiling(size*1.7);body.Children.Add(detail);
            var evidence=Text(record.Evidence,size);evidence.SetResourceReference(TextBlock.ForegroundProperty,"OpsisTextMutedBrush");body.Children.Add(evidence);
        }
        var copy=Button(T("Αντιγραφή ημέρας","Copy day"),()=>{try{Clipboard.SetText(date+"\n"+fasting+"\n\n"+string.Join("\n\n",records.Select(Format)));status.Text=T("Αντιγράφηκε.","Copied.");}catch(System.Runtime.InteropServices.ExternalException){status.Text=T("Μη διαθέσιμο πρόχειρο.","Clipboard unavailable.");}},true);
        var page=Page(date,T("Πλήρες δημόσιο περιεχόμενο της ημέρας, ανεξάρτητα από το ενεργό φίλτρο.","Full public content of the day, independent of the active filter."),Row(copy),status);
        if(selectedDate is DateOnly selected)
        {
            var references=MsoeReadingLinks.ForDate(selected);
            page.Children.Add(Row(Button(T("Μέγας Συναξαριστής (διαδίκτυο)","Great Synaxarion (online)"),()=>EvidenceWorkspace.ShowDialogFor(Window.GetWindow(this),references))));
            page.Children.Add(Text(T("Εξωτερική βιβλιοθήκη ανά μήνα και, όπου επιβεβαιώθηκε, ανά ημέρα. Οι σύνδεσμοι δεν πιστοποιούν τις τοπικές εγγραφές. Απαιτείται σύνδεση στο διαδίκτυο.","External reading by month and, where confirmed, by day. Links do not verify local records. Internet access required.")));
        }
        var counts=Text(T("Σύνολο καταχωρίσεων: ","Total records: ")+records.Count+" · "+
            T("Γεγονότα: ","Events: ")+records.Count(r=>r.Kind=="event")+" · "+
            T("Γεννήσεις: ","Births: ")+records.Count(r=>r.Kind=="birth")+" · "+
            T("Θάνατοι: ","Deaths: ")+records.Count(r=>r.Kind=="death")+" · "+
            T("Εορτές / αργίες: ","Feasts / holidays: ")+records.Count(r=>r.Kind is "feast" or "holiday")+" · "+
            T("Ονομαστικές εορτές: ","Name days: ")+records.Count(r=>r.Kind=="name"));
        System.Windows.Automation.AutomationProperties.SetName(counts,T("Σύνοψη ημέρας ανά κατηγορία","Daily category summary"));
        page.Children.Add(Card(counts));
        if(records.Count==0)body.Children.Add(Text(T("Δεν υπάρχουν καταχωρίσεις για την ημέρα.","No records are available for this day."),size));
        page.Children.Add(Card(Scroll(body)));Content=page;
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
