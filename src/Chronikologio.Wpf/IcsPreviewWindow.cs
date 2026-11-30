using System.Windows;
using System.Windows.Controls;
using Chronikologio.Core;
using static Chronikologio.Wpf.WorkspaceUi;

namespace Chronikologio.Wpf;
internal sealed class IcsPreviewWindow : Window
{
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    private readonly Button _accept;
    internal bool CanImport=>_accept.IsEnabled;
    internal IcsPreviewWindow(Window? owner,PersonalIcsImport.Preview preview)
    {
        Title=T("Προεπισκόπηση εισαγωγής ICS","ICS import preview");Width=720;Height=520;MinWidth=420;MinHeight=300;
        DialogChrome.Attach(this,owner);
        var list=List(T("Εγγραφές προς εισαγωγή","Entries to import"));
        list.ItemsSource=preview.Events.Select(e=>Civil(e.Date)+" · "+e.Title+(e.Yearly?" · "+T("Ετήσια","Yearly"):"")+(e.Notes.Length>0?" · "+T("Με σημειώσεις","With notes"):"")).ToArray();
        _accept=Button(T("Συγχώνευση χωρίς αντικατάσταση","Merge without replacing"),()=>DialogResult=true,true);
        _accept.IsEnabled=preview.Events.Count>0;
        var cancel=Button(T("Ακύρωση","Cancel"),()=>DialogResult=false);cancel.IsCancel=true;
        var page=Page(Title,$"{T("Εγγραφές","Entries")}: {preview.Events.Count} · {T("Ετήσιες","Yearly")}: {preview.Events.Count(e=>e.Yearly)} · {T("Παραλείφθηκαν","Skipped")}: {preview.Skipped}",
            Text(T("Σημειώσεις μόνο με ρητή επιλογή. Ώρες, πολυήμερα και σύνθετες επαναλήψεις δεν εισάγονται. Σειρές με εξαιρέσεις ή ακυρώσεις παραλείπονται ολόκληρες. Οι υπάρχουσες εγγραφές διατηρούνται.","Notes only with explicit opt-in. Times, multi-day events and complex recurrences are not imported. Series with exceptions or cancellations are skipped entirely. Existing entries are retained.")),Row(_accept,cancel));
        page.Children.Add(list);Content=new Border{Padding=new Thickness(16),Child=page};
    }
}
