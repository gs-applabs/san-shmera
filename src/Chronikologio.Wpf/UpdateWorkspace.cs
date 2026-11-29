using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using Chronikologio.Core;

namespace Chronikologio.Wpf;

// Preview checks only: stable installer may still contain WinForms.
// Reuse the shared trusted-release checker; never install a mismatched package.
internal sealed class UpdateWorkspace : UserControl,IDisposable
{
    private readonly CancellationTokenSource _cancel=new();
    private readonly TextBlock _status=new(){TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,8)};
    private readonly TextBlock _notes=new(){TextWrapping=TextWrapping.Wrap};
    private readonly Button _check=new(){HorizontalAlignment=HorizontalAlignment.Left};
    private bool _disposed;
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    public UpdateWorkspace()
    {
        var panel=new StackPanel{Margin=new Thickness(20),MaxWidth=800,HorizontalAlignment=HorizontalAlignment.Left};
        panel.Children.Add(new TextBlock{Text=T("Ενημερώσεις","Updates"),FontSize=28,FontWeight=FontWeights.SemiBold});
        panel.Children.Add(new TextBlock{Text=T("Έλεγχος αποκλειστικά για επίσημο πακέτο Heritage WPF και το αντίστοιχο SHA-256. Η εγκατάσταση ενημερώσεων παραμένει ανενεργή μέχρι την πιστοποίηση της διαδρομής αναβάθμισης.","Check only for an official Heritage WPF package and its SHA-256. Update installation remains disabled until the upgrade path is certified."),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,12)});
        _check.Content=T("Έλεγχος τώρα","Check now");_check.SetResourceReference(StyleProperty,"OpsisWpfButton");_check.Click+=Check;
        panel.Children.Add(_check);panel.Children.Add(_status);panel.Children.Add(_notes);
        Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    }
    private async void Check(object sender,RoutedEventArgs e)
    {
        if(_disposed||!_check.IsEnabled)return;
        _check.IsEnabled=false;_notes.Text="";_status.Text=T("Έλεγχος…","Checking…");
        try
        {
            var current=typeof(UpdateWorkspace).Assembly.GetName().Version??new Version(2,0,0);
            var result=await new UpdateChecker(installerName:UpdateChecker.HeritageInstallerName).CheckAsync(current,manual:true,ct:_cancel.Token);
            if(_disposed)return;
            _status.Text=result.Outcome switch
            {
                UpdateOutcome.Available=>T("Διαθέσιμη έκδοση: ","Available release: ")+result.Update!.Tag,
                UpdateOutcome.UpToDate=>T("Δεν βρέθηκε νεότερη σταθερή έκδοση.","No newer stable release found."),
                UpdateOutcome.NoInstaller=>T("Δεν βρέθηκε αξιόπιστο πακέτο εγκατάστασης.","No trusted installer package found."),
                _=>T("Δεν ολοκληρώθηκε ο έλεγχος.","Check could not complete.")
            };
            if(result.Update is { } info)_notes.Text=info.Notes.Length>12000?info.Notes[..12000]:info.Notes;
        }
        catch(Exception ex) when(ex is IOException or HttpRequestException or OperationCanceledException or UnauthorizedAccessException)
        {if(!_disposed)_status.Text=T("Αδυναμία ελέγχου.","Check unavailable.");}
        finally{if(!_disposed)_check.IsEnabled=true;}
    }
    public void Dispose(){if(_disposed)return;_disposed=true;_check.Click-=Check;_cancel.Cancel();_cancel.Dispose();}
}
