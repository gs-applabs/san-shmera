using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using Chronikologio.Core;
using static Chronikologio.Wpf.WorkspaceUi;

namespace Chronikologio.Wpf;

// Local, explicit diagnostics: no private entries, user names, paths, network or background polling.
internal sealed class DiagnosticsWorkspace : UserControl
{
    internal bool HasLibrary{get;}
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    public DiagnosticsWorkspace(DayStore store,string theme)
    {
        HasLibrary=store.DayCount>0&&store.Errors.Count==0;
        var packed=File.Exists(Path.Combine(store.DataRoot,"media.pack"));
        var version=typeof(DiagnosticsWorkspace).Assembly.GetName().Version;
        var report=string.Join("\n",new[]{
            "Chronikologio Heritage · "+version,
            RuntimeInformation.FrameworkDescription+" · "+RuntimeInformation.ProcessArchitecture,
            T("Περιοχή","Region")+": "+store.Region,
            T("Γλώσσα","Language")+": "+Loc.Language,
            T("Θέμα","Theme")+": "+theme,
            T("Ημέρες βιβλιοθήκης","Library days")+": "+store.DayCount,
            T("Σφάλματα φόρτωσης","Load errors")+": "+store.Errors.Count,
            T("Μορφή πολυμέσων","Media format")+": "+(packed?T("Συμπιεσμένη","Packed"):T("Αρχεία","Loose files"))
        });
        var status=Text();
        var copy=Button(T("Αντιγραφή διαγνωστικών","Copy diagnostics"),()=>{try{Clipboard.SetText(report);status.Text=T("Αντιγράφηκαν.","Copied.");}catch(System.Runtime.InteropServices.ExternalException){status.Text=T("Μη διαθέσιμο πρόχειρο.","Clipboard unavailable.");}},true);
        var page=Page(T("Διαγνωστικά εφαρμογής","Application diagnostics"),T("Τοπική αναφορά χωρίς προσωπικές εγγραφές ή διαδρομές αρχείων. Δεν αποστέλλεται αυτόματα.","Local report without personal entries or file paths. Nothing is sent automatically."),Row(copy),status);
        var details=Text(report,16);details.LineHeight=26;page.Children.Add(Card(Scroll(details)));Content=page;
    }
}
