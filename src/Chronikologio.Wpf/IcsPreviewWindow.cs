using System.Windows;
using System.Windows.Controls;
using Chronikologio.Core;
using static Chronikologio.Wpf.WorkspaceUi;

namespace Chronikologio.Wpf;
internal sealed class IcsPreviewWindow : Window
{
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    private readonly Button _accept;
    private readonly ListBox _list=List(T("Νέες εγγραφές προς επιλογή","New entries to select"));
    private readonly TextBlock _selection=Text();
    private sealed record RowItem(PersonalEvent Event)
    {
        public string Label=>Civil(Event.Date)+" · "+Event.Title+PersonalWorkspace.SpanLabel(Event)+(Event.Recurrence is { } rule?" · "+rule.RuleText+(rule.HasDateSets?" · EXDATE/RDATE":""):"")+
            (Event.Yearly?" · "+T("Ετήσια","Yearly"):"")+(Event.Notes.Length>0?" · "+T("Με σημειώσεις","With notes"):"");
    }
    internal bool CanImport=>_accept.IsEnabled;
    internal IReadOnlyList<Guid> SelectedIds=>_list.SelectedItems.Cast<RowItem>().Select(x=>x.Event.Id).ToArray();
    internal IcsPreviewWindow(Window? owner,PersonalIcsImport.Preview preview,PersonalCalendarSnapshot? existing=null,bool expanded=false)
    {
        Title=T("Προεπισκόπηση εισαγωγής ICS","ICS import preview");Width=800;Height=600;UseLayoutRounding=true;MinWidth=420;MinHeight=300;
        DialogChrome.Attach(this,owner);
        var candidates=PersonalCalendar.InspectIcs(preview,existing??new PersonalCalendarSnapshot("",Array.Empty<PersonalEvent>()));
        var additions=candidates.Where(x=>x.Disposition==PersonalCalendar.ImportDisposition.New).Select(x=>new RowItem(x.Event)).ToArray();
        var retained=candidates.Where(x=>x.Disposition!=PersonalCalendar.ImportDisposition.New).ToArray();
        _list.SelectionMode=SelectionMode.Extended;
        _list.DisplayMemberPath=nameof(RowItem.Label);_list.ItemsSource=additions;
        _accept=Button(T("Εισαγωγή επιλεγμένων","Import selected"),()=>DialogResult=true,true);
        _list.SelectionChanged+=(_,_)=>RefreshSelection();
        _list.SelectAll();RefreshSelection();
        var existingList=List(T("Υπάρχουσες εγγραφές που διατηρούνται","Existing entries retained"));
        existingList.ItemsSource=retained.Select(x=>Civil(x.Event.Date)+" · "+x.Event.Title+" · "+
            (x.Disposition==PersonalCalendar.ImportDisposition.Identical?T("Ίδια","Identical"):T("Σύγκρουση — διατήρηση τοπικής εγγραφής","Conflict — keep local record"))).ToArray();
        var cancel=Button(T("Ακύρωση","Cancel"),()=>DialogResult=false);cancel.IsCancel=true;
        var page=Page(Title,
            $"{T("Νέες","New")}: {additions.Length} · {T("Ίδιες","Identical")}: {retained.Count(x=>x.Disposition==PersonalCalendar.ImportDisposition.Identical)} · {T("Συγκρούσεις","Conflicts")}: {retained.Count(x=>x.Disposition==PersonalCalendar.ImportDisposition.Conflict)} · {T("Παραλείφθηκαν","Skipped")}: {preview.Skipped}",
            new ScrollViewer
            {
                MaxHeight = 104, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = Text(expanded?T("Συγκεκριμένες εμφανίσεις του επιλεγμένου διαστήματος. Οι σειρές δεν διατηρούνται. Επιλέξτε νέες εγγραφές με Ctrl/Shift· οι υπάρχουσες δεν αντικαθίστανται.","Concrete occurrences for the chosen range. Series are not retained. Select new entries with Ctrl/Shift; existing records are not replaced."):T("Επιλέξτε νέες εγγραφές με Ctrl/Shift. Οι υπάρχουσες δεν αντικαθίστανται. Σημειώσεις μόνο με ρητή επιλογή. Υποστηρίζονται μεμονωμένα πολυήμερα και ώρες UTC/χωρίς ζώνη. Επαναλήψεις ολοήμερων και πολυήμερων με INTERVAL/COUNT/UNTIL/EXDATE/RDATE, BYDAY, BYMONTHDAY, BYMONTH, BYSETPOS, BYYEARDAY, BYWEEKNO και WKST. Ωριαίες UTC/χωρίς ζώνη με χρονικό UNTIL και EXDATE/RDATE στην ίδια ώρα έναρξης. Γνωστά TZID ή σταθερά VTIMEZONE μόνο με ρητή μετατροπή σε UTC. Ολοήμερες αποσπασμένες ακυρώσεις μετατρέπονται σε EXDATE. Άλλοι BYxxx, μεταβαλλόμενες VTIMEZONE και τροποποιημένες αποσπασμένες εμφανίσεις παραλείπονται.","Select new entries with Ctrl/Shift. Existing entries are not replaced. Notes only with explicit opt-in. One-off multi-day and UTC/floating times are supported. All-day spans support INTERVAL/COUNT/UNTIL/EXDATE/RDATE, BYDAY, BYMONTHDAY, BYMONTH, BYSETPOS, BYYEARDAY, BYWEEKNO and WKST. UTC/floating timed recurrence supports date-time UNTIL and same-start-time EXDATE/RDATE. Known TZID or fixed VTIMEZONE only with explicit UTC conversion. Detached all-day cancellations become EXDATE. Other BYxxx, changing VTIMEZONE and modified detached instances are skipped."))
            },
            Row(Button(T("Επιλογή όλων","Select all"),()=>_list.SelectAll()),Button(T("Καμία επιλογή","Select none"),()=>_list.UnselectAll()),_accept,cancel),_selection);
        if(retained.Length==0)page.Children.Add(_list);
        else page.Children.Add(Split(_list,existingList));
        Content=new Border{Padding=new Thickness(16),Child=page};
    }
    private void RefreshSelection()
    {
        _accept.IsEnabled=_list.SelectedItems.Count>0;
        _selection.Text=T("Επιλεγμένες νέες εγγραφές: ","Selected new entries: ")+_list.SelectedItems.Count;
    }
    internal void RunSelectionSmoke()
    {
        var count=_list.Items.Count;
        if(SelectedIds.Count!=count||CanImport!=(count>0))throw new Exception("Initial ICS selection failed.");
        _list.UnselectAll();if(CanImport||SelectedIds.Count!=0)throw new Exception("Empty ICS selection failed.");
        if(count>0){_list.SelectedIndex=0;if(!CanImport||SelectedIds.Count!=1)throw new Exception("Single ICS selection failed.");}
        _list.SelectAll();
    }
}
