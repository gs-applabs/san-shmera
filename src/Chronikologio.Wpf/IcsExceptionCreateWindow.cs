using System.IO;
using System.Windows;
using System.Windows.Controls;
using Chronikologio.Core;
using Chronikologio.Ics;
using static Chronikologio.Wpf.WorkspaceUi;

namespace Chronikologio.Wpf;

internal sealed class IcsExceptionCreateWindow : Window
{
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    private readonly string _source;
    private readonly DateOnly _from,_through;
    private readonly ListBox _masters=List(T("Επαναλαμβανόμενα γεγονότα","Recurring events"));
    private readonly TextBox _identity=Input("RECURRENCE-ID",16,260),_start=Input("DTSTART",16,260),_end=Input("DTEND",16,260);
    private readonly ComboBox _status=Combo(T("Κατάσταση","Status"),new[]{"","CONFIRMED","TENTATIVE","CANCELLED"},200);
    private readonly CheckBox _future=new(){Content=T("Αυτή και οι επόμενες εμφανίσεις","This and future occurrences")};
    private readonly TextBlock _message=Text();
    private readonly Button _apply;
    internal string? Candidate{get;private set;}
    public IcsExceptionCreateWindow(Window? owner,string source,DateOnly from,DateOnly through)
    {
        _source=source;_from=from;_through=through;
        Title=T("Νέα εξαίρεση ICS","New ICS exception");
        Width=850;Height=620;MinWidth=520;MinHeight=420;
        DialogChrome.Attach(this,owner);
        var masters=IcsRuleEditor.FindExceptionMasters(source);
        _masters.DisplayMemberPath=nameof(IcsRuleEditor.ExceptionMaster.Label);_masters.ItemsSource=masters;
        var fields=new StackPanel();
        fields.Children.Add(Text(T("Αρχική εμφάνιση (RECURRENCE-ID)","Original occurrence (RECURRENCE-ID)")));fields.Children.Add(_identity);
        fields.Children.Add(Text(T("Νέα έναρξη (ίδια μορφή με το πρωτότυπο)","New start (same format as original)")));fields.Children.Add(_start);
        fields.Children.Add(Text(T("Νέα λήξη (εφόσον υπάρχει DTEND)","New end (if DTEND exists)")));fields.Children.Add(_end);
        fields.Children.Add(Text(T("Κατάσταση","Status")));fields.Children.Add(_status);fields.Children.Add(_future);
        var validate=Button(T("Έλεγχος","Validate"),()=>Validate(false));
        _apply=Button(T("Εφαρμογή στο προσχέδιο","Apply to draft"),()=>Validate(true),true);
        var close=Button(T("Ακύρωση","Cancel"),()=>DialogResult=false);close.IsCancel=true;
        var page=Page(Title,T("Εισαγάγετε την ακριβή αρχική τοπική ώρα ή UTC (YYYYMMDD ή YYYYMMDDTHHMMSS[Z]). Η νέα εξαίρεση κληρονομεί τον τίτλο και τα μεταδεδομένα του κύριου γεγονότος. Δεν αλλάζει ήδη εισαχθείσες εμφανίσεις.","Enter the exact original local or UTC timestamp (YYYYMMDD or YYYYMMDDTHHMMSS[Z]). The new exception inherits the master title and metadata. Previously imported occurrences are not changed."),Row(validate,_apply,close),_message);
        page.Children.Add(Split(_masters,Card(Scroll(fields))));
        Content=new Border{Padding=new Thickness(16),Child=page};
        _masters.SelectionChanged+=(_,_)=>LoadSelected();
        _masters.SelectedIndex=masters.Count>0?0:-1;LoadSelected();
    }
    private void LoadSelected()
    {
        var master=_masters.SelectedItem as IcsRuleEditor.ExceptionMaster;
        _apply.IsEnabled=_identity.IsEnabled=_start.IsEnabled=_status.IsEnabled=_future.IsEnabled=master is not null;
        _end.IsEnabled=master?.HasEnd==true;
        _identity.Text=_start.Text=master?.Start??"";_end.Text=master?.End??"";
        _status.SelectedIndex=0;_future.IsChecked=false;
        _message.Text=master is null?T("Δεν υπάρχουν επαναλαμβανόμενα γεγονότα.","No recurring events."):"";
    }
    private string BuildCandidate()
    {
        if(_masters.SelectedItem is not IcsRuleEditor.ExceptionMaster master)throw new InvalidOperationException("Select a recurring event.");
        return IcsRuleEditor.AddException(_source,master,_identity.Text.Trim(),_start.Text.Trim(),_end.Text.Trim(),
            _status.SelectedItem as string??"",_future.IsChecked==true,DateTime.UtcNow,_from,_through);
    }
    private void Validate(bool apply)
    {
        try
        {
            var candidate=BuildCandidate();
            var preview=AdvancedIcsImport.Parse(candidate,_from,_through);
            _message.Text=T("Έγκυρες εμφανίσεις: ","Valid occurrences: ")+preview.Events.Count;
            if(apply){Candidate=candidate;DialogResult=true;}
        }
        catch(Exception ex) when(ex is IOException or InvalidDataException or ArgumentException or InvalidOperationException){_message.Text=ex.Message;}
    }
    internal void RunSmoke()
    {
        if(_masters.Items.Count!=1||!_apply.IsEnabled)throw new Exception("Create exception editor load failed.");
        _status.SelectedItem="CANCELLED";
        if(AdvancedIcsImport.Parse(BuildCandidate(),_from,_through).Events.Count!=1)
            throw new Exception("Create exception editor cancellation failed.");
    }
}
