using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Chronikologio.Core;
using static Chronikologio.Wpf.WorkspaceUi;

namespace Chronikologio.Wpf;

// Preview does not overwrite the shared production feed at startup.
// Publication is explicit and uses the existing public-only Core writer.
internal sealed class FeedWorkspace : UserControl
{
    private readonly DayStore _store;
    private readonly Func<FeedWriteResult> _publish;
    private readonly TextBlock _preview=Text(),_status=Text();
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    public FeedWorkspace(DayStore store,Func<FeedWriteResult> publish)
    {
        _store=store;_publish=publish;
        var page=Page(T("Ροή Σαν σήμερα / OPSIS","On this day / OPSIS feed"),T("Δημόσιες εγγραφές για τις επόμενες 7 ημέρες. Χειροκίνητη δημοσίευση με επιβεβαίωση ή αυτόματη ενημέρωση από τις ρυθμίσεις. Δεν περιλαμβάνονται προσωπικές εγγραφές.","Public records for the next 7 days. Publish manually with confirmation or opt in to automatic updates in settings. No personal entries are included."),
            Row(Button(T("Προεπισκόπηση","Preview"),Refresh),Button(T("Αντιγραφή JSON","Copy JSON"),CopyJson),Button(T("Δημοσίευση κοινόχρηστης ροής","Publish shared feed"),Publish,true)),_status);
        page.Children.Add(Card(Scroll(_preview)));Content=page;Refresh();
    }
    private void Refresh()
    {
        using var json=JsonDocument.Parse(FeedExchange.Build(_store,DateOnly.FromDateTime(DateTime.Today)));
        _preview.Text=string.Join("\n\n",json.RootElement.GetProperty("days").EnumerateArray().Select(d=>d.GetProperty("date").GetString()+"\n"+string.Join("\n",d.GetProperty("lines").EnumerateArray().Select(l=>l.GetString()))));
        _status.Text=T("Τοπική προεπισκόπηση — δεν έγινε δημοσίευση.","Local preview — not published.");
    }
    private void CopyJson()
    {
        try{Clipboard.SetText(FeedExchange.Build(_store,DateOnly.FromDateTime(DateTime.Today)));_status.Text=T("Η δημόσια ροή αντιγράφηκε χωρίς δημοσίευση.","Public feed copied without publishing.");}
        catch(System.Runtime.InteropServices.ExternalException){_status.Text=T("Μη διαθέσιμο πρόχειρο.","Clipboard unavailable.");}
    }
    private void Publish()
    {
        if(MessageBox.Show(Window.GetWindow(this),T("Ενημέρωση της κοινόχρηστης ροής OPSIS; Οι παλαιότερες εκδόσεις WinForms δεν αναγνωρίζουν την αποκλειστική κατοχή.","Update the shared OPSIS feed? Older WinForms versions do not recognize exclusive ownership."),T("Δημοσίευση","Publish"),MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        _status.Text=ResultText(_publish());
    }
    internal static string ResultText(FeedWriteResult result)=>result switch
    {
        FeedWriteResult.Written=>T("Η κοινόχρηστη ροή ενημερώθηκε.","Shared feed updated."),
        FeedWriteResult.Unchanged=>T("Η ροή είναι ήδη ενημερωμένη.","Feed already current."),
        FeedWriteResult.Busy=>T("Η ροή χρησιμοποιείται ή είναι κλειδωμένη.","Feed busy or locked."),
        _=>T("Η εγγραφή δεν είναι διαθέσιμη.","Publication unavailable.")
    };
    internal void RunSmoke(string folder)
    {
        var day=new DateOnly(2026,3,25);
        if(!FeedExchange.TryWrite(_store,day,folder))throw new Exception("Isolated WPF feed publication failed.");
        var file=Path.Combine(folder,FeedExchange.FileName);
        using var json=JsonDocument.Parse(File.ReadAllText(file));
        var root=json.RootElement;
        if(root.GetProperty("key").GetString()!="san-simera"||root.GetProperty("days").GetArrayLength()!=7||root.GetProperty("region").GetString()!=_store.Region)throw new Exception("Feed schema mismatch.");
        if(FeedExchange.TryWrite(_store,day,folder))throw new Exception("Unchanged feed was rewritten.");
    }
}
