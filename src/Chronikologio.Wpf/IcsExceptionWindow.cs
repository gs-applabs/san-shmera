using System.IO;
using System.Windows;
using System.Windows.Controls;
using Chronikologio.Core;
using Chronikologio.Ics;
using static Chronikologio.Wpf.WorkspaceUi;

namespace Chronikologio.Wpf;

internal sealed class IcsExceptionWindow : Window
{
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    private readonly string _source;
    private readonly DateOnly _from,_through;
    private readonly ListBox _targets=List(T("Εξαιρέσεις","Exceptions"));
    private readonly TextBox _start=Input("DTSTART",16,260),_end=Input("DTEND",16,260);
    private readonly ComboBox _state=Combo(T("Κατάσταση","Status"),new[]{"","CONFIRMED","TENTATIVE","CANCELLED"},200);
    private readonly TextBlock _identity=Text(),_status=Text();
    private readonly Button _apply;
    internal string? Candidate{get;private set;}
    public IcsExceptionWindow(Window? owner,string source,DateOnly from,DateOnly through)
    {
        _source=source;_from=from;_through=through;
        Title=T("Επεξεργασία εξαιρέσεων ICS","ICS exception editor");
        Width=850;Height=570;MinWidth=520;MinHeight=400;
        DialogChrome.Attach(this,owner);
        var targets=IcsRuleEditor.FindExceptions(source);
        _targets.DisplayMemberPath=nameof(IcsRuleEditor.ExceptionTarget.Label);
        _targets.ItemsSource=targets;
        var validate=Button(T("Έλεγχος","Validate"),()=>Validate(false));
        _apply=Button(T("Εφαρμογή στο προσχέδιο","Apply to draft"),()=>Validate(true),true);
        var cancel=Button(T("Ακύρωση","Cancel"),()=>DialogResult=false);cancel.IsCancel=true;
        var fields=new StackPanel();
        fields.Children.Add(_identity);
        fields.Children.Add(Text(T("Έναρξη (ίδια μορφή και ζώνη)","Start (same format and zone)")));fields.Children.Add(_start);
        fields.Children.Add(Text(T("Λήξη (ίδια μορφή και ζώνη)","End (same format and zone)")));fields.Children.Add(_end);
        fields.Children.Add(Text(T("Κατάσταση · κενό = χωρίς STATUS","Status · blank = no STATUS")));fields.Children.Add(_state);
        var create=Button(T("Νέα εξαίρεση","New exception"),Create);
        var page=Page(Title,T("Δημιουργία ή επεξεργασία εξαιρέσεων. Οι υπάρχοντες κανόνες και τα πρωτότυπα διατηρούνται. Η αλλαγή επιλογής απορρίπτει τις μη εφαρμοσμένες αλλαγές.","Create or edit exceptions. Existing rules and originals are preserved. Changing selection discards unapplied edits."),Row(create,validate,_apply,cancel),_status);
        page.Children.Add(Split(_targets,Card(Scroll(fields))));
        Content=new Border{Padding=new Thickness(16),Child=page};
        _targets.SelectionChanged+=(_,_)=>LoadSelected();
        _targets.SelectedIndex=targets.Count>0?0:-1;LoadSelected();
    }
    private void LoadSelected()
    {
        var t=_targets.SelectedItem as IcsRuleEditor.ExceptionTarget;
        _apply.IsEnabled=t is not null;
        _identity.Text=t?.RecurrenceId??"";
        _start.Text=t?.Start??"";_start.IsEnabled=t?.HasStart==true;
        _end.Text=t?.End??"";_end.IsEnabled=t?.HasEnd==true;
        _state.IsEnabled=t is not null;_state.SelectedItem=t?.Status.ToUpperInvariant()??"";
        _status.Text=t is null?T("Δεν υπάρχουν υπάρχουσες εξαιρέσεις.","No existing exceptions."):"";
    }
    private string BuildCandidate()
    {
        if(_targets.SelectedItem is not IcsRuleEditor.ExceptionTarget t)throw new InvalidOperationException("Select an exception.");
        return IcsRuleEditor.ReplaceException(_source,t,_start.Text.Trim(),_end.Text.Trim(),_state.SelectedItem as string??"");
    }
    private void Validate(bool apply)
    {
        try
        {
            var candidate=BuildCandidate();
            var preview=AdvancedIcsImport.Parse(candidate,_from,_through);
            _status.Text=T("Έγκυρες εμφανίσεις: ","Valid occurrences: ")+preview.Events.Count;
            if(apply){Candidate=candidate;DialogResult=true;}
        }
        catch(Exception ex) when(ex is IOException or InvalidDataException or ArgumentException or InvalidOperationException){_status.Text=ex.Message;}
    }

    private void Create()
    {
        try
        {
            var dialog=new IcsExceptionCreateWindow(this,_source,_from,_through);
            if(dialog.ShowDialog()==true&&dialog.Candidate is string candidate)
            {Candidate=candidate;DialogResult=true;}
        }
        catch(Exception ex) when(ex is IOException or InvalidDataException or ArgumentException or InvalidOperationException){_status.Text=ex.Message;}
    }
    internal void RunSmoke()
    {
        if(_targets.Items.Count!=1||!_apply.IsEnabled||!_start.IsEnabled||BuildCandidate()!=_source)
            throw new Exception("Exception editor load failed.");
        _state.SelectedItem="CANCELLED";
        if(AdvancedIcsImport.Parse(BuildCandidate(),_from,_through).Events.Count!=1)
            throw new Exception("Exception editor cancellation failed.");
    }
}
