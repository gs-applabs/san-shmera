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
    private readonly Button _preview,_export,_remove;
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
        _remove=Button(T("Αφαίρεση πρωτοτύπου","Remove original"),Remove);
        _files.SelectionChanged+=(_,_)=>UpdateButtons();
        var close=Button(T("Κλείσιμο","Close"),Close);close.IsCancel=true;
        var page=Page(Title,T("Τα πρωτότυπα διατηρούν όλους τους κανόνες και τα ιδιωτικά μεταδεδομένα τους, χωρίς κρυπτογράφηση. Ο υπολογισμός γίνεται μόνο κατόπιν επιλογής διαστήματος. Δεν περιλαμβάνονται στο JSON backup ή στις αυτόματες υπενθυμίσεις. Εξαγάγετε ξεχωριστά κάθε πρωτότυπο. Δεν υπάρχει συγχρονισμός ή αυτόματη ενημέρωση.","Originals retain every rule and private metadata, unencrypted. Occurrences are evaluated only for a chosen date range. Originals are not in JSON backup or automatic reminders; export each separately. No synchronization or automatic updates."),
            Text(T("Ημερομηνίες έναρξης (UTC για χρονισμένες ζώνες) — έως 366 ημέρες","Start dates (UTC for zoned times) — up to 366 days")),
            Row(_from,_through),Row(Button(T("Προσθήκη πρωτοτύπου","Add original"),Add),Button(T("Ανανέωση","Refresh"),()=>Guard(()=>Reload())),_preview,_export,_remove,close),_status);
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
    private void UpdateButtons(){_preview.IsEnabled=_export.IsEnabled=_remove.IsEnabled=Selected is not null;}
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
        if(_files.Items.Count!=0||_preview.IsEnabled||_export.IsEnabled||_remove.IsEnabled)throw new Exception("Archive empty state failed.");
        SetRange(date,date);
        var (a,b)=Range();var entry=_archive.Import(source,a,b);Reload(entry.Id);
        if(_files.Items.Count!=1||Selected!=entry||!_preview.IsEnabled||!_export.IsEnabled||!_remove.IsEnabled)throw new Exception("Archive selection failed.");
        var preview=_archive.Preview(entry.Id,a,b);
        if(preview.Events.Count!=3)throw new Exception("Archived advanced ICS preview failed.");
        var output=source+".archive-copy";
        try{_archive.ExportOriginal(entry.Id,output);if(!File.ReadAllBytes(source).SequenceEqual(File.ReadAllBytes(output)))throw new Exception("Archive original changed.");}
        finally{File.Delete(output);}
        _archive.Remove(entry.Id);Reload();
        if(_files.Items.Count!=0||_preview.IsEnabled)throw new Exception("Archive removal failed.");
    }
}
