using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Chronikologio.Core;
using static Chronikologio.Wpf.WorkspaceUi;

namespace Chronikologio.Wpf;

internal sealed class MuseumExhibitionWindow:Window
{
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    private readonly MuseumCatalog.Exhibition _exhibit;
    private readonly CuratedMuseumExhibitions.Tour? _tour;
    private readonly Func<int,BitmapSource?> _picture;
    private readonly Action<int> _open;
    private readonly Image _image=new(){MaxHeight=280,HorizontalAlignment=HorizontalAlignment.Center,Stretch=System.Windows.Media.Stretch.Uniform};
    private readonly TextBlock _caption=Text("",20),_detail=Text(),_counter=Text(),_missing=Text();
    private readonly ProgressBar _progress=new(){Minimum=0,Height=8};
    private readonly Button _previous,_next,_source,_full;
    private readonly ComboBox _objects=new(){MinWidth=220,MaxWidth=440};
    private readonly List<(Button Control,IReadOnlyList<int> Stops)> _facetNavigation=new();
    private int _index;
    private bool _syncing;
    internal MuseumExhibitionWindow(MuseumCatalog.Exhibition exhibit,string attribution,string sha,bool verifiedPack,bool combinedReview,Func<int,BitmapSource?> picture,Action<int> open,Window? owner,CuratedMuseumExhibitions.Tour? tour=null)
    {
        _exhibit=exhibit;_picture=picture;_open=open;_tour=tour;
        Title=tour?.Title(Loc.Language)??T("Εικονική μουσειακή έκθεση","Virtual museum exhibition");Width=1050;Height=740;MinWidth=650;MinHeight=480;
        DialogChrome.Attach(this,owner);
        _previous=Button(T("Προηγούμενο","Previous"),()=>{_index--;Draw();});
        _next=Button(T("Επόμενο","Next"),()=>{_index++;Draw();});
        _source=Button(T("Τεκμήριο Met","Met record"),()=>{if(Selected is {} item)EvidenceWorkspace.ShowDialogFor(this,new[]{new SourceRef("museum",item.Title+" · "+attribution,item.ObjectUrl)});});
        _full=Button(T("Πλήρης εγγραφή","Full record"),()=>{if(Selected is {} item){_open(item.Id);Close();}},true);
        System.Windows.Automation.AutomationProperties.SetName(_objects,T("Επιλογή αντικειμένου έκθεσης","Select exhibition object"));
        _objects.ItemsSource=exhibit.Objects.Select((item,index)=>
            $"{index+1}. {item.Title} · Met {item.Id}").ToArray();
        _objects.SelectionChanged+=(_,_)=>{
            if(_syncing||_objects.SelectedIndex<0||_objects.SelectedIndex>=_exhibit.Objects.Count)return;
            _index=_objects.SelectedIndex;Draw();
        };
        var page=Page(Title,tour?.Intro(Loc.Language)??T("Περιήγηση σε έως 12 πραγματικά αντικείμενα του ενεργού φίλτρου, με τα καταγεγραμμένα μεταδεδομένα. Δεν γίνεται λήψη εικόνων ούτε ανακατασκευή αντικειμένων.","Browse up to 12 real objects from the active filter with recorded metadata. No image downloads or reconstructions."),
            Row(_previous,_next,_source,_full,Button(T("Κλείσιμο","Close"),Close)),_objects,_counter,_progress);
        var provenance=Text(attribution+"\nSHA-256: "+sha+"\n"+(combinedReview?T("Συνδυασμένη επισκόπηση · όχι έγκριση διανομής.","Combined review · not distribution approval."):verifiedPack?T("Ακεραιότητα manifest, όχι ανεξάρτητη έγκριση δικαιωμάτων.","Manifest integrity, not independent rights clearance."):T("Μη επαληθευμένη τοπική προέλευση.","Unverified local provenance.")),12);
        var exhibitPanel=new StackPanel{Margin=new Thickness(10)};
        exhibitPanel.Children.Add(_caption);exhibitPanel.Children.Add(_image);exhibitPanel.Children.Add(_missing);exhibitPanel.Children.Add(_detail);
        var stats=new StackPanel{Margin=new Thickness(10)};
        stats.Children.Add(Text(tour is null?T("Κατανομή ολόκληρου του ενεργού φίλτρου","Distribution of all matching records"):T("Κατανομή επιμελημένης έκθεσης","Curated exhibition distribution"),17));
        if(tour is not null)stats.Children.Add(Text(tour.Conclusion(Loc.Language),14));
        stats.Children.Add(Text(T("Επιλέξτε κατηγορία για μετάβαση στο επόμενο αντίστοιχο έκθεμα. Δίπλα στο συνολικό πλήθος εμφανίζονται οι διαθέσιμες στάσεις.","Select a category to move to its next matching exhibit stop. The total is accompanied by the number of available stops."),12));
        void Facets(string label,IReadOnlyList<MuseumCatalog.FacetCount> rows,MuseumCatalog.Facet facet)
        {
            stats.Children.Add(Text(label,15));
            foreach(var r in rows.Take(8))
            {
                var value=string.IsNullOrWhiteSpace(r.Value)?T("Μη καταγεγραμμένο","Not recorded"):r.Value;
                var stops=MuseumCatalog.FacetStops(exhibit,facet,r.Value);
                var caption=value+" · "+r.Count+" · "+T("στάσεις: ","stops: ")+stops.Count;
                var nav=Button(caption,()=>
                {
                    var next=MuseumCatalog.NextFacetStop(stops,_index);
                    if(next>=0){_index=next;Draw();}
                });
                nav.Content=new TextBlock{Text=caption,TextWrapping=TextWrapping.Wrap};
                nav.HorizontalAlignment=HorizontalAlignment.Stretch;nav.IsEnabled=stops.Count>0;
                _facetNavigation.Add((nav,stops));stats.Children.Add(nav);
                var bar=new ProgressBar{Minimum=0,Maximum=Math.Max(1,exhibit.Total),Value=r.Count,Height=9,Margin=new Thickness(0,0,0,5)};
                bar.SetResourceReference(Control.ForegroundProperty,"OpsisAccentBrush");stats.Children.Add(bar);
            }
            if(rows.Count>8)stats.Children.Add(Text(T("Επιπλέον κατηγορίες: ","Additional categories: ")+(rows.Count-8),12));
        }
        Facets(T("Πολιτισμός","Culture"),exhibit.Cultures,MuseumCatalog.Facet.Culture);
        Facets(T("Υλικό","Medium"),exhibit.Media,MuseumCatalog.Facet.Medium);
        Facets(T("Συλλογή","Department"),exhibit.Departments,MuseumCatalog.Facet.Department);
        stats.Children.Add(provenance);page.Children.Add(Split(Card(Scroll(exhibitPanel)),Card(Scroll(stats))));Content=page;Draw();
    }
    private MuseumCatalog.Item? Selected=>_exhibit.Objects.Count==0?null:_exhibit.Objects[_index];
    private void Draw()
    {
        var item=Selected;int n=_exhibit.Objects.Count;
        _syncing=true;
        try{_objects.IsEnabled=n>0;_objects.SelectedIndex=n==0?-1:_index;}
        finally{_syncing=false;}
        _counter.Text=$"{(item is null?0:_index+1)}/{n} · {_exhibit.Total} "+T("αντικείμενα στο φίλτρο","matching objects");
        _progress.Maximum=Math.Max(1,n);_progress.Value=item is null?0:_index+1;
        foreach(var facet in _facetNavigation)
        {
            var active=item is not null&&facet.Stops.Contains(_index);
            facet.Control.FontWeight=active?FontWeights.SemiBold:FontWeights.Normal;
            System.Windows.Automation.AutomationProperties.SetHelpText(facet.Control,active?
                T("Περιλαμβάνει την τρέχουσα στάση.","Includes the current stop."):
                T("Δεν περιλαμβάνει την τρέχουσα στάση.","Does not include the current stop."));
        }
        _previous.IsEnabled=_index>0;_next.IsEnabled=item!=null&&_index<n-1;_source.IsEnabled=_full.IsEnabled=item!=null;
        _image.Source=item is null?null:_picture(item.Id);_image.Visibility=_image.Source is null?Visibility.Collapsed:Visibility.Visible;
        _missing.Text=item is not null&&_image.Source is null?T("Δεν υπάρχει διαθέσιμη επαληθευμένη τοπική εικόνα.","No verified local image available."):"";
        _caption.Text=item?.Title??T("Δεν υπάρχουν αντικείμενα.","No matching objects.");
        _detail.Text=item is null?"":$"{item.Department} · {item.Culture}\n{item.Date}\n{item.Medium}\n\n{item.Credit}\nMet ID: {item.Id}\n{item.ObjectUrl}";
        if(item is not null&&_tour is not null)
            _detail.Text=_tour.Narrative(item.Id,Loc.Language)+"\n\n"+_detail.Text;
        System.Windows.Automation.AutomationProperties.SetName(_image,item?.Title??"");
    }
    internal void RunSmoke(bool capture)
    {
        if(_exhibit.Objects.Count==0){if(_next.IsEnabled||_source.IsEnabled||_objects.IsEnabled||_objects.SelectedIndex!=-1)throw new Exception("Empty exhibit navigation.");return;}
        _objects.SelectedIndex=_exhibit.Objects.Count-1;
        if(_index!=_exhibit.Objects.Count-1||_next.IsEnabled||!_source.IsEnabled)throw new Exception("Exhibit selection navigation.");
        _index=0;Draw();if(_previous.IsEnabled||_objects.SelectedIndex!=0)throw new Exception("Exhibit start navigation.");
        foreach(var facet in _facetNavigation)
        {
            if(facet.Control.IsEnabled!=(facet.Stops.Count>0))throw new Exception("Exhibit facet admission.");
            if(facet.Stops.Count==0)continue;
            var expected=MuseumCatalog.NextFacetStop(facet.Stops,_index);
            facet.Control.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if(_index!=expected||_objects.SelectedIndex!=expected)throw new Exception("Exhibit facet navigation.");
        }
        _index=0;Draw();
        if(capture&&Environment.GetEnvironmentVariable("CHRON_R5_DIALOG_RENDER_DIR") is {Length:>0} dir)DialogRenderEvidence.Capture(this,dir,"museum-exhibition");
    }
}
