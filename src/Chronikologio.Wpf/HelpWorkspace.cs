using System.Windows;
using System.Windows.Controls;
using Chronikologio.Core;

namespace Chronikologio.Wpf;

internal sealed class HelpWorkspace : UserControl
{
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    public HelpWorkspace()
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
        Add(T("Πλοήγηση και αναζήτηση","Navigation and search"),T("Ctrl+K: καθολική αναζήτηση. Ctrl+F: αναζήτηση στην ημέρα. Ctrl+R: λειτουργία ανάγνωσης. Ctrl+M: εμφάνιση ή απόκρυψη πλοήγησης. Ctrl+Home: σημερινή ημερομηνία. F1: βοήθεια. Esc: επιστροφή από ενότητα στην ημερήσια προβολή.","Ctrl+K: global search. Ctrl+F: search the day. Ctrl+R: reading mode. Ctrl+M: toggle navigation. Ctrl+Home: today's date. F1: help. Esc: return from a workspace to the daily view."));
        Add(T("Προσωπικά δεδομένα","Private data"),T("Το προσωπικό ημερολόγιο διατηρείται σε χωριστό τοπικό αρχείο. Η δημόσια βιβλιοθήκη είναι μόνο ανάγνωσης. Χρησιμοποιήστε τα διαθέσιμα εργαλεία αντιγράφων ασφαλείας πριν από αλλαγές εγκατάστασης.","The personal calendar is kept in a separate local file. The public library is read-only. Use the available backup tools before installation changes."));
        Add(T("Πηγές και εικόνες","Sources and images"),T("Ελέγχετε την τεκμηρίωση και την καταγεγραμμένη άδεια κάθε εικόνας. Η καταγραφή δεν ισοδυναμεί με ολοκληρωμένο έλεγχο δικαιωμάτων.","Check the evidence and recorded license for each image. Recorded attribution does not mean rights review is complete."));
        var version=System.Reflection.CustomAttributeExtensions.GetCustomAttribute<System.Reflection.AssemblyInformationalVersionAttribute>(typeof(HelpWorkspace).Assembly)?.InformationalVersion.Split('+')[0]??"2.0.0";
        Add(T("Ενημερώσεις και εμφάνιση","Updates and appearance"),T("Ο έλεγχος στην εκκίνηση ενεργοποιείται προαιρετικά και γίνεται το πολύ μία φορά ανά 24 ώρες. Δεν εγκαθιστά αυτόματα ενημερώσεις. Η επαναφορά εμφάνισης διατηρεί τις επιλογές γλώσσας, χώρας, ροής και προσωπικά δεδομένα.","Optional startup checks run at most once per 24 hours. Updates are never installed automatically. Appearance reset preserves language, country, feed preferences and private data."));
        Add(T("Σχετικά με την έκδοση","About this version"),version+" · "+T("Heritage WPF 2.0 — έκδοση προεπισκόπησης. Ο εγκαταστάτης και η αναβάθμιση alpha.1 → alpha.2 έχουν περάσει τις αυτοματοποιημένες δοκιμές. Εκκρεμεί πλήρης ισοδυναμία και δοκιμή ενημέρωσης από δημοσιευμένο release.","Heritage WPF 2.0 — preview. Installer and alpha.1 to alpha.2 upgrade passed automated tests. Full parity and update from a published release remain pending."));
        Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    }
}
