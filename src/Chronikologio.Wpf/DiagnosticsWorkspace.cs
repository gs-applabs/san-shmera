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
    private static string IntegrityLabel(CulturalPack.IntegrityState state)=>state switch
    {
        CulturalPack.IntegrityState.Verified=>T("Ταύτιση SHA-256","SHA-256 matches"),
        CulturalPack.IntegrityState.MissingManifest=>T("Λείπει manifest","Manifest missing"),
        CulturalPack.IntegrityState.InvalidManifest=>T("Μη έγκυρο manifest","Invalid manifest"),
        CulturalPack.IntegrityState.NotDeclared=>T("Δεν δηλώνεται","Not declared"),
        CulturalPack.IntegrityState.MissingFile=>T("Λείπει αρχείο","File missing"),
        _=>T("Αποτυχία ακεραιότητας / πρόσβασης","Integrity / access failure")
    };
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    public DiagnosticsWorkspace(DayStore store,string theme,string? culturalRoot=null)
    {
        HasLibrary=store.DayCount>0&&store.Errors.Count==0;
        var packed=File.Exists(Path.Combine(store.DataRoot,"media.pack"));
        var version=typeof(DiagnosticsWorkspace).Assembly.GetName().Version;
        var report=string.Join("\n",new[]{
            "Χρονικολόγιο · "+version,
            RuntimeInformation.FrameworkDescription+" · "+RuntimeInformation.ProcessArchitecture,
            T("Περιοχή","Region")+": "+store.Region,
            T("Γλώσσα","Language")+": "+Loc.Language,
            T("Θέμα","Theme")+": "+theme,
            T("Ημέρες βιβλιοθήκης","Library days")+": "+store.DayCount,
            T("Σφάλματα φόρτωσης","Load errors")+": "+store.Errors.Count,
            T("Μορφή πολυμέσων","Media format")+": "+(packed?T("Συμπιεσμένη","Packed"):T("Αρχεία","Loose files"))
        });
        var status=Text();var packReport="";
        var details=Text(report,16);details.LineHeight=26;
        var copy=Button(T("Αντιγραφή διαγνωστικών","Copy diagnostics"),()=>{try{Clipboard.SetText(report+packReport);status.Text=T("Αντιγράφηκαν.","Copied.");}catch(System.Runtime.InteropServices.ExternalException){status.Text=T("Μη διαθέσιμο πρόχειρο.","Clipboard unavailable.");}},true);
        Button? inspect=null;
        inspect=Button(T("Έλεγχος πολιτιστικού πακέτου","Check cultural pack"),async ()=>
        {
            if(culturalRoot is null||inspect is null)return;
            inspect.IsEnabled=false;packReport="";details.Text=report;
            status.Text=T("Έλεγχος τοπικών αρχείων…","Checking local files…");
            try
            {
                var result=await System.Threading.Tasks.Task.Run(()=>CulturalPack.Inspect(culturalRoot));
                if(!IsLoaded)return;
                packReport="\n\n"+T("Ακεραιότητα πολιτιστικού πακέτου","Cultural pack integrity")+" · "+result.Verified+"/"+result.Rows.Count+"\n"+
                    string.Join("\n",result.Rows.Select(r=>r.Name+" · "+IntegrityLabel(r.State)))+"\n"+
                    T("Έλεγχος bytes/SHA-256, όχι έγκριση δικαιωμάτων, εικόνων ή ιστορικής ακρίβειας.",
                      "Byte/SHA-256 check, not approval of rights, images or historical accuracy.");
                details.Text=report+packReport;status.Text=T("Ο έλεγχος ολοκληρώθηκε.","Check completed.");
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
            {if(IsLoaded)status.Text=T("Ο έλεγχος δεν ολοκληρώθηκε.","Check did not complete.");}
            finally{inspect.IsEnabled=culturalRoot is not null;}
        });
        inspect.IsEnabled=culturalRoot is not null;
        var page=Page(T("Διαγνωστικά εφαρμογής","Application diagnostics"),T("Τοπική αναφορά χωρίς προσωπικές εγγραφές ή διαδρομές αρχείων. Δεν αποστέλλεται αυτόματα.","Local report without personal entries or file paths. Nothing is sent automatically."),Row(copy,inspect),status);
        page.Children.Add(Card(Scroll(details)));Content=page;
    }
}
