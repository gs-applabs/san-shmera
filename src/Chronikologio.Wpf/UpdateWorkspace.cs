using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using Chronikologio.Core;

namespace Chronikologio.Wpf;

// Only official stable Heritage assets. Launch is deliberately not exposed until upgrade certification.
internal sealed class UpdateWorkspace : UserControl,IDisposable
{
    private CancellationTokenSource? _work;
    private UpdateInfo? _offer;
    private UpdateInstaller.VerifiedDownload? _verified;
    private readonly TextBlock _status=new(){TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,8)};
    private readonly TextBlock _notes=new(){TextWrapping=TextWrapping.Wrap};
    private readonly TextBox _verifiedPath=new(){IsReadOnly=true,TextWrapping=TextWrapping.Wrap,Visibility=Visibility.Collapsed};
    private readonly ProgressBar _progress=new(){Minimum=0,Maximum=100,Height=12,Visibility=Visibility.Collapsed,Margin=new Thickness(0,8,0,8)};
    private readonly Button _check=new(),_download=new(){IsEnabled=false},_cancel=new(){IsEnabled=false},_copy=new(){IsEnabled=false};
    private bool _disposed;
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    private static string Folder=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Chronikologio","WpfPreview","update");
    public UpdateWorkspace()
    {
        var panel=new StackPanel{Margin=new Thickness(20),MaxWidth=800,HorizontalAlignment=HorizontalAlignment.Left};
        panel.Children.Add(new TextBlock{Text=T("Ενημερώσεις","Updates"),FontSize=28,FontWeight=FontWeights.SemiBold});
        panel.Children.Add(new TextBlock{Text=T("Επίσημο πακέτο Heritage WPF και SHA-256. Η λήψη είναι προαιρετική. Η εκτέλεση εγκαταστάτη από εδώ παραμένει ανενεργή έως την πιστοποίηση αναβάθμισης.","Official Heritage WPF package and SHA-256. Download is optional. Launch from here remains disabled until upgrade certification."),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,12)});
        _check.Content=T("Έλεγχος τώρα","Check now");_download.Content=T("Λήψη και επαλήθευση","Download and verify");_cancel.Content=T("Ακύρωση","Cancel");_copy.Content=T("Αντιγραφή διαδρομής","Copy path");
        var row=new WrapPanel();
        foreach(var b in new[]{_check,_download,_cancel,_copy}){b.SetResourceReference(StyleProperty,"OpsisWpfButton");b.Margin=new Thickness(0,0,8,6);row.Children.Add(b);}
        _check.Click+=Check;_download.Click+=Download;_cancel.Click+=Cancel;_copy.Click+=CopyPath;
        _verifiedPath.SetResourceReference(StyleProperty,"OpsisWpfTextBox");
        System.Windows.Automation.AutomationProperties.SetName(_verifiedPath,T("Επαληθευμένο αρχείο","Verified file"));
        System.Windows.Automation.AutomationProperties.SetName(_progress,T("Πρόοδος λήψης","Download progress"));
        panel.Children.Add(row);panel.Children.Add(_progress);panel.Children.Add(_status);panel.Children.Add(_verifiedPath);panel.Children.Add(_notes);
        Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    }
    private CancellationTokenSource Begin()
    {
        var cts=new CancellationTokenSource();_work=cts;_check.IsEnabled=_download.IsEnabled=false;_cancel.IsEnabled=true;_copy.IsEnabled=false;return cts;
    }
    private void End(CancellationTokenSource cts)
    {
        if(ReferenceEquals(_work,cts))_work=null;
        cts.Dispose();
        if(!_disposed){_check.IsEnabled=true;_download.IsEnabled=_offer is not null;_cancel.IsEnabled=false;_copy.IsEnabled=_verified is not null;_progress.Visibility=Visibility.Collapsed;}
    }
    private void Cancel(object sender,RoutedEventArgs e)=>_work?.Cancel();
    private void CopyPath(object sender,RoutedEventArgs e)
    {
        if(_disposed||_work is not null||_verified is not { } result)return;
        if(!File.Exists(result.Path)){_verified=null;_copy.IsEnabled=false;_verifiedPath.Visibility=Visibility.Collapsed;_status.Text=T("Το αρχείο δεν υπάρχει πλέον.","The file is no longer available.");return;}
        try{Clipboard.SetText(result.Path);_status.Text=T("Η διαδρομή αντιγράφηκε.","Path copied.");}
        catch(System.Runtime.InteropServices.ExternalException){_status.Text=T("Το πρόχειρο δεν είναι διαθέσιμο.","Clipboard unavailable.");}
    }
    private async void Check(object sender,RoutedEventArgs e)
    {
        if(_disposed||_work is not null)return;
        _offer=null;_verified=null;_verifiedPath.Text="";_verifiedPath.Visibility=Visibility.Collapsed;_notes.Text="";
        var cts=Begin();_status.Text=T("Έλεγχος…","Checking…");
        try
        {
            var current=typeof(UpdateWorkspace).Assembly.GetName().Version??new Version(2,0,0);
            var result=await new UpdateChecker(installerName:UpdateChecker.HeritageInstallerName).CheckAsync(current,manual:true,ct:cts.Token);
            if(_disposed)return;
            cts.Token.ThrowIfCancellationRequested();
            _offer=result.Outcome==UpdateOutcome.Available?result.Update:null;
            _status.Text=result.Outcome switch
            {
                UpdateOutcome.Available=>T("Διαθέσιμη έκδοση: ","Available release: ")+result.Update!.Tag,
                UpdateOutcome.UpToDate=>T("Δεν βρέθηκε νεότερη σταθερή έκδοση.","No newer stable release found."),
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
    private async void Download(object sender,RoutedEventArgs e)
    {
        if(_disposed||_work is not null||_offer is not { } info)return;
        _verified=null;var cts=Begin();_verifiedPath.Visibility=Visibility.Collapsed;_verifiedPath.Text="";_progress.Value=0;_progress.Visibility=Visibility.Visible;
        _status.Text=T("Λήψη και επαλήθευση…","Downloading and verifying…");
        try
        {
            var progress=new Progress<int>(value=>{if(!_disposed&&ReferenceEquals(_work,cts))_progress.Value=value;});
            var result=await new UpdateInstaller(installerName:UpdateChecker.HeritageInstallerName).DownloadVerifiedAsync(info,Folder,progress,cts.Token);
            if(_disposed)return;
            cts.Token.ThrowIfCancellationRequested();
            _verified=result;_verifiedPath.Text=result.Path+"\nSHA-256: "+result.Sha256;_verifiedPath.Visibility=Visibility.Visible;
            _status.Text=T("Το SHA-256 επαληθεύτηκε. Δεν εκτελέστηκε εγκατάσταση.","SHA-256 verified. No installation was launched.");
        }
        catch(OperationCanceledException){if(!_disposed)_status.Text=T("Ακυρώθηκε.","Cancelled.");}
        catch(UpdateException ex){if(!_disposed)_status.Text=cts.IsCancellationRequested?T("Ακυρώθηκε.","Cancelled."):T("Αποτυχία επαλήθευσης ή λήψης: ","Download or verification failed: ")+ex.Failure;}
        catch(Exception ex) when(ex is IOException or HttpRequestException or UnauthorizedAccessException)
        {if(!_disposed)_status.Text=T("Αδυναμία λήψης.","Download unavailable.");}
        finally{End(cts);}
    }
    public void Dispose()
    {
        if(_disposed)return;_disposed=true;_check.Click-=Check;_download.Click-=Download;_cancel.Click-=Cancel;_copy.Click-=CopyPath;_work?.Cancel();
    }
}
