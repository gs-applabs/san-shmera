using System.IO;
using System.Windows;
using System.Windows.Controls;
using Chronikologio.Core;
using Microsoft.Win32;
using static Chronikologio.Wpf.WorkspaceUi;

namespace Chronikologio.Wpf;

internal sealed class PersonalWorkspace : UserControl
{
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    private readonly PersonalCalendar _store;
    private readonly string? _legacyPath;
    private PersonalCalendarSnapshot? _snapshot;
    private readonly TextBox _title=Input(T("Τίτλος","Title"),160,280),_date=Input(T("Ημερομηνία","Date"),10,150),_notes=Input(T("Σημειώσεις","Notes"),1000,280);
    private readonly ComboBox _kind=Combo(T("Είδος","Kind"),new[]{T("Γενέθλια","Birthday"),T("Ονομαστική εορτή","Name day"),T("Επέτειος","Anniversary"),T("Υπενθύμιση","Reminder"),T("Άλλο","Other")});
    private readonly CheckBox _yearly=Check(T("Ετήσια επανάληψη","Annual recurrence")),_week=Check(T("Επόμενες 7 ημέρες","Next 7 days")),_upcoming=Check(T("Μόνο επόμενες καταχωρίσεις","Upcoming only"));
    private readonly ListBox _list=List(T("Προσωπικές εγγραφές","Personal entries"));
    private readonly TextBlock _status=Text(),_due=Text();
    private readonly CheckBox _simpleYearly=Check(T("Απλές ετήσιες επαναλήψεις ICS","Simple yearly ICS recurrence"));
    private Guid? _editing;
    private sealed record Display(PersonalEvent Event,DateOnly Date){public string Label=>Civil(Date)+" · "+Event.Title;}
    public PersonalWorkspace(string path,string? legacyPath=null)
    {
        _store=new PersonalCalendar(path);_legacyPath=legacyPath;_date.Text=Civil(DateOnly.FromDateTime(DateTime.Today));
        _notes.AcceptsReturn=true;_notes.TextWrapping=TextWrapping.Wrap;_notes.MinHeight=90;
        _list.DisplayMemberPath="Label";_list.SelectionChanged+=(_,_)=>Edit();_week.Checked+=(_,_)=>Refresh();_week.Unchecked+=(_,_)=>Refresh();
        _upcoming.IsChecked=true;
        _upcoming.Checked+=(_,_)=>{_week.IsEnabled=true;Refresh();};
        _upcoming.Unchecked+=(_,_)=>{_week.IsChecked=false;_week.IsEnabled=false;Refresh();};
        var page=Page(T("Προσωπικό ημερολόγιο","Personal calendar"),T("Δοκιμαστικός τοπικός φάκελος WPF, χωριστός από το παραγωγικό ημερολόγιο. Χωρίς cloud, κρυπτογράφηση ή δημόσια ροή.","Separate local WPF preview folder. No cloud, encryption or public feed."),
            Row(Button(T("Επαναφόρτωση","Reload"),Reload),_upcoming,_week),_due,_status);
        var editor=new StackPanel();
        foreach(var e in new UIElement[]{Text(T("Τίτλος","Title")),_title,Text(T("Ημερομηνία","Date")),_date,_kind,_yearly,Text(T("Σημειώσεις","Notes")),_notes,
            Row(Button(T("Αποθήκευση","Save"),Save,true),Button(T("Νέα","New"),Clear),Button(T("Διαγραφή","Delete"),Delete)),Row(Button("Backup JSON",Backup),Button(T("Συγχώνευση JSON","Merge JSON"),Merge)),_simpleYearly,Row(Button(T("Εξαγωγή ICS","Export ICS"),Export),Button(T("Εισαγωγή ICS","Import ICS"),Import))})editor.Children.Add(e);
        if(_legacyPath is not null&&File.Exists(_legacyPath))editor.Children.Add(Button(T("Εισαγωγή παλαιού ημερολογίου","Import previous calendar"),ImportLegacy));
        page.Children.Add(Split(_list,Card(Scroll(editor))));Content=page;Reload();
    }
    private void Guard(Action action)
    {
        try{action();}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException or ArgumentException){_status.Text=ex.Message;}
    }
    private void Reload(){_snapshot=null;_list.ItemsSource=null;_due.Text="";Guard(()=>{_snapshot=_store.Load();Clear();Refresh();_status.Text=T("Τοπικά δεδομένα φορτώθηκαν.","Local data loaded.") ;});}
    private void Refresh()
    {
        if(_snapshot is null)return;var today=DateOnly.FromDateTime(DateTime.Today);
        var due=PersonalCalendar.DueWithin(_snapshot.Events,today,6);
        _due.Text=$"{T("Σήμερα","Today")}: {due.Count(x=>x.Date==today)} · {T("7 ημέρες","7 days")}: {due.Count}";
        _list.ItemsSource=_upcoming.IsChecked==true?(_week.IsChecked==true?due:PersonalCalendar.Upcoming(_snapshot.Events,today)).Select(x=>new Display(x.Event,x.Date)).ToArray():_snapshot.Events.OrderBy(x=>x.Date).Select(x=>new Display(x,x.Date)).ToArray();
    }
    private void Edit()
    {
        if(_list.SelectedItem is not Display d){_editing=null;return;}var e=d.Event;
        _editing=e.Id;_title.Text=e.Title;_date.Text=Civil(e.Date);_notes.Text=e.Notes;_yearly.IsChecked=e.Yearly;_kind.SelectedIndex=(int)e.Kind;
    }
    private void Clear(){_list.SelectedIndex=-1;_editing=null;_title.Text=_notes.Text="";_date.Text=Civil(DateOnly.FromDateTime(DateTime.Today));_kind.SelectedIndex=4;_yearly.IsChecked=false;}
    private void Save()=>Guard(()=>{
        if(_snapshot is null)throw new InvalidOperationException(T("Επαναφορτώστε πρώτα.","Reload first."));
        if(!CalendarTools.TryParseCivilDate(_date.Text,out var d))throw new ArgumentException(T("Μη έγκυρη ημερομηνία.","Invalid date."));
        var e=new PersonalEvent(_editing??Guid.NewGuid(),d,_title.Text.Trim(),(PersonalEventKind)Math.Max(0,_kind.SelectedIndex),_yearly.IsChecked==true,_notes.Text);
        _snapshot=_store.Save(_snapshot.Revision,_snapshot.Events.Where(x=>x.Id!=e.Id).Append(e));Clear();Refresh();_status.Text=T("Αποθηκεύτηκε.","Saved.");
    });
    private void Delete()=>Guard(()=>{
        if(_snapshot is null||_editing is not Guid id)return;
        if(MessageBox.Show(T("Διαγραφή επιλεγμένης εγγραφής;","Delete selected entry?"),T("Χρονικολόγιο","Chronikologio"),MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
        _snapshot=_store.Save(_snapshot.Revision,_snapshot.Events.Where(x=>x.Id!=id));Clear();Refresh();_status.Text=T("Διαγράφηκε.","Deleted.");
    });
    private string? Pick(bool save,string filter)
    {
        FileDialog d=save?new SaveFileDialog{OverwritePrompt=false,AddExtension=true}:new OpenFileDialog{CheckFileExists=true};
        d.Filter=filter;return d.ShowDialog(Window.GetWindow(this))==true?d.FileName:null;
    }
    private void Backup()=>Guard(()=>{if(_snapshot is null)return;if(MessageBox.Show(T("Το backup περιέχει σημειώσεις χωρίς κρυπτογράφηση. Συνέχεια;","The backup includes unencrypted notes. Continue?"),"Backup",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;if(Pick(true,"JSON (*.json)|*.json") is string p){_store.WriteBackup(p);_status.Text=T("Backup αποθηκεύτηκε.","Backup saved."); }});
    private void Export()=>Guard(()=>{if(_snapshot is null)return;if(Pick(true,"ICS (*.ics)|*.ics") is string p){_store.WriteUpcomingIcs(p,DateOnly.FromDateTime(DateTime.Today),DateTime.UtcNow);_status.Text=T("ICS χωρίς σημειώσεις αποθηκεύτηκε.","ICS saved without notes."); }});
    private void Apply(PersonalCalendar.ImportResult r){_snapshot=r.Snapshot;Clear();Refresh();_status.Text=$"{T("Προστέθηκαν","Added")} {r.Added} · {T("ίδια","Identical")} {r.Identical} · {T("συγκρούσεις","Conflicts")} {r.Conflicts}";}
    private void Merge()=>Guard(()=>{if(_snapshot is null)return;if(Pick(false,"JSON (*.json)|*.json") is string p&&MessageBox.Show(T("Συγχώνευση χωρίς αντικατάσταση;","Merge without overwriting?"),"JSON",MessageBoxButton.YesNo)==MessageBoxResult.Yes)Apply(_store.MergeBackup(p,_snapshot.Revision));});
    private void Import()=>Guard(()=>{if(_snapshot is null)return;if(Pick(false,"ICS (*.ics)|*.ics") is not string p)return;var preview=PersonalIcsImport.Read(p,_simpleYearly.IsChecked==true);var dialog=new IcsPreviewWindow(Window.GetWindow(this),preview);if(dialog.ShowDialog()==true)Apply(_store.MergeIcs(preview,_snapshot.Revision));});
    private void ImportLegacy()=>Guard(()=>{
        if(_snapshot is null||_legacyPath is null||!File.Exists(_legacyPath))return;
        if(MessageBox.Show(Window.GetWindow(this),T("Αντιγραφή προσωπικών εγγραφών από την προηγούμενη εφαρμογή; Οι υπάρχουσες εγγραφές WPF και το αρχικό αρχείο διατηρούνται.","Copy private records from the previous application? Existing WPF records and the original file are preserved."),T("Μεταφορά ημερολογίου","Calendar migration"),MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
        Apply(_store.MergeBackup(_legacyPath,_snapshot.Revision));
    });
    internal bool IsEnglishUi=>_kind.Items[0]?.ToString()=="Birthday" && _due.Text.StartsWith("Today:");
    internal void RunSmoke()
    {
        _upcoming.IsChecked=false;
        _title.Text="WPF smoke fixture";_date.Text="25/03/2026";Save();
        if(_snapshot?.Events.Count!=1)throw new Exception("Personal save failed: "+_status.Text);
        _list.SelectedIndex=0;_title.Text="WPF edited fixture";Save();
        if(_snapshot?.Events.Single().Title!="WPF edited fixture")throw new Exception("Personal edit failed.");
        Reload();if(_snapshot?.Events.Count!=1)throw new Exception("Personal reload failed.");
        var testDir=Path.Combine(Path.GetTempPath(),"chron-wpf-export-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(testDir);
        try
        {
            var legacyFile=Path.Combine(testDir,"legacy.json");var legacyStore=new PersonalCalendar(legacyFile);
            var fixture=new PersonalEvent(Guid.NewGuid(),DateOnly.FromDateTime(DateTime.Today),"Legacy fixture",PersonalEventKind.Other,false);
            legacyStore.Save("",new[]{fixture});var before=File.ReadAllBytes(legacyFile);
            var imported=_store.MergeBackup(legacyFile,_snapshot.Revision);if(imported.Added!=1||imported.Snapshot.Events.Count!=2||!before.SequenceEqual(File.ReadAllBytes(legacyFile)))throw new Exception("Legacy personal migration failed.");
            _snapshot=imported.Snapshot;var repeated=_store.MergeBackup(legacyFile,_snapshot.Revision);if(repeated.Added!=0||repeated.Identical!=1)throw new Exception("Repeated migration duplicated data.");
            _snapshot=_store.Save(_snapshot.Revision,_snapshot.Events.Where(e=>e.Id!=fixture.Id));
            var backup=Path.Combine(testDir,"backup.json");_store.WriteBackup(backup);
            var merged=_store.MergeBackup(backup,_snapshot.Revision);
            if(merged.Identical!=1||merged.Added!=0)throw new Exception("Backup merge failed.");
            var ics=Path.Combine(testDir,"test.ics");_store.WriteUpcomingIcs(ics,new DateOnly(2026,1,1),DateTime.UtcNow);
            var preview=PersonalIcsImport.Read(ics);
            if(preview.Events.Count!=1||preview.Events[0].Title!="WPF edited fixture")throw new Exception("ICS roundtrip failed.");
            var dialog=new IcsPreviewWindow(Window.GetWindow(this),preview);try{if(!dialog.CanImport)throw new Exception("ICS preview disabled valid entries.");}finally{dialog.Close();}
            var empty=new IcsPreviewWindow(Window.GetWindow(this),new PersonalIcsImport.Preview(Array.Empty<PersonalEvent>(),1));try{if(empty.CanImport)throw new Exception("Empty ICS preview enabled import.");}finally{empty.Close();}
        }
        finally{Directory.Delete(testDir,true);}
    }
}
