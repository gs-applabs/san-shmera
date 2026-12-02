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
    private readonly Chronikologio.Ics.IcsArchive _archive;
    private readonly string? _legacyPath;
    private PersonalCalendarSnapshot? _snapshot;
    private readonly TextBox _title=Input(T("Τίτλος","Title"),160,280),_date=Input(T("Ημερομηνία","Date"),10,150),_notes=Input(T("Σημειώσεις","Notes"),1000,280);
    private readonly TextBox _endDate=Input(T("Τελική ημερομηνία","End date"),10,150),_startTime=Input(T("Ώρα έναρξης","Start time"),8,100),_endTime=Input(T("Ώρα λήξης","End time"),8,100);
    private readonly CheckBox _utc=Check(T("Ώρες UTC","UTC times"));
    private readonly TextBox _rule=Input(T("Κανόνας RRULE","RRULE recurrence"),200,280);
    private readonly TextBox _excluded=Input("EXDATE",PersonalRecurrence.MaxDateSet*9,280),_additional=Input("RDATE",PersonalRecurrence.MaxDateSet*9,280);
    private readonly ComboBox _kind=Combo(T("Είδος","Kind"),new[]{T("Γενέθλια","Birthday"),T("Ονομαστική εορτή","Name day"),T("Επέτειος","Anniversary"),T("Υπενθύμιση","Reminder"),T("Άλλο","Other")});
    private readonly CheckBox _yearly=Check(T("Ετήσια επανάληψη","Annual recurrence")),_week=Check(T("Επόμενες 7 ημέρες","Next 7 days")),_upcoming=Check(T("Μόνο επόμενες καταχωρίσεις","Upcoming only"));
    private readonly ListBox _list=List(T("Προσωπικές εγγραφές","Personal entries"));
    private readonly TextBlock _status=Text(),_due=Text();
    private readonly CheckBox _simpleYearly=Check(T("Εισαγωγή υποστηριζόμενων επαναλήψεων ICS","Import supported ICS recurrences"));
    private readonly CheckBox _knownZones=Check(T("Μετατροπή γνωστών TZID / σταθερών VTIMEZONE σε UTC","Convert known TZID / fixed VTIMEZONE to UTC"));
    private readonly CheckBox _icsNotes=Check(T("Σημειώσεις σε εισαγωγή / πλήρη εξαγωγή ICS","Notes in ICS import / full export"));
    private Guid? _editing;
    internal sealed record EditorState(Guid? Id,string Title,string Date,string Notes,int Kind,bool Yearly,string EndDate="",string StartTime="",string EndTime="",bool Utc=false,string Rule="",string Excluded="",string Additional="");
    internal sealed record Draft(EditorState Current,EditorState Baseline,string Revision);
    private EditorState? _baseline;
    private string? _draftRevision;
    private bool _changingSelection;
    private readonly Func<bool>? _confirmDiscard;
    private EditorState Current()=>new(_editing,_title.Text,_date.Text,_notes.Text,_kind.SelectedIndex,_yearly.IsChecked==true,_endDate.Text,_startTime.Text,_endTime.Text,_utc.IsChecked==true,_rule.Text,_excluded.Text,_additional.Text);
    internal bool IsDirty=>_baseline is not null&&Current()!=_baseline;
    internal Draft? CaptureDraft()=>IsDirty&&_baseline is not null&&_snapshot is not null?new(Current(),_baseline,_draftRevision??_snapshot.Revision):null;
    private void SetEditor(EditorState state)
    {
        _editing=state.Id;_title.Text=state.Title;_date.Text=state.Date;_notes.Text=state.Notes;_kind.SelectedIndex=state.Kind;_yearly.IsChecked=state.Yearly;_endDate.Text=state.EndDate;_startTime.Text=state.StartTime;_endTime.Text=state.EndTime;_utc.IsChecked=state.Utc;_rule.Text=state.Rule;_excluded.Text=state.Excluded;_additional.Text=state.Additional;
    }
    internal void RestoreDraft(Draft draft)
    {
        SetEditor(draft.Current);_baseline=draft.Baseline;_draftRevision=draft.Revision;SyncSelection();
        _status.Text=T("Το μη αποθηκευμένο προσχέδιο επανήλθε.","Unsaved draft restored.");
    }
    private bool ConfirmDiscard()=>!IsDirty||(_confirmDiscard?.Invoke()??(MessageBox.Show(Window.GetWindow(this),T("Απόρριψη μη αποθηκευμένων αλλαγών;","Discard unsaved changes?"),T("Προσωπικό ημερολόγιο","Personal calendar"),MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes));
    private void SyncSelection()
    {
        _changingSelection=true;
        try{_list.SelectedItem=_list.Items.Cast<Display>().FirstOrDefault(d=>d.Event.Id==_editing);}
        finally{_changingSelection=false;}
    }
    private sealed record Display(PersonalEvent Event,DateOnly Date,DateOnly? SeriesStart=null){public string Label=>Civil(Date)+" · "+Event.Title+SpanLabel(Event,SeriesStart)+(Event.Recurrence is { } rule?" · "+rule.RuleText+(rule.HasDateSets?" · EXDATE/RDATE":""):"");}
    private static string Clock(TimeOnly? t)=>t?.ToString("HH:mm:ss",System.Globalization.CultureInfo.InvariantCulture)??"";
    internal static string SpanLabel(PersonalEvent e,DateOnly? occurrenceStart=null)
    {
        if(e.Span is not { } span)return "";
        var start=occurrenceStart??e.Date;
        var end=start.AddDays(span.EndDate.DayNumber-e.Date.DayNumber);
        return span.StartTime.HasValue?
            $" · {Civil(start)} {Clock(span.StartTime)} → {Civil(end)} {Clock(span.EndTime)} · "+(span.Utc?"UTC":T("Χωρίς ζώνη","Floating")):
            $" · {Civil(start)} – {Civil(end)}";
    }
    public PersonalWorkspace(string path,string? legacyPath=null,Func<bool>? confirmDiscard=null)
    {
        _store=new PersonalCalendar(path,true);_archive=new Chronikologio.Ics.IcsArchive(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!,"ics-series-archive"));_legacyPath=legacyPath;_confirmDiscard=confirmDiscard;_date.Text=Civil(DateOnly.FromDateTime(DateTime.Today));
        _notes.AcceptsReturn=true;_notes.TextWrapping=TextWrapping.Wrap;_notes.MinHeight=90;
        _list.DisplayMemberPath="Label";_list.SelectionChanged+=(_,_)=>Edit();_week.Checked+=(_,_)=>Refresh();_week.Unchecked+=(_,_)=>Refresh();
        _upcoming.IsChecked=true;
        _upcoming.Checked+=(_,_)=>{_week.IsEnabled=true;Refresh();};
        _upcoming.Unchecked+=(_,_)=>{_week.IsChecked=false;_week.IsEnabled=false;Refresh();};
        var page=Page(T("Προσωπικό ημερολόγιο","Personal calendar"),T("Δοκιμαστικός τοπικός φάκελος WPF, χωριστός από το παραγωγικό ημερολόγιο. Χωρίς cloud, κρυπτογράφηση ή δημόσια ροή.","Separate local WPF preview folder. No cloud, encryption or public feed."),
            Row(Button(T("Επαναφόρτωση","Reload"),Reload),_upcoming,_week),_due,_status);
        var editor=new StackPanel();
        foreach(var e in new UIElement[]{Text(T("Τίτλος","Title")),_title,Text(T("Ημερομηνία","Date")),_date,Text(T("Προαιρετική λήξη (συμπεριλαμβάνεται για ολοήμερα)","Optional end (inclusive for all-day)")),_endDate,
            Text(T("Ώρες έναρξης/λήξης HH:mm ή HH:mm:ss (και οι δύο)","Start/end HH:mm or HH:mm:ss (both)")),Row(_startTime,_endTime,_utc),
            Text(T("Οι υπενθυμίσεις αφορούν την καταγεγραμμένη ημερομηνία, όχι την ακριβή ώρα. Οι ωριαίες επαναλήψεις UTC/χωρίς ζώνη δέχονται χρονικό UNTIL και EXDATE/RDATE στην ίδια ώρα έναρξης.","Reminders use recorded dates, not exact times. UTC/floating timed recurrence accepts date-time UNTIL and EXDATE/RDATE at the original start time.")),_kind,_yearly,Text(T("Προαιρετικό RRULE αντί ετήσιας επανάληψης","Optional RRULE instead of annual recurrence")),_rule,Text(T("π.χ. FREQ=MONTHLY;BYDAY=1MO;COUNT=10 (η έναρξη πρέπει να συμφωνεί)","e.g. FREQ=MONTHLY;BYDAY=1MO;COUNT=10 (start must match)")),Text(T("Εξαιρέσεις EXDATE / πρόσθετες RDATE (YYYYMMDD, ίδια ώρα έναρξης για ωριαία)","EXDATE exclusions / RDATE additions (YYYYMMDD, original start time for timed events)")),_excluded,_additional,Text(T("Σημειώσεις","Notes")),_notes,
            Row(Button(T("Αποθήκευση","Save"),Save,true),Button(T("Νέα","New"),()=>{if(ConfirmDiscard())Clear();}),Button(T("Διαγραφή","Delete"),Delete)),Row(Button("Backup JSON",Backup),Button(T("Συγχώνευση JSON","Merge JSON"),Merge)),Row(Button(T("Πλήρες backup με ICS","Full backup with ICS"),BackupCombined),Button(T("Συγχώνευση πλήρους backup","Merge full backup"),MergeCombined)),_simpleYearly,_icsNotes,_knownZones,Row(Button(T("Εξαγωγή επόμενων ICS","Export upcoming ICS"),Export),Button(T("Εξαγωγή όλων ICS","Export all ICS"),ExportFull),Button(T("Εισαγωγή ICS","Import ICS"),Import)),Row(Button(T("Σύνθετο ICS — συγκεκριμένες εμφανίσεις","Advanced ICS — concrete occurrences"),ImportAdvanced)),Row(Button(T("Αρχειοθήκη σύνθετων σειρών ICS","Archived complex ICS series"),OpenArchive))})editor.Children.Add(e);
        if(_legacyPath is not null&&File.Exists(_legacyPath))editor.Children.Add(Button(T("Εισαγωγή παλαιού ημερολογίου","Import previous calendar"),ImportLegacy));
        page.Children.Add(Split(_list,Card(Scroll(editor))));Content=page;Reload();
    }
    private void Guard(Action action)
    {
        try{action();}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException or ArgumentException){_status.Text=ex.Message;}
    }
    private void Reload()
    {
        if(!ConfirmDiscard())return;
        Guard(()=>{var loaded=_store.Load();_snapshot=loaded;Clear();Refresh();_status.Text=T("Τοπικά δεδομένα φορτώθηκαν.","Local data loaded.");});
    }
    private void Refresh()
    {
        if(_snapshot is null)return;var today=DateOnly.FromDateTime(DateTime.Today);
        var due=PersonalCalendar.DueWithin(_snapshot.Events,today,6);
        _due.Text=$"{T("Σήμερα","Today")}: {due.Count(x=>x.Date==today)} · {T("7 ημέρες","7 days")}: {due.Count}";
        _changingSelection=true;
        try{_list.ItemsSource=_upcoming.IsChecked==true?(_week.IsChecked==true?due:PersonalCalendar.Upcoming(_snapshot.Events,today)).Select(x=>new Display(x.Event,x.Date,x.SeriesStart)).ToArray():_snapshot.Events.OrderBy(x=>x.Date).Select(x=>new Display(x,x.Date)).ToArray();}
        finally{_changingSelection=false;}SyncSelection();
    }
    private void Edit()
    {
        if(_changingSelection||_list.SelectedItem is not Display d||d.Event.Id==_editing)return;
        if(!ConfirmDiscard()){SyncSelection();return;}var e=d.Event;
        SetEditor(new(e.Id,e.Title,Civil(e.Date),e.Notes,(int)e.Kind,e.Yearly,e.Span is { } span?Civil(span.EndDate):"",Clock(e.Span?.StartTime),Clock(e.Span?.EndTime),e.Span?.Utc==true,e.Recurrence?.RuleText??"",e.Recurrence?.ExcludedDates??"",e.Recurrence?.AdditionalDates??""));_baseline=Current();_draftRevision=null;
    }
    private void Clear()
    {
        SetEditor(new(null,"",Civil(DateOnly.FromDateTime(DateTime.Today)),"",4,false));
        _baseline=Current();_draftRevision=null;SyncSelection();
    }
    private string ExpectedRevision()=>_draftRevision??_snapshot!.Revision;
    private void Save()=>Guard(()=>{
        if(_snapshot is null)throw new InvalidOperationException(T("Επαναφορτώστε πρώτα.","Reload first."));
        if(!CalendarTools.TryParseCivilDate(_date.Text,out var d))throw new ArgumentException(T("Μη έγκυρη ημερομηνία.","Invalid date."));
        var last=d;
        if(!string.IsNullOrWhiteSpace(_endDate.Text)&&!CalendarTools.TryParseCivilDate(_endDate.Text,out last))
            throw new ArgumentException(T("Μη έγκυρη λήξη.","Invalid end date."));
        PersonalEventSpan? span=null;
        if(!string.IsNullOrWhiteSpace(_startTime.Text)||!string.IsNullOrWhiteSpace(_endTime.Text))
        {
            var formats=new[]{"HH:mm","HH:mm:ss"};
            if(!TimeOnly.TryParseExact(_startTime.Text.Trim(),formats,System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out var start)||
               !TimeOnly.TryParseExact(_endTime.Text.Trim(),formats,System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out var end))
                throw new ArgumentException(T("Συμπληρώστε και τις δύο έγκυρες ώρες.","Enter both valid times."));
            span=new(last,start,end,_utc.IsChecked==true);
        }
        else if(last!=d)span=new(last);
        if(_utc.IsChecked==true&&span?.StartTime is null)throw new ArgumentException(T("Η επιλογή UTC απαιτεί ώρες.","UTC requires times."));
        PersonalRecurrence? recurrence=null;
        if(!string.IsNullOrWhiteSpace(_rule.Text)&&(!PersonalRecurrence.TryParse(_rule.Text.Trim(),d,out recurrence,span)||_yearly.IsChecked==true))
            throw new ArgumentException(T("Μη υποστηριζόμενος κανόνας ή ασύμβατη επανάληψη.","Unsupported rule or incompatible recurrence."));
        if(!PersonalRecurrence.TryDateSet(_excluded.Text.Trim(),out var excluded)||!PersonalRecurrence.TryDateSet(_additional.Text.Trim(),out var added)||
            recurrence is null&&(excluded.Length>0||added.Length>0))throw new ArgumentException(T("Μη έγκυρες ημερομηνίες ή απουσία RRULE.","Invalid dates or missing RRULE."));
        if(recurrence is not null)recurrence=recurrence with {ExcludedDates=excluded,AdditionalDates=added};
        bool yearly=_yearly.IsChecked==true;
        if(span is null&&recurrence is {Frequency:PersonalFrequency.Yearly,Interval:1,Count:null,Until:null,HasDateSets:false,HasSelectors:false}&&!(d.Month==2&&d.Day==29)){yearly=true;recurrence=null;}
        var e=new PersonalEvent(_editing??Guid.NewGuid(),d,_title.Text.Trim(),(PersonalEventKind)Math.Max(0,_kind.SelectedIndex),yearly,_notes.Text){Span=span,Recurrence=recurrence};
        _snapshot=_store.Save(ExpectedRevision(),_snapshot.Events.Where(x=>x.Id!=e.Id).Append(e));Clear();Refresh();_status.Text=T("Αποθηκεύτηκε.","Saved.");
    });
    private void Delete()=>Guard(()=>{
        if(_snapshot is null||_editing is not Guid id||!ConfirmDiscard())return;
        if(MessageBox.Show(T("Διαγραφή επιλεγμένης εγγραφής;","Delete selected entry?"),T("Χρονικολόγιο","Chronikologio"),MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        _snapshot=_store.Save(ExpectedRevision(),_snapshot.Events.Where(x=>x.Id!=id));Clear();Refresh();_status.Text=T("Διαγράφηκε.","Deleted.");
    });
    private string? Pick(bool save,string filter)
    {
        FileDialog d=save?new SaveFileDialog{OverwritePrompt=false,AddExtension=true}:new OpenFileDialog{CheckFileExists=true};
        d.Filter=filter;return d.ShowDialog(Window.GetWindow(this))==true?d.FileName:null;
    }
    private void Backup()=>Guard(()=>{if(_snapshot is null)return;if(MessageBox.Show(T("Το backup περιέχει σημειώσεις χωρίς κρυπτογράφηση. Συνέχεια;","The backup includes unencrypted notes. Continue?"),"Backup",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;if(Pick(true,"JSON (*.json)|*.json") is string p){_store.WriteBackup(p);_status.Text=T("Backup αποθηκεύτηκε.","Backup saved."); }});
    private void Export()=>Guard(()=>{if(_snapshot is null)return;if(Pick(true,"ICS (*.ics)|*.ics") is string p){_store.WriteUpcomingIcs(p,DateOnly.FromDateTime(DateTime.Today),DateTime.UtcNow);_status.Text=T("ICS χωρίς σημειώσεις αποθηκεύτηκε.","ICS saved without notes."); }});
    private void ExportFull()=>Guard(()=>{
        if(_snapshot is null)return;
        var notes=_icsNotes.IsChecked==true;
        if(notes&&MessageBox.Show(Window.GetWindow(this),T("Το ICS θα περιέχει ιδιωτικές σημειώσεις χωρίς κρυπτογράφηση. Συνέχεια;","The ICS will contain unencrypted private notes. Continue?"),"ICS",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        if(Pick(true,"ICS (*.ics)|*.ics") is string p)
        {
            _store.WriteFullIcs(p,DateTime.UtcNow,notes);
            _status.Text=notes?T("Πλήρες ICS με σημειώσεις αποθηκεύτηκε.","Full ICS with notes saved."):T("Πλήρες ICS χωρίς σημειώσεις αποθηκεύτηκε.","Full ICS without notes saved.");
        }
    });
    private void Apply(PersonalCalendar.ImportResult r){_snapshot=r.Snapshot;Clear();Refresh();_status.Text=$"{T("Προστέθηκαν","Added")} {r.Added} · {T("ίδια","Identical")} {r.Identical} · {T("συγκρούσεις","Conflicts")} {r.Conflicts}";}
    private void Merge()=>Guard(()=>{if(_snapshot is null||!ConfirmDiscard())return;if(Pick(false,"JSON (*.json)|*.json") is string p&&MessageBox.Show(T("Συγχώνευση χωρίς αντικατάσταση;","Merge without overwriting?"),"JSON",MessageBoxButton.YesNo)==MessageBoxResult.Yes)Apply(_store.MergeBackup(p,_snapshot.Revision));});
    private void Import()=>Guard(()=>{if(_snapshot is null||!ConfirmDiscard())return;if(Pick(false,"ICS (*.ics)|*.ics") is not string p)return;var preview=PersonalIcsImport.Read(p,_simpleYearly.IsChecked==true,_icsNotes.IsChecked==true,true,_knownZones.IsChecked==true);var dialog=new IcsPreviewWindow(Window.GetWindow(this),preview,_snapshot);if(dialog.ShowDialog()==true)Apply(_store.MergeIcs(preview,_snapshot.Revision,dialog.SelectedIds));});
    private void BackupCombined()=>Guard(()=>{
        if(_snapshot is null)return;
        if(MessageBox.Show(Window.GetWindow(this),T("Το πλήρες backup περιέχει σημειώσεις και όλα τα ιδιωτικά μεταδεδομένα των πρωτοτύπων ICS χωρίς κρυπτογράφηση. Συνέχεια;","Full backup contains notes and all private original ICS metadata without encryption. Continue?"),"Backup",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        if(Pick(true,"Chronikologio backup (*.json)|*.json") is string path)
        {_archive.WriteCombinedBackup(_store,path);_status.Text=T("Πλήρες backup αποθηκεύτηκε.","Full backup saved.");}
    });
    private void MergeCombined()=>Guard(()=>{
        if(_snapshot is null||!ConfirmDiscard())return;
        var pending=_archive.HasPendingCombinedBackup;
        string? path=pending?null:Pick(false,"Chronikologio backup (*.json)|*.json");
        if(!pending&&path is null)return;
        var message=pending?T("Βρέθηκε ημιτελής εισαγωγή πλήρους backup. Συνέχιση χωρίς αντικατάσταση τρεχουσών εγγραφών;","An interrupted full backup import was found. Resume without overwriting current entries?"):
            T("Συγχώνευση τοπικών εγγραφών και πρωτοτύπων χωρίς αντικατάσταση;","Merge local entries and original ICS without overwriting?");
        if(MessageBox.Show(Window.GetWindow(this),message,"Backup",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        var result=pending?_archive.ResumeCombinedBackup(_store,_snapshot.Revision):_archive.MergeCombinedBackup(_store,path!,_snapshot.Revision);
        Apply(result.Calendar);_status.Text+=" · "+T("Νέα πρωτότυπα: ","New originals: ")+result.OriginalsAdded+" · "+T("Ίδια πρωτότυπα: ","Identical originals: ")+result.OriginalsIdentical;
    });
    private void OpenArchive()=>Guard(()=>{
        if(_snapshot is null||!ConfirmDiscard())return;
        var dialog=new IcsArchiveWindow(Window.GetWindow(this),_archive,_snapshot,_icsNotes.IsChecked==true);
        if(dialog.ShowDialog()==true&&dialog.SelectedPreview is { } preview)
            Apply(_store.MergeIcs(preview,_snapshot.Revision,dialog.SelectedIds));
    });
    private void ImportAdvanced()=>Guard(()=>{
        if(_snapshot is null||!ConfirmDiscard())return;
        var owner=Window.GetWindow(this);
        var from=Input(T("Από ημερομηνία","From date"),10,150);
        var through=Input(T("Έως ημερομηνία","Through date"),10,150);
        var today=DateOnly.FromDateTime(DateTime.Today);
        from.Text=Civil(today);through.Text=Civil(today.AddDays(89));
        var window=new Window{Title=T("Σύνθετη εισαγωγή ICS","Advanced ICS import"),Width=620,Height=350,MinWidth=420,MinHeight=300};
        DialogChrome.Attach(window,owner);
        var status=Text();DateOnly a=default,b=default;
        var proceed=Button(T("Επιλογή αρχείου","Choose file"),()=>{
            if(!CalendarTools.TryParseCivilDate(from.Text,out a)||!CalendarTools.TryParseCivilDate(through.Text,out b)||
                a.Year<2||b.Year>=9999||b<a||b.DayNumber-a.DayNumber>=Chronikologio.Ics.AdvancedIcsImport.MaxDays)
            {status.Text=T("Επιλέξτε έως 366 ημέρες.","Choose up to 366 days.");return;}
            window.DialogResult=true;
        },true);
        var cancel=Button(T("Ακύρωση","Cancel"),()=>window.DialogResult=false);cancel.IsCancel=true;
        var page=Page(window.Title,T("Μόνο συγκεκριμένες εμφανίσεις, όχι επαναλαμβανόμενη σειρά. Το αρχικό αρχείο παραμένει ανέπαφο. Δεν συγχρονίζονται μελλοντικές αλλαγές. Γνωστές IANA και υποστηριζόμενα VTIMEZONE μετατρέπονται σε UTC. THISANDFUTURE ελέγχει τις μεταβολές χρονικής απόκλισης. Προσαρμοσμένοι κανόνες μόνο σταθερής απόκλισης ή δύο ετήσιων μεταβάσεων· άλλες περιπτώσεις απορρίπτονται.","Concrete occurrences only, not a recurring series. Original file stays intact. Future changes are not synchronized. Known IANA and supported VTIMEZONE convert to UTC. THISANDFUTURE checks offset changes. Custom definitions must be fixed-offset or two annual transitions; other cases are rejected."),
            Text(T("Ημερομηνίες έναρξης εμφανίσεων (UTC για χρονισμένες ζώνες)","Occurrence start dates (UTC for zoned times)")),Row(from,through),Row(proceed,cancel),status);
        window.Content=new Border{Padding=new Thickness(16),Child=page};
        if(window.ShowDialog()!=true||Pick(false,"ICS (*.ics)|*.ics") is not string path)return;
        var preview=Chronikologio.Ics.AdvancedIcsImport.Read(path,a,b,_icsNotes.IsChecked==true);
        var dialog=new IcsPreviewWindow(owner,preview,_snapshot,true);
        if(dialog.ShowDialog()==true)Apply(_store.MergeIcs(preview,_snapshot.Revision,dialog.SelectedIds));
    });
    private void ImportLegacy()=>Guard(()=>{
        if(_snapshot is null||_legacyPath is null||!File.Exists(_legacyPath)||!ConfirmDiscard())return;
        if(MessageBox.Show(Window.GetWindow(this),T("Αντιγραφή προσωπικών εγγραφών από την προηγούμενη εφαρμογή; Οι υπάρχουσες εγγραφές WPF και το αρχικό αρχείο διατηρούνται.","Copy private records from the previous application? Existing WPF records and the original file are preserved."),T("Μεταφορά ημερολογίου","Calendar migration"),MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
        Apply(_store.MergeBackup(_legacyPath,_snapshot.Revision));
    });
    internal bool IsEnglishUi=>_kind.Items[0]?.ToString()=="Birthday" && _due.Text.StartsWith("Today:");
    internal void RunSmoke()
    {
        _upcoming.IsChecked=false;
        _title.Text="WPF smoke fixture";_date.Text="25/03/2026";Save();
        if(_snapshot?.Events.Count!=1)throw new Exception("Personal save failed: "+_status.Text);
        _list.SelectedIndex=0;_title.Text="WPF edited fixture";var originalId=_editing;
        _upcoming.IsChecked=true;_week.IsChecked=true;_upcoming.IsChecked=false;
        if(_editing!=originalId||!IsDirty||_title.Text!="WPF edited fixture")throw new Exception("Personal draft lost during filter change.");
        var draft=CaptureDraft()??throw new Exception("Draft capture failed.");Clear();RestoreDraft(draft);
        if(_editing!=originalId||!IsDirty)throw new Exception("Personal draft restore failed.");Save();
        if(_snapshot?.Events.Single().Title!="WPF edited fixture"||_snapshot.Events.Single().Id!=originalId||IsDirty)throw new Exception("Personal edit failed.");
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
            var full=Path.Combine(testDir,"full.ics");_store.WriteFullIcs(full,DateTime.UtcNow);
            var fullPreview=PersonalIcsImport.Read(full,true);if(fullPreview.Events.Count!=1||fullPreview.Events[0].Id!=originalId)throw new Exception("Full ICS roundtrip failed.");
            if(_icsNotes.IsChecked==true||_knownZones.IsChecked==true)throw new Exception("ICS notes and zone conversion must be opt-in.");
            var dialog=new IcsPreviewWindow(Window.GetWindow(this),preview);try{if(!dialog.CanImport)throw new Exception("ICS preview disabled valid entries.");dialog.RunSelectionSmoke();}finally{dialog.Close();}
            var empty=new IcsPreviewWindow(Window.GetWindow(this),new PersonalIcsImport.Preview(Array.Empty<PersonalEvent>(),1));try{if(empty.CanImport)throw new Exception("Empty ICS preview enabled import.");}finally{empty.Close();}
            var existingPreview=new PersonalIcsImport.Preview(new[]{fullPreview.Events[0],fullPreview.Events[0] with {Id=Guid.NewGuid(),Title="New ICS fixture"}},0);
            var selective=new IcsPreviewWindow(Window.GetWindow(this),existingPreview,_snapshot);
            try{if(selective.SelectedIds.Count!=1||selective.SelectedIds.Contains(fullPreview.Events[0].Id))throw new Exception("Existing ICS entry selectable.");selective.RunSelectionSmoke();}finally{selective.Close();}
            var advancedFile=Path.Combine(testDir,"advanced.ics");
            File.WriteAllText(advancedFile,"BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//Synthetic//EN\r\nBEGIN:VEVENT\r\nUID:advanced-smoke\r\nDTSTAMP:20260101T000000Z\r\nDTSTART:20260325T090000Z\r\nDTEND:20260325T091500Z\r\nRRULE:FREQ=HOURLY;COUNT=3\r\nSUMMARY:Advanced fixture\r\nEND:VEVENT\r\nEND:VCALENDAR\r\n");
            var advanced=Chronikologio.Ics.AdvancedIcsImport.Read(advancedFile,new(2026,3,25),new(2026,3,25));
            if(advanced.Events.Count!=3||advanced.Events[2].Span?.StartTime!=new TimeOnly(11,0))throw new Exception("Advanced ICS expansion failed.");
            var advancedDialog=new IcsPreviewWindow(Window.GetWindow(this),advanced,_snapshot,true);
            try
            {
                if(!advancedDialog.CanImport||advancedDialog.SelectedIds.Count!=3)throw new Exception("Advanced ICS selection failed.");
                var isolated=new PersonalCalendar(Path.Combine(testDir,"advanced-calendar.json"),true);
                var added=isolated.MergeIcs(advanced,"",advancedDialog.SelectedIds);
                if(added.Added!=3||isolated.MergeIcs(advanced,added.Snapshot.Revision).Identical!=3)throw new Exception("Advanced ICS repeated merge failed.");
                advancedDialog.RunSelectionSmoke();
            }
            finally{advancedDialog.Close();}
            var archive=new Chronikologio.Ics.IcsArchive(Path.Combine(testDir,"archive"));
            var archiveWindow=new IcsArchiveWindow(Window.GetWindow(this),archive,_snapshot,false);
            try{archiveWindow.RunSmoke(advancedFile,new(2026,3,25));}finally{archiveWindow.Close();}
        }
        finally{Directory.Delete(testDir,true);}
        _title.Text="Extended fixture";_date.Text="25/03/2026";_endDate.Text="27/03/2026";_startTime.Text="09:00";_endTime.Text="10:30";_utc.IsChecked=true;Save();
        var extended=_snapshot!.Events.Single(x=>x.Title=="Extended fixture");
        if(extended.Span is not {Utc:true,EndDate:var end}||end!=new DateOnly(2026,3,27))throw new Exception("Extended calendar save failed: "+_status.Text);
        Reload();_list.SelectedItem=_list.Items.Cast<Display>().Single(x=>x.Event.Id==extended.Id);
        if(_startTime.Text!="09:00:00"||_endTime.Text!="10:30:00"||!_utc.IsChecked.GetValueOrDefault())throw new Exception("Extended calendar edit failed.");
        _title.Text="Extended edited";Save();
        if(_snapshot.Events.Single(x=>x.Id==extended.Id).Span!=extended.Span)throw new Exception("Extended event data lost during edit.");
        _snapshot=_store.Save(_snapshot.Revision,_snapshot.Events.Where(e=>e.Id!=extended.Id));Clear();Refresh();
        _title.Text="Recurring fixture";_date.Text="31/01/2026";_rule.Text="FREQ=MONTHLY;COUNT=3;BYMONTHDAY=-1";_excluded.Text="20260331";_additional.Text="20260402";Save();
        var recurring=_snapshot.Events.Single(x=>x.Title=="Recurring fixture");
        if(recurring.Recurrence is not {Frequency:PersonalFrequency.Monthly,Count:3})throw new Exception("Recurring calendar save failed: "+_status.Text);
        Reload();_list.SelectedItem=_list.Items.Cast<Display>().Single(x=>x.Event.Id==recurring.Id);
        if(_rule.Text!="FREQ=MONTHLY;COUNT=3;BYMONTHDAY=-1"||_excluded.Text!="20260331"||_additional.Text!="20260402")throw new Exception("Recurring calendar edit lost rule.");
        _title.Text="Recurring edited";Save();
        if(_snapshot.Events.Single(x=>x.Id==recurring.Id).Recurrence!=recurring.Recurrence)throw new Exception("Recurring calendar edit failed.");
        _snapshot=_store.Save(_snapshot.Revision,_snapshot.Events.Where(e=>e.Id!=recurring.Id));Clear();Refresh();
    }
}
