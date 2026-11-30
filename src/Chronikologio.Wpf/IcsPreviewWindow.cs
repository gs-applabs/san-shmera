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
        if(owner is not null)Owner=owner;
        Title=T("Προεπισκόπηση εισαγωγής ICS","ICS import preview");Width=720;Height=520;MinWidth=420;MinHeight=300;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;ShowInTaskbar=false;
        if(owner is not null)
        {
            foreach(var dictionary in owner.Resources.MergedDictionaries)Resources.MergedDictionaries.Add(dictionary);
            SetResourceReference(BackgroundProperty,"OpsisBackgroundBrush");
            SetResourceReference(ForegroundProperty,"OpsisTextBrush");
        }
        var list=List(T("Εγγραφές προς εισαγωγή","Entries to import"));
        list.ItemsSource=preview.Events.Select(e=>Civil(e.Date)+" · "+e.Title+(e.Yearly?" · "+T("Ετήσια","Yearly"):"")).ToArray();
        _accept=Button(T("Συγχώνευση χωρίς αντικατάσταση","Merge without replacing"),()=>DialogResult=true,true);
        _accept.IsEnabled=preview.Events.Count>0;
        var cancel=Button(T("Ακύρωση","Cancel"),()=>DialogResult=false);cancel.IsCancel=true;
        var page=Page(Title,$"{T("Εγγραφές","Entries")}: {preview.Events.Count} · {T("Ετήσιες","Yearly")}: {preview.Events.Count(e=>e.Yearly)} · {T("Παραλείφθηκαν","Skipped")}: {preview.Skipped}",
            Text(T("Δεν εισάγονται σημειώσεις, ώρες, σύνθετες επαναλήψεις ή εξαιρέσεις. Οι υπάρχουσες εγγραφές διατηρούνται.","Notes, times, complex recurrences and exceptions are not imported. Existing entries are retained.")),Row(_accept,cancel));
        page.Children.Add(list);Content=new Border{Padding=new Thickness(16),Child=page};
        Closed+=(_,_)=>Resources.MergedDictionaries.Clear();
    }
}
