using System.Windows;
using System.Windows.Controls;
using Chronikologio.Core;

namespace Chronikologio.Wpf;

internal sealed class HelpWorkspace : UserControl
{
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    public HelpWorkspace(Action? welcome=null)
    {
        var panel=new StackPanel{Margin=new Thickness(20),MaxWidth=850,HorizontalAlignment=HorizontalAlignment.Left};
        void Add(string title,string body)
        {
            var heading=new TextBlock{Text=title,FontSize=19,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,16,0,6),TextWrapping=TextWrapping.Wrap};
            heading.SetResourceReference(TextBlock.ForegroundProperty,"OpsisAccentBrush");
            panel.Children.Add(heading);
            panel.Children.Add(new TextBlock{Text=body,TextWrapping=TextWrapping.Wrap,LineHeight=24});
        }
        Add(T("Οδηγός Χρονολογίου","Chronikologio guide"),T("Η ημερήσια επισκόπηση συνδέει γεγονότα, εορτές και πρόσωπα με την επιλεγμένη ημερομηνία. Επιλέξτε καταχώριση για τις λεπτομέρειες και την τεκμηρίωση.","The daily overview connects events, feasts and people with the selected date. Select a record for details and evidence."));
        if(welcome is not null)
        {
            var again=new Button{Content=T("Οδηγός καλωσορίσματος","Welcome guide"),HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,10,0,0)};
            again.SetResourceReference(StyleProperty,"OpsisWpfButton");System.Windows.Automation.AutomationProperties.SetAutomationId(again,"help.welcome");
            again.Click+=(_,_)=>welcome();panel.Children.Add(again);
        }
        Add(T("Η αρχική σελίδα","The home page"),T("Καρτέλες και χρωματιστά φίλτρα διαλέγουν τι βλέπετε. Η γραμμή ετών έχει βέλη ‹ ›. Πατήστε μια κάρτα για το πλαϊνό πάνελ ανάγνωσης· το πλάτος του αλλάζει με σύρσιμο. Δίπλα υπάρχουν ο μήνας και τα ονόματα που εορτάζουν.","Tabs and coloured filters choose what you see. The year timeline has ‹ › arrows. Select a card for the side reading panel; drag its edge to resize it. The month and today's names are beside it."));
        Add(T("Ρυθμίσεις","Settings"),T("Το γρανάζι ανοίγει τις ρυθμίσεις: κατηγορίες αριστερά και αναζήτηση επάνω. Ο έλεγχος ενημερώσεων, η ροή και τα διαγνωστικά ανοίγουν μέσα στην ίδια σελίδα. Το εικονίδιο ήλιου αλλάζει φωτεινό και σκοτεινό θέμα.","The gear opens Settings: categories on the left and a search field at the top. Update check, feed and diagnostics open inside the same page. The sun icon switches between light and dark."));
        Add(T("Πλοήγηση και αναζήτηση","Navigation and search"),T("Το πεδίο επάνω αναζητά σε όλη τη βιβλιοθήκη και το μικρό βέλος διαλέγει κατηγορία. Το «Πίσω» σας γυρίζει από όπου ήρθατε. Ctrl+K: καθολική αναζήτηση. Ctrl+F: αναζήτηση στην ημέρα. Ctrl+R: λειτουργία ανάγνωσης. Ctrl+M: εμφάνιση ή απόκρυψη πλοήγησης. Ctrl+T: επόμενο θέμα. Ctrl+Home: σημερινή ημερομηνία. Ctrl+,: ρυθμίσεις. Ctrl+1: εργαλεία ημερολογίου. Ctrl+2: αστρονομία. Ctrl+3: προσωπικό ημερολόγιο. Ctrl+4: ιστορική βιβλιοθήκη. F1: βοήθεια. Esc: επιστροφή από ενότητα στην ημερήσια προβολή.","The field at the top searches the whole library and the small arrow picks a category. “Back” returns you to where you came from. Ctrl+K: global search. Ctrl+F: search the day. Ctrl+R: reading mode. Ctrl+M: toggle navigation. Ctrl+T: next theme. Ctrl+Home: today's date. Ctrl+,: settings. Ctrl+1: calendar tools. Ctrl+2: astronomy. Ctrl+3: personal calendar. Ctrl+4: history library. F1: help. Esc: return from a workspace to the daily view."));
        Add(T("Προσωπικά δεδομένα","Private data"),T("Το προσωπικό ημερολόγιο διατηρείται σε χωριστό τοπικό αρχείο. Η δημόσια βιβλιοθήκη είναι μόνο ανάγνωσης. Χρησιμοποιήστε πλήρες αντίγραφο ασφαλείας JSON με ICS πριν από αλλαγές εγκατάστασης. Τα αντίγραφα περιέχουν μη κρυπτογραφημένα ιδιωτικά δεδομένα. Αν διακοπεί μια εισαγωγή πλήρους backup, συνεχίστε από τη συγχώνευση πλήρους backup στο προσωπικό ημερολόγιο.","The personal calendar is kept in a separate local file. The public library is read-only. Use a full JSON backup with ICS before installation changes. Backups contain unencrypted private data. If a full backup import is interrupted, resume it using the full backup merge action in the personal calendar."));
        Add(T("Πηγές και εικόνες","Sources and images"),T("Ελέγχετε την τεκμηρίωση και την καταγεγραμμένη άδεια κάθε εικόνας. Η καταγραφή δεν ισοδυναμεί με ολοκληρωμένο έλεγχο δικαιωμάτων.","Check the evidence and recorded license for each image. Recorded attribution does not mean rights review is complete."));
        var version=System.Reflection.CustomAttributeExtensions.GetCustomAttribute<System.Reflection.AssemblyInformationalVersionAttribute>(typeof(HelpWorkspace).Assembly)?.InformationalVersion.Split('+')[0]??"2.0.0";
        Add(T("Θέμα Windows","Windows theme"),T("Η επιλογή Όπως τα Windows χρησιμοποιεί το φωτεινό ή σκοτεινό θέμα Opsis ανάλογα με τη ρύθμιση των Windows. Επανελέγχεται όταν επιστρέφετε στο παράθυρο, χωρίς χρονοδιακόπτη.","Follow Windows uses the light or dark Opsis palette according to Windows preferences. It refreshes when you return to the window, without polling."));
        Add(T("Ενημερώσεις και εμφάνιση","Updates and appearance"),T("Ο έλεγχος στην εκκίνηση ενεργοποιείται προαιρετικά και γίνεται το πολύ μία φορά ανά 24 ώρες. Τίποτα δεν εγκαθίσταται χωρίς εσάς: με το «Ενημέρωση» και την επιβεβαίωσή σας γίνονται λήψη, έλεγχος SHA-256 και εγκατάσταση, και το πρόγραμμα ανοίγει ξανά. Η επαναφορά εμφάνισης διατηρεί τις επιλογές γλώσσας, χώρας, ροής και προσωπικά δεδομένα.","Optional startup checks run at most once per 24 hours. Nothing is installed without you: “Update” and your confirmation download, check the SHA-256, install and reopen the program. Appearance reset preserves language, country, feed preferences and private data."));
        Add(T("Σχετικά με την έκδοση","About this version"),version+" · "+T("Heritage WPF 2.0 — έκδοση προεπισκόπησης. Οι αυτοματοποιημένες δοκιμές εγκατάστασης, αναβάθμισης και ανάκτησης προσωπικών αρχείων ελέγχουν τη βάση ανάπτυξης. Εκκρεμούν η τελική αποδοχή της εφαρμογής και η δοκιμή ενημέρωσης από δημοσιευμένο release.","Heritage WPF 2.0 — preview. Automated install, upgrade and private-file recovery tests validate the development baseline. Final application acceptance and update from a published release remain pending."));
        Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    }
}
