using System.IO;
using System.Windows;
using System.Windows.Controls;
using Chronikologio.Core;
using Chronikologio.Ics;
using Microsoft.Win32;
using static Chronikologio.Wpf.WorkspaceUi;

namespace Chronikologio.Wpf;

internal sealed class IcsArchiveWindow : Window
{
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    private readonly IcsArchive _archive;
    private readonly PersonalCalendarSnapshot _existing;
    private readonly bool _includeNotes;
    private readonly ListBox _files=List(T("Αποθηκευμένα πρωτότυπα ICS","Archived ICS originals"));
    private readonly TextBox _from=Input(T("Από ημερομηνία","From date"),10,150),_through=Input(T("Έως ημερομηνία","Through date"),10,150);
    private readonly TextBlock _status=Text();
    private readonly Button _preview,_export,_remove,_edit;
    internal PersonalIcsImport.Preview? SelectedPreview{get;private set;}
    internal IReadOnlyList<Guid> SelectedIds{get;private set;}=Array.Empty<Guid>();
    private sealed record RowItem(IcsArchive.Entry Entry)
    {
        public string Label=>Entry.Id[..16]+"… · "+Entry.Bytes+" B";
    }
    private IcsArchive.Entry? Selected=>(_files.SelectedItem as RowItem)?.Entry;
    public IcsArchiveWindow(Window? owner,IcsArchive archive,PersonalCalendarSnapshot existing,bool includeNotes)
    {
        _archive=archive;_existing=existing;_includeNotes=includeNotes;
        Title=T("Αρχειοθήκη σύνθετων σειρών ICS","Complex ICS series archive");
        Width=850;Height=620;MinWidth=480;MinHeight=420;
        DialogChrome.Attach(this,owner);
        var today=DateOnly.FromDateTime(DateTime.Today);SetRange(today,today.AddDays(89));
        _files.DisplayMemberPath=nameof(RowItem.Label);
        _preview=Button(T("Εμφανίσεις / εισαγωγή","Occurrences / import"),Preview,true);
        _export=Button(T("Εξαγωγή πρωτοτύπου","Export original"),Export);
        _edit=Button(T("Επεξεργασία σειράς ICS","Edit ICS series"),Edit);
        _remove=Button(T("Αφαίρεση πρωτοτύπου","Remove original"),Remove);
        _files.SelectionChanged+=(_,_)=>UpdateButtons();
        var close=Button(T("Κλείσιμο","Close"),Close);close.IsCancel=true;
        var page=Page(Title,T("Τα πρωτότυπα διατηρούν όλους τους κανόνες και τα ιδιωτικά μεταδεδομένα τους, χωρίς κρυπτογράφηση. Επιλέξτε διάστημα για προεπισκόπηση. Περιλαμβάνονται στο πλήρες backup με ICS και προαιρετικά στις υπενθυμίσεις (ημερομηνίες έναρξης). Δεν υπάρχει συγχρονισμός ή αυτόματη ενημέρωση.","Originals retain every rule and private metadata, unencrypted. Choose a date range to preview. Originals are included in full backup with ICS and optionally in reminders (start dates). No synchronization or automatic updates."),
            Text(T("Ημερομηνίες έναρξης (UTC για χρονισμένες ζώνες) — έως 366 ημέρες","Start dates (UTC for zoned times) — up to 366 days")),
            Row(_from,_through),Row(Button(T("Προσθήκη πρωτοτύπου","Add original"),Add),Button(T("Ανανέωση","Refresh"),()=>Guard(()=>Reload())),_preview,_edit,_export,_remove,close),_status);
        page.Children.Add(_files);Content=new Border{Padding=new Thickness(16),Child=page};Guard(()=>Reload());
    }
    private void SetRange(DateOnly a,DateOnly b){_from.Text=Civil(a);_through.Text=Civil(b);}
    private (DateOnly From,DateOnly Through) Range()
    {
        if(!CalendarTools.TryParseCivilDate(_from.Text,out var a)||!CalendarTools.TryParseCivilDate(_through.Text,out var b)||
           a.Year<2||b.Year>=9999||b<a||b.DayNumber-a.DayNumber>=AdvancedIcsImport.MaxDays)
            throw new ArgumentException(T("Επιλέξτε έως 366 έγκυρες ημέρες.","Choose up to 366 valid days."));
        return (a,b);
    }
    private void Guard(Action action)
    {
        try{action();}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException or ArgumentException)
        {_status.Text=ex.Message;}
    }
    private void UpdateButtons(){_preview.IsEnabled=_edit.IsEnabled=_export.IsEnabled=_remove.IsEnabled=Selected is not null;}
    private void Reload(string? select=null)
    {
        _files.ItemsSource=null;UpdateButtons();
        var entries=_archive.List().Select(x=>new RowItem(x)).ToArray();
        _files.ItemsSource=entries;_files.SelectedItem=entries.FirstOrDefault(e=>e.Entry.Id==select)??entries.FirstOrDefault();
        _status.Text=$"{entries.Length}/{IcsArchive.MaxFiles} · "+T("Τοπικά πρωτότυπα","Local originals");UpdateButtons();
    }
    private void Add()=>Guard(()=>{
        var (a,b)=Range();
        if(MessageBox.Show(this,T("Θα αποθηκευτεί ολόκληρο το αρχικό ICS, μαζί με σημειώσεις και άλλα ιδιωτικά μεταδεδομένα, χωρίς κρυπτογράφηση. Συνέχεια;","The entire original ICS, including notes and other private metadata, will be stored unencrypted. Continue?"),Title,MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        var picker=new OpenFileDialog{Filter="ICS (*.ics)|*.ics",CheckFileExists=true};
        if(picker.ShowDialog(this)!=true)return;
        var entry=_archive.Import(picker.FileName,a,b);Reload(entry.Id);
    });
    private void Preview()=>Guard(()=>{
        if(Selected is not { } entry)return;
        var (a,b)=Range();
        var preview=_archive.Preview(entry.Id,a,b,_includeNotes);
        var dialog=new IcsPreviewWindow(this,preview,_existing,true);
        if(dialog.ShowDialog()==true){SelectedPreview=preview;SelectedIds=dialog.SelectedIds;DialogResult=true;}
    });
    private void Edit()=>Guard(()=>{
        if(Selected is not { } entry)return;
        var (a,b)=Range();
        var original=_archive.ReadForEdit(entry.Id);
        var window=new Window{Title=T("Επεξεργασία σύνθετου ICS","Edit complex ICS"),Width=850,Height=700,MinWidth=480,MinHeight=400};
        DialogChrome.Attach(window,this);
        var editor=Input(T("Πηγαίο κείμενο ICS","ICS source text"),AdvancedIcsImport.MaxBytes,600);
        editor.Text=original;editor.AcceptsReturn=true;editor.AcceptsTab=true;editor.TextWrapping=TextWrapping.NoWrap;
        editor.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;editor.HorizontalScrollBarVisibility=ScrollBarVisibility.Auto;
        var status=Text();string? validated=null;
        var save=Button(T("Αποθήκευση αλλαγών","Save changes"),()=>{
            if(validated!=editor.Text)return;
            if(MessageBox.Show(window,T("Αντικατάσταση του επιλεγμένου πρωτοτύπου; Οι ήδη εισαχθείσες εμφανίσεις δεν ενημερώνονται. Εξαγάγετε προηγουμένως το πρωτότυπο εάν χρειάζεται.","Replace the selected original? Already imported occurrences are not updated. Export the original first if needed."),window.Title,MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            try{var updated=_archive.Replace(entry.Id,editor.Text,a,b);Reload(updated.Id);window.DialogResult=true;}
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException or ArgumentException){status.Text=ex.Message;}
        },true);save.IsEnabled=false;
        editor.TextChanged+=(_,_)=>{validated=null;save.IsEnabled=false;status.Text="";};
        var validate=Button(T("Έλεγχος και προεπισκόπηση","Validate and preview"),()=>{
            try
            {
                var preview=AdvancedIcsImport.Parse(editor.Text,a,b,_includeNotes);
                var dialog=new IcsPreviewWindow(window,preview,_existing,true);
                dialog.ShowDialog();validated=editor.Text;save.IsEnabled=true;
                status.Text=T("Έγκυρες εμφανίσεις: ","Valid occurrences: ")+preview.Events.Count;
            }
            catch(Exception ex) when(ex is IOException or InvalidDataException or ArgumentException){status.Text=ex.Message;validated=null;save.IsEnabled=false;}
        });
        var cancel=Button(T("Ακύρωση","Cancel"),()=>window.DialogResult=false);cancel.IsCancel=true;
        var layout=new DockPanel{Margin=new Thickness(16)};
        var header=new StackPanel();
        header.Children.Add(Text(T("Επεξεργασία κειμένου RFC 5545. Ο έλεγχος αφορά το επιλεγμένο διάστημα. Τα ήδη εισαχθέντα δεδομένα παραμένουν ανεξάρτητα.","RFC 5545 source editing. Validation covers the selected date range. Previously imported records remain independent.")));
        var rules=Button(T("Γραφικός επεξεργαστής κανόνα","Visual recurrence editor"),()=>{
            try
            {
                var dialog=new IcsRuleWindow(window,editor.Text,a,b);
                if(dialog.ShowDialog()==true&&dialog.Candidate is string candidate)editor.Text=candidate;
            }
            catch(Exception ex) when(ex is IOException or InvalidDataException or ArgumentException or InvalidOperationException){status.Text=ex.Message;}
        });
        var exceptions=Button(T("Εξαιρέσεις επανάληψης","Recurrence exceptions"),()=>{
            try
            {
                var dialog=new IcsExceptionWindow(window,editor.Text,a,b);
                if(dialog.ShowDialog()==true&&dialog.Candidate is string candidate)editor.Text=candidate;
            }
            catch(Exception ex) when(ex is IOException or InvalidDataException or ArgumentException or InvalidOperationException){status.Text=ex.Message;}
        });
        header.Children.Add(Row(rules,exceptions,validate,save,cancel));header.Children.Add(status);
        DockPanel.SetDock(header,Dock.Top);layout.Children.Add(header);layout.Children.Add(editor);window.Content=layout;
        window.ShowDialog();
    });
    private void Export()=>Guard(()=>{
        if(Selected is not { } entry)return;
        if(MessageBox.Show(this,T("Το πρωτότυπο περιέχει όλα τα ιδιωτικά μεταδεδομένα και δεν κρυπτογραφείται. Συνέχεια;","The original contains all private metadata and is unencrypted. Continue?"),Title,MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        var picker=new SaveFileDialog{Filter="ICS (*.ics)|*.ics",AddExtension=true,OverwritePrompt=false,FileName="calendar-"+entry.Id[..12]+".ics"};
        if(picker.ShowDialog(this)!=true)return;
        _archive.ExportOriginal(entry.Id,picker.FileName);_status.Text=T("Εξήχθη το ακριβές πρωτότυπο.","Exact original exported.");
    });
    private void Remove()=>Guard(()=>{
        if(Selected is not { } entry)return;
        if(MessageBox.Show(this,T("Αφαίρεση τοπικού πρωτοτύπου; Οι ήδη εισαχθείσες εμφανίσεις δεν διαγράφονται.","Remove local original? Already imported occurrences are not deleted."),Title,MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        _archive.Remove(entry.Id);Reload();
    });
    internal void RunSmoke(string source,DateOnly date)
    {
        if(_files.Items.Count!=0||_preview.IsEnabled||_edit.IsEnabled||_export.IsEnabled||_remove.IsEnabled)throw new Exception("Archive empty state failed.");
        SetRange(date,date);
        var (a,b)=Range();var entry=_archive.Import(source,a,b);Reload(entry.Id);
        if(_files.Items.Count!=1||Selected!=entry||!_preview.IsEnabled||!_edit.IsEnabled||!_export.IsEnabled||!_remove.IsEnabled)throw new Exception("Archive selection failed.");
        // The archive window is not shown in this headless smoke path. Use its already shown shell owner.
        var ruleWindow=new IcsRuleWindow(Owner,_archive.ReadForEdit(entry.Id),a,b);
        try{ruleWindow.RunSmoke();}finally{ruleWindow.Close();}
        var synthetic="BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//Synthetic//EN\r\nBEGIN:VEVENT\r\nUID:exception\r\nDTSTAMP:20260101T000000Z\r\nDTSTART:20260325T090000Z\r\nRRULE:FREQ=DAILY;COUNT=2\r\nSUMMARY:Master\r\nEND:VEVENT\r\nBEGIN:VEVENT\r\nUID:exception\r\nDTSTAMP:20260101T000000Z\r\nRECURRENCE-ID:20260326T090000Z\r\nDTSTART:20260326T100000Z\r\nSUMMARY:Moved\r\nEND:VEVENT\r\nEND:VCALENDAR\r\n";
        var exceptionWindow=new IcsExceptionWindow(Owner,synthetic,new(2026,3,25),new(2026,3,26));
        try{exceptionWindow.RunSmoke();}finally{exceptionWindow.Close();}
        var createSource="BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//Synthetic//EN\r\nBEGIN:VEVENT\r\nUID:create\r\nDTSTAMP:20260101T000000Z\r\nDTSTART:20260325T090000Z\r\nRRULE:FREQ=DAILY;COUNT=2\r\nSUMMARY:Master\r\nEND:VEVENT\r\nEND:VCALENDAR\r\n";
        var createWindow=new IcsExceptionCreateWindow(Owner,createSource,new(2026,3,25),new(2026,3,26));
        try{createWindow.RunSmoke();}finally{createWindow.Close();}
        var preview=_archive.Preview(entry.Id,a,b);
        if(preview.Events.Count!=3)throw new Exception("Archived advanced ICS preview failed.");
        var output=source+".archive-copy";
        try{_archive.ExportOriginal(entry.Id,output);if(!File.ReadAllBytes(source).SequenceEqual(File.ReadAllBytes(output)))throw new Exception("Archive original changed.");}
        finally{File.Delete(output);}
        _archive.Remove(entry.Id);Reload();
        if(_files.Items.Count!=0||_preview.IsEnabled)throw new Exception("Archive removal failed.");
    }
}
