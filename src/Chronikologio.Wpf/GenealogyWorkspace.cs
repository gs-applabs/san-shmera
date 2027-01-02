using System.IO;
using System.Windows;
using System.Windows.Controls;
using Chronikologio.Core;
using Microsoft.Win32;
using static Chronikologio.Wpf.WorkspaceUi;

namespace Chronikologio.Wpf;

internal sealed class GenealogyWorkspace : UserControl, IDisposable
{
    private const int InlineRelationsLimit=50;
    private GedcomPreview.Document? _document;
    private bool _disposed;
    private readonly TextBox _search=Input(T("Όνομα","Name"),160,240);
    private readonly ComboBox _searchField=new(){Width=160,SelectedIndex=0};
    private readonly ListBox _people=List(T("Πρόσωπα","People"));
    private readonly TextBlock _detail=Text(),_status=Text();
    private readonly StackPanel _relations=new();
    private readonly Stack<string> _back=new();
    private readonly GenealogySessionNotebook _notebook=new();
    private readonly Button _notes,_notebookOverview,_saveNotes,_loadNotes,_copyGedcom,_editGedcom;
    private readonly CataloguePager _pager;
    private GedcomPreview.Person[] _matches=[];
    private readonly Button _backButton=new(),_ancestors,_descendants,_diagram,_review,_connection;
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    public GenealogyWorkspace()
    {
        _pager=new CataloguePager(()=>RenderPage());
        // A private query must not survive Clear/Dispose in the WPF undo stack.
        _search.IsUndoEnabled=false;
        _search.MaxLength=GedcomPreview.MaxSearchLength;
        _search.SpellCheck.IsEnabled=false;
        _ancestors=Button(T("Πρόγονοι","Ancestors"),()=>ShowGenerations(true));
        _descendants=Button(T("Απόγονοι","Descendants"),()=>ShowGenerations(false));
        _diagram=Button(T("Γενεαλογικό διάγραμμα","Family diagram"),ShowDiagram,true);
        _review=Button(T("Έλεγχος εγγραφών","Review records"),ShowReview);
        _connection=Button(T("Σύνδεση προσώπων","Person connection"),ShowConnection);
        _notes=Button(T("Σημειώσεις συνεδρίας","Session notes"),ShowNotes);
        _notebookOverview=Button(T("Ερευνητικό σημειωματάριο","Research notebook"),ShowNotebook);
        _saveNotes=Button(T("Αποθήκευση κρυπτογραφημένων σημειώσεων","Save encrypted notes"),()=>NotebookFile(true));
        _loadNotes=Button(T("Ανάκτηση κρυπτογραφημένων σημειώσεων","Load encrypted notes"),()=>NotebookFile(false));
        _copyGedcom=Button(T("Επαληθευμένο αντίγραφο GEDCOM","Verified GEDCOM copy"),CopyOriginal);
        _editGedcom=Button(T("Επεξεργασία πεδίων σε νέο GEDCOM","Edit fields in new GEDCOM"),EditField);
        _notes.IsEnabled=_notebookOverview.IsEnabled=_saveNotes.IsEnabled=_loadNotes.IsEnabled=_copyGedcom.IsEnabled=_editGedcom.IsEnabled=false;
        _ancestors.IsEnabled=_descendants.IsEnabled=_diagram.IsEnabled=_review.IsEnabled=_connection.IsEnabled=false;
        _backButton.Content=T("Προηγούμενο πρόσωπο","Previous person");_backButton.IsEnabled=false;_backButton.SetResourceReference(StyleProperty,"OpsisWpfButton");_backButton.Click+=(_,_)=>GoBack();
        _searchField.ItemsSource=new[]{T("Όνομα / ID","Name / ID"),T("Γέννηση","Birth"),T("Θάνατος","Death"),T("Όλα τα πεδία","All fields"),T("ID οικογένειας","Family ID")};
        _searchField.SelectedIndex=0;
        System.Windows.Automation.AutomationProperties.SetName(_searchField,T("Πεδίο αναζήτησης","Search field"));
        _searchField.SelectionChanged+=(_,_)=>Refresh();
        var page=Page(T("Ιδιωτική γενεαλογία","Private genealogy"),
            T("Προεπισκόπηση GEDCOM UTF-8: πρόσωπα, ημερομηνίες ως έχουν και ρητές οικογενειακές σχέσεις. Το GEDCOM δεν αποθηκεύεται αυτόματα ούτε δημοσιεύεται. Προαιρετικό χωριστό κρυπτογραφημένο αρχείο σημειώσεων.","UTF-8 GEDCOM preview: people, literal dates and explicit family relationships. No automatic GEDCOM persistence, public feed or attachment loading. Optional separate encrypted notes file."),
            Row(Button(T("Άνοιγμα GEDCOM","Open GEDCOM"),Open,true),_searchField,_search,Button(T("Αναζήτηση","Search"),Refresh),Button(T("Εκκαθάριση","Clear"),Clear),_backButton),Row(_ancestors,_descendants,_diagram,_review,_connection,_notes),Row(_notebookOverview,_saveNotes,_loadNotes,_copyGedcom,_editGedcom,Button(T("Έλεγχος τοπικής ώρας / DST","Civil time / DST review"),ShowCivilTimeReview)),_pager.View,_status);
        _people.DisplayMemberPath=nameof(GedcomPreview.Person.DisplayLabel);_people.SelectionChanged+=(_,_)=>Detail();
        var right=new StackPanel();right.Children.Add(_detail);right.Children.Add(_relations);page.Children.Add(Split(_people,Card(Scroll(right))));Content=page;
        _search.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter)Refresh();};
    }
    private static OpenFileDialog CreatePrivatePicker()=>new()
    {
        Filter="GEDCOM (*.ged)|*.ged",CheckFileExists=true,Multiselect=false,AddToRecent=false
    };
    private void Open()
    {
        var picker=CreatePrivatePicker();
        if(picker.ShowDialog(Window.GetWindow(this))!=true)return;
        ImportPrivate(picker.FileName,()=>AppMessage.Show(Window.GetWindow(this),
            T("Το GEDCOM μπορεί να περιέχει προσωπικά στοιχεία εν ζωή προσώπων. Η προεπισκόπηση διαβάζει μόνο το επιλεγμένο αρχείο στη μνήμη, χωρίς δημοσίευση, συνημμένα ή αυτόματη εξαγωγή. Τα στοιχεία αποδεσμεύονται όταν φύγετε από την ενότητα. Επιβεβαιώστε ότι επιτρέπεται η επεξεργασία τους.",
              "GEDCOM may contain personal information about living people. Preview reads only the selected file in memory, without publishing, attachments or automatic export. Data references are cleared when you leave this workspace. Confirm that you are permitted to process these data."),
            T("Ιδιωτική προεπισκόπηση GEDCOM","Private GEDCOM preview"),MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes,GedcomPreview.Read);
    }
    private bool ImportPrivate(string path,Func<bool> consent,Func<string,GedcomPreview.Document> read)
    {
        if(_disposed)return false;
        if(!consent()){_status.Text=T("Η εισαγωγή ακυρώθηκε. Δεν διαβάστηκε το αρχείο.","Import cancelled. The file was not read.");return false;}
        GedcomPreview.Document doc;
        try{doc=read(path);}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidDataException)
        {
            // Do not surface file paths or arbitrary private record content from exceptions.
            _status.Text=T("Δεν φορτώθηκε το GEDCOM. Ελέγξτε την πρόσβαση, το UTF-8 και τη μορφή του αρχείου. Η προηγούμενη προεπισκόπηση διατηρήθηκε.",
                "GEDCOM not loaded. Check access, UTF-8 and file format. The previous preview was retained.");
            return false;
        }
        Clear();_document=doc;_review.IsEnabled=_notebookOverview.IsEnabled=_saveNotes.IsEnabled=_loadNotes.IsEnabled=_copyGedcom.IsEnabled=true;Refresh();return true;
    }
    private void CopyOriginal()
    {
        if(_document is not {} admitted)return;
        if(AppMessage.Show(Window.GetWindow(this),
            T("Δημιουργία νέου, μη κρυπτογραφημένου αντιγράφου του αρχικού GEDCOM, μαζί με όλα τα προσωπικά δεδομένα του. Δεν περιλαμβάνει τις ιδιωτικές σημειώσεις. Επιλέξτε ασφαλή τοπικό φάκελο. Επιτρέπεται η αντιγραφή;",
              "Create a new, unencrypted copy of the original GEDCOM including all its personal data. Private notes are not included. Choose a safe local folder. Are you permitted to copy it?"),
            T("Ιδιωτικό αντίγραφο GEDCOM","Private GEDCOM copy"),MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        var source=CreatePrivatePicker();
        if(source.ShowDialog(Window.GetWindow(this))!=true)return;
        var target=new SaveFileDialog{Filter="GEDCOM (*.ged)|*.ged",DefaultExt=".ged",AddExtension=true,
            AddToRecent=false,FileName="verified-copy.ged"};
        if(target.ShowDialog(Window.GetWindow(this))!=true)return;
        try
        {
            GedcomPreview.CopyVerifiedOriginal(admitted,source.FileName,target.FileName);
            _status.Text=T("Δημιουργήθηκε επαληθευμένο αντίγραφο χωρίς αλλαγές.","Verified unmodified copy created.");
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidDataException)
        {
            _status.Text=T("Η αντιγραφή απέτυχε. Ελέγξτε ότι επιλέξατε το ίδιο GEDCOM και νέο αρχείο. Ελέγξτε τυχόν ημιτελές νέο αντίγραφο.",
                "Copy failed. Check that you selected the same GEDCOM and a new destination. Check for any incomplete new copy.");
        }
    }

    private void EditField()
    {
        if(_document is not {} admitted||_people.SelectedItem is not GedcomPreview.Person person)return;
        var title=T("Ιδιωτική επεξεργασία GEDCOM","Private GEDCOM editing");
        if(AppMessage.Show(Window.GetWindow(this),
            T("Επιτρέπεται η επεξεργασία και εξαγωγή των προσωπικών δεδομένων; Θα δημιουργηθεί νέο μη κρυπτογραφημένο αρχείο. Το αρχικό και οι σημειώσεις δεν αλλάζουν.",
                "Are you permitted to edit and export these personal data? A new unencrypted file will be created. The original and notes remain unchanged."),
            title,MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        var source=CreatePrivatePicker();
        if(source.ShowDialog(Window.GetWindow(this))!=true)return;
        IReadOnlyDictionary<GedcomPreview.EditableField,string> available;
        try{available=GedcomPreview.ReadEditableValues(admitted,source.FileName,person.Id);}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidDataException)
        {
            _status.Text=T("Το αρχικό αρχείο δεν επαληθεύτηκε.","The original file could not be verified.");return;
        }
        var w=new Window{Title=title,Width=720,Height=620,MinWidth=460,MinHeight=360};
        DialogChrome.Attach(w,Window.GetWindow(this));
        var body=new StackPanel();
        body.Children.Add(Text(person.DisplayLabel,18));
        var editors=new List<(GedcomPreview.EditableField Field,string Original,TextBox Input)>();
        var status=Text();
        var labels=new[]{T("Όνομα NAME","NAME"),T("Γέννηση DATE","Birth DATE"),T("Θάνατος DATE","Death DATE")};
        foreach(var field in Enum.GetValues<GedcomPreview.EditableField>())
        {
            var section=new StackPanel();
            var label=labels[(int)field];
            section.Children.Add(Text(label,16));
            if(available.TryGetValue(field,out var original))
            {
                section.Children.Add(Text(T("Αρχική τιμή","Original literal")+": "+original));
                var replacement=Input(T("Νέα τιμή","New value")+" · "+label,200,320);
                replacement.IsUndoEnabled=false;replacement.SpellCheck.IsEnabled=false;
                replacement.Text=original;
                System.Windows.Automation.AutomationProperties.SetName(replacement,T("Νέα τιμή","New value")+" · "+label);
                section.Children.Add(replacement);
                editors.Add((field,original,replacement));
            }
            else section.Children.Add(Text(T("Μη διαθέσιμο μοναδικό απλό πεδίο.","No unique editable leaf available.")));
            body.Children.Add(Card(section));
        }
        GedcomPreview.FieldEdit[] Changes()=>editors.Where(e=>e.Input.Text!=e.Original)
            .Select(e=>new GedcomPreview.FieldEdit(e.Field,e.Original,e.Input.Text)).ToArray();
        void Save()
        {
            var changes=Changes();
            if(changes.Length==0)return;
            var target=new SaveFileDialog{Filter="GEDCOM (*.ged)|*.ged",DefaultExt=".ged",AddExtension=true,AddToRecent=false,FileName="edited-copy.ged"};
            if(target.ShowDialog(w)!=true)return;
            try
            {
                GedcomPreview.ExportEditedValues(admitted,source.FileName,target.FileName,person.Id,changes);
                _status.Text=T("Δημιουργήθηκε νέο GEDCOM. Ανοίξτε το χωριστά για επανέλεγχο. Οι σημειώσεις παραμένουν στο αρχικό.","New GEDCOM created. Open it separately to review. Notes remain bound to the original.");
                w.Close();
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidDataException)
            {status.Text=T("Η αλλαγή απορρίφθηκε. Χρησιμοποιήστε έγκυρες νέες τιμές και νέο αρχείο. Ελέγξτε τυχόν ημιτελές αντίγραφο.","Edit refused. Use valid new values and a new file. Check for any incomplete copy.");}
        }
        var save=Button(T("Εξαγωγή νέου GEDCOM","Export new GEDCOM"),Save,true);
        void Update()
        {
            int count=Changes().Length;
            save.IsEnabled=count>0;
            status.Text=T("Επιλεγμένες αλλαγές: ","Selected changes: ")+count;
        }
        foreach(var editor in editors)editor.Input.TextChanged+=(_,_)=>Update();
        body.Children.Add(Text(T("Όνομα με /επώνυμο/ ή ημερομηνία π.χ. 1 JAN 1900.","Name with /surname/ or date e.g. 1 JAN 1900.")));
        body.Children.Add(Row(save,Button(T("Ακύρωση","Cancel"),w.Close)));body.Children.Add(status);
        var page=Page(title,T("Αλλάξτε έως τρία υπάρχοντα μοναδικά πεδία του ίδιου προσώπου. Όλες οι αλλαγές ελέγχονται πριν από την εγγραφή. Καμία αυτόματη αποθήκευση ή μεταφορά σημειώσεων.",
            "Change up to three existing unique leaves of the same person. All changes are validated before writing. No automatic saving or transfer of notes."));
        page.Children.Add(Scroll(body));w.Content=new Border{Padding=new Thickness(16),Child=page};Update();
        try{w.ShowDialog();}
        finally{foreach(var editor in editors)editor.Input.Clear();editors.Clear();body.Children.Clear();w.Content=null;}
    }

    private void ShowCivilTimeReview()
    {
        var title=T("Έλεγχος τοπικής ώρας / DST","Civil time / DST review");
        var window=new Window{Title=title,Width=720,Height=510,MinWidth=420,MinHeight=350};
        DialogChrome.Attach(window,Window.GetWindow(this));
        var date=Input(T("Γρηγοριανή ημερομηνία","Gregorian date"),10,145);
        var time=Input(T("Τοπική ώρα HH:mm","Local time HH:mm"),5,110);
        date.IsUndoEnabled=time.IsUndoEnabled=false;
        date.SpellCheck.IsEnabled=time.SpellCheck.IsEnabled=false;
        var zones=TimeZoneInfo.GetSystemTimeZones().OrderBy(z=>z.Id,StringComparer.Ordinal).ToArray();
        var selector=Combo(T("Ζώνη ώρας","Time zone"),zones.Select(z=>z.Id),260);
        selector.MaxWidth=520;selector.SelectedIndex=-1;
        var result=Text();
        void Evaluate()
        {
            result.Text="";
            if(!CalendarTools.TryParseCivilDate(date.Text,out var day)||
                !TimeOnly.TryParseExact(time.Text.Trim(),"HH:mm",System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None,out var clock)||
                selector.SelectedIndex<0||selector.SelectedIndex>=zones.Length)
            {
                result.Text=T("Δώστε πλήρη ημερομηνία, ώρα HH:mm και επιλέξτε ζώνη.","Enter a full date, HH:mm and select a zone.");
                return;
            }
            try
            {
                var check=CalendarTools.CheckLocalTime(day,clock,zones[selector.SelectedIndex]);
                result.Text=check.State switch
                {
                    CalendarTools.LocalTimeState.Nonexistent=>T("Η ώρα δεν υπάρχει με τους εγκατεστημένους κανόνες (κενό αλλαγής ώρας).","This time does not exist under the installed rules (clock-change gap)."),
                    CalendarTools.LocalTimeState.Ambiguous=>T("Αμφίσημη ώρα: δύο δυνατές αντιστοιχίσεις. Δεν επιλέγεται αυτόματα καμία.","Ambiguous time: two possible mappings. Neither is chosen automatically."),
                    _=>T("Μία αντιστοίχιση σύμφωνα με τους εγκατεστημένους κανόνες.","One mapping under the installed rules.")
                };
                foreach(var candidate in check.Candidates)
                    result.Text+="\n"+candidate.ToString("yyyy-MM-dd HH:mm zzz",System.Globalization.CultureInfo.InvariantCulture)+
                        " → "+candidate.UtcDateTime.ToString("yyyy-MM-dd HH:mm 'UTC'",System.Globalization.CultureInfo.InvariantCulture);
            }
            catch(ArgumentException)
            {
                result.Text=T("Η ημερομηνία και η απόκλιση υπερβαίνουν το υποστηριζόμενο εύρος.","Date and offset exceed the supported range.");
            }
        }
        var body=new StackPanel();
        body.Children.Add(Text(T("Ημερομηνία (ηη/μμ/εεεε ή yyyy-MM-dd)","Date (dd/MM/yyyy or yyyy-MM-dd)")));
        body.Children.Add(date);
        body.Children.Add(Text(T("Τοπική ώρα (HH:mm)","Local time (HH:mm)")));body.Children.Add(time);
        body.Children.Add(Text(T("Ρητή επιλογή ζώνης ώρας","Explicit time zone selection")));body.Children.Add(selector);
        body.Children.Add(Row(Button(T("Έλεγχος","Check"),Evaluate,true),Button(T("Κλείσιμο","Close"),window.Close)));
        body.Children.Add(Card(result));
        var page=Page(title,T("Χειροκίνητος, ιδιωτικός έλεγχος με τους κανόνες του λειτουργικού. Δεν τεκμηριώνει την ιστορική υιοθέτηση ζώνης ούτε συμπληρώνει ή αλλάζει δεδομένα GEDCOM.",
            "Manual, private review using operating-system rules. It does not establish historical zone adoption or fill in or change GEDCOM data."));
        page.Children.Add(Scroll(body));window.Content=new Border{Padding=new Thickness(16),Child=page};
        window.ShowDialog();
    }

    private void Refresh()
    {
        if(_document is null)return;
        // MaxLength does not constrain programmatic assignment.
        if(_search.Text.Length>GedcomPreview.MaxSearchLength)
        {
            _status.Text=T("Η αναζήτηση υπερβαίνει το επιτρεπόμενο μήκος.","Search exceeds the permitted length.");
            return;
        }
        _matches=_document.Search(_search.Text,(GedcomPreview.SearchField)Math.Max(0,_searchField.SelectedIndex),Loc.Culture);
        _pager.Reset();RenderPage();
    }
    private void RenderPage(string? selectedId=null)
    {
        if(_document is null)return;
        var rows=_matches.Skip(_pager.Offset).Take(CataloguePager.Size).ToArray();
        _people.ItemsSource=rows;_people.SelectedItem=rows.FirstOrDefault(p=>p.Id==selectedId)??rows.FirstOrDefault();Detail();_pager.Update(_matches.Length,rows.Length);
        _status.Text=$"{_matches.Length}/{_document.People.Count} · "+T("Οικογένειες: ","Families: ")+_document.Families.Count+" · "+T("Παραλειφθείσες γραμμές: ","Ignored lines: ")+_document.IgnoredLines;
    }
    private void Detail()
    {
        _relations.Children.Clear();
        _ancestors.IsEnabled=_descendants.IsEnabled=_diagram.IsEnabled=_connection.IsEnabled=_notes.IsEnabled=_editGedcom.IsEnabled=_document is not null&&_people.SelectedItem is GedcomPreview.Person;
        if(_document is null||_people.SelectedItem is not GedcomPreview.Person p){_detail.Text="";return;}
        // Resolve each relationship only once per selection; retain full lists for the chooser.
        var parents=_document.ParentsOf(p.Id);
        var partners=_document.PartnersOf(p.Id);
        var children=_document.ChildrenOf(p.Id);
        var siblings=_document.SiblingsOf(p.Id);
        string Names(IReadOnlyList<GedcomPreview.Person> items)
        {
            var summary=string.Join("\n",items.Take(InlineRelationsLimit).Select(x=>x.DisplayLabel));
            return items.Count>InlineRelationsLimit
                ?summary+"\n"+T("Επιπλέον σχέσεις: ","More relationships: ")+(items.Count-InlineRelationsLimit)
                :summary;
        }
        _detail.Text=p.DisplayLabel+"\n"+T("Γέννηση: ","Birth: ")+p.Birth+"\n"+T("Θάνατος: ","Death: ")+p.Death+
            "\n\n"+T("Γονείς","Parents")+"\n"+Names(parents)+
            "\n\n"+T("Σύντροφοι / συν-γονείς","Partners / co-parents")+"\n"+Names(partners)+
            "\n\n"+T("Παιδιά","Children")+"\n"+Names(children)+
            "\n\n"+T("Μέλη ίδιας οικογένειας (αδέλφια)","Shared-family siblings")+"\n"+Names(siblings);
        Group(T("Γονείς","Parents"),parents);
        Group(T("Συν-γονείς","Co-parents"),partners);
        Group(T("Παιδιά","Children"),children);
        Group(T("Μέλη ίδιας οικογένειας (αδέλφια)","Shared-family siblings"),siblings);
    }
    private void Group(string title,IReadOnlyList<GedcomPreview.Person> people)
    {
        if(people.Count==0)return;
        _relations.Children.Add(Text(title,16));var row=new WrapPanel();
        foreach(var person in people.Take(InlineRelationsLimit))row.Children.Add(Button(person.DisplayLabel,()=>Navigate(person.Id)));
        _relations.Children.Add(Card(row));
        if(people.Count>InlineRelationsLimit)_relations.Children.Add(Button(T("Όλες οι σχέσεις","All relationships")+$" ({people.Count})",()=>ShowRelations(title,people)));
    }
    private void ShowRelations(string title,IReadOnlyList<GedcomPreview.Person> people)
    {
        var list=List(title);list.DisplayMemberPath=nameof(GedcomPreview.Person.DisplayLabel);list.ItemsSource=people;list.SelectedIndex=0;
        var w=new Window{Title=title,Width=540,Height=480,MinWidth=360,MinHeight=300};DialogChrome.Attach(w,Window.GetWindow(this));
        void OpenSelected(){if(list.SelectedItem is GedcomPreview.Person selected){w.Close();Navigate(selected.Id);}}
        list.MouseDoubleClick+=(_,_)=>OpenSelected();
        list.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){e.Handled=true;OpenSelected();}};
        var page=Page(title,$"{people.Count}",Row(Button(T("Μετάβαση","Go to person"),OpenSelected,true),Button(T("Κλείσιμο","Close"),w.Close)));
        page.Children.Add(list);w.Content=new Border{Padding=new Thickness(16),Child=page};w.ShowDialog();
    }
    private static string ReviewKindLabel(GenealogyReview.Kind kind)
        =>kind switch
        {
            GenealogyReview.Kind.SameNameAndBirth=>T("Ίδιο όνομα και ίδια γέννηση","Same name and birth"),
            GenealogyReview.Kind.SameName=>T("Ίδιο όνομα, λείπει γέννηση","Same name, a birth is missing"),
            GenealogyReview.Kind.SeveralParentFamilies=>T("Παιδί σε περισσότερες οικογένειες","Child in more than one family"),
            GenealogyReview.Kind.InvalidExactBirth=>T("Μη έγκυρη πλήρης Γρηγοριανή ημερομηνία γέννησης","Invalid full Gregorian birth date"),
            GenealogyReview.Kind.InvalidExactDeath=>T("Μη έγκυρη πλήρης Γρηγοριανή ημερομηνία θανάτου","Invalid full Gregorian death date"),
            GenealogyReview.Kind.DeathBeforeBirth=>T("Καταγεγραμμένος θάνατος πριν από τη γέννηση","Recorded death before birth"),
            GenealogyReview.Kind.RecordedParentBornAfterChild=>T("Καταγεγραμμένος γονέας γεννήθηκε μετά το παιδί","Recorded parent born after child"),
            _=>T("Χωρίς οικογενειακή σύνδεση","No family link")
        };

    private static string Describe(GenealogyReview.Finding finding)
        =>ReviewKindLabel(finding.Kind)+": "+string.Join(", ",finding.People.Take(5).Select(p=>p.DisplayLabel))+(finding.People.Count>5?" …":"");
    private void ShowReview()=>ShowReview(null);
    private void ShowReview(string? captureDir)
    {
        if(_document is not {} document)return;
        var report=GenealogyReview.Build(document);
        var title=T("Έλεγχος εγγραφών","Review records");
        var list=List(title);
        var members=List(T("Πρόσωπα της επιλεγμένης ένδειξης","People in selected finding"));
        members.DisplayMemberPath=nameof(GedcomPreview.Person.DisplayLabel);
        var kinds=Enum.GetValues<GenealogyReview.Kind>();
        var options=new[]{T("Όλες οι ενδείξεις","All findings")+" ("+report.Total+")"}
            .Concat(kinds.Select(k=>ReviewKindLabel(k)+" ("+report.Counts[k]+")"));
        var category=Combo(T("Κατηγορία ενδείξεων","Finding category"),options,230);
        var summary=Text();
        var detail=Text();
        var window=new Window{Title=title,Width=880,Height=650,MinWidth=460,MinHeight=380};
        DialogChrome.Attach(window,Window.GetWindow(this));
        void OpenSelected()
        {
            if(members.SelectedItem is GedcomPreview.Person person){window.Close();Navigate(person.Id);}
        }
        var open=Button(T("Μετάβαση στο επιλεγμένο πρόσωπο","Go to selected person"),OpenSelected,true);
        open.IsEnabled=false;
        members.SelectionChanged+=(_,_)=>open.IsEnabled=members.SelectedItem is GedcomPreview.Person;
        void Populate()
        {
            members.ItemsSource=list.SelectedItem is ListBoxItem{Tag:GenealogyReview.Finding finding}
                ?finding.People:Array.Empty<GedcomPreview.Person>();
            members.SelectedIndex=members.Items.Count==0?-1:0;
        }
        list.SelectionChanged+=(_,_)=>Populate();
        members.MouseDoubleClick+=(_,_)=>OpenSelected();
        members.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){e.Handled=true;OpenSelected();}};
        void ShowDetails()
        {
            if(members.SelectedItem is not GedcomPreview.Person person){detail.Text="";return;}
            var birth=string.IsNullOrWhiteSpace(person.Birth)?T("Δεν καταγράφηκε","Not recorded"):person.Birth;
            var death=string.IsNullOrWhiteSpace(person.Death)?T("Δεν καταγράφηκε","Not recorded"):person.Death;
            detail.Text=person.DisplayLabel+" · "+T("Γέννηση","Birth")+": "+birth+" · "+T("Θάνατος","Death")+": "+death;
        }
        members.SelectionChanged+=(_,_)=>ShowDetails();
        void ApplyCategory()
        {
            GenealogyReview.Kind? selected=category.SelectedIndex>0&&category.SelectedIndex<=kinds.Length
                ?kinds[category.SelectedIndex-1]:null;
            var filtered=selected is null?report:GenealogyReview.Build(document,selected);
            list.ItemsSource=filtered.Findings.Select(f=>new ListBoxItem{Content=Describe(f),Tag=f}).ToArray();
            list.SelectedIndex=filtered.Findings.Count==0?-1:0;
            Populate();ShowDetails();
            summary.Text=T("Εμφανίζονται ","Showing ")+filtered.Findings.Count+"/"+filtered.FilteredTotal+
                " · "+T("Σύνολο ενδείξεων: ","Total findings: ")+report.Total;
        }
        category.SelectionChanged+=(_,_)=>ApplyCategory();
        ApplyCategory();
        var note=T("Ενδείξεις προς έλεγχο, όχι βέβαια σφάλματα ή βιολογική πιστοποίηση. Τίποτα δεν αλλάζει στο αρχείο.","Points to check, not confirmed errors or biological verification. Nothing in the file changes.");
        var page=Page(title,note,Row(category,open,Button(T("Κλείσιμο","Close"),window.Close)),summary,detail);
        var split=new Grid();
        split.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
        split.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
        Grid.SetRow(list,0);Grid.SetRow(members,1);
        split.Children.Add(list);split.Children.Add(members);
        page.Children.Add(split);window.Content=new Border{Padding=new Thickness(16),Child=page};
        window.Closed+=(_,_)=>{members.ItemsSource=null;list.ItemsSource=null;detail.Text="";window.Content=null;};
        if(captureDir is null)window.ShowDialog();
        else try{DialogRenderEvidence.Capture(window,captureDir,"genealogy-review-fixture");}
            finally{window.Close();}
    }
    private string? NotebookPassword(bool saving)
    {
        var title=T("Κωδικός κρυπτογράφησης","Encryption password");
        var window=new Window{Title=title,Width=540,Height=saving?420:340,MinWidth=380,MinHeight=300};
        DialogChrome.Attach(window,Window.GetWindow(this));
        var password=new PasswordBox{MaxLength=GenealogySessionNotebook.MaximumPasswordLength,MinHeight=36};
        var repeat=new PasswordBox{MaxLength=GenealogySessionNotebook.MaximumPasswordLength,MinHeight=36};
        System.Windows.Automation.AutomationProperties.SetName(password,title);
        System.Windows.Automation.AutomationProperties.SetName(repeat,T("Επανάληψη κωδικού","Repeat password"));
        var status=Text();
        void Confirm()
        {
            if(password.Password.Length<GenealogySessionNotebook.MinimumPasswordLength||
                saving&&password.Password!=repeat.Password)
            {
                status.Text=T("Τουλάχιστον 12 χαρακτήρες. Οι δύο κωδικοί πρέπει να συμφωνούν κατά την αποθήκευση.",
                    "At least 12 characters. Both passwords must match when saving.");return;
            }
            window.DialogResult=true;
        }
        var body=new StackPanel();
        body.Children.Add(Text(T("Χρησιμοποιήστε ισχυρή, μοναδική φράση. Δεν υπάρχει ανάκτηση ξεχασμένου κωδικού.",
            "Use a strong, unique passphrase. A forgotten password cannot be recovered.")));
        body.Children.Add(password);
        if(saving){body.Children.Add(Text(T("Επανάληψη κωδικού","Repeat password")));body.Children.Add(repeat);}
        body.Children.Add(Row(Button(T("Συνέχεια","Continue"),Confirm,true),Button(T("Ακύρωση","Cancel"),window.Close)));
        body.Children.Add(status);
        window.Content=new Border{Padding=new Thickness(16),Child=Scroll(body)};
        try{return window.ShowDialog()==true?password.Password:null;}
        finally{password.Clear();repeat.Clear();window.Content=null;}
    }
    private void NotebookFile(bool saving)
    {
        if(_document is not {} document)return;
        string? path;
        if(saving)
        {
            var picker=new SaveFileDialog{Filter="Chronikologio encrypted notes (*.chrnotes)|*.chrnotes",DefaultExt=".chrnotes",
                AddExtension=true,AddToRecent=false,FileName="genealogy-notes.chrnotes"};
            if(picker.ShowDialog(Window.GetWindow(this))!=true)return;path=picker.FileName;
        }
        else
        {
            var picker=new OpenFileDialog{Filter="Chronikologio encrypted notes (*.chrnotes)|*.chrnotes",CheckFileExists=true,AddToRecent=false};
            if(picker.ShowDialog(Window.GetWindow(this))!=true)return;path=picker.FileName;
         }
        var password=NotebookPassword(saving);if(password is null)return;
        try
        {
            if(saving)_notebook.SaveEncrypted(path,document,password);
            else if(!_notebook.LoadEncrypted(path,document,password,preview=>
                {
                    var summary=T("Το αρχείο επαληθεύτηκε για το ίδιο GEDCOM. Η ανάκτηση αντικαθιστά τις σημειώσεις μόνο μετά τη συγκατάθεσή σας.",
                        "The file was authenticated for the same GEDCOM. Recovery replaces notes only after your consent.")+"\n\n"+
                        T("Τρέχουσες → εισερχόμενες: ","Current → incoming: ")+preview.Current+" → "+preview.Incoming+"\n"+
                        T("Προσθήκες: ","Added: ")+preview.Added+" · "+T("Αλλαγές: ","Changed: ")+preview.Changed+"\n"+
                        T("Αφαιρέσεις: ","Removed: ")+preview.Removed+" · "+T("Αμετάβλητες: ","Unchanged: ")+preview.Unchanged+"\n"+
                        T("Σύνδεσμοι τεκμηρίων: ","Evidence links: ")+preview.CurrentLinks+" → "+preview.IncomingLinks;
                    return AppMessage.Show(Window.GetWindow(this),summary,T("Προεπισκόπηση ανάκτησης","Recovery preview"),
                        MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes&&
                        ReferenceEquals(_document,document)&&!_disposed;
                }))
            {
                _status.Text=T("Η ανάκτηση ακυρώθηκε. Οι σημειώσεις διατηρήθηκαν.","Recovery cancelled. Current notes retained.");return;
            }
            _status.Text=saving?T("Κρυπτογραφημένο αρχείο σημειώσεων αποθηκεύτηκε.","Encrypted notes file saved."):
                T("Ανακτήθηκαν σημειώσεις του ίδιου GEDCOM.","Notes for the same GEDCOM restored.");
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or
            InvalidDataException or System.Security.Cryptography.CryptographicException or System.Text.Json.JsonException)
        {
            _status.Text=saving?T("Αποτυχία αποθήκευσης. Επιλέξτε νέο όνομα αρχείου. Οι σημειώσεις διατηρήθηκαν.",
                "Save failed. Choose a new file name. Current notes retained."):
                T("Αποτυχία ανάκτησης. Ελέγξτε κωδικό, αρχείο και ίδιο GEDCOM. Οι σημειώσεις διατηρήθηκαν.",
                    "Load failed. Check password, file and same GEDCOM. Current notes retained.");
        }
    }
    private void ShowNotebook()=>ShowNotebook(null);
    private void ShowNotebook(string? captureDir)
    {
        if(_document is not {} document)return;
        var title=T("Ιδιωτικό ερευνητικό σημειωματάριο","Private research notebook");
        var window=new Window{Title=title,Width=900,Height=650,MinWidth=460,MinHeight=360};
        DialogChrome.Attach(window,Window.GetWindow(this));
        var search=Input(T("Αναζήτηση σημειώσεων και τεκμηρίων","Search notes and evidence"),GedcomPreview.MaxSearchLength,260);
        search.IsUndoEnabled=false;search.SpellCheck.IsEnabled=false;
        var evidenceOnly=Check(T("Μόνο με τεκμήρια","With evidence only"));
        var summary=Text();
        var list=List(T("Πρόσωπα με σημειώσεις","People with notes"));
        list.DisplayMemberPath=nameof(GenealogySessionNotebook.Entry.DisplayLabel);
        var detail=new StackPanel();
        var personLabel=Text("",18);var noteText=Text();var evidenceText=Text();
        detail.Children.Add(personLabel);
        detail.Children.Add(Text(T("Σημείωση συνεδρίας","Session note"),16));
        detail.Children.Add(noteText);
        detail.Children.Add(Text(T("Προσωπικά τεκμήρια (μη επαληθευμένα)","Personal evidence (unverified)"),16));
        detail.Children.Add(evidenceText);
        void OpenSelected()
        {
            if(list.SelectedItem is not GenealogySessionNotebook.Entry entry)return;
            var id=entry.Person.Id;window.Close();Navigate(id);
        }
        var open=Button(T("Μετάβαση στο πρόσωπο","Go to person"),OpenSelected,true);
        var edit=Button(T("Επεξεργασία σημείωσης","Edit note"),()=>
        {
            if(list.SelectedItem is not GenealogySessionNotebook.Entry entry)return;
            var id=entry.Person.Id;window.Close();Navigate(id);ShowNotes();
        });
        void Select()
        {
            var entry=list.SelectedItem as GenealogySessionNotebook.Entry;
            open.IsEnabled=edit.IsEnabled=entry is not null;
            personLabel.Text=entry?.Person.DisplayLabel??"";
            noteText.Text=entry is null?"":string.IsNullOrWhiteSpace(entry.Text)?T("Χωρίς κείμενο","No text"):entry.Text;
            evidenceText.Text=entry is null?"":entry.Evidence.Count==0?T("Χωρίς τεκμήρια","No evidence"):string.Join("\n\n",entry.Evidence);
        }
        void Apply()
        {
            if(search.Text.Length>GedcomPreview.MaxSearchLength)
            {summary.Text=T("Η αναζήτηση υπερβαίνει το όριο.","Search exceeds the limit.");return;}
            var previous=(list.SelectedItem as GenealogySessionNotebook.Entry)?.Person.Id;
            var result=_notebook.Browse(document,search.Text,evidenceOnly.IsChecked==true,Loc.Culture);
            list.ItemsSource=result.Entries;
            list.SelectedItem=result.Entries.FirstOrDefault(e=>e.Person.Id==previous)??result.Entries.FirstOrDefault();
            summary.Text=T("Πρόσωπα: ","People: ")+result.Entries.Count+"/"+result.TotalPeople+
                " · "+T("Τεκμήρια: ","Evidence links: ")+result.MatchingLinks+"/"+result.TotalLinks;
            Select();
        }
        list.SelectionChanged+=(_,_)=>Select();
        list.MouseDoubleClick+=(_,_)=>OpenSelected();
        list.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){e.Handled=true;OpenSelected();}};
        TextChangedEventHandler searchChanged=(_,_)=>Apply();
        search.TextChanged+=searchChanged;
        evidenceOnly.Checked+=(_,_)=>Apply();evidenceOnly.Unchecked+=(_,_)=>Apply();
        var page=Page(title,T("Μόνο οι σημειώσεις του τρέχοντος GEDCOM στη μνήμη. Οι σύνδεσμοι εμφανίζονται ως κείμενο, δεν ανοίγονται ούτε επαληθεύονται αυτόματα.",
            "Only notes for the current GEDCOM in memory. Links are shown as text and are not automatically opened or verified."),
            Row(search,evidenceOnly),summary,Row(open,edit,Button(T("Κλείσιμο","Close"),window.Close)));
        page.Children.Add(Split(list,Card(Scroll(detail))));
        window.Content=new Border{Padding=new Thickness(16),Child=page};Apply();
        try
        {
            if(captureDir is null)window.ShowDialog();
            else DialogRenderEvidence.Capture(window,captureDir,"genealogy-notebook-fixture");
        }
        finally
        {
            if(captureDir is not null)window.Close();
            list.ItemsSource=null;search.TextChanged-=searchChanged;
            search.Clear();personLabel.Text=noteText.Text=evidenceText.Text="";
            window.Content=null;
        }
    }

    private void ShowNotes()
    {
        if(_document is null||_people.SelectedItem is not GedcomPreview.Person person)return;
        var title=T("Ιδιωτικές σημειώσεις συνεδρίας","Private session notes");
        var window=new Window{Title=title,Width=740,Height=650,MinWidth=420,MinHeight=340};
        DialogChrome.Attach(window,Window.GetWindow(this));
        var input=new TextBox{Text=_notebook.Get(person.Id),AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,
            MaxLength=GenealogySessionNotebook.MaxTextLength,IsUndoEnabled=false,MinHeight=160,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        input.SpellCheck.IsEnabled=false;
        System.Windows.Automation.AutomationProperties.SetName(input,title);
        var evidence=new TextBox{Text=string.Join("\n",_notebook.GetEvidence(person.Id)),AcceptsReturn=true,
            TextWrapping=TextWrapping.Wrap,MaxLength=GenealogySessionNotebook.MaxEvidenceLinks*(GenealogySessionNotebook.MaxEvidenceUrlLength+2),
            IsUndoEnabled=false,MinHeight=100,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        evidence.SpellCheck.IsEnabled=false;
        System.Windows.Automation.AutomationProperties.SetName(evidence,T("Ιδιωτικοί σύνδεσμοι τεκμηρίων","Private evidence links"));
        var status=Text();
        void Keep()
        {
            if(!_notebook.TrySet(person.Id,input.Text,evidence.Text.Split('\n')))
            {
                status.Text=T("Μη έγκυρος σύνδεσμος HTTPS ή υπέρβαση ορίου σημειώσεων/συνδέσμων.",
                    "Invalid HTTPS link or note/evidence limit exceeded.");return;
            }
            window.Close();
        }
        var page=Page(title,T("Μόνο στη μνήμη της τρέχουσας προεπισκόπησης. Οι σημειώσεις χάνονται με εκκαθάριση, αλλαγή αρχείου ή έξοδο. Δεν αποθηκεύονται στο GEDCOM.",
            "Only in the current preview's memory. Notes are lost on clear, file change or exit. No GEDCOM writes."),
            Text(person.DisplayLabel),Row(Button(T("Διατήρηση στη συνεδρία","Keep for session"),Keep,true),
            Button(T("Διαγραφή σημείωσης","Delete note"),()=>{_notebook.TrySet(person.Id,"");window.Close();}),
            Button(T("Ακύρωση","Cancel"),window.Close)),status);
        var body=new StackPanel();
        body.Children.Add(Text(T("Σημείωση","Note")));body.Children.Add(input);
        body.Children.Add(Text(T("Σύνδεσμοι τεκμηρίων HTTPS, ένας ανά γραμμή (έως 8). Προσωπικές αναφορές, όχι επαληθευμένες πηγές. Δεν ανοίγονται ούτε αποστέλλονται αυτόματα.",
            "HTTPS evidence links, one per line (up to 8). Personal references, not verified sources. Never automatically opened or transmitted.")));
        body.Children.Add(evidence);
        page.Children.Add(Scroll(body));window.Content=new Border{Padding=new Thickness(16),Child=page};
        window.Closed+=(_,_)=>{input.Text="";evidence.Text="";window.Content=null;};
        window.ShowDialog();
    }
    private void ShowConnection()
    {
        if(_document is null||_people.SelectedItem is not GedcomPreview.Person selected)return;
        new GenealogyConnectionWindow(_document,selected,NavigateFromConnection,Window.GetWindow(this)).ShowDialog();
    }
    private void NavigateFromConnection(string id)=>Navigate(id);
    private void ShowDiagram()
    {
        if(_document is null||_people.SelectedItem is not GedcomPreview.Person selected)return;
        var window=new Window{Title=T("Γενεαλογικό διάγραμμα","Family diagram"),Width=1050,Height=700,MinWidth=480,MinHeight=400};
        DialogChrome.Attach(window,Window.GetWindow(this));
        var graph=new GenealogyGraphView(_document,selected.Id,id=>{window.Close();Navigate(id);});
        window.Content=new Border{Padding=new Thickness(16),Child=graph};
        window.Closed+=(_,_)=>window.Content=null;
        window.ShowDialog();
    }
    private void ShowGenerations(bool ancestors)
    {
        if(_document is null||_people.SelectedItem is not GedcomPreview.Person selected)return;
        var rows=_document.Generations(selected.Id,ancestors);
        var title=ancestors?T("Πρόγονοι","Ancestors"):T("Απόγονοι","Descendants");
        var list=List(title);list.DisplayMemberPath=nameof(GedcomPreview.Document.GenerationMember.DisplayLabel);
        var window=new Window{Title=title,Width=680,Height=520,MinWidth=380,MinHeight=300};
        DialogChrome.Attach(window,Window.GetWindow(this));
        void OpenSelected(){if(list.SelectedItem is GedcomPreview.Document.GenerationMember member){window.Close();Navigate(member.Person.Id);}}
        var open=Button(T("Μετάβαση","Go to person"),OpenSelected,true);
        list.SelectionChanged+=(_,_)=>open.IsEnabled=list.SelectedItem is GedcomPreview.Document.GenerationMember;
        list.MouseDoubleClick+=(_,_)=>OpenSelected();
        list.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){e.Handled=true;OpenSelected();}};
        CataloguePager? pager=null;
        void Render()
        {
            var pageRows=rows.Skip(pager!.Offset).Take(CataloguePager.Size).ToArray();
            list.ItemsSource=pageRows;list.SelectedIndex=pageRows.Length==0?-1:0;open.IsEnabled=pageRows.Length>0;
            pager.Update(rows.Count,pageRows.Length);
        }
        pager=new CataloguePager(Render);
        var page=Page(title,selected.DisplayLabel+" · "+T("Ελάχιστη απόσταση γενεών βάσει ρητών σχέσεων GEDCOM, όχι βιολογική πιστοποίηση.","Minimum generation distance from explicit GEDCOM relationships, not biological verification."),Row(open,Button(T("Κλείσιμο","Close"),window.Close)),pager.View);
        page.Children.Add(list);window.Content=new Border{Padding=new Thickness(16),Child=page};Render();window.ShowDialog();
    }
    private void Navigate(string id,bool remember=true)
    {
        if(_document is null)return;
        var person=_document.People.FirstOrDefault(x=>x.Id==id);if(person is null)return;
        if(_people.SelectedItem is GedcomPreview.Person selected)
        {
            if(selected.Id==id)return;
            if(remember&&_back.Count<100)_back.Push(selected.Id);
        }
        _search.Text="";_matches=_document.People.ToArray();
        int index=Array.FindIndex(_matches,p=>p.Id==id);_pager.Locate(index,_matches.Length);RenderPage(id);_people.ScrollIntoView(person);
        _backButton.IsEnabled=_back.Count>0;
    }
    private void GoBack(){if(_back.TryPop(out var id))Navigate(id,false);_backButton.IsEnabled=_back.Count>0;}
    private void Clear(){_notebook.Clear();_notes.IsEnabled=_notebookOverview.IsEnabled=_saveNotes.IsEnabled=_loadNotes.IsEnabled=_copyGedcom.IsEnabled=_editGedcom.IsEnabled=false;_back.Clear();_backButton.IsEnabled=false;_document=null;_matches=[];_pager.Reset();_pager.Update(0,0);_people.ItemsSource=null;_relations.Children.Clear();_ancestors.IsEnabled=_descendants.IsEnabled=_diagram.IsEnabled=_review.IsEnabled=_connection.IsEnabled=false;_detail.Text=_status.Text=_search.Text="";}
    public void Dispose(){if(_disposed)return;_disposed=true;Clear();}
    // Called only by the isolated application smoke renderer. Never capture
    // an open personal document or any real notebook data.
    internal void CaptureR5Evidence(string directory)
    {
        if(_disposed||_document is not null||_notebook.Count!=0)
            throw new InvalidOperationException("Synthetic render requires an empty genealogy workspace.");
        var fixture=GedcomPreview.Parse("0 HEAD\n1 GEDC\n2 VERS 7.0\n"+
            "0 @I1@ INDI\n1 NAME Synthetic /Parent/\n1 BIRT\n2 DATE 1 JAN 1901\n"+
            "0 @I2@ INDI\n1 NAME Synthetic /Child/\n1 BIRT\n2 DATE 1 JAN 1900\n"+
            "0 @I3@ INDI\n1 NAME Synthetic /Unlinked/\n"+
            "0 @F1@ FAM\n1 HUSB @I1@\n1 CHIL @I2@\n0 TRLR\n");
        try
        {
            if(!ImportPrivate("synthetic-render.ged",()=>true,_=>fixture)||
                !_notebook.TrySet("@I1@","SYNTHETIC TEST NOTE",new[]{"https://example.invalid/fixture"})||
                !_notebook.TrySet("@I2@","SYNTHETIC SECOND NOTE"))
                throw new InvalidOperationException("Cannot prepare synthetic genealogy render.");
            ShowReview(directory);ShowNotebook(directory);
        }
        finally{Clear();}
    }
    internal bool IsEnglishUi=>System.Windows.Automation.AutomationProperties.GetName(_search)=="Name";
    internal void RunSmoke()
    {
        var fixture=GedcomPreview.Parse("0 HEAD\n1 GEDC\n2 VERS 7.0\n0 @I1@ INDI\n1 NAME Fictional /Fixture/\n0 @I2@ INDI\n1 NAME Child /Fixture/\n0 @F1@ FAM\n1 HUSB @I1@\n1 CHIL @I2@\n0 TRLR\n");
        if(CreatePrivatePicker().AddToRecent||_search.IsUndoEnabled||_search.MaxLength!=GedcomPreview.MaxSearchLength||_search.SpellCheck.IsEnabled)
            throw new Exception("GEDCOM private picker/search configuration failed.");
        int reads=0;
        if(ImportPrivate("synthetic. ged",()=>false,_=>{reads++;return fixture;})||reads!=0||_document is not null)throw new Exception("GEDCOM cancellation read private data.");
        if(!ImportPrivate("synthetic.ged",()=>true,_=>{reads++;return fixture;})||reads!=1||!ReferenceEquals(_document,fixture))throw new Exception("GEDCOM consent import failed.");
        if(ImportPrivate("synthetic.ged",()=>true,_=>throw new IOException("PRIVATE_FIXTURE_PATH"))||!ReferenceEquals(_document,fixture)||_status.Text.Contains("PRIVATE_FIXTURE_PATH"))throw new Exception("GEDCOM import failure privacy failed.");
        if(ImportPrivate("synthetic.ged",()=>false,_=>{reads++;return fixture;})||reads!=1||!ReferenceEquals(_document,fixture))
            throw new Exception("GEDCOM cancellation replaced existing preview.");
        foreach(var failure in new Exception[]{new UnauthorizedAccessException("PRIVATE_FIXTURE"),new InvalidDataException("PRIVATE_FIXTURE"),new ArgumentException("PRIVATE_FIXTURE")})
            if(ImportPrivate("synthetic.ged",()=>true,_=>throw failure)||!ReferenceEquals(_document,fixture)||_status.Text.Contains("PRIVATE_FIXTURE"))
                throw new Exception("GEDCOM failure matrix privacy failed.");
        if(!_notes.IsEnabled||!_notebook.TrySet("@I1@","Synthetic session note")||
            _notebook.Get("@I1@")!="Synthetic session note"||_notebook.Get("@I2@")!="")
            throw new Exception("GEDCOM session notes isolation failed.");
        if(!_notebookOverview.IsEnabled||_notebook.Browse(fixture,"session",false,Loc.Culture).Entries.Single().Person.Id!="@I1@")
            throw new Exception("GEDCOM notebook overview failed.");
        if(ImportPrivate("synthetic.ged",()=>false,_=>throw new Exception("Cancelled note fixture read."))||
            _notebook.Count!=1)throw new Exception("Cancelled import discarded session notes.");
        if(ImportPrivate("synthetic.ged",()=>true,_=>throw new IOException("PRIVATE_FIXTURE"))||
            _notebook.Count!=1)throw new Exception("Failed import discarded session notes.");
        _search.Text=new string('x',GedcomPreview.MaxSearchLength+1);
        Refresh();
        if(_matches.Length!=2||_status.Text.Contains(_search.Text))throw new Exception("GEDCOM oversized query failed.");
        _search.Text="";
        Refresh();if(!_ancestors.IsEnabled||!_descendants.IsEnabled||_document.Generations("@I1@",false).Count!=1)throw new Exception("Genealogy generation actions failed.");if(_people.Items.Count!=2||!_detail.Text.Contains("Child"))throw new Exception("Genealogy preview failed.");
        string? opened=null;
        if(!_review.IsEnabled||Describe(GenealogyReview.Build(_document!).Findings.FirstOrDefault()??new(GenealogyReview.Kind.NoFamily,_document!.People)).Length==0)throw new Exception("Genealogy review action failed.");
        var connection=new GenealogyConnectionWindow(_document!,fixture.People[0],_=>{},Window.GetWindow(this));
        try{connection.RunSmoke("@I2@");}finally{connection.Close();}
        var diagram=new GenealogyGraphView(_document,"@I1@",id=>opened=id);
        diagram.RunSmoke();if(!_diagram.IsEnabled||opened!="@I2@")throw new Exception("Genealogy diagram navigation failed.");
        _search.Text="Child";Refresh();if(_people.Items.Count!=1||!_detail.Text.Contains("Fictional"))throw new Exception("Genealogy search failed.");
        _search.Text="";Refresh();
        Navigate("@I2@");if((_people.SelectedItem as GedcomPreview.Person)?.Id!="@I2@")throw new Exception("Relationship navigation failed.");
        GoBack();if((_people.SelectedItem as GedcomPreview.Person)?.Id!="@I1@"||_backButton.IsEnabled)throw new Exception("Genealogy back navigation failed.");
        if(!ImportPrivate("synthetic.ged",()=>true,_=>fixture)||_notebook.Count!=0)
            throw new Exception("Successful GEDCOM replacement retained notes.");
        if(!_notebook.TrySet("@I1@","Synthetic clear fixture"))throw new Exception("Cannot prepare note clear fixture.");
        _document=GedcomPreview.Parse("0 HEAD\n1 GEDC\n2 VERS 7.0\n"+string.Concat(Enumerable.Range(1,205).Select(i=>$"0 @I{i}@ INDI\n1 NAME Synthetic /{i}/\n"))+"0 @F1@ FAM\n1 HUSB @I1@\n"+string.Concat(Enumerable.Range(2,204).Select(i=>$"1 CHIL @I{i}@\n"))+"0 TRLR\n");
        Refresh();if(_pager.Total!=205||_people.Items.Count!=100)throw new Exception("Genealogy first page failed.");
        if(_detail.Text.Contains("@I205@")||!_detail.Text.Contains("154"))throw new Exception("Genealogy inline relationship budget failed.");
        if(_people.DisplayMemberPath!=nameof(GedcomPreview.Person.DisplayLabel))throw new Exception("Genealogy identity display failed.");
        Navigate("@I205@");if(_pager.Offset!=200||_people.Items.Count!=5||(_people.SelectedItem as GedcomPreview.Person)?.Id!="@I205@")throw new Exception("Genealogy cross-page navigation failed.");
        GoBack();if(_pager.Offset!=0||(_people.SelectedItem as GedcomPreview.Person)?.Id!="@I1@")throw new Exception("Genealogy cross-page back failed.");
        _pager.NextForSmoke();if(_pager.Offset!=100||_people.Items.Count!=100)throw new Exception("Genealogy next page failed.");
        _search.Text="Synthetic private query";Clear();
        if(_search.CanUndo||_search.CanRedo||_search.Text.Length!=0||_document is not null||_people.Items.Count!=0||_matches.Length!=0||
            _notebook.Count!=0||_notes.IsEnabled||_notebookOverview.IsEnabled)
            throw new Exception("GEDCOM explicit clear retained query or preview.");
        if(!ImportPrivate("synthetic.ged",()=>true,_=>{reads++;return fixture;})||reads!=2)
            throw new Exception("GEDCOM reimport after clear failed.");
        _search.Text="Another private query";
        if(!_notebook.TrySet("@I1@","Synthetic disposal fixture"))throw new Exception("Cannot prepare note disposal fixture.");
        Dispose();if(ImportPrivate("synthetic.ged",()=>throw new Exception("Disposed consent invoked."),_=>{reads++;return fixture;})||reads!=2)throw new Exception("Disposed genealogy admitted private data.");
        if(_document is not null||_matches.Length!=0||_back.Count!=0||_people.Items.Count!=0||_relations.Children.Count!=0||_detail.Text.Length!=0||_search.Text.Length!=0||_search.CanUndo||_search.CanRedo||_ancestors.IsEnabled||_descendants.IsEnabled||_diagram.IsEnabled||_notebook.Count!=0||_notes.IsEnabled)throw new Exception("Private genealogy clear failed.");
    }
}
