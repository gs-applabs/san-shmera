using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using Chronikologio.Core;

namespace Chronikologio.Wpf;

// Only official Heritage channel assets. One button does the whole update, after the user confirms:
// download, SHA-256, a second check just before the start, then the setup closes the program and opens it again.
internal sealed class UpdateWorkspace : UserControl,IDisposable
{
    private CancellationTokenSource? _work;
    private UpdateInfo? _offer;
    private readonly Func<bool> _unsaved;
    private readonly TextBlock _status=new(){TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,8)};
    private readonly TextBlock _notes=new(){TextWrapping=TextWrapping.Wrap};
    private readonly ProgressBar _progress=new(){Minimum=0,Maximum=100,Height=12,Visibility=Visibility.Collapsed,Margin=new Thickness(0,8,0,8)};
    private readonly Button _check=new(),_update=new(){IsEnabled=false},_page=new(){IsEnabled=false},_skip=new(){IsEnabled=false},_cancel=new(){IsEnabled=false};
    private bool _disposed;
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    private static string Folder=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Chronikologio","WpfPreview","update");
    internal static string CurrentTag=>System.Reflection.CustomAttributeExtensions.GetCustomAttribute<System.Reflection.AssemblyInformationalVersionAttribute>(typeof(UpdateWorkspace).Assembly)?.InformationalVersion??"";
    public UpdateWorkspace(UpdateInfo? initialOffer=null,Func<bool>? unsaved=null)
    {
        _unsaved=unsaved??(()=>false);
        var panel=new StackPanel{Margin=new Thickness(20),MaxWidth=800,HorizontalAlignment=HorizontalAlignment.Left};
        panel.Children.Add(new TextBlock{Text=T("Ενημερώσεις","Updates"),FontSize=28,FontWeight=FontWeights.SemiBold});
        panel.Children.Add(new TextBlock{Text=T("Τρέχουσα έκδοση: ","Current version: ")+CurrentTag.Split('+')[0],Margin=new Thickness(0,8,0,0)});
        panel.Children.Add(new TextBlock{Text=T("Η «Ενημέρωση» κατεβάζει το επίσημο πακέτο από το GitHub, ελέγχει το SHA-256 και το εγκαθιστά. Το πρόγραμμα κλείνει και ανοίγει ξανά.","“Update” downloads the official package from GitHub, checks its SHA-256 and installs it. The program closes and opens again."),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,12)});
        _check.Content=T("Έλεγχος τώρα","Check now");_update.Content=T("Ενημέρωση","Update");_page.Content=T("Σημειώσεις έκδοσης","Release notes");_skip.Content=T("Παράλειψη έκδοσης","Skip this version");_cancel.Content=T("Ακύρωση","Cancel");
        var row=new WrapPanel();
        foreach(var b in new[]{_check,_update,_page,_skip,_cancel}){b.SetResourceReference(StyleProperty,"OpsisWpfButton");b.Margin=new Thickness(0,0,8,6);row.Children.Add(b);}
        _check.Click+=Check;_update.Click+=Update;_page.Click+=OpenPage;_skip.Click+=Skip;_cancel.Click+=Cancel;
        System.Windows.Automation.AutomationProperties.SetName(_progress,T("Πρόοδος λήψης","Download progress"));
        panel.Children.Add(row);panel.Children.Add(_progress);panel.Children.Add(_status);panel.Children.Add(_notes);
        Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        if(initialOffer is not null){_offer=initialOffer;Enable();_status.Text=Offered(initialOffer);_notes.Text=Short(initialOffer.Notes);}
    }
    private static string Offered(UpdateInfo info)=>T("Διαθέσιμη έκδοση: ","Available release: ")+info.Tag;
    private static string Short(string notes)=>notes.Length>12000?notes[..12000]:notes;
    private void Enable()
    {
        _check.IsEnabled=true;_cancel.IsEnabled=false;_update.IsEnabled=_skip.IsEnabled=_offer is not null;
        _page.IsEnabled=_offer is { } info&&UpdateChecker.IsTrustedReleasePage(info.PageUrl);
    }
    private CancellationTokenSource Begin()
    {
        var cts=new CancellationTokenSource();_work=cts;_check.IsEnabled=_update.IsEnabled=_page.IsEnabled=_skip.IsEnabled=false;_cancel.IsEnabled=true;return cts;
    }
    private void End(CancellationTokenSource cts)
    {
        if(ReferenceEquals(_work,cts))_work=null;
        cts.Dispose();
        if(!_disposed){Enable();_progress.Visibility=Visibility.Collapsed;}
    }
    private void Cancel(object sender,RoutedEventArgs e)=>_work?.Cancel();
    private void OpenPage(object sender,RoutedEventArgs e)
    {
        if(_offer is not { } info||!UpdateChecker.IsTrustedReleasePage(info.PageUrl))return;
        try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(info.PageUrl){UseShellExecute=true});}
        catch(System.ComponentModel.Win32Exception){_status.Text=T("Δεν άνοιξε ο περιηγητής.","The browser did not open.");}
    }
    private void Skip(object sender,RoutedEventArgs e)
    {
        if(_work is not null||_offer is not { } info)return;
        new UpdateChecker(installerName:UpdateChecker.HeritageInstallerName).Skip(info.Tag);
        _offer=null;_notes.Text="";Enable();_status.Text=T("Η έκδοση δεν θα προταθεί ξανά αυτόματα: ","This release will not be offered automatically again: ")+info.Tag;
    }
    internal bool InitialActionsSafe=>!_update.IsEnabled&&!_page.IsEnabled&&!_skip.IsEnabled&&_check.IsEnabled;
    private async void Check(object sender,RoutedEventArgs e)
    {
        if(_disposed||_work is not null)return;
        _offer=null;_notes.Text="";
        var cts=Begin();_status.Text=T("Έλεγχος…","Checking…");
        try
        {
            var result=await new UpdateChecker(installerName:UpdateChecker.HeritageInstallerName).CheckHeritageAsync(CurrentTag,manual:true,ct:cts.Token);
            if(_disposed)return;
            cts.Token.ThrowIfCancellationRequested();
            _offer=result.Outcome==UpdateOutcome.Available?result.Update:null;
            _status.Text=result.Outcome switch
            {
                UpdateOutcome.Available=>Offered(result.Update!),
                UpdateOutcome.UpToDate=>T("Δεν βρέθηκε νεότερη έκδοση Heritage στις πρόσφατες δημοσιεύσεις.","No newer Heritage release found among recent releases."),
                UpdateOutcome.NoInstaller=>T("Δεν βρέθηκε αξιόπιστο πακέτο Heritage.","No trusted Heritage package found."),
                _=>T("Δεν ολοκληρώθηκε ο έλεγχος.","Check could not complete.")
            };
            if(_offer is { } info)_notes.Text=info.Notes.Length>12000?info.Notes[..12000]:info.Notes;
        }
        catch(OperationCanceledException){if(!_disposed)_status.Text=T("Ακυρώθηκε.","Cancelled.");}
        catch(Exception ex) when(ex is IOException or HttpRequestException or UnauthorizedAccessException)
        {if(!_disposed)_status.Text=T("Αδυναμία ελέγχου.","Check unavailable.");}
        finally{End(cts);}
    }
    private async void Update(object sender,RoutedEventArgs e)
    {
        if(_disposed||_work is not null||_offer is not { } info)return;
        if(_unsaved()){_status.Text=T("Αποθηκεύστε πρώτα τις αλλαγές στο προσωπικό ημερολόγιο.","Save the personal calendar changes first.");return;}
        var confirm=T("Λήψη και εγκατάσταση της έκδοσης ","Download and install release ")+info.Tag+";\n"+T("Το Χρονικολόγιο θα κλείσει και θα ανοίξει ξανά. Θα ζητηθούν δικαιώματα διαχειριστή. Το πακέτο μπορεί να μην έχει ψηφιακή υπογραφή· ελέγχεται το SHA-256.","Chronikologio will close and open again. Administrator rights will be requested. The package may be unsigned; its SHA-256 is checked.");
        if(AppMessage.Show(Window.GetWindow(this),confirm,T("Ενημέρωση","Update"),MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        var cts=Begin();_progress.Value=0;_progress.Visibility=Visibility.Visible;
        _status.Text=T("Λήψη και επαλήθευση…","Downloading and verifying…");
        try
        {
            var progress=new Progress<int>(value=>{if(!_disposed&&ReferenceEquals(_work,cts)){_progress.Value=value;if(value<100)_status.Text=T("Λήψη… ","Downloading… ")+value+"%";}});
            var download=await new UpdateInstaller(installerName:UpdateChecker.HeritageInstallerName).DownloadVerifiedAsync(info,Folder,progress,cts.Token);
            if(_disposed)return;
            cts.Token.ThrowIfCancellationRequested();
            if(_unsaved()){_status.Text=T("Αποθηκεύστε πρώτα τις αλλαγές στο προσωπικό ημερολόγιο.","Save the personal calendar changes first.");return;}
            _cancel.IsEnabled=false;_status.Text=T("Εκκίνηση της εγκατάστασης…","Starting the setup…");
            var log=Path.Combine(Folder,"last-install.log");
            var launched=await Task.Run(()=>UpdateInstaller.LaunchVerified(download,expectedInstallerName:UpdateChecker.HeritageInstallerName,logPath:Path.Combine(Folder,"last-update.log"),arguments:UpdateInstaller.UnattendedArguments(log)));
            if(_disposed)return;
            _status.Text=launched?T("Η εγκατάσταση ξεκίνησε. Το πρόγραμμα θα κλείσει και θα ανοίξει ξανά.","The setup has started. The program will close and open again."):T("Ο εγκαταστάτης απορρίφθηκε. Δοκιμάστε ξανά.","The installer was rejected. Try again.");
        }
        catch(OperationCanceledException){if(!_disposed)_status.Text=T("Ακυρώθηκε.","Cancelled.");}
        catch(UpdateException ex){if(!_disposed)_status.Text=cts.IsCancellationRequested?T("Ακυρώθηκε.","Cancelled."):ex.Failure==UpdateFailure.HashMismatch?T("Η λήψη απορρίφθηκε: το αρχείο δεν ταιριάζει με το SHA-256 και δεν εκτελέστηκε.","Download rejected: the file does not match its SHA-256 and was not run."):T("Αποτυχία λήψης ή επαλήθευσης: ","Download or verification failed: ")+ex.Failure;}
        catch(Exception ex) when(ex is IOException or HttpRequestException or UnauthorizedAccessException or System.ComponentModel.Win32Exception or InvalidOperationException)
        {if(!_disposed)_status.Text=T("Η ενημέρωση δεν ολοκληρώθηκε.","The update did not complete.");}
        finally{End(cts);}
    }
    public void Dispose()
    {
        if(_disposed)return;_disposed=true;_check.Click-=Check;_update.Click-=Update;_page.Click-=OpenPage;_skip.Click-=Skip;_cancel.Click-=Cancel;_work?.Cancel();
    }
}
