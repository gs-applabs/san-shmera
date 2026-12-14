using System.IO;
using System.Windows;
using System.Windows.Controls;
using Chronikologio.Core;
using Chronikologio.Ics;
using static Chronikologio.Wpf.WorkspaceUi;

namespace Chronikologio.Wpf;

internal sealed class IcsRuleWindow : Window
{
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    private readonly string _source;
    private readonly DateOnly _from,_through;
    private readonly ListBox _targets=List(T("Κύρια γεγονότα","Master events"));
    private readonly ComboBox _frequency=Combo(T("Συχνότητα","Frequency"),new[]{""}.Concat(IcsRuleEditor.Frequencies),180);
    private readonly ComboBox _weekStart=Combo(T("Έναρξη εβδομάδας","Week start"),new[]{"","MO","TU","WE","TH","FR","SA","SU"},180);
    private readonly Dictionary<string,TextBox> _fields=new(StringComparer.Ordinal);
    private readonly TextBlock _status=Text();
    private readonly Button _apply;
    internal string? Candidate{get;private set;}
    public IcsRuleWindow(Window? owner,string source,DateOnly from,DateOnly through)
    {
        _source=source;_from=from;_through=through;
        Title=T("Επεξεργαστής κανόνων επανάληψης","Recurrence rule editor");
        Width=960;Height=740;MinWidth=520;MinHeight=450;
        DialogChrome.Attach(this,owner);
        var targets=IcsRuleEditor.Find(source);
        _targets.DisplayMemberPath=nameof(IcsRuleEditor.Target.Label);_targets.ItemsSource=targets;
        var fields=new StackPanel();
        fields.Children.Add(Text(T("Συχνότητα FREQ (κενό: χωρίς κανόνα)","Frequency FREQ (blank: no rule)")));
        fields.Children.Add(_frequency);
        foreach(var key in IcsRuleEditor.Fields.Where(k=>k!="FREQ"))
        {
            if(key=="WKST"){fields.Children.Add(Text(T("Έναρξη εβδομάδας WKST","Week start WKST")));fields.Children.Add(_weekStart);continue;}
            string label=key switch{
                "INTERVAL"=>T("Διάστημα INTERVAL","Interval INTERVAL"),
                "COUNT"=>T("Πλήθος COUNT","Count COUNT"),
                "UNTIL"=>T("Λήξη UNTIL (YYYYMMDD ή YYYYMMDDTHHMMSS[Z])","End UNTIL (YYYYMMDD or YYYYMMDDTHHMMSS[Z])"),
                "BYDAY"=>T("Ημέρες BYDAY (MO,WE,-1FR)","Weekdays BYDAY (MO,WE,-1FR)"),
                "BYMONTHDAY"=>T("Ημέρες μήνα BYMONTHDAY","Month days BYMONTHDAY"),
                "BYMONTH"=>T("Μήνες BYMONTH","Months BYMONTH"),
                "BYSETPOS"=>T("Θέσεις BYSETPOS","Positions BYSETPOS"),
                "BYWEEKNO"=>T("Εβδομάδες BYWEEKNO","Week numbers BYWEEKNO"),
                "BYYEARDAY"=>T("Ημέρες έτους BYYEARDAY","Year days BYYEARDAY"),
                "BYHOUR"=>T("Ώρες BYHOUR","Hours BYHOUR"),
                "BYMINUTE"=>T("Λεπτά BYMINUTE","Minutes BYMINUTE"),
                "BYSECOND"=>T("Δευτερόλεπτα BYSECOND","Seconds BYSECOND"),_=>key};
            fields.Children.Add(Text(label));
            var input=Input(label,200,260);_fields[key]=input;fields.Children.Add(input);
        }
        var validate=Button(T("Έλεγχος κανόνα","Validate rule"),()=>Validate(false));
        _apply=Button(T("Εφαρμογή στο προσχέδιο","Apply to draft"),()=>Validate(true),true);
        var cancel=Button(T("Ακύρωση","Cancel"),()=>DialogResult=false);cancel.IsCancel=true;
        var page=Page(Title,T("Επιλέξτε κύριο γεγονός. Μόνο το RRULE αλλάζει· οι εξαιρέσεις, ζώνες και σημειώσεις διατηρούνται. Αλλαγή επιλογής απορρίπτει τις μη εφαρμοσμένες τιμές. Χωρίστε πολλαπλές τιμές με κόμμα. COUNT και UNTIL είναι αμοιβαία αποκλειόμενα.","Choose a master event. Only RRULE changes; exceptions, zones and notes remain. Switching selection discards unapplied values. Separate values with commas. COUNT and UNTIL are mutually exclusive."),Row(validate,_apply,cancel),_status);
        page.Children.Add(Split(_targets,Card(Scroll(fields))));
        Content=new Border{Padding=new Thickness(16),Child=page};
        _targets.SelectionChanged+=(_,_)=>LoadSelected();
        _targets.SelectedIndex=targets.Count>0?0:-1;LoadSelected();
    }
    private void LoadSelected()
    {
        _status.Text="";_apply.IsEnabled=_targets.SelectedItem is IcsRuleEditor.Target;
        var values=_targets.SelectedItem is IcsRuleEditor.Target t?IcsRuleEditor.ReadFields(t.Rule):new Dictionary<string,string>();
        _frequency.SelectedItem=values.GetValueOrDefault("FREQ","");
        _weekStart.SelectedItem=values.GetValueOrDefault("WKST","");
        foreach(var (key,box) in _fields)box.Text=values.GetValueOrDefault(key,"");
    }
    private string BuildCandidate()
    {
        if(_targets.SelectedItem is not IcsRuleEditor.Target target)throw new InvalidOperationException("Select a master event.");
        var values=_fields.ToDictionary(k=>k.Key,v=>v.Value.Text,StringComparer.Ordinal);
        values["FREQ"]=_frequency.SelectedItem as string??"";values["WKST"]=_weekStart.SelectedItem as string??"";
        return IcsRuleEditor.Replace(_source,target,values);
    }
    private void Validate(bool apply)
    {
        try
        {
            var candidate=BuildCandidate();
            var preview=AdvancedIcsImport.Parse(candidate,_from,_through);
            _status.Text=T("Έγκυρες εμφανίσεις στο διάστημα: ","Valid occurrences in range: ")+preview.Events.Count;
            if(apply){Candidate=candidate;DialogResult=true;}
        }
        catch(Exception ex) when(ex is IOException or InvalidDataException or ArgumentException or InvalidOperationException){_status.Text=ex.Message;}
    }
    internal void RunSmoke()
    {
        if(_targets.Items.Count!=1||!_apply.IsEnabled||_frequency.SelectedItem as string!="HOURLY"||_fields["COUNT"].Text!="3")
            throw new Exception("Visual recurrence editor did not load the source rule.");
        _fields["COUNT"].Text="4";
        var edited=BuildCandidate();
        if(AdvancedIcsImport.Parse(edited,_from,_through).Events.Count!=4)throw new Exception("Visual recurrence editor candidate failed.");
        _fields["COUNT"].Text="3";
        if(BuildCandidate()!=_source)throw new Exception("Visual recurrence editor changed unchanged source.");
    }
}
