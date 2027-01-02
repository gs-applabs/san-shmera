using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Animation;
using Chronikologio.Core;
using Opsis.UI.Wpf;

namespace Chronikologio.Wpf;

public partial class PreviewWindow : Window,IDisposable
{
    private ThemeScope? _theme;
    private string? _appliedPalette;
    private bool _appliedHighContrast;
    private readonly DayPreviewModel _model;
    private DayStore _store;
    private readonly PreviewSettings _settings;
    private readonly string _settingsPath;
    private bool _ready;
    private bool _changing;
    private bool _reading;
    private PersonalWorkspace.Draft? _personalDraft;
    private CancellationTokenSource? _startupUpdate;
    private UpdateInfo? _startupOffer;
    private bool _disposed;
    private FeedPublication? _feedOwner;
    private System.Windows.Threading.DispatcherTimer? _feedTimer;
    private (DateOnly Date,string Region,string Language)? _lastFeed;
    private ImageRef? _featureThumbnail,_detailThumbnail;
    private static string T(string el,string en)=>Loc.Language=="en"?en:el;
    private readonly string _privatePath;
    private readonly string? _smokeRoot;
    internal PreviewWindow(DayStore store,PreviewSettings settings,bool smoke=false)
    {
        _store=store;_settings=settings;
        _smokeRoot=smoke?Path.Combine(Path.GetTempPath(),"chron-wpf-smoke-"+Guid.NewGuid().ToString("N")):null;
        _privatePath=Path.Combine(_smokeRoot??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Chronikologio","WpfPreview"),"personal-calendar.json");
        _settingsPath=_smokeRoot is null?PreviewSettings.DefaultPath:Path.Combine(_smokeRoot,"settings.json");
        InitializeComponent();
        _appliedPalette=SystemAppearance.Resolve(settings.Theme);_appliedHighContrast=SystemParameters.HighContrast;
        _theme=new ThemeScope(this,_appliedPalette);
        Activated+=RefreshWindowsAppearance;
        _model=new DayPreviewModel(store);
        Axis.Picked+=record=>{if(_model.SelectTimelineRecord(record)){DailyTimeline.SelectedItem=record;DailyTimeline.ScrollIntoView(record);OpenPanel();}};
        DataContext=_model;
        ThemePicker.SelectedIndex=Array.IndexOf(PreviewSettings.Themes,settings.Theme);
        IntroModePicker.SelectedIndex=PreviewSettings.IntroIndex(settings.IntroMode);
        // the search box gives way to the brand in a narrow window
        HeaderBar.SizeChanged+=(_,_)=>SearchDock.Width=Math.Clamp(HeaderBar.ActualWidth-HeaderBar.ColumnDefinitions[0].ActualWidth-12,240,440);
        LanguagePicker.SelectedIndex=PreviewSettings.LanguageIndex(settings.Language);RegionPicker.SelectedIndex=store.Region=="cy"?1:0;Motion.IsChecked=settings.Motion;ImagePreference.IsChecked=settings.ShowImages;ReminderPreference.IsChecked=settings.PersonalStartupReminder;DailyReminderPreference.IsChecked=settings.DailyPersonalReminder;ArchiveReminderPreference.IsChecked=settings.ArchivePersonalReminder;
        if(!smoke){Width=Math.Min(settings.Width,Math.Max(MinWidth,SystemParameters.WorkArea.Width));Height=Math.Min(settings.Height,Math.Max(MinHeight,SystemParameters.WorkArea.Height));WindowStartupLocation=WindowStartupLocation.CenterScreen;if(settings.Maximized)WindowState=WindowState.Maximized;}
        FeedPreference.IsChecked=settings.AutomaticPublicFeed;StartupUpdatePreference.IsChecked=settings.StartupUpdateCheck;
        _reading=settings.ReadingMode;SetNavigation(settings.NavigationVisible);ReadingSizePicker.SelectedIndex=settings.ReadingFontSize switch{17=>1,20=>2,_=>0};ApplyReadingSize();
        _ready=true;ApplyShellLanguage();RefreshReminder();ConfigureFeed();
        if(settings.DailyPersonalReminder)RefreshDailyReminderState();
        Loaded+=StartStartupCheck;
        Loaded+=ShowFirstWelcome;
        Closing+=(_,e)=>{if(_smokeRoot is null&&(Workspace.Content is PersonalWorkspace personal?personal.IsDirty:_personalDraft is not null)&&AppMessage.Show(this,T("Υπάρχουν μη αποθηκευμένες αλλαγές στο προσωπικό ημερολόγιο. Έξοδος χωρίς αποθήκευση;","Unsaved personal calendar changes exist. Exit without saving?"),T("Χρονικολόγιο","Chronikologio"),MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes){e.Cancel=true;return;}if(_smokeRoot is null){var oldWidth=_settings.Width;var oldHeight=_settings.Height;var oldMax=_settings.Maximized;var bounds=RestoreBounds;_settings.Width=Math.Clamp(bounds.Width>0?bounds.Width:Width,850,4000);_settings.Height=Math.Clamp(bounds.Height>0?bounds.Height:Height,620,3000);if(WindowState!=WindowState.Minimized)_settings.Maximized=WindowState==WindowState.Maximized;if(Math.Abs(oldWidth-_settings.Width)>1||Math.Abs(oldHeight-_settings.Height)>1||oldMax!=_settings.Maximized)SaveSettings();}};
        _model.PropertyChanged+=ModelChanged;
        RefreshDayImages();RefreshFilterCards();

        PreviewKeyDown+=(_,e)=>{if(HandleShortcut(e.Key,Keyboard.Modifiers))e.Handled=true;};
    }
    private void ModelChanged(object? sender,System.ComponentModel.PropertyChangedEventArgs e)
    {
        if(e.PropertyName is nameof(DayPreviewModel.ActiveSection) or nameof(DayPreviewModel.EventCount) or nameof(DayPreviewModel.FeastCount) or nameof(DayPreviewModel.PeopleCount))RefreshFilterCards();
        if(e.PropertyName==nameof(DayPreviewModel.HasNames))RefreshNamesPanel();
        if(e.PropertyName==nameof(DayPreviewModel.HasTimeline))RefreshTimelinePanel();
        if(e.PropertyName==nameof(DayPreviewModel.DateTitle)&&_panelOpen){_panelOpen=false;ApplyPanel();}
        if(e.PropertyName is nameof(DayPreviewModel.FeaturedRecord) or nameof(DayPreviewModel.Selected)){DayStatus.Text="";RefreshDayImages();}
    }
    // One dispatch path for actual key events and the installed WPF smoke gate.
    internal bool HandleShortcut(Key key,ModifierKeys modifiers)
    {
        if(modifiers==ModifierKeys.Control)
        {
            switch(key)
            {
                case Key.K: ShowGlobal();HeaderSearch.Focus();return true;
                case Key.F: ShowDay();Search.Focus();Search.SelectAll();return true;
                case Key.R: ShowDay();ToggleReading(this,new RoutedEventArgs());return true;
                case Key.T: CycleTheme();return true;
                case Key.M: ToggleNavigation(this,new RoutedEventArgs());return true;
                case Key.Home: _model.Today.Execute(null);OpenHome(this,new RoutedEventArgs());return true;
                case Key.OemComma: OpenSettings(this,new RoutedEventArgs());return true;
                case Key.D1: ShowCalendar();return true;
                case Key.D2: ShowAstronomy();return true;
                case Key.D3: ShowPersonal();return true;
                case Key.D4: ShowHistory();return true;
            }
        }
        // Keep the existing unmodified F1/Escape behavior, without swallowing
        // unrelated Alt/Shift/Control combinations used by native controls.
        if(modifiers==ModifierKeys.None)
        {
            if(key==Key.F1){OpenHelp(this,new RoutedEventArgs());return true;}
            if(key==Key.Escape&&(Workspace.Visibility==Visibility.Visible||SettingsView.Visibility==Visibility.Visible))
            {ShowDay();return true;}
        }
        return false;
    }
    private void RefreshNavigation()
    {
        RefreshBack();
        Button? active=SettingsView.Visibility==Visibility.Visible?null:Workspace.Visibility==Visibility.Visible?Workspace.Content switch
        {
            CalendarBrowser=>NavCalendar,CalendarWorkspace=>NavTools,NameSearchWorkspace=>NavNames,AtlasWorkspace=>NavAtlas,MuseumWorkspace=>NavMuseum,AstronomyWorkspace=>NavAstronomy,GenealogyWorkspace=>NavGenealogy,HistoryWorkspace=>NavHistory,PersonalWorkspace=>NavPersonal,_=>null
        }:_model.ActiveSection switch{"feast"=>NavFeast,"name"=>NavNameDays,"holiday"=>NavHoliday,"event"=>NavEvents,"domestic"=>NavDomestic,"world"=>NavWorld,"birth"=>NavBirths,"death"=>NavDeaths,_=>NavHome};
        foreach(var b in new[]{NavHome,NavNames,NavCalendar,NavTools,NavAtlas,NavMuseum,NavAstronomy,NavGenealogy,NavHistory,NavPersonal,NavFeast,NavNameDays,NavHoliday,NavEvents,NavDomestic,NavWorld,NavBirths,NavDeaths})
        {
            bool selected=ReferenceEquals(b,active);b.SetResourceReference(Control.BorderBrushProperty,selected?"OpsisAccentBrush":"OpsisSurfaceBrush");b.BorderThickness=new Thickness(selected?2:1);
            System.Windows.Automation.AutomationProperties.SetItemStatus(b,selected?T("Ενεργή ενότητα","Active section"):"");
        }
        if(active==NavFeast||active==NavNameDays||active==NavHoliday||active==NavNames||active==NavCalendar||active==NavTools)CalendarGroup.IsExpanded=true;
        if(active==NavEvents||active==NavDomestic||active==NavWorld||active==NavBirths||active==NavDeaths)HistoryGroup.IsExpanded=true;
    }
    private void RefreshFilterCards()
    {
        void Update(Button card,string section,int count,string label)
        {
            bool active=_model.ActiveSection==section;
            card.SetResourceReference(Control.BorderBrushProperty,active?"OpsisAccentBrush":"OpsisBorderBrush");
            card.BorderThickness=new Thickness(active?2:1);
            System.Windows.Automation.AutomationProperties.SetName(card,label+": "+count);
            System.Windows.Automation.AutomationProperties.SetItemStatus(card,active?T("Ενεργό φίλτρο","Active filter"):T("Μη ενεργό φίλτρο","Inactive filter"));
        }
        Update(EventCard,"event",_model.EventCount,T("Γεγονότα","Events"));
        Update(CelebrationCard,"celebrations",_model.FeastCount,T("Εορτές / Αργίες","Feasts / Holidays"));
        Update(PeopleCard,"people",_model.PeopleCount,T("Πρόσωπα","People"));Update(TodayTab,"all",_model.AllRecords.Count,T("Όλη η ημέρα","Whole day"));RefreshFeaturedPanel();RefreshTimelinePanel();RefreshNavigation();
    }
    private void RefreshDayImages()
    {
        if(DayView.Visibility!=Visibility.Visible||!_settings.ShowImages){ReleaseDayImages();ApplyThumbnails(_settings.ShowImages);return;}
        ApplyThumbnails(true);
        SetThumbnail(FeatureImage,FeatureCredits,_reading?null:_model.FeaturedRecord?.Images?.FirstOrDefault(),ref _featureThumbnail);
        FeatureMedia.Visibility=FeatureImage.Source is null?Visibility.Collapsed:Visibility.Visible;
        SetThumbnail(DetailImage,DetailCredits,_model.Selected?.Images?.FirstOrDefault(),ref _detailThumbnail);
        DetailImage.Visibility=DetailImage.Source is null?Visibility.Collapsed:Visibility.Visible;
    }
    private bool? _thumbnails;
    private void ApplyThumbnails(bool enabled)
    {
        if(_thumbnails==enabled)return;
        _thumbnails=enabled;DayThumb.Clear();
        DayThumb.Loader=enabled?item=>SelectedImageWindow.Decode(_store.ReadImageBytes(item),420):null;
        DailyRecords.Items.Refresh();DailyTimeline.Items.Refresh();
    }
    private void SetThumbnail(Image target,TextBlock credits,ImageRef? item,ref ImageRef? loaded)
    {
        if(item is not null&&Equals(loaded,item)&&target.Source is not null)return;
        loaded=null;target.Source=null;credits.Text="";credits.ToolTip=null;
        if(item is null)return;
        try{target.Source=ReferenceEquals(target,DetailImage)&&Equals(_featureThumbnail,item)&&FeatureImage.Source is not null?FeatureImage.Source:SelectedImageWindow.Decode(_store.ReadImageBytes(item),900);loaded=item;credits.Text=item.Creator+" · "+item.License;credits.ToolTip=item.Caption+"\n"+item.SourceUrl+"\n"+T("Εκκρεμεί έλεγχος δικαιωμάτων","Rights review pending");}
        catch(Exception ex) when(ex is IOException or ArgumentException or InvalidOperationException or UnauthorizedAccessException or NotSupportedException){credits.Text=T("Η εικόνα δεν είναι διαθέσιμη","Image unavailable");credits.ToolTip=null;}
    }
    private void ReleaseDayImages(){_featureThumbnail=null;_detailThumbnail=null;FeatureMedia.Visibility=Visibility.Collapsed;DetailImage.Visibility=Visibility.Collapsed;FeatureImage.Source=null;DetailImage.Source=null;FeatureCredits.Text="";DetailCredits.Text="";FeatureCredits.ToolTip=null;DetailCredits.ToolTip=null;}
    private void ClearWorkspace()
    {
        CloseSettingsFrames();
        bool personal=Workspace.Content is PersonalWorkspace;
        if(Workspace.Content is PersonalWorkspace editor)_personalDraft=editor.CaptureDraft();
        if(Workspace.Content is IDisposable disposable)disposable.Dispose();
        Workspace.Content=null;
        Workspace.BeginAnimation(OpacityProperty,null);
        Workspace.Opacity=1;
        if(personal&&_settings.PersonalStartupReminder)RefreshReminder();
    }
    // Every page opened from another one offers the way back to it. Pages are not kept alive, so each step
    // remembers how to open the page again; the day page is the root.
    private readonly List<(string Label,Action Open)> _back=new();
    private bool _goingBack;
    private (string Label,Action Open) CurrentPlace()
    {
        if(SettingsView.Visibility==Visibility.Visible)return (T("← Πίσω στις ρυθμίσεις","← Back to settings"),()=>OpenSettings(this,new RoutedEventArgs()));
        var back=T("← Πίσω","← Back");
        Action? page=Workspace.Visibility!=Visibility.Visible?null:Workspace.Content switch
        {
            GlobalSearchWorkspace=>SearchFromHeader,
            CalendarWorkspace=>()=>ShowCalendar(),
            CalendarBrowser=>()=>ShowCalendarBrowser(),
            AstronomyWorkspace=>()=>ShowAstronomy(),
            HistoryWorkspace=>()=>ShowHistory(),
            MuseumWorkspace=>()=>ShowMuseum(),
            AtlasWorkspace=>()=>ShowAtlas(),
            GenealogyWorkspace=>()=>ShowGenealogy(),
            NameSearchWorkspace=>()=>ShowNames(),
            PersonalWorkspace=>()=>ShowPersonal(),
            UpdateWorkspace=>()=>OpenUpdates(this,new RoutedEventArgs()),
            HelpWorkspace=>()=>OpenHelp(this,new RoutedEventArgs()),
            FeedWorkspace=>()=>OpenFeed(this,new RoutedEventArgs()),
            DiagnosticsWorkspace=>()=>OpenDiagnostics(this,new RoutedEventArgs()),
            _=>null
        };
        return page is null?(T("← Πίσω στην αρχική","← Back to home"),ShowDay):(back,page);
    }
    private void RememberPlace()
    {
        if(_goingBack)return;
        _back.Add(CurrentPlace());
        if(_back.Count>12)_back.RemoveAt(0);
    }
    private void RefreshBack()
    {
        var away=Workspace.Visibility==Visibility.Visible||SettingsView.Visibility==Visibility.Visible;
        BackButton.Visibility=away?Visibility.Visible:Visibility.Collapsed;
        if(away)BackButton.Content=_back.Count>0?_back[^1].Label:T("← Πίσω στην αρχική","← Back to home");
    }
    private void GoBack(object sender,RoutedEventArgs e)
    {
        if(_back.Count==0){ShowDay();return;}
        var step=_back[^1];_back.RemoveAt(_back.Count-1);
        _goingBack=true;
        try{step.Open();}finally{_goingBack=false;}
        RefreshBack();
    }
    private void ShowDay(){_back.Clear();bool changed=DayView.Visibility!=Visibility.Visible;SettingsView.Visibility=Visibility.Collapsed;ClearWorkspace();Workspace.Visibility=Visibility.Collapsed;DayView.Visibility=Visibility.Visible;RefreshNavigation();RefreshDayImages();if(changed)AnimateOnce(DayView);}
    private void AnimateOnce(UIElement element)
    {
        element.BeginAnimation(OpacityProperty,null);element.Opacity=1;
        if(_settings.Motion&&SystemParameters.ClientAreaAnimation&&!SystemParameters.HighContrast&&WindowState!=WindowState.Minimized)
            element.BeginAnimation(OpacityProperty,new DoubleAnimation(0.82,1,TimeSpan.FromMilliseconds(180)){FillBehavior=FillBehavior.Stop});
    }
    private void ToggleNavigation(object sender,RoutedEventArgs e)
    {
        SetNavigation(NavigationPanel.Visibility!=Visibility.Visible);
        _settings.NavigationVisible=NavigationPanel.Visibility==Visibility.Visible;SaveSettings();
    }
    private void SetNavigation(bool open)
    {
        NavigationPanel.Visibility=open?Visibility.Visible:Visibility.Collapsed;
        NavigationColumn.Width=new GridLength(open?238:0);NavigationGap.Width=new GridLength(open?16:0);
    }
    private bool _panelOpen;
    private void DayViewResized(object sender,SizeChangedEventArgs e)
    {
        var narrow=e.NewSize.Width<900;
        MonthCard.Visibility=narrow?Visibility.Collapsed:Visibility.Visible;
        DailyDatePicker.Visibility=narrow?Visibility.Visible:Visibility.Collapsed;
        FeatureMedia.Width=e.NewSize.Width<760?170:e.NewSize.Width<1100?250:340;
        ApplyPanel();
    }
    // the reading panel is a column beside the page; in reading mode it takes most of the window
    private void ApplyPanel()
    {
        var open=_panelOpen||_reading;
        ReadingPanel.Visibility=PanelSplitter.Visibility=open?Visibility.Visible:Visibility.Collapsed;
        var width=DayView.ActualWidth;
        PanelColumn.Width=new GridLength(open&&width>0?Math.Max(170,_reading?width*0.56:Math.Min(700,width*0.46)):0);
        MonthCard.Visibility=width>=900&&(!open||width>=1700)?Visibility.Visible:Visibility.Collapsed;
        PanelClose.Visibility=_reading?Visibility.Collapsed:Visibility.Visible;
    }
    private void OpenPanel(){_panelOpen=true;ApplyPanel();}
    private void ClosePanel(object sender,RoutedEventArgs e){_panelOpen=false;ApplyPanel();}
    private void PanelKey(object sender,System.Windows.Input.KeyEventArgs e){if(e.Key==Key.Escape&&!_reading){e.Handled=true;ClosePanel(sender,e);}}
    private void RecordClicked(object sender,System.Windows.Input.MouseButtonEventArgs e){if(e.OriginalSource is DependencyObject source&&ItemsControl.ContainerFromElement(DailyRecords,source) is ListBoxItem)OpenPanel();}
    private void RecordKey(object sender,System.Windows.Input.KeyEventArgs e){if(e.Key==Key.Enter&&DailyRecords.SelectedItem is not null){e.Handled=true;OpenPanel();}}
    private void StripBack(object sender,RoutedEventArgs e)=>ScrollStrip(-3);
    private void StripForward(object sender,RoutedEventArgs e)=>ScrollStrip(3);
    private void ScrollStrip(int items)
    {
        if(FindChild<ScrollViewer>(DailyTimeline) is { } strip)strip.ScrollToHorizontalOffset(strip.HorizontalOffset+items);
    }
    private static TChild? FindChild<TChild>(DependencyObject root) where TChild:DependencyObject
    {
        for(var i=0;i<System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);i++)
        {
            var child=System.Windows.Media.VisualTreeHelper.GetChild(root,i);
            if(child is TChild found)return found;
            if(FindChild<TChild>(child) is { } deeper)return deeper;
        }
        return null;
    }
    private void TimelineWheel(object sender,System.Windows.Input.MouseWheelEventArgs e)
    {
        e.Handled=true;
        DayScroll.ScrollToVerticalOffset(DayScroll.VerticalOffset-e.Delta);
    }
    private void HeaderSearchChanged(object sender,TextChangedEventArgs e)=>HeaderSearchHint.Visibility=HeaderSearch.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
    private void HeaderSearchKey(object sender,System.Windows.Input.KeyEventArgs e)
    {
        if(e.Key!=Key.Enter||HeaderSearch.Text.Trim().Length==0)return;
        e.Handled=true;SearchFromHeader();
    }
    private int _searchKind;
    private void SearchFromHeader()=>ShowGlobal().Search(HeaderSearch.Text.Trim(),_searchKind);
    private void OpenSearchOptions(object sender,RoutedEventArgs e)=>SearchOptionsPopup.IsOpen=true;
    private void SearchKindClicked(object sender,RoutedEventArgs e)
    {
        var choice=(RadioButton)sender;_searchKind=int.Parse((string)choice.Tag,System.Globalization.CultureInfo.InvariantCulture);
        // the arrow names the category while the search is narrowed
        SearchOptions.Content=_searchKind==0?"▾":$"{choice.Content} ▾";
        SearchOptionsPopup.IsOpen=false;
        if(HeaderSearch.Text.Trim().Length>0)SearchFromHeader();
    }
    private void ClearSearch(object sender,RoutedEventArgs e)
    {
        HeaderSearch.Text="";_searchKind=0;SearchOptions.Content="▾";SearchOptionsPopup.IsOpen=false;
        SearchKinds.Children.OfType<RadioButton>().First().IsChecked=true;
        if(Workspace.Content is GlobalSearchWorkspace page)page.Search("",0);
        HeaderSearch.Focus();
    }
    private int _settingsCategory;
    private void SettingsSearchChanged(object sender,TextChangedEventArgs e)
    {
        SettingsSearchHint.Visibility=SettingsSearch.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
        RefreshSettingsCards();
    }
    private void SettingsCategoryClicked(object sender,RoutedEventArgs e)
    {
        _settingsCategory=int.Parse((string)((Button)sender).Tag,System.Globalization.CultureInfo.InvariantCulture);
        if(SettingsSearch.Text.Length>0)SettingsSearch.Text="";
        RefreshSettingsCards();SettingsScroll.ScrollToTop();
    }
    // Without a search one category is shown; a search shows every card that matches, whatever the category.
    private void RefreshSettingsCards()
    {
        var words=TextNorm.Fold(SettingsSearch.Text).Split(' ',StringSplitOptions.RemoveEmptyEntries);
        var cards=SettingsCards.Children.OfType<Border>().ToArray();
        var buttons=SettingsRail.Children.OfType<Button>().ToArray();
        for(int i=0;i<cards.Length;i++)
        {
            var keys=TextNorm.Fold((string)cards[i].Tag);
            bool shown=words.Length==0?i==_settingsCategory:words.All(w=>keys.Contains(w,StringComparison.Ordinal));
            cards[i].Visibility=shown?Visibility.Visible:Visibility.Collapsed;
            bool selected=words.Length==0&&i==_settingsCategory;
            buttons[i].SetResourceReference(Control.BorderBrushProperty,selected?"OpsisAccentBrush":"OpsisSurfaceBrush");buttons[i].BorderThickness=new Thickness(selected?2:1);
            AutomationProperties.SetItemStatus(buttons[i],selected?T("Ενεργή κατηγορία","Active category"):"");
        }
    }
    // Updates, feed and diagnostics open inside their frame; the page is created when the frame opens and released when it closes.
    private void SettingsFrameExpanded(object sender,RoutedEventArgs e)
    {
        if(!ReferenceEquals(sender,e.OriginalSource)||sender is not Expander {Content:ContentControl host} frame||host.Content is not null)return;
        host.Content=ReferenceEquals(frame,UpdatesFrame)?new UpdateWorkspace(_startupOffer,()=>_personalDraft is not null):
            ReferenceEquals(frame,FeedFrame)?new FeedWorkspace(_store,PublishFeed):new DiagnosticsWorkspace(_store,_settings.Theme,CulturalRoot);
    }
    private void SettingsFrameCollapsed(object sender,RoutedEventArgs e)
    {
        if(!ReferenceEquals(sender,e.OriginalSource)||sender is not Expander {Content:ContentControl host})return;
        if(host.Content is IDisposable page)page.Dispose();
        host.Content=null;
    }
    private void CloseSettingsFrames()
    {
        foreach(var frame in new[]{UpdatesFrame,FeedFrame,DiagnosticsFrame})frame.IsExpanded=false;
    }
    private void OpenFeaturedImage(object sender,RoutedEventArgs e){OpenFeatured(sender,e);OpenImages(sender,e);}
    private void ToggleReading(object sender,RoutedEventArgs e)
    {
        _reading=!_reading;_settings.ReadingMode=_reading;ApplyReadingMode();RefreshDayImages();SaveSettings();
    }
    private void ApplyReadingMode()
    {
        var visibility=_reading?Visibility.Collapsed:Visibility.Visible;
        FastingSummary.Visibility=CounterGrid.Visibility=FilterChips.Visibility=visibility;RefreshFeaturedPanel();RefreshNamesPanel();RefreshTimelinePanel();ApplyPanel();
        ReadingToggle.Content=_reading?T("Πλήρης επισκόπηση","Full overview"):T("Λειτουργία ανάγνωσης","Reading mode");
        System.Windows.Automation.AutomationProperties.SetItemStatus(ReadingToggle,_reading?T("Ενεργή","Active"):T("Ανενεργή","Inactive"));
    }
    private void RefreshNamesPanel(){DailyNamesPanel.Visibility=!_reading&&_model.HasNames?Visibility.Visible:Visibility.Collapsed;}
    private void RefreshTimelinePanel(){DailyTimelinePanel.Visibility=!_reading&&_model.HasTimeline?Visibility.Visible:Visibility.Collapsed;StripRow.Visibility=_model.ActiveSection=="all"?Visibility.Visible:Visibility.Collapsed;}
    // every tab shows one thing: the saint belongs to the whole day and to the feasts
    private void RefreshFeaturedPanel(){FeaturedPanel.Visibility=!_reading&&_model.ActiveSection is "all" or "celebrations"?Visibility.Visible:Visibility.Collapsed;}
    private void TimelineSelectionChanged(object sender,SelectionChangedEventArgs e)
    {
        if(!_ready||DailyTimeline.SelectedItem is not DayPreviewModel.Record record)return;
        if(_model.SelectTimelineRecord(record))OpenPanel();
    }
    private string? FeedFolder=>_smokeRoot is null?null:Path.Combine(_smokeRoot,"automatic-feed");
    private void ConfigureFeed()
    {
        if(!_settings.AutomaticPublicFeed){StopFeed();return;}
        _feedOwner??=new FeedPublication(FeedFolder);
        if(_feedTimer is null)
        {
            _feedTimer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMinutes(1)};
            _feedTimer.Tick+=FeedTick;_feedTimer.Start();
        }
        FeedTick(null,EventArgs.Empty);
    }
    private void FeedTick(object? sender,EventArgs e)
    {
        if(_feedOwner is null)return;
        var key=(DateOnly.FromDateTime(DateTime.Today),_store.Region,Loc.Language);
        if(_lastFeed==key&&_feedOwner.HasOwnership)return;
        var result=_feedOwner.Publish(_store,key.Item1);
        if(result is FeedWriteResult.Written or FeedWriteResult.Unchanged)_lastFeed=key;
        FeedPreferenceStatus.Text=FeedWorkspace.ResultText(result);
    }
    private void StopFeed()
    {
        if(_feedTimer is not null){_feedTimer.Stop();_feedTimer.Tick-=FeedTick;_feedTimer=null;}
        _feedOwner?.Dispose();_feedOwner=null;_lastFeed=null;FeedPreferenceStatus.Text="";
    }
    private void FeedPreferenceChanged(object sender,RoutedEventArgs e)
    {
        if(!_ready)return;_settings.AutomaticPublicFeed=FeedPreference.IsChecked==true;ConfigureFeed();SaveSettings();
    }
    private FeedWriteResult PublishFeed()
    {
        if(_feedOwner is not null)return _feedOwner.Publish(_store);
        using var once=new FeedPublication(FeedFolder);return once.Publish(_store);
    }
    private void OpenFeed(object sender,RoutedEventArgs e)=>ShowWorkspace(new FeedWorkspace(_store,PublishFeed));
    private void OpenDayText(object sender,RoutedEventArgs e)=>ShowWorkspace(new DayTextWorkspace(_model.DateTitle,_model.Fasting,_model.AllRecords,_settings.ReadingFontSize,CurrentDate));
    private void CopyRecord(object sender,RoutedEventArgs e)
    {
        if(_model.Selected is not { } record)return;
        try{Clipboard.SetText(DayTextWorkspace.Format(record));DayStatus.Text=T("Το τεκμήριο αντιγράφηκε.","Record copied.");}
        catch(System.Runtime.InteropServices.ExternalException){DayStatus.Text=T("Μη διαθέσιμο πρόχειρο.","Clipboard unavailable.");}
    }
    private void OpenDaySources(object sender,RoutedEventArgs e)
    {
        if(_model.Selected?.Sources is not { } sources)return;
        ShowWorkspace(new EvidenceWorkspace(sources));
    }
    private void OpenDiagnostics(object sender,RoutedEventArgs e)=>ShowWorkspace(new DiagnosticsWorkspace(_store,_settings.Theme,CulturalRoot));
    private void OpenHome(object sender,RoutedEventArgs e)
    {
        _model.Filter="";_model.SelectSection.Execute("all");ShowDay();
    }
    private void OpenFeatured(object sender,RoutedEventArgs e)
    {
        OpenHome(sender,e);if(_model.FeaturedRecord is { } record){_model.Selected=record;OpenPanel();}
    }
    private void OpenUpdates(object sender,RoutedEventArgs e)=>ShowWorkspace(new UpdateWorkspace(_startupOffer,()=>Workspace.Content is PersonalWorkspace personal?personal.IsDirty:_personalDraft is not null));
    private void StartupUpdateChanged(object sender,RoutedEventArgs e)
    {
        if(!_ready)return;
        _settings.StartupUpdateCheck=StartupUpdatePreference.IsChecked==true;
        if(!_settings.StartupUpdateCheck){_startupUpdate?.Cancel();_startupOffer=null;RefreshUpdateBanner();}
        SaveSettings();
    }
    private async void StartStartupCheck(object sender,RoutedEventArgs e)
    {
        Loaded-=StartStartupCheck;
        if(_smokeRoot is not null)return;
        // like GearWin: once at the start and then once a day while the program stays open
        var daily=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromHours(24)};
        daily.Tick+=(_,_)=>CheckForUpdate();Closed+=(_,_)=>daily.Stop();daily.Start();
        CheckForUpdate();
    }
    private async void CheckForUpdate()
    {
        if(_disposed||!_settings.StartupUpdateCheck||_startupUpdate is not null)return;
        var cts=new CancellationTokenSource();_startupUpdate=cts;
        try
        {
            var result=await new UpdateChecker().CheckAsync(UpdateWorkspace.CurrentVersion,ct:cts.Token);
            if(!_disposed&&!cts.IsCancellationRequested&&_settings.StartupUpdateCheck&&result.Outcome==UpdateOutcome.Available)
            {_startupOffer=result.Update;RefreshUpdateBanner();}
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Net.Http.HttpRequestException or OperationCanceledException){}
        finally{if(ReferenceEquals(_startupUpdate,cts))_startupUpdate=null;cts.Dispose();}
    }
    private void RefreshUpdateBanner()
    {
        UpdateBanner.Visibility=_startupOffer is null?Visibility.Collapsed:Visibility.Visible;
        if(_startupOffer is { } offer)UpdateBanner.Content=T("Διαθέσιμη έκδοση: ","Available release: ")+offer.Tag;
    }
    private void ResetAppearanceClicked(object sender,RoutedEventArgs e)
    {
        if(AppMessage.Show(this,T("Επαναφορά μόνο των ρυθμίσεων εμφάνισης; Τα προσωπικά δεδομένα και οι επιλογές δημοσίευσης διατηρούνται.","Reset appearance only? Private data and publication preferences are retained."),T("Επαναφορά εμφάνισης","Reset appearance"),MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes)ResetAppearance();
    }
    private void ResetAppearance()
    {
        var defaults=new PreviewSettings();_ready=false;
        try
        {
            _settings.Theme=defaults.Theme;_settings.Motion=defaults.Motion;_settings.ShowImages=defaults.ShowImages;
            _settings.ReadingMode=defaults.ReadingMode;_settings.ReadingFontSize=defaults.ReadingFontSize;_settings.NavigationVisible=defaults.NavigationVisible;
            ThemePicker.SelectedIndex=Array.IndexOf(PreviewSettings.Themes,_settings.Theme);ApplyAppearance(_settings.Theme);
            Motion.IsChecked=_settings.Motion;ImagePreference.IsChecked=_settings.ShowImages;ReadingSizePicker.SelectedIndex=0;
            _reading=_settings.ReadingMode;SetNavigation(_settings.NavigationVisible);ApplyReadingSize();ApplyReadingMode();RefreshDayImages();
        }
        finally{_ready=true;}
        SaveSettings();
    }
    private void OpenHelp(object sender,RoutedEventArgs e)=>OpenWorkspace(()=>new HelpWorkspace(OpenWelcome));
    private void OpenWelcome()=>ShowWorkspace(new WelcomeWorkspace(ThemePicker,LanguagePicker,RegionPicker,StartupUpdatePreference,ReminderPreference,ShowDay));
    private void ShowFirstWelcome(object sender,RoutedEventArgs e)
    {
        Loaded-=ShowFirstWelcome;
        // not over a record opened from a link, and never in a test run
        if(_smokeRoot is not null||_settings.WelcomeSeen||Workspace.Visibility==Visibility.Visible)return;
        _settings.WelcomeSeen=true;SaveSettings();OpenWelcome();
    }
    private void OpenSettings(object sender,RoutedEventArgs e)
    {
        RefreshAstronomyPicker();
        if(SettingsView.Visibility==Visibility.Visible)return;
        RememberPlace();ClearWorkspace();ReleaseDayImages();DayView.Visibility=Visibility.Collapsed;Workspace.Visibility=Visibility.Collapsed;SettingsView.Visibility=Visibility.Visible;RefreshSettingsCards();RefreshDailyReminderState();RefreshNavigation();AnimateOnce(SettingsView);
    }
    private sealed record AstronomyChoice(string Id,string Label);
    private void RefreshAstronomyPicker()
    {
        bool previous=_changing;_changing=true;
        try
        {
            AstronomySitePicker.ItemsSource=new[]{"auto"}.Concat(SkyCalendar.Sites.Select(s=>s.Id))
                .Select(id=>new AstronomyChoice(id,AstronomyWorkspace.SiteName(id))).ToArray();
            AstronomySitePicker.SelectedValue=_settings.AstronomySite;
        }
        finally{_changing=previous;}
    }
    private void AstronomySiteChanged(object sender,SelectionChangedEventArgs e)
    {
        if(!_ready||_changing||AstronomySitePicker.SelectedValue is not string id)return;
        if(id!="auto"&&!SkyCalendar.Sites.Any(s=>s.Id==id))return;
        if(id==_settings.AstronomySite)return;
        _settings.AstronomySite=id;SaveSettings();
    }
    private void RefreshReminder()
    {
        ReminderBanner.Visibility=Visibility.Collapsed;
        ArchiveReminderPreference.Content=T("Συμπερίληψη αρχειοθετημένων σειρών στις υπενθυμίσεις","Include archived series in reminders");
        if(!_settings.PersonalStartupReminder)return;
        try
        {
            var today=DateOnly.FromDateTime(DateTime.Today);
            var due=DailyReminder.Summary(_privatePath,today,6,_settings.ArchivePersonalReminder);
            ReminderBanner.Content=T("Προσωπικές υπενθυμίσεις","Personal reminders")+": "+due.Today+" / "+due.Total+" · "+T("σήμερα / 7 ημέρες","today / 7 days")+(due.Unavailable>0?" · "+T("Μερικά πρωτότυπα δεν αξιολογήθηκαν","Some originals could not be evaluated"):"");
            ReminderBanner.Visibility=Visibility.Visible;
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
        {ReminderBanner.Content=T("Οι προσωπικές υπενθυμίσεις δεν φορτώθηκαν","Personal reminders could not load");ReminderBanner.Visibility=Visibility.Visible;}
    }
    private void ReminderChanged(object sender,RoutedEventArgs e)
    {
        if(!_ready)return;_settings.PersonalStartupReminder=ReminderPreference.IsChecked==true;RefreshReminder();SaveSettings();
    }
    private void ArchiveReminderChanged(object sender,RoutedEventArgs e)
    {
        if(!_ready)return;_settings.ArchivePersonalReminder=ArchiveReminderPreference.IsChecked==true;RefreshReminder();SaveSettings();
    }
    private void RefreshDailyReminderState()
    {
        if(_smokeRoot is not null||!_settings.DailyPersonalReminder)return;
        try
        {
            var active=DailyReminder.IsConfigured();
            DailyReminderPreference.IsChecked=active;
            DailyReminderStatus.Text=active?T("Η ημερήσια εργασία είναι ενεργή.","Daily task is active."):T("Η εργασία δεν βρέθηκε ή δεν είναι ενεργή. Επιλέξτε ξανά για ενεργοποίηση.","Task missing or inactive. Select again to enable.");
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.Runtime.InteropServices.COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {
            DailyReminderPreference.IsChecked=false;
            DailyReminderStatus.Text=T("Δεν ήταν δυνατός ο έλεγχος: ","Could not verify: ")+ex.Message;
        }
    }
    private void DailyReminderChanged(object sender,RoutedEventArgs e)
    {
        if(!_ready)return;
        var enabled=DailyReminderPreference.IsChecked==true;
        var previous=_settings.DailyPersonalReminder;
        try
        {
            // The one-shot runner checks persisted opt-in before reading private data.
            // Persist disabling first, so even a failed task removal cannot show reminders.
            if(enabled&&_smokeRoot is null)DailyReminder.Configure(true);
            _settings.DailyPersonalReminder=enabled;
            _settings.Save(_settingsPath);
            if(!enabled&&_smokeRoot is null)DailyReminder.Configure(false);
            DailyReminderStatus.Text=enabled?T("Η ημερήσια εργασία ρυθμίστηκε.","Daily task configured."):T("Η ημερήσια εργασία απενεργοποιήθηκε.","Daily task disabled.");
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.Runtime.InteropServices.COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {
            _settings.DailyPersonalReminder=PreviewSettings.Load(_settingsPath).DailyPersonalReminder;
            if(enabled&&!previous&&!_settings.DailyPersonalReminder&&_smokeRoot is null)
                try{DailyReminder.Configure(false);}catch(Exception){}
            DailyReminderPreference.IsChecked=_settings.DailyPersonalReminder;
            DailyReminderStatus.Text=T("Η αλλαγή δεν ολοκληρώθηκε: ","Change could not complete: ")+ex.Message;
        }
    }
    private void ImagesChanged(object sender,RoutedEventArgs e)
    {
        if(!_ready)return;_settings.ShowImages=ImagePreference.IsChecked==true;RefreshDayImages();SaveSettings();
    }
    private void OpenDay(object sender,RoutedEventArgs e)=>ShowDay();
    private void DaySectionClicked(object sender,RoutedEventArgs e)=>ShowDay();
    private DateOnly CurrentDate=>DateOnly.FromDateTime(_model.SelectedDate??DateTime.Today);
    private T ShowWorkspace<T>(T page) where T:UserControl
    {
        if(Workspace.Visibility!=Visibility.Visible||Workspace.Content?.GetType()!=page.GetType())RememberPlace();
        SettingsView.Visibility=Visibility.Collapsed;ClearWorkspace();ReleaseDayImages();DayView.Visibility=Visibility.Collapsed;Workspace.Content=page;Workspace.Visibility=Visibility.Visible;
        RefreshNavigation();AnimateOnce(Workspace);
        return page;
    }
    // Match the legacy same-page navigation guard. Construct only on a real
    // change of workspace; never cache inactive controls or private genealogy.
    private T OpenWorkspace<T>(Func<T> factory) where T:UserControl
    {
        if(Workspace.Visibility==Visibility.Visible&&Workspace.Content is T current)return current;
        return ShowWorkspace(factory());
    }
    private CalendarWorkspace ShowCalendar()=>OpenWorkspace(()=>new CalendarWorkspace(CurrentDate,_store.Region));
    private AstronomyWorkspace ShowAstronomy()=>OpenWorkspace(()=>new AstronomyWorkspace(CurrentDate,_settings.AstronomySite=="auto"?(_store.Region=="cy"?"nicosia":"athens"):_settings.AstronomySite,
            site=>{_settings.AstronomySite=site;RefreshAstronomyPicker();SaveSettings();}));
    private void OpenHistoricalLexicon(object sender,RoutedEventArgs e)=>HistoricalReferenceDialogs.ShowLexicon(this);
    private void OpenHistoricalManuscripts(object sender,RoutedEventArgs e)=>HistoricalReferenceDialogs.ShowManuscripts(this);
    private HistoryWorkspace ShowHistory()=>OpenWorkspace(()=>new HistoryWorkspace(_store,term=>ShowAtlas().SearchForTerm(term),Path.Combine(Path.GetDirectoryName(Path.GetFullPath(_store.DataRoot).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar))??_store.DataRoot,"source-evidence","giga2-46505903627","authority-candidates.json")));
    private void NavigateDate(DateOnly d){_model.SetDate(d);_model.SelectSection.Execute("all");_model.Filter="";ShowDay();}
    private CalendarBrowser ShowCalendarBrowser()=>OpenWorkspace(()=>new CalendarBrowser(_store,CurrentDate,NavigateDate));
    private NameSearchWorkspace ShowNames()=>OpenWorkspace(()=>new NameSearchWorkspace(_store,CurrentDate.Year,NavigateDate));
    private GlobalSearchWorkspace ShowGlobal()=>OpenWorkspace(()=>new GlobalSearchWorkspace(_store,CurrentDate.Year,NavigateDate,OpenHistoryEntry));
    private string CulturalRoot=>_smokeRoot is not null&&Environment.GetEnvironmentVariable("CHRON_SOURCE_REVIEW_CULTURAL_ROOT") is {Length:>0} reviewRoot?Path.GetFullPath(reviewRoot):Path.Combine(Path.GetDirectoryName(Path.GetFullPath(_store.DataRoot).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar))??_store.DataRoot,"cultural-data");
    private MuseumWorkspace ShowMuseum()=>OpenWorkspace(()=>new MuseumWorkspace(CulturalRoot,Path.Combine(Path.GetDirectoryName(Path.GetFullPath(_store.DataRoot).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar))??_store.DataRoot,"source-evidence","giga2-46571820545","met.json")));
    private void OpenMuseum(object sender,RoutedEventArgs e)=>ShowMuseum();
    private AtlasWorkspace ShowAtlas()=>OpenWorkspace(()=>new AtlasWorkspace(CulturalRoot,term=>ShowHistory().SearchForTerm(term)));
    private void OpenAtlas(object sender,RoutedEventArgs e)=>ShowAtlas();
    private GenealogyWorkspace ShowGenealogy()=>OpenWorkspace(()=>new GenealogyWorkspace());
    private void OpenGlobal(object sender,RoutedEventArgs e){SearchFromHeader();HeaderSearch.Focus();}
    private void OpenGenealogy(object sender,RoutedEventArgs e)=>ShowGenealogy();
    private void OpenNames(object sender,RoutedEventArgs e)=>ShowNames();
    private void OpenCalendarBrowser(object sender,RoutedEventArgs e)=>ShowCalendarBrowser();
    private void OpenImages(object sender,RoutedEventArgs e)
    {
        if(_model.Selected?.Images is {Count:>0} images)new SelectedImageWindow(this,_store,images).ShowDialog();
        else DayStatus.Text=T("Δεν υπάρχουν εικόνες για την επιλεγμένη εγγραφή.","No images for the selected record.");
    }
    private PersonalWorkspace ShowPersonal()
    {
        if(Workspace.Visibility==Visibility.Visible&&Workspace.Content is PersonalWorkspace current)return current;
        var page=ShowWorkspace(new PersonalWorkspace(_privatePath,_smokeRoot is null?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Chronikologio","personal-calendar.json"):null));
        if(_personalDraft is { } draft){page.RestoreDraft(draft);_personalDraft=null;}
        return page;
    }
    public bool OpenHistoryEntry(string link)=>HistoryLink.TryParse(link,out var id)&&ShowHistory().OpenEntry(id);
    private void OpenCalendar(object sender,RoutedEventArgs e)=>ShowCalendar();
    private void OpenAstronomy(object sender,RoutedEventArgs e)=>ShowAstronomy();
    private void OpenHistory(object sender,RoutedEventArgs e)=>ShowHistory();
    private void OpenPersonal(object sender,RoutedEventArgs e)=>ShowPersonal();
    private void QuickThemeClicked(object sender,RoutedEventArgs e)
    {
        var next=SystemAppearance.Resolve(_settings.Theme) switch { "heritage-light"=>"heritage-dark", "heritage-dark"=>"heritage-light", "light"=>"dark", _=>"light" };
        ThemePicker.SelectedIndex=Array.IndexOf(PreviewSettings.Themes,next);
    }
    private void CycleTheme()
    {
        int index=Array.IndexOf(PreviewSettings.Themes,_settings.Theme);
        ThemePicker.SelectedIndex=(index+1)%PreviewSettings.Themes.Length;
    }
    private void RefreshWindowsAppearance(object? sender,EventArgs e){if(!_disposed&&_ready)ApplyAppearance(_settings.Theme);}
    private void ApplyAppearance(string preference)
    {
        if(_theme is null)return;
        var effective=SystemAppearance.Resolve(preference);bool contrast=SystemParameters.HighContrast;
        if(effective==_appliedPalette&&contrast==_appliedHighContrast)return;
        _theme.Apply(effective);_appliedPalette=effective;_appliedHighContrast=contrast;
    }
    private void ThemeChanged(object sender,SelectionChangedEventArgs e)
    {
        if(_theme is not null&&ThemePicker.SelectedItem is ComboBoxItem {Tag:string name})
        {ApplyAppearance(name);RefreshThemeIcon(name);if(_ready){_settings.Theme=name;SaveSettings();}}
    }
    // the sun offers the light appearance, the moon the dark one
    private void RefreshThemeIcon(string theme)=>QuickThemeButton.Content=SystemAppearance.Resolve(theme) is "light" or "heritage-light" or "dawn"?"\uE708":"\uE706";
    private void SaveSettings()
    {
        try{_settings.Save(_settingsPath);PreferenceStatus.Text="";}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){PreferenceStatus.Text=ex.Message;}
    }
    private void ApplyReadingSize(){ReadingDetail.FontSize=_settings.ReadingFontSize;ReadingDetail.LineHeight=Math.Ceiling(_settings.ReadingFontSize*1.7);ReadingEvidence.FontSize=_settings.ReadingFontSize;}
    private void ReadingSizeChanged(object sender,SelectionChangedEventArgs e)
    {
        if(!_ready)return;_settings.ReadingFontSize=ReadingSizePicker.SelectedIndex switch{1=>17,2=>20,_=>14};ApplyReadingSize();SaveSettings();
    }
    private void IntroModeChanged(object sender,SelectionChangedEventArgs e)
    {
        if(!_ready)return;
        var mode=PreviewSettings.IntroModeForIndex(IntroModePicker.SelectedIndex);
        if(mode==_settings.IntroMode)return;
        var previousMode=_settings.IntroMode;var previousAttempt=_settings.IntroAttempted;
        _settings.IntroMode=mode;
        if(mode=="once")_settings.IntroAttempted=false;
        try{_settings.Save(_settingsPath);PreferenceStatus.Text="";}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException)
        {
            _settings.IntroMode=previousMode;_settings.IntroAttempted=previousAttempt;
            _ready=false;try{IntroModePicker.SelectedIndex=PreviewSettings.IntroIndex(previousMode);}finally{_ready=true;}
            PreferenceStatus.Text=T("Η ρύθμιση εισαγωγής δεν αποθηκεύτηκε.","Intro preference was not saved.");
        }
    }
    private void IntroPreviewClicked(object sender,RoutedEventArgs e)=>ShowIntroPreview();
    private void ShowIntroPreview()
    {
        if(_disposed||_smokeRoot is not null||!IsVisible)return;
        try
        {
            var intro=new IntroWindow(Loc.Language=="en"?"english":"greek",reportProcessExit:false){Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,Topmost=false};
            intro.ShowDialog();
        }
        catch(Exception){PreferenceStatus.Text=T("Η εισαγωγή δεν είναι διαθέσιμη.","The introduction is unavailable.");}
    }
    private bool _startupPresentationEnabled;
    internal static bool CanAnimateSplash(bool preference,bool windowsAnimations,bool highContrast,bool minimized)
        =>preference&&windowsAnimations&&!highContrast&&!minimized;
    internal void EnableStartupIntro()
    {
        if(_smokeRoot is not null||_startupPresentationEnabled)return;
        _startupPresentationEnabled=true;
        StartupSplash.Opacity=1;
        StartupSplash.Visibility=Visibility.Visible;
        ContentRendered+=FinishStartupPresentation;
    }
    private void FinishStartupPresentation(object? sender,EventArgs e)
    {
        ContentRendered-=FinishStartupPresentation;
        if(_disposed)return;
        if(!CanAnimateSplash(_settings.Motion,SystemParameters.ClientAreaAnimation,SystemParameters.HighContrast,WindowState==WindowState.Minimized))
        {HideStartupSplash();ShowStartupIntro();return;}
        var fade=new DoubleAnimation(1,0,TimeSpan.FromMilliseconds(240)){FillBehavior=FillBehavior.Stop};
        fade.Completed+=(_,_)=>{if(_disposed)return;HideStartupSplash();ShowStartupIntro();};
        StartupSplash.BeginAnimation(OpacityProperty,fade);
    }
    private void HideStartupSplash()
    {
        StartupSplash.BeginAnimation(OpacityProperty,null);
        StartupSplash.Visibility=Visibility.Collapsed;
        StartupSplash.Opacity=1;
    }
    private void ShowStartupIntro()
    {
        if(_disposed||_smokeRoot is not null||!_settings.ShouldShowIntro||!IsVisible)return;
        // Once means one launch attempt, including skip or unavailable decoder, never a repeated prompt.
        if(_settings.IntroMode=="once")
        {
            _settings.IntroAttempted=true;
            try{_settings.Save(_settingsPath);}
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException)
            {_settings.IntroAttempted=false;PreferenceStatus.Text=T("Η ρύθμιση εισαγωγής δεν αποθηκεύτηκε.","Intro preference was not saved.");return;}
        }
        ShowIntroPreview();
    }
    private void MotionChanged(object sender,RoutedEventArgs e)
    {
        if(!_ready)return;_settings.Motion=Motion.IsChecked==true;SaveSettings();
    }
    private void PreferencesChanged(object sender,SelectionChangedEventArgs e)
    {
        if(!_ready||_changing)return;
        var lang=PreviewSettings.LanguageSetting(LanguagePicker.SelectedIndex);
        var region=RegionPicker.SelectedIndex==1?"cy":"gr";
        try
        {
            _changing=true;
            var store=region==_store.Region?_store:DayStore.Load(_store.DataRoot,region);
            if(store.Errors.Count>0||store.DayCount==0)throw new IOException("Unable to load regional library.");
            bool settingsOpen=SettingsView.Visibility==Visibility.Visible;ReleaseDayImages();_store=store;Loc.Set(Countries.Resolve(lang,region));_model.ChangeStore(store);_settings.Region=region;_settings.Language=lang;
            ApplyShellLanguage();RefreshReminder();if(Workspace.Content is WelcomeWorkspace welcome)welcome.Refresh();else if(!settingsOpen)ShowDay();FeedTick(null,EventArgs.Empty);SaveSettings();
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {LanguagePicker.SelectedIndex=PreviewSettings.LanguageIndex(_settings.Language);RegionPicker.SelectedIndex=_settings.Region=="cy"?1:0;PreferenceStatus.Text=ex.Message;}
        finally{_changing=false;}
    }
    private static readonly (string El,string En)[] ShellText=[
        ("Εισαγωγή εφαρμογής","Application introduction"),("Ποτέ","Never"),("Μία φορά","Once"),("Πάντα","Always"),("Προεπισκόπηση εισαγωγής","Preview introduction"),
        ("Όλη η ημέρα","Whole day"),("Άγιοι και εορτές","Saints and feasts"),("Εμφάνιση","Appearance"),("Υπενθυμίσεις","Reminders"),("Ενημερώσεις και ροή","Updates and feed"),("Γλώσσα και περιοχή","Language and region"),("Ρυθμίσεις","Settings"),("Έλεγχος ενημερώσεων","Check for updates"),("Ροή Σαν σήμερα / OPSIS","On this day / OPSIS feed"),("Διαγνωστικά εφαρμογής","App diagnostics"),("Μέγεθος κειμένου ανάγνωσης","Reading text size"),("Τόπος αστρονομίας","Astronomy site"),("Βοήθεια και διαγνωστικά","Help and diagnostics"),
        ("Αναζήτηση αγίων, γεγονότων, προσώπων…","Search saints, events, people…"),("Αναζήτηση στις ρυθμίσεις…","Search the settings…"),("Αναζήτηση στις ρυθμίσεις","Search the settings"),("Προηγούμενος άγιος","Previous saint"),("Επόμενος άγιος","Next saint"),
        ("Πίσω στη γραμμή ετών","Back on the timeline"),("Εμπρός στη γραμμή ετών","Forward on the timeline"),("Κλείσιμο","Close"),("Επιλογές αναζήτησης","Search options"),("Ιστορία / πρόσωπα","History / people"),("Αργίες / μνήμες","Holidays / remembrance"),("Εορτές","Feasts"),("Ονόματα","Names"),("Εκκαθάριση","Clear"),("Όλα","All"),
        ("ΧΡΟΝΙΚΟΛΟΓΙΟ","CHRONIKOLOGIO"),("Αρχική","Home"),("Όλες","All"),("Σκούρο","Dark"),("Φωτεινό","Light"),("Μεσάνυχτα","Midnight"),("Δάσος","Forest"),("Αυγή","Dawn"),("Υψηλή αντίθεση","Contrast"),("Heritage σκοτεινό","Heritage Dark"),("Heritage φωτεινό","Heritage Light"),("Εικόνα τεκμηρίου","Record image"),("Όπως τα Windows","Follow Windows"),("Γραμμή ιστορικών ετών","Historical year timeline"),("Ονόματα που εορτάζουν","Names celebrated today"),("Επαναφορά εμφάνισης","Reset appearance"),("Έλεγχος ενημερώσεων κατά την εκκίνηση","Check for updates at startup"),("Αυτόματη δημόσια ροή OPSIS","Automatic public OPSIS feed"),("Αντιγραφή τεκμηρίου","Copy record"),("Πηγές τεκμηρίου","Record sources"),("Πλήρες κείμενο ημέρας","Full day text"),("Ροή Σαν σήμερα / OPSIS","On this day / OPSIS feed"),("Προηγούμενο γεγονός","Previous event"),("Επόμενο γεγονός","Next event"),("Μέγεθος κειμένου ανάγνωσης","Reading text size"),("Κανονικό (14)","Normal (14)"),("Μεγάλο (17)","Large (17)"),("Πολύ μεγάλο (20)","Extra large (20)"),("Πλοήγηση","Navigation"),("Βοήθεια","Help"),("Ιστορική εικόνα","Historical image"),("Γλώσσα","Language"),("Χώρα","Country"),("Λειτουργία ανάγνωσης","Reading mode"),("Πλήρης επισκόπηση","Full overview"),("Αλλαγή πλάτους ανάγνωσης","Resize reading panels"),("Διαγνωστικά εφαρμογής","Application diagnostics"),("Καταχωρίσεις ημέρας","Daily records"),("Προηγούμενη ημέρα","Previous day"),("Επόμενη ημέρα","Next day"),("Ημερομηνία","Date"),("Αναζήτηση τίτλου στην επιλεγμένη ημέρα","Search titles on the selected day"),("Ρυθμίσεις","Settings"),("Προσωπικές υπενθυμίσεις κατά την εκκίνηση","Personal reminders at startup"),("Ημερήσια υπενθύμιση στις 09:00 (και με κλειστή εφαρμογή)","Daily reminder at 09:00 (also when closed)"),("Έλεγχος ενημερώσεων","Check for updates"),("Ανά χώρα","By country"),("Τόπος αστρονομίας","Astronomy site"),("Γλώσσα και περιοχή","Language and region"),("Προεπισκοπήσεις εικόνων","Image previews"),("Επιστροφή στην αρχική","Back to home"),("Σαν σήμερα","On this day"),("Εορτές / Αργίες","Feasts / Holidays"),("Πρόσωπα","People"),("Ημερολόγιο","Calendar"),("Ιστορία","History"),("Φωτεινό / Σκοτεινό","Light / Dark"),("2.0 · ΠΡΟΕΠΙΣΚΟΠΗΣΗ","2.0 · PREVIEW"),("ΗΜΕΡΟΛΟΓΙΟ","CALENDAR"),("ΙΣΤΟΡΙΑ","HISTORY"),
        ("Σήμερα / Όλα","Today / All"),("Εορτές","Feasts"),("Ονομαστικές εορτές","Name days"),("Αργίες","Holidays"),("Μήνας / Έτος","Month / Year"),
        ("Εργαλεία ημερολογίου","Calendar tools"),("Αστρονομία","Astronomy"),("Προσωπικό ημερολόγιο","Personal calendar"),
        ("Γεγονότα","Events"),("Γεννήσεις","Births"),("Θάνατοι","Deaths"),("Ιστορική βιβλιοθήκη / Κουίζ","History library / Quiz"),
        ("Θέμα εμφάνισης","Theme"),("Ήπιες μεταβάσεις","Subtle transitions"),("Σήμερα","Today"),("ΤΕΚΜΗΡΙΩΣΗ","EVIDENCE"),
        ("Εικόνες και δικαιώματα","Images and rights"),("Δημόσια βιβλιοθήκη μόνο ανάγνωσης · ιδιωτικός φάκελος χρήστη","Public library read-only · separate private user folder"),
        ("Ελλάδα","Greece"),("Κύπρος","Cyprus"),("Αναζήτηση ονομάτων","Name search"),("Καθολική αναζήτηση","Global search"),("Ιδιωτική γενεαλογία","Private genealogy"),("Αρχαίος άτλας","Ancient atlas"),("Μουσειακή συλλογή","Museum collection")];
    private void ApplyShellLanguage()
    {
        string Translate(string value)
        {foreach(var pair in ShellText)if(value==pair.El||value==pair.En)return T(pair.El,pair.En);return value;}
        UiLanguage.Apply(this,Translate,Workspace);
        Month.Build();Axis.InvalidateVisual();
        VersionLine.Text=(Loc.Language=="en"?"Version ":"Έκδοση ")+UpdateWorkspace.CurrentTag.Split('+')[0];
        SplashTitle.Text=T("ΧΡΟΝΙΚΟΛΟΓΙΟ","CHRONIKOLOGIO");SplashVersion.Text=VersionLine.Text;
        RefreshAstronomyPicker();
        AutomationProperties.SetName(NavigationToggle,T("Πλοήγηση","Navigation"));
        AutomationProperties.SetName(HelpButton,T("Βοήθεια","Help"));
        AutomationProperties.SetName(GlobalSearchButton,T("Καθολική αναζήτηση","Global search"));
        AutomationProperties.SetName(SettingsButton,T("Ρυθμίσεις","Settings"));
        AutomationProperties.SetName(QuickThemeButton,T("Φωτεινό / Σκοτεινό","Light / Dark"));
        AutomationProperties.SetName(Search,T("Αναζήτηση τίτλου ημέρας","Search selected day titles"));
        AutomationProperties.SetName(DailyRecords,T("Καταχωρίσεις ημέρας","Daily records"));
        AutomationProperties.SetName(LanguagePicker,T("Γλώσσα","Language"));
        AutomationProperties.SetName(RegionPicker,T("Χώρα","Country"));
        AutomationProperties.SetName(ThemePicker,T("Θέμα εμφάνισης","Theme"));
        AutomationProperties.SetName(IntroModePicker,T("Εισαγωγή εφαρμογής","Application introduction"));
        AutomationProperties.SetName(IntroPreviewButton,T("Προεπισκόπηση εισαγωγής","Preview introduction"));
        AutomationProperties.SetName(ReadingSizePicker,T("Μέγεθος κειμένου ανάγνωσης","Reading text size"));
        AutomationProperties.SetName(AstronomySitePicker,T("Τόπος αστρονομίας","Astronomy site"));
        AutomationProperties.SetName(DailyTimeline,T("Γραμμή ιστορικών ετών","Historical year timeline"));
        Title=T("Χρονικολόγιο 2.0","Chronikologio 2.0");
        DailyDatePicker.Language=UiLanguage.Current;DailyDatePicker.FirstDayOfWeek=DayOfWeek.Monday;
        DailyTimelinePanel.Header=T("Γραμμή ιστορικών ετών","Historical year timeline");DailyNamesPanel.Header=T("Ονόματα που εορτάζουν","Names celebrated today");
        // Refresh existing bindings without replacing them when culture and region change.
        NavDomestic.GetBindingExpression(ContentControl.ContentProperty)?.UpdateTarget();NavWorld.GetBindingExpression(ContentControl.ContentProperty)?.UpdateTarget();
        System.Windows.Automation.AutomationProperties.SetName(QuickThemeButton,T("Φωτεινό / Σκοτεινό","Light / Dark"));
        System.Windows.Automation.AutomationProperties.SetHelpText(QuickThemeButton,T("Εναλλαγή φωτεινής και σκοτεινής εμφάνισης. Ctrl+T: επόμενο θέμα.","Toggle light and dark appearance. Ctrl+T: next theme."));
        SettingsButton.ToolTip=T("Ρυθμίσεις","Settings");QuickThemeButton.ToolTip=T("Φωτεινό / Σκοτεινό","Light / Dark");RefreshThemeIcon(_settings.Theme);
        System.Windows.Automation.AutomationProperties.SetName(DetailImage,T("Εικόνα τεκμηρίου","Record image"));
        System.Windows.Automation.AutomationProperties.SetName(Search,T("Αναζήτηση τίτλου ημέρας","Search selected day titles"));RefreshFilterCards();ApplyReadingMode();RefreshUpdateBanner();
    }
    private void AssertShellLanguage(bool english)
    {
        Dispatcher.Invoke(()=>{},System.Windows.Threading.DispatcherPriority.ApplicationIdle);UpdateLayout();
        string Expected(string el,string en)=>english?en:el;
        if(!string.Equals(DailyDatePicker.Language.IetfLanguageTag,Expected("el-GR","en-GB"),StringComparison.OrdinalIgnoreCase)||DailyDatePicker.FirstDayOfWeek!=DayOfWeek.Monday)
            throw new Exception($"Calendar culture failed: {DailyDatePicker.Language.IetfLanguageTag}, {DailyDatePicker.FirstDayOfWeek}.");
        if(DailyTimelinePanel.Header?.ToString()!=Expected("Γραμμή ιστορικών ετών","Historical year timeline")||DailyNamesPanel.Header?.ToString()!=Expected("Ονόματα που εορτάζουν","Names celebrated today"))
            throw new Exception("Daily group localization failed.");
        if(System.Windows.Automation.AutomationProperties.GetName(QuickThemeButton)!=Expected("Φωτεινό / Σκοτεινό","Light / Dark"))
            throw new Exception("Theme accessible label failed.");
        AssertAccessibleControl(NavigationToggle,"shell.navigation",Expected("Πλοήγηση","Navigation"),PatternInterface.Invoke);
        AssertAccessibleControl(HelpButton,"shell.help",Expected("Βοήθεια","Help"),PatternInterface.Invoke);
        AssertAccessibleControl(GlobalSearchButton,"shell.search",Expected("Καθολική αναζήτηση","Global search"),PatternInterface.Invoke);
        AssertAccessibleControl(SettingsButton,"shell.settings",Expected("Ρυθμίσεις","Settings"),PatternInterface.Invoke);
        AssertAccessibleControl(QuickThemeButton,"shell.theme",Expected("Φωτεινό / Σκοτεινό","Light / Dark"),PatternInterface.Invoke);
        AssertAccessibleControl(Search,"day.search",Expected("Αναζήτηση τίτλου ημέρας","Search selected day titles"),PatternInterface.Value);
        AssertAccessibleControl(DailyRecords,"day.records",Expected("Καταχωρίσεις ημέρας","Daily records"),PatternInterface.Selection);
        AssertAccessibleControl(LanguagePicker,"settings.language",Expected("Γλώσσα","Language"),PatternInterface.Selection);
        AssertAccessibleControl(RegionPicker,"settings.country",Expected("Χώρα","Country"),PatternInterface.Selection);
        AssertAccessibleControl(ThemePicker,"settings.theme",Expected("Θέμα εμφάνισης","Theme"),PatternInterface.Selection);
        AssertAccessibleControl(ReadingSizePicker,"settings.reading-size",Expected("Μέγεθος κειμένου ανάγνωσης","Reading text size"),PatternInterface.Selection);
        AssertAccessibleControl(AstronomySitePicker,"settings.astronomy-site",Expected("Τόπος αστρονομίας","Astronomy site"),PatternInterface.Selection);
        if(!System.Windows.Data.BindingOperations.IsDataBound(NavDomestic,ContentControl.ContentProperty)||!System.Windows.Data.BindingOperations.IsDataBound(NavWorld,ContentControl.ContentProperty))
            throw new Exception("Country caption binding lost.");
        if(NavDomestic.Content?.ToString()!=_model.DomesticCaption||NavWorld.Content?.ToString()!=_model.WorldCaption)
            throw new Exception($"Country caption mismatch: {NavDomestic.Content} / {_model.DomesticCaption}; {NavWorld.Content} / {_model.WorldCaption}.");
        if(((ComboBoxItem)ThemePicker.Items[0]).Content?.ToString()!=Expected("Σκούρο","Dark"))
            throw new Exception("Theme label localization failed.");
    }
    private static void AssertAccessibleControl(FrameworkElement element,string id,string name,PatternInterface pattern)
    {
        var peer=UIElementAutomationPeer.CreatePeerForElement(element);
        if(peer is null||peer.GetAutomationId()!=id||peer.GetName()!=name||peer.GetPattern(pattern) is null)
            throw new Exception("Accessibility peer contract failed: "+id);
    }
    private static void VerifySharedWpfScope()
    {
        var owner = new Grid();
        var original = owner.Resources;
        using var scope = new ThemeScope(owner, "heritage-dark");
        if (original.MergedDictionaries.Count != 1) throw new Exception("Initial theme scope missing.");
        var replacement = new ResourceDictionary { ["HostMarker"] = "retained" };
        owner.Resources = replacement;
        scope.Apply("heritage-light");
        scope.Apply("heritage-dark");
        if (original.MergedDictionaries.Count != 0 || replacement.MergedDictionaries.Count != 1 ||
            !Equals(replacement["HostMarker"], "retained")) throw new Exception("Theme scope replacement failed.");
        var toggle = new System.Windows.Controls.Primitives.ToggleButton
        {
            Content = "_Toggle", Style = (Style)owner.FindResource("OpsisWpfToggle"),
            HorizontalContentAlignment = HorizontalAlignment.Right, VerticalContentAlignment = VerticalAlignment.Bottom
        };
        owner.Children.Add(toggle);
        owner.Measure(new Size(400, 100)); owner.Arrange(new Rect(0, 0, 400, 100));
        toggle.ApplyTemplate();
        if (toggle.Template.FindName("ToggleContent", toggle) is not ContentPresenter label ||
            label.HorizontalAlignment != HorizontalAlignment.Right || label.VerticalAlignment != VerticalAlignment.Bottom ||
            !label.RecognizesAccessKey) throw new Exception("Shared toggle content alignment failed.");
        scope.Dispose();
        if (replacement.MergedDictionaries.Count != 0 || !Equals(replacement["HostMarker"], "retained"))
            throw new Exception("Theme scope disposal failed.");
    }

    public void RunSmoke()
    {
        VerifySharedWpfScope();
        _model.SetDate(new DateOnly(2026,3,25));
        if(_model.Records.Count==0)throw new Exception("No records on fixture date.");
        _model.SelectSection.Execute("event");
        if(_model.Records.Count==0||_model.Records.Any(x=>x.Kind!="event"))throw new Exception("Event filter failed.");
        var actualEvents=_store.GetDay(new DateOnly(2026,3,25)).Events;
        _model.SelectSection.Execute("domestic");if(_model.Records.Count!=actualEvents.Count(e=>Countries.IsDomestic(_store.Region,e))||_model.Records.Any(r=>r.Domestic!=true))throw new Exception("Domestic event filter failed.");
        _model.SelectSection.Execute("world");if(_model.Records.Count!=actualEvents.Count(e=>!Countries.IsDomestic(_store.Region,e))||_model.Records.Any(r=>r.Domestic!=false)||_model.DomesticCount+_model.WorldCount!=_model.EventCount)throw new Exception("World event filter failed.");
        _model.SelectSection.Execute("celebrations");if(_model.Records.Count!=_model.FeastCount||_model.Records.Any(r=>r.Kind is not ("feast" or "holiday")))throw new Exception("Celebrations filter failed.");
        _model.SelectSection.Execute("people");if(_model.Records.Count!=_model.PeopleCount||_model.Records.Any(r=>r.Kind is not ("birth" or "death")))throw new Exception("People filter failed.");
        _model.Filter="unlikely-no-match-1";
        if(_model.Records.Count!=0||string.IsNullOrWhiteSpace(_model.EmptyMessage)||_model.HasSelectedImages)throw new Exception("Search filter failed.");
        _model.Filter="";_model.SelectSection.Execute("all");
        _model.Next.Execute(null);_model.Previous.Execute(null);
        if(_model.SelectedDate!=new DateTime(2026,3,25))throw new Exception("Date navigation failed.");
        ShowInTaskbar=false;WindowStartupLocation=WindowStartupLocation.Manual;Left=-30000;Top=-30000;
        Show();UpdateLayout();Dispatcher.Invoke(()=>{},System.Windows.Threading.DispatcherPriority.DataBind);
        if(Month.SelectedDate!=new DateTime(2026,3,25)||!System.Windows.Data.BindingOperations.IsDataBound(Month,MiniMonth.SelectedDateProperty))
            throw new Exception("Mini month initial binding failed.");
        Month.SelectDateFromUser(new DateTime(2026,3,26));
        Dispatcher.Invoke(()=>{},System.Windows.Threading.DispatcherPriority.DataBind);
        if(!System.Windows.Data.BindingOperations.IsDataBound(Month,MiniMonth.SelectedDateProperty)||
            Month.SelectedDate!=new DateTime(2026,3,26)||_model.SelectedDate!=new DateTime(2026,3,26))
            throw new Exception("Mini month broke the bound date selection.");
        Month.SelectDateFromUser(new DateTime(2026,3,25));
        Dispatcher.Invoke(()=>{},System.Windows.Threading.DispatcherPriority.DataBind);
        if(Month.SelectedDate!=new DateTime(2026,3,25)||_model.SelectedDate!=new DateTime(2026,3,25))
            throw new Exception("Mini month return navigation failed.");
        if(MiniMonth.AdjacentMonth(DateTime.MinValue,-1)!=null||MiniMonth.AdjacentMonth(DateTime.MaxValue,1)!=null||
            MiniMonth.AdjacentMonth(new DateTime(2024,1,31),1)!=new DateTime(2024,2,29))
            throw new Exception("Mini month boundary navigation failed.");
        if(_model.HasNames!=(DailyNamesPanel.Visibility==Visibility.Visible))throw new Exception("Celebrating names visibility failed.");
        if(_model.TimelineRecords.Count==0||!_model.TimelineRecords.Select(r=>r.Year).SequenceEqual(_model.TimelineRecords.Select(r=>r.Year).OrderBy(y=>y)))throw new Exception("Daily timeline ordering failed.");
        DailyTimelinePanel.IsExpanded=true;UpdateLayout();DailyTimeline.SelectedIndex=DailyTimeline.Items.Count-1;
        if(!ReferenceEquals(_model.Selected,DailyTimeline.SelectedItem))throw new Exception("Daily timeline navigation failed.");
        var timelineRecord=(DayPreviewModel.Record)DailyTimeline.SelectedItem;
        _model.Filter="unlikely-no-match-timeline";if(_model.HasTimeline||DailyTimelinePanel.Visibility!=Visibility.Collapsed||_model.SelectTimelineRecord(timelineRecord))throw new Exception("Timeline stale/empty state failed.");
        _model.Filter="";DailyTimelinePanel.IsExpanded=false;
        // Legacy shortcut parity through the same handler used by PreviewKeyDown.
        if(!HandleShortcut(Key.D1,ModifierKeys.Control)||Workspace.Content is not CalendarWorkspace)throw new Exception("Ctrl+1 calendar shortcut failed.");
        if(!HandleShortcut(Key.D2,ModifierKeys.Control)||Workspace.Content is not AstronomyWorkspace)throw new Exception("Ctrl+2 astronomy shortcut failed.");
        if(!HandleShortcut(Key.D3,ModifierKeys.Control)||Workspace.Content is not PersonalWorkspace)throw new Exception("Ctrl+3 personal shortcut failed.");
        if(!HandleShortcut(Key.D4,ModifierKeys.Control)||Workspace.Content is not HistoryWorkspace)throw new Exception("Ctrl+4 history shortcut failed.");
        if(!HandleShortcut(Key.OemComma,ModifierKeys.Control)||SettingsView.Visibility!=Visibility.Visible)throw new Exception("Ctrl+comma settings shortcut failed.");
        if(HandleShortcut(Key.D1,ModifierKeys.Control|ModifierKeys.Shift)||HandleShortcut(Key.D1,ModifierKeys.None))throw new Exception("Unexpected shortcut interception.");
        if(!HandleShortcut(Key.Escape,ModifierKeys.None)||DayView.Visibility!=Visibility.Visible)throw new Exception("Escape settings shortcut failed.");
        if(!HandleShortcut(Key.F1,ModifierKeys.None)||Workspace.Content is not HelpWorkspace)throw new Exception("F1 shortcut failed.");
        if(!HandleShortcut(Key.Escape,ModifierKeys.None)||HandleShortcut(Key.Escape,ModifierKeys.None))throw new Exception("Escape navigation guard failed.");
        // All ordinary workspace navigation is idempotent while active, but
        // a real departure still disposes/releases controls and private state.
        void Same<T>(Func<T> open) where T:UserControl
        {
            var first=open();
            if(!ReferenceEquals(first,open()))throw new Exception("Active workspace recreated: "+typeof(T).Name);
            ShowDay();
            if(Workspace.Content is not null)throw new Exception("Inactive workspace retained: "+typeof(T).Name);
            if(ReferenceEquals(first,open()))throw new Exception("Inactive workspace reused: "+typeof(T).Name);
            ShowDay();
        }
        Same(ShowCalendar);Same(ShowCalendarBrowser);Same(ShowNames);Same(ShowGlobal);
        Same(ShowHistory);Same(ShowAtlas);Same(ShowMuseum);Same(ShowGenealogy);
        var browser=ShowCalendarBrowser();browser.RunSmoke();ShowDay();
        ShowNames().RunSmoke();ShowDay();
        ShowGlobal().RunSmoke();ShowDay();
        ShowGenealogy().RunSmoke();ShowDay();
        if(Environment.GetEnvironmentVariable("CHRON_VERIFY_CULTURAL_PACK")=="1")
        {
            if(!File.Exists(Path.Combine(CulturalRoot,"manifest.json")))throw new Exception("Missing cultural development pack.");
            ShowAtlas().AssertPackLoaded(CulturalRoot);ShowDay();
            ShowMuseum().AssertPackLoaded(CulturalRoot);ShowDay();
        }
        var crossAtlas=ShowAtlas();crossAtlas.RunSmoke();
        if(!ReferenceEquals(crossAtlas,ShowAtlas()))throw new Exception("Active atlas state lost.");
        crossAtlas.SearchHistoryForSmoke();
        if(Workspace.Content is not HistoryWorkspace crossHistory||crossHistory.QueryText!="SYNTHETIC UNKNOWN DATE")
            throw new Exception("Atlas to history text search failed.");
        if(!ReferenceEquals(crossHistory,ShowHistory())||crossHistory.QueryText!="SYNTHETIC UNKNOWN DATE")
            throw new Exception("Active historical search lost.");
        crossHistory.SearchAtlasForSmoke();
        if(Workspace.Content is not AtlasWorkspace returnedAtlas||returnedAtlas.QueryText!="SYNTHETIC UNKNOWN DATE")
            throw new Exception("History to atlas text search failed.");
        ShowDay();
        ShowMuseum().RunSmoke();ShowDay();
        LanguagePicker.SelectedIndex=1;RegionPicker.SelectedIndex=1;
        if(_store.Region!="cy"||Loc.Language!="en"||!_model.CountLabel.EndsWith("records"))throw new Exception("Region/language preferences failed.");
        AssertShellLanguage(true);
        var saved=PreviewSettings.Load(_settingsPath);if(saved.Region!="cy"||saved.Language!="en")throw new Exception("Preferences persistence failed.");
        ShowNames().RunSmoke();ShowDay();ShowGlobal().RunSmoke();ShowDay();
        var englishCalendar=ShowCalendar();if(!englishCalendar.IsEnglishUi)throw new Exception("English calendar tools failed.");englishCalendar.RunSmoke();ShowDay();
        var englishSky=ShowAstronomy();if(!englishSky.IsEnglishUi)throw new Exception("English astronomy failed.");ShowDay();
        var englishHistory=ShowHistory();if(!englishHistory.IsEnglishUi)throw new Exception("English history failed.");ShowDay();
        var englishAtlas=ShowAtlas();if(!englishAtlas.IsEnglishUi)throw new Exception("English atlas failed.");ShowDay();
        var englishMuseum=ShowMuseum();if(!englishMuseum.IsEnglishUi)throw new Exception("English museum failed.");ShowDay();
        var englishGenealogy=ShowGenealogy();if(!englishGenealogy.IsEnglishUi)throw new Exception("English genealogy failed.");ShowDay();
        var englishPersonal=ShowPersonal();if(!englishPersonal.IsEnglishUi)throw new Exception("English personal calendar failed.");ShowDay();
        LanguagePicker.SelectedIndex=0;RegionPicker.SelectedIndex=0;
        AssertShellLanguage(false);
        var sample=_store.AllEvents.SelectMany(e=>e.Images??Array.Empty<ImageRef>()).FirstOrDefault();
        if(sample is null)throw new Exception("No image fixture in real library.");
        var thumb=SelectedImageWindow.Decode(_store.ReadImageBytes(sample),480);if(Math.Max(thumb.PixelWidth,thumb.PixelHeight)>480||!thumb.IsFrozen)throw new Exception("Thumbnail limit failed.");
        var decoded=SelectedImageWindow.Decode(_store.ReadImageBytes(sample));if(decoded.PixelWidth<=0||!decoded.IsFrozen)throw new Exception("Image decode failed.");
        var viewer=new SelectedImageWindow(this,_store,new[]{sample,sample});try
        {
            if(viewer.Owner!=this||viewer.ShowInTaskbar||!viewer.Resources.MergedDictionaries.Contains(Resources))throw new Exception("Dialog scope failed.");
            viewer.RunSmoke();
        }
        finally{viewer.Close();}
        if(viewer.Resources.MergedDictionaries.Contains(Resources))throw new Exception("Dialog resource scope retained after close.");
        var calendar=ShowCalendar();calendar.RunSmoke();UpdateLayout();ShowDay();
        OpenSettings(this,new RoutedEventArgs());
        AstronomySitePicker.SelectedValue="patras";
        if(PreviewSettings.Load(_settingsPath).AstronomySite!="patras")throw new Exception("Astronomy setting not persisted.");
        var selectedAstronomy=ShowAstronomy();
        if(selectedAstronomy.SelectedSiteId!="patras"||!ReferenceEquals(selectedAstronomy,ShowAstronomy()))throw new Exception("Astronomy preference or same-page preservation failed.");
        selectedAstronomy.SelectSiteForSmoke("limassol");
        OpenSettings(this,new RoutedEventArgs());
        if(AstronomySitePicker.SelectedValue as string!="limassol"||PreviewSettings.Load(_settingsPath).AstronomySite!="limassol")throw new Exception("Astronomy workspace setting not synchronized.");
        AstronomySitePicker.SelectedValue="auto";
        RegionPicker.SelectedIndex=1;
        if(ShowAstronomy().SelectedSiteId!="nicosia")throw new Exception("Automatic Cyprus astronomy site failed.");
        OpenSettings(this,new RoutedEventArgs());RegionPicker.SelectedIndex=0;
        if(ShowAstronomy().SelectedSiteId!="athens"||PreviewSettings.Load(_settingsPath).AstronomySite!="auto")throw new Exception("Automatic Greece astronomy site failed.");
        ShowDay();
        var astronomy=ShowAstronomy();astronomy.RunSmoke();ShowDay();
        var history=ShowHistory();history.RunSmoke();if(System.Windows.Automation.AutomationProperties.GetItemStatus(NavHistory)!="Ενεργή ενότητα")throw new Exception("Active navigation failed.");ShowDay();
        if(OpenHistoryEntry("file:///C:/Windows"))throw new Exception("Unsafe history link accepted.");
        if(!OpenHistoryEntry("birth:01-01:1484:8a13fb59"))throw new Exception("Known historical link failed.");ShowDay();
        var personal=ShowPersonal();personal.RunSmoke();ShowDay();
        _model.SelectSection.Execute("event");UpdateLayout();if(!HistoryGroup.IsExpanded||System.Windows.Automation.AutomationProperties.GetItemStatus(NavEvents)!="Ενεργή ενότητα")throw new Exception("Daily navigation state failed.");
        _model.SelectSection.Execute("people");UpdateLayout();
        if(PeopleCard.BorderThickness.Left!=2||System.Windows.Automation.AutomationProperties.GetItemStatus(PeopleCard)!="Ενεργό φίλτρο")throw new Exception("Active filter accessibility failed.");
        _model.Filter="unlikely-no-match-1";UpdateLayout();if(ImagesButton.IsEnabled||CopyRecordButton.IsEnabled||DaySourcesButton.IsEnabled)throw new Exception("Empty state action enabled.");
        var featuredBefore=_model.FeaturedRecord;
        if(_model.HasMultipleFeatured){_model.FeaturedNext.Execute(null);if(ReferenceEquals(featuredBefore,_model.FeaturedRecord))throw new Exception("Featured carousel next failed.");_model.FeaturedPrevious.Execute(null);if(!ReferenceEquals(featuredBefore,_model.FeaturedRecord))throw new Exception("Featured carousel previous failed.");}
        OpenFeatured(this,new RoutedEventArgs());
        if(_model.FeaturedRecord is not null && !ReferenceEquals(_model.Selected,_model.FeaturedRecord))throw new Exception("Featured navigation failed.");
        if(ReadingPanel.Visibility!=Visibility.Visible)throw new Exception("Reading panel did not open.");
        ClosePanel(this,new RoutedEventArgs());
        if(ReadingPanel.Visibility!=Visibility.Collapsed)throw new Exception("Reading panel did not close.");
        using(var intro=File.OpenRead(Path.Combine(IntroWindow.Folder,"intro.mp4")))
            if(!Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(intro)).Equals(IntroWindow.VideoSha256,StringComparison.OrdinalIgnoreCase)||!File.Exists(Path.Combine(IntroWindow.Folder,"poster-clean.png")))throw new Exception("Installer intro assets failed.");
        OpenWelcome();
        if(Workspace.Content is not WelcomeWorkspace guide)throw new Exception("Welcome guide did not open.");
        {
            // the program's own message window: themed, both answers, No on closing
            var (box,answer)=AppMessage.Create(this,"SYNTHETIC QUESTION; Δεύτερη γραμμή με αρκετό κείμενο για αναδίπλωση.","Δοκιμή",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No);
            box.Show();box.UpdateLayout();
            if(box.Background is null||box.WindowStyle!=WindowStyle.None||box.ActualWidth<360||answer()!=MessageBoxResult.No)throw new Exception("Themed message window failed.");
            if(Environment.GetEnvironmentVariable("CHRON_WPF_RENDER_DIR") is {Length:>0} messageShots)
            {
                Directory.CreateDirectory(messageShots);var content=(FrameworkElement)box.Content;
                var picture=new System.Windows.Media.Imaging.RenderTargetBitmap((int)content.ActualWidth,(int)content.ActualHeight,96,96,System.Windows.Media.PixelFormats.Pbgra32);picture.Render(content);
                var png=new System.Windows.Media.Imaging.PngBitmapEncoder();png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(picture));
                using var file=File.Create(Path.Combine(messageShots,"wpf-message.png"));png.Save(file);
            }
            box.Close();
        }
        for(int i=1;i<WelcomeWorkspace.Pages;i++){guide.Next();UpdateLayout();if(i==2&&Environment.GetEnvironmentVariable("CHRON_WPF_RENDER_DIR") is {Length:>0} shots){Directory.CreateDirectory(shots);Capture(shots,"wpf-welcome.png");}}
        if(guide.Page!=WelcomeWorkspace.Pages-1||StartupUpdatePreference.IsChecked==true||ReminderPreference.IsChecked==true)throw new Exception("Welcome guide pages failed.");
        guide.Next();
        if(DayView.Visibility!=Visibility.Visible)throw new Exception("Welcome guide did not close.");
        SettingsSearch.Text="υπενθύμ";
        if(SettingsCards.Children.OfType<Border>().Count(c=>c.Visibility==Visibility.Visible)!=1)throw new Exception("Settings search failed.");
        SettingsSearch.Text="";
        if(SettingsCards.Children.OfType<Border>().Count(c=>c.Visibility==Visibility.Visible)!=1)throw new Exception("Settings search reset failed.");
        foreach(var category in SettingsRail.Children.OfType<Button>().Reverse())SettingsCategoryClicked(category,new RoutedEventArgs());
        if(SettingsCards.Children.OfType<Border>().First().Visibility!=Visibility.Visible)throw new Exception("Settings category failed.");
        foreach(var frame in new[]{UpdatesFrame,FeedFrame,DiagnosticsFrame})
        {
            frame.IsExpanded=true;if(((ContentControl)frame.Content).Content is null)throw new Exception("Settings frame did not open.");
            frame.IsExpanded=false;if(((ContentControl)frame.Content).Content is not null)throw new Exception("Settings frame did not release its page.");
        }
        if(_model.EventCount!=_model.Records.Concat(_model.TimelineRecords).Count(r=>r.Kind=="event"))throw new Exception("Dashboard event count failed.");
        if(string.IsNullOrWhiteSpace(_model.FeaturedTitle))throw new Exception("Missing day feature title.");
        ThemePicker.SelectedIndex=Array.IndexOf(PreviewSettings.Themes,"heritage-dark");
        QuickThemeClicked(this,new RoutedEventArgs());
        if(_settings.Theme!="heritage-light")throw new Exception("Heritage quick theme failed.");
        QuickThemeClicked(this,new RoutedEventArgs());
        if(_settings.Theme!="heritage-dark")throw new Exception("Heritage quick theme reversal failed.");
        if(SystemAppearance.Resolve("system",()=>true)!="dark"||SystemAppearance.Resolve("system",()=>false)!="light"||SystemAppearance.Resolve("forest",()=>false)!="forest")throw new Exception("System theme resolution failed.");
        ThemePicker.SelectedIndex=Array.IndexOf(PreviewSettings.Themes,"system");
        if(PreviewSettings.Load(_settingsPath).Theme!="system"||_appliedPalette is not ("dark" or "light"))throw new Exception("System theme persistence failed.");
        CycleTheme();if(_settings.Theme!="dark")throw new Exception("Theme cycle wrap failed.");
        ThemePicker.SelectedIndex=Array.IndexOf(PreviewSettings.Themes,"heritage-dark");
        OpenSettings(this,new RoutedEventArgs());
        if(SettingsView.Visibility!=Visibility.Visible||DayView.Visibility==Visibility.Visible)throw new Exception("Settings navigation failed.");
        ReadingSizePicker.SelectedIndex=2;if(ReadingDetail.FontSize!=20||ReadingEvidence.FontSize!=20||PreviewSettings.Load(_settingsPath).ReadingFontSize!=20)throw new Exception("Reading size preference failed.");
        ReadingSizePicker.SelectedIndex=0;if(ReadingDetail.FontSize!=14)throw new Exception("Reading size restore failed.");
        if(!CanAnimateSplash(true,true,false,false)||CanAnimateSplash(false,true,false,false)||CanAnimateSplash(true,false,false,false)||CanAnimateSplash(true,true,true,false)||CanAnimateSplash(true,true,false,true))throw new Exception("Splash motion policy failed.");
        if(SplashBrand.Animate||StartupSplash.Visibility!=Visibility.Collapsed||StartupSplash.IsHitTestVisible)throw new Exception("Splash isolation failed.");
        StartupSplash.Visibility=Visibility.Visible;HideStartupSplash();
        if(StartupSplash.Visibility!=Visibility.Collapsed||StartupSplash.Opacity!=1)throw new Exception("Splash cleanup failed.");
        if(new PreviewSettings().ShouldShowIntro||new PreviewSettings{IntroMode="invalid"}.ShouldShowIntro)throw new Exception("Intro default must be off.");
        IntroModePicker.SelectedIndex=1;var introPrefs=PreviewSettings.Load(_settingsPath);
        if(introPrefs.IntroMode!="once"||!introPrefs.ShouldShowIntro)throw new Exception("Intro once preference failed.");
        introPrefs.IntroAttempted=true;introPrefs.Save(_settingsPath);
        if(PreviewSettings.Load(_settingsPath).ShouldShowIntro)throw new Exception("Intro once replay failed.");
        IntroModePicker.SelectedIndex=2;if(!PreviewSettings.Load(_settingsPath).ShouldShowIntro)throw new Exception("Intro always preference failed.");
        IntroModePicker.SelectedIndex=0;if(PreviewSettings.Load(_settingsPath).ShouldShowIntro)throw new Exception("Intro never preference failed.");
        IntroPreviewClicked(this,new RoutedEventArgs()); // smoke path never opens the video or mutates once state.
        StartupUpdatePreference.IsChecked=true;if(!PreviewSettings.Load(_settingsPath).StartupUpdateCheck||_startupUpdate is not null)throw new Exception("Startup update opt-in failed.");
        ThemePicker.SelectedIndex=0;Motion.IsChecked=true;ImagePreference.IsChecked=false;ReadingSizePicker.SelectedIndex=2;
        ResetAppearance();var restored=PreviewSettings.Load(_settingsPath);
        if(restored.Theme!="heritage-dark"||restored.Motion||!restored.ShowImages||restored.ReadingFontSize!=14||!restored.StartupUpdateCheck||restored.Region!="gr"||restored.Language!="el")throw new Exception("Appearance reset modified unrelated preferences.");
        StartupUpdatePreference.IsChecked=false;if(PreviewSettings.Load(_settingsPath).StartupUpdateCheck)throw new Exception("Startup update opt-out failed.");
        FeedPreference.IsChecked=true;
        if(!PreviewSettings.Load(_settingsPath).AutomaticPublicFeed||_feedOwner?.HasOwnership!=true||!File.Exists(Path.Combine(FeedFolder!,FeedExchange.FileName)))throw new Exception("Opt-in feed failed.");
        FeedPreference.IsChecked=false;if(_feedOwner is not null||_feedTimer is not null||PreviewSettings.Load(_settingsPath).AutomaticPublicFeed)throw new Exception("Feed opt-out failed.");
        ReminderPreference.IsChecked=true;
        if(!PreviewSettings.Load(_settingsPath).PersonalStartupReminder||ReminderBanner.Visibility!=Visibility.Visible)throw new Exception("Reminder preference failed.");
        ReminderPreference.IsChecked=false;
        if(PreviewSettings.Load(_settingsPath).PersonalStartupReminder||ReminderBanner.Visibility!=Visibility.Collapsed)throw new Exception("Reminder opt-out failed.");
        DailyReminderPreference.IsChecked=true;DailyReminderChanged(this,new RoutedEventArgs());
        if(!PreviewSettings.Load(_settingsPath).DailyPersonalReminder)throw new Exception("Daily reminder opt-in failed.");
        DailyReminderPreference.IsChecked=false;DailyReminderChanged(this,new RoutedEventArgs());
        if(PreviewSettings.Load(_settingsPath).DailyPersonalReminder)throw new Exception("Daily reminder opt-out failed.");
        if(ArchiveReminderPreference.IsChecked==true)throw new Exception("Archive reminders must be opt-in.");
        ArchiveReminderPreference.IsChecked=true;ArchiveReminderChanged(this,new RoutedEventArgs());
        if(!PreviewSettings.Load(_settingsPath).ArchivePersonalReminder)throw new Exception("Archive reminder opt-in failed.");
        ArchiveReminderPreference.IsChecked=false;ArchiveReminderChanged(this,new RoutedEventArgs());
        if(PreviewSettings.Load(_settingsPath).ArchivePersonalReminder)throw new Exception("Archive reminder opt-out failed.");
        if(DailyReminder.CountDue(Path.Combine(_smokeRoot!,"missing-reminder-calendar.json"),DateOnly.FromDateTime(DateTime.Today))!=0)throw new Exception("Empty daily reminder failed.");
        ImagePreference.IsChecked=false;
        if(PreviewSettings.Load(_settingsPath).ShowImages||FeatureImage.Source is not null||DetailImage.Source is not null)throw new Exception("Image preference failed.");
        ImagePreference.IsChecked=true;
        if(!PreviewSettings.Load(_settingsPath).ShowImages)throw new Exception("Image preference restore failed.");
        var legacy=Path.Combine(_smokeRoot!,"legacy.json");var migrated=Path.Combine(_smokeRoot!,"migrated.json");
        File.WriteAllText(legacy,"{\"Theme\":\"light\",\"Language\":\"en\",\"Region\":\"cy\",\"Animations\":true,\"AstronomySite\":\"nicosia\",\"PersonalStartupReminder\":true,\"Width\":1400,\"Height\":900,\"Maximized\":true}");
        var migration=PreviewSettings.LoadOrMigrate(migrated,legacy);
        if(migration.Theme!="heritage-light"||migration.Language!="en"||migration.Region!="cy"||!migration.Motion||!migration.PersonalStartupReminder||migration.Width!=1400||migration.Height!=900||!migration.Maximized||migration.AstronomySite!="nicosia"||!File.Exists(legacy))throw new Exception("Legacy settings migration failed.");
        migration.Theme="forest";migration.Save(migrated);
        if(PreviewSettings.LoadOrMigrate(migrated,legacy).Theme!="forest")throw new Exception("Existing settings overwritten.");
        var legacyAuto=Path.Combine(_smokeRoot!,"legacy-auto.json");var migratedAuto=Path.Combine(_smokeRoot!,"migrated-auto.json");
        var legacyAutoText="{\"Language\":\"auto\",\"Region\":\"cy\",\"Width\":\"invalid\",\"Height\":null,\"Animations\":true}";
        File.WriteAllText(legacyAuto,legacyAutoText);
        var automatic=PreviewSettings.LoadOrMigrate(migratedAuto,legacyAuto);
        if(automatic.Language!="auto"||automatic.Region!="cy"||automatic.Width!=1280||automatic.Height!=820||!automatic.Motion||
           PreviewSettings.Load(migratedAuto).Language!="auto"||File.ReadAllText(legacyAuto)!=legacyAutoText)
            throw new Exception("Automatic language migration or invalid legacy dimension handling failed.");
        LanguagePicker.SelectedIndex=2;RegionPicker.SelectedIndex=1;
        if(Loc.Language!=Countries.Resolve("auto","cy")||PreviewSettings.Load(_settingsPath).Language!="auto")throw new Exception("Country language selection failed.");
        RegionPicker.SelectedIndex=0;
        if(Loc.Language!=Countries.Resolve("auto","gr")||PreviewSettings.Load(_settingsPath).Language!="auto")throw new Exception("Country language persistence failed.");
        LanguagePicker.SelectedIndex=1;
        if(Loc.Language!="en"||PreviewSettings.Load(_settingsPath).Language!="en")throw new Exception("Explicit language override failed.");
        if(Month.Children.OfType<DockPanel>().First().Children.OfType<TextBlock>().Single().Text!=DateOnly.FromDateTime(Month.SelectedDate!.Value).ToString("MMMM yyyy",Loc.Culture))throw new Exception("Mini month kept the previous language.");
        LanguagePicker.SelectedIndex=0;
        var dir=Environment.GetEnvironmentVariable("CHRON_WPF_RENDER_DIR");
        ShowDay();ToggleReading(this,new RoutedEventArgs());UpdateLayout();
        if(!PreviewSettings.Load(_settingsPath).ReadingMode||CounterGrid.Visibility!=Visibility.Collapsed||FeaturedPanel.Visibility!=Visibility.Collapsed||DailyTimelinePanel.Visibility!=Visibility.Collapsed||FeatureImage.Source is not null)throw new Exception("Reading mode failed.");
        if(!string.IsNullOrEmpty(dir)){Directory.CreateDirectory(dir);Capture(dir,"wpf-reading.png");}
        ToggleReading(this,new RoutedEventArgs());if(PreviewSettings.Load(_settingsPath).ReadingMode||CounterGrid.Visibility!=Visibility.Visible)throw new Exception("Overview restore failed.");
        ToggleNavigation(this,new RoutedEventArgs());if(PreviewSettings.Load(_settingsPath).NavigationVisible||NavigationPanel.Visibility!=Visibility.Collapsed)throw new Exception("Navigation preference failed.");
        ToggleNavigation(this,new RoutedEventArgs());if(!PreviewSettings.Load(_settingsPath).NavigationVisible)throw new Exception("Navigation preference restore failed.");
        OpenDayText(this,new RoutedEventArgs());if(Workspace.Content is not DayTextWorkspace text||text.RecordCount!=_model.AllRecords.Count)throw new Exception("Full day text failed.");
        if(text.GroupedRecordCount!=text.RecordCount||text.SectionCount!=_model.AllRecords.Select(DayTextWorkspace.GroupKey).Distinct().Count())throw new Exception("Day text category grouping lost records.");
        if(text.JumpToSection("invalid-category"))throw new Exception("Day text admitted an unknown category.");
        foreach(var key in _model.AllRecords.Select(DayTextWorkspace.GroupKey).Distinct())if(!text.JumpToSection(key))throw new Exception("Day text category navigation failed: "+key);
        if(_model.AllRecords.Count>0)text.JumpToSection(DayTextWorkspace.GroupKey(_model.AllRecords[0]));
        if(!string.IsNullOrEmpty(dir))Capture(dir,"wpf-day-text.png");ShowDay();
        OpenFeed(this,new RoutedEventArgs());if(Workspace.Content is not FeedWorkspace feed)throw new Exception("Feed navigation failed.");feed.RunSmoke(Path.Combine(_smokeRoot!,"feed-test"));
        if(!string.IsNullOrEmpty(dir))Capture(dir,"wpf-feed.png");ShowDay();
        OpenDiagnostics(this,new RoutedEventArgs());if(Workspace.Content is not DiagnosticsWorkspace diagnostic||!diagnostic.HasLibrary)throw new Exception("Diagnostics navigation failed.");
        if(!string.IsNullOrEmpty(dir)){Directory.CreateDirectory(dir);Capture(dir,"wpf-diagnostics.png");}
        ShowDay();
        OpenUpdates(this,new RoutedEventArgs());if(Workspace.Content is not UpdateWorkspace updates||!updates.InitialActionsSafe)throw new Exception("Update navigation or initial action guard failed.");
        if(!string.IsNullOrEmpty(dir)){Directory.CreateDirectory(dir);Capture(dir,"wpf-updates.png");}
        ShowDay();
        OpenHelp(this,new RoutedEventArgs());
        if(Workspace.Content is not HelpWorkspace)throw new Exception("Help navigation failed.");
        if(!string.IsNullOrEmpty(dir)){Directory.CreateDirectory(dir);Capture(dir,"wpf-help.png");}
        ShowDay();OpenSettings(this,new RoutedEventArgs());
        if(!string.IsNullOrEmpty(dir)){Directory.CreateDirectory(dir);Capture(dir,"wpf-settings.png");}
        ShowDay();
        for(int i=0;i<ThemePicker.Items.Count;i++)
        {
            ThemePicker.SelectedIndex=i;
            UpdateLayout();AssertListSelection();
            OpenSettings(this,new RoutedEventArgs());UpdateLayout();AssertComboAppearance();ShowDay();
            if(string.IsNullOrEmpty(dir))continue;
            Directory.CreateDirectory(dir);
            Capture(dir,$"wpf-theme-{i}.png");
            ShowCalendar();Capture(dir,$"wpf-calendar-{i}.png");
            if(i==0)
            {
                ShowAstronomy().RunSmoke();Capture(dir,"wpf-astronomy.png");
                ShowHistory();Capture(dir,"wpf-history.png");
                ShowPersonal();Capture(dir,"wpf-personal.png");
                ShowCalendarBrowser();Capture(dir,"wpf-month.png");
                ShowNames().RunSmoke();Capture(dir,"wpf-names.png");
                ShowGlobal().RunSmoke();Capture(dir,"wpf-global.png");
                ShowGenealogy().RunSmoke();Capture(dir,"wpf-genealogy.png");
                ShowAtlas().RunSmoke();Capture(dir,"wpf-atlas-fixture.png");
                ShowMuseum().RunSmoke();Capture(dir,"wpf-museum-fixture.png");
            }
            ShowDay();
        }
        ThemePicker.SelectedIndex=Array.IndexOf(PreviewSettings.Themes,"heritage-dark");
        if(!string.IsNullOrEmpty(dir)){DailyRecords.ScrollIntoView(DailyRecords.SelectedItem);UpdateLayout();Capture(dir,"wpf-list-selection.png");}
        if(!string.IsNullOrEmpty(dir)){Width=850;Height=620;ToggleNavigation(this,new RoutedEventArgs());if(NavigationPanel.Visibility!=Visibility.Collapsed)throw new Exception("Navigation collapse failed.");Capture(dir,"wpf-compact.png");ToggleNavigation(this,new RoutedEventArgs());if(NavigationPanel.Visibility!=Visibility.Visible)throw new Exception("Navigation restore failed.");UpdateLayout();if(MonthCard.Visibility!=Visibility.Collapsed)throw new Exception("Compact month layout failed.");Capture(dir,"wpf-compact-sidebar.png");Width=1280;Height=820;LanguagePicker.SelectedIndex=1;RegionPicker.SelectedIndex=1;Capture(dir,"wpf-en-cy.png");ShowCalendar();Capture(dir,"wpf-calendar-en.png");ShowDay();LanguagePicker.SelectedIndex=0;RegionPicker.SelectedIndex=0;CaptureDpiMatrix(dir);CaptureCalendarToolsMatrix(dir);AssertCultureThemeMatrix();CaptureStartupMatrix(dir);CaptureR5FeatureMatrix(dir);}
        AssertHeaderLayout();
    }
    private void AssertComboAppearance()
    {
        ThemePicker.ApplyTemplate();UpdateLayout();
        if(ThemePicker.Template.FindName("DropToggle",ThemePicker) is not System.Windows.Controls.Primitives.ToggleButton toggle||
            ThemePicker.Template.FindName("PART_Popup",ThemePicker) is not System.Windows.Controls.Primitives.Popup popup||
            ThemePicker.Template.FindName("PopupChrome",ThemePicker) is not Border chrome||
            chrome.Background is not SolidColorBrush fill||TryFindResource("OpsisSurfaceBrush") is not SolidColorBrush surface||fill.Color!=surface.Color)
            throw new Exception("Shared combo template or popup palette failed.");
        int original=ThemePicker.SelectedIndex;
        // Popup opening is deferred until Loaded and binding/layout dispatcher work.
        void Drain(){Dispatcher.Invoke(()=>{},System.Windows.Threading.DispatcherPriority.ApplicationIdle);UpdateLayout();}
        Drain();
        ThemePicker.SetCurrentValue(ComboBox.IsDropDownOpenProperty,true);
        try
        {
            Drain();
            if(!ThemePicker.IsDropDownOpen||!popup.IsOpen||toggle.IsChecked!=true)
                throw new Exception($"Combo popup synchronization failed: loaded={ThemePicker.IsLoaded}, combo={ThemePicker.IsDropDownOpen}, popup={popup.IsOpen}, toggle={toggle.IsChecked}.");
        }
        finally{ThemePicker.SetCurrentValue(ComboBox.IsDropDownOpenProperty,false);Drain();}
        if(popup.IsOpen||toggle.IsChecked!=false||ThemePicker.SelectedIndex!=original)throw new Exception("Combo close or selection retention failed.");
        HeaderSearch.Text="Νικόλαος";SearchFromHeader();
        if(Workspace.Visibility!=Visibility.Visible)throw new Exception("Header search failed.");
        ShowDay();OpenSettings(this,new RoutedEventArgs());OpenUpdates(this,new RoutedEventArgs());
        if(BackButton.Visibility!=Visibility.Visible)throw new Exception("Back button missing.");
        GoBack(this,new RoutedEventArgs());
        if(SettingsView.Visibility!=Visibility.Visible)throw new Exception("Back to settings failed.");
        GoBack(this,new RoutedEventArgs());
        if(DayView.Visibility!=Visibility.Visible||BackButton.Visibility!=Visibility.Collapsed)throw new Exception("Back to home failed.");
        SearchFromHeader();
        SearchKindClicked(SearchKinds.Children.OfType<RadioButton>().ElementAt(3),new RoutedEventArgs());
        if(_searchKind!=3)throw new Exception("Search category failed.");
        ClearSearch(this,new RoutedEventArgs());
        if(_searchKind!=0||HeaderSearch.Text.Length!=0)throw new Exception("Search clear failed.");
        OpenHome(this,new RoutedEventArgs());
    }
    private void AssertCultureThemeMatrix()
    {
        // Reuse the existing shell, UIA and theme checks for every supported
        // explicit language/region pair. Run only in the render-evidence smoke,
        // not again in each packed/installed smoke. No physical display claims.
        int originalTheme=ThemePicker.SelectedIndex,originalLanguage=LanguagePicker.SelectedIndex,originalRegion=RegionPicker.SelectedIndex;
        int count=0;
        try
        {
            for(int region=0;region<2;region++)
            {
                RegionPicker.SelectedIndex=region;
                for(int language=0;language<2;language++)
                {
                    LanguagePicker.SelectedIndex=language;
                    for(int theme=0;theme<PreviewSettings.Themes.Length;theme++)
                    {
                        ThemePicker.SelectedIndex=theme;
                        ShowDay();UpdateLayout();
                        if(_store.Region!=(region==0?"gr":"cy")||Loc.Language!=(language==0?"el":"en")||_settings.Theme!=PreviewSettings.Themes[theme])
                            throw new Exception("Culture/theme matrix configuration mismatch.");
                        AssertShellLanguage(language==1);AssertHeaderLayout();AssertListSelection();
                        count++;
                        Console.WriteLine($"PASS culture-theme: {_store.Region}/{Loc.Language}/{_settings.Theme}");
                    }
                }
            }
            if(count!=4*PreviewSettings.Themes.Length)throw new Exception("Incomplete culture/theme matrix.");
            Console.WriteLine($"PASS culture-theme matrix: {count} combinations");
        }
        finally
        {
            RegionPicker.SelectedIndex=originalRegion;LanguagePicker.SelectedIndex=originalLanguage;ThemePicker.SelectedIndex=originalTheme;
            ShowDay();UpdateLayout();
        }
    }
    private void AssertListSelection()
    {
        if(DailyRecords.Items.Count==0)return;
        DailyRecords.SelectedIndex=0;
        DailyRecords.ScrollIntoView(DailyRecords.Items[0]);UpdateLayout();
        if(DailyRecords.ItemContainerGenerator.ContainerFromIndex(0) is not ListBoxItem item)throw new Exception("Daily list container unavailable.");
        item.ApplyTemplate();
        if(item.Template.FindName("SelectionStripe",item) is not Border stripe||stripe.Visibility!=Visibility.Visible||
            item.Template.FindName("ItemChrome",item) is not Border chrome||chrome.BorderBrush is not SolidColorBrush border||
            TryFindResource("OpsisAccentBrush") is not SolidColorBrush accent||border.Color!=accent.Color)
            throw new Exception("Shared list selection indicators failed.");
        if(item.Template.FindName("ItemFocus",item) is not Border focus||focus.IsHitTestVisible)throw new Exception("List keyboard focus overlay missing.");
        DailyRecords.SelectedIndex=-1;UpdateLayout();
        if(stripe.Visibility!=Visibility.Hidden)throw new Exception("List selection stripe remained after deselect.");
        DailyRecords.SelectedIndex=0;
    }
    private void AssertHeaderLayout(bool update=true)
    {
        if(update)UpdateLayout();
        var children=HeaderActions.Children.OfType<Button>().Concat(new[]{SearchOptions,GlobalSearchButton}).ToArray();
        if(children.Length!=5)throw new Exception("Missing header actions.");
        var boxes=children.Select(b=>new Rect(b.TranslatePoint(new Point(0,0),HeaderBar),b.RenderSize)).ToArray();
        foreach(var bounds in boxes)
            if(bounds.Width<20||bounds.Height<30||bounds.Left< -1||bounds.Top< -1||bounds.Right>HeaderBar.ActualWidth+1||bounds.Bottom>HeaderBar.ActualHeight+1)
                throw new Exception("Header action outside layout: "+bounds);
        for(int i=0;i<boxes.Length;i++)for(int j=i+1;j<boxes.Length;j++)
        {
            var overlap=Rect.Intersect(boxes[i],boxes[j]);
            if(!overlap.IsEmpty&&overlap.Width>1&&overlap.Height>1)throw new Exception("Overlapping header actions.");
        }
    }
    private void CaptureR5FeatureMatrix(string dir)
    {
        if(_smokeRoot is null)throw new InvalidOperationException("Feature evidence requires isolated smoke profile.");
        if(Environment.GetEnvironmentVariable("CHRON_R5_DIALOG_RENDER_DIR") is not {Length:>0} dialogDir)return;
        int originalTheme=ThemePicker.SelectedIndex,originalLanguage=LanguagePicker.SelectedIndex;
        try
        {
            foreach(var (theme,language) in new[]{("heritage-dark","el"),("heritage-light","en")})
            {
                ShowDay();ThemePicker.SelectedIndex=Array.IndexOf(PreviewSettings.Themes,theme);
                LanguagePicker.SelectedIndex=language=="en"?1:0;
                UpdateLayout();
                ShowGenealogy().CaptureR5Evidence(dialogDir);
                ShowDay();
                ShowAtlas().PrepareTemporalRenderFixture();
                Capture(dir,"wpf-atlas-temporal-fixture-"+language+".png");
                ShowDay();
            }
        }
        finally
        {
            ShowDay();ThemePicker.SelectedIndex=originalTheme;LanguagePicker.SelectedIndex=originalLanguage;
            UpdateLayout();
        }
    }

    private void CaptureStartupMatrix(string dir)
    {
        if(_smokeRoot is null)throw new InvalidOperationException("Startup render requires an isolated smoke profile.");
        int originalTheme=ThemePicker.SelectedIndex,originalLanguage=LanguagePicker.SelectedIndex;
        double originalWidth=Width,originalHeight=Height;
        try
        {
            Width=1280;Height=820;
            foreach(var theme in new[]{"heritage-dark","heritage-light"})
            foreach(var language in new[]{"el","en"})
            {
                ThemePicker.SelectedIndex=Array.IndexOf(PreviewSettings.Themes,theme);
                LanguagePicker.SelectedIndex=language=="en"?1:0;
                ShowDay();UpdateLayout();
                StartupSplash.Visibility=Visibility.Visible;
                UpdateLayout();
                if(!StartupSplash.IsVisible||SplashBrand.Animate||SplashBrand.ActualWidth<=0||
                   SplashTitle.Text!=(language=="en"?"CHRONIKOLOGIO":"ΧΡΟΝΙΚΟΛΟΓΙΟ")||SplashVersion.Text!=VersionLine.Text)
                    throw new Exception("Startup brand/layout mismatch.");
                foreach(int dpi in new[]{96,192})Capture(dir,$"wpf-startup-splash-{theme}-{language}-{dpi}.png",dpi);
                HideStartupSplash();
                OpenSettings(this,new RoutedEventArgs());
                SettingsCategoryClicked(SettingsRail.Children.OfType<Button>().First(),new RoutedEventArgs());
                UpdateLayout();IntroPreviewButton.BringIntoView();UpdateLayout();
                if(!IntroModePicker.IsVisible||!IntroPreviewButton.IsVisible||IntroModePicker.ActualWidth<=0||
                   AutomationProperties.GetName(IntroModePicker)!=(language=="en"?"Application introduction":"Εισαγωγή εφαρμογής")||
                   IntroPreviewButton.Content?.ToString()!=(language=="en"?"Preview introduction":"Προεπισκόπηση εισαγωγής"))
                    throw new Exception("Intro settings accessibility/layout mismatch.");
                foreach(int dpi in new[]{96,192})Capture(dir,$"wpf-startup-settings-{theme}-{language}-{dpi}.png",dpi);
                ShowDay();
            }
            Console.WriteLine("PASS startup render matrix: 16 captures; virtual render, no media playback.");
        }
        finally
        {
            HideStartupSplash();ThemePicker.SelectedIndex=originalTheme;LanguagePicker.SelectedIndex=originalLanguage;
            Width=originalWidth;Height=originalHeight;ShowDay();UpdateLayout();
        }
    }
    private void CaptureDpiMatrix(string dir)
    {
        Width=850;Height=620;
        foreach(var (theme,language) in new[]{("heritage-dark","el"),("heritage-light","en")})
        {
            ThemePicker.SelectedIndex=Array.IndexOf(PreviewSettings.Themes,theme);
            LanguagePicker.SelectedIndex=language=="en"?1:0;
            ShowDay();UpdateLayout();AssertHeaderLayout();
            foreach(int dpi in new[]{120,144,192})Capture(dir,$"wpf-scale-{theme}-{dpi}.png",dpi);
        }
        foreach(var theme in new[]{"heritage-dark","heritage-light"})
        {
            ThemePicker.SelectedIndex=Array.IndexOf(PreviewSettings.Themes,theme);
            ShowDay();UpdateLayout();AssertHeaderLayout();
            CaptureLargeViewport(dir,$"wpf-large-{theme}-192.png");
        }
        Width=1280;Height=820;LanguagePicker.SelectedIndex=0;ThemePicker.SelectedIndex=Array.IndexOf(PreviewSettings.Themes,"heritage-dark");
        ShowDay();AssertHeaderLayout();
    }
    private void CaptureCalendarToolsMatrix(string dir)
    {
        // Explicit WPF layout avoids hosted-runner HWND size clamping.
        var root=(FrameworkElement)Content;
        double oldWidth=root.Width,oldHeight=root.Height;
        int originalTheme=ThemePicker.SelectedIndex,originalLanguage=LanguagePicker.SelectedIndex;
        bool originalNav=NavigationPanel.Visibility==Visibility.Visible;
        try
        {
            SetNavigation(true);
            foreach(var (theme,language) in new[]{("heritage-dark","el"),("heritage-light","en")})
            {
                ThemePicker.SelectedIndex=Array.IndexOf(PreviewSettings.Themes,theme);
                LanguagePicker.SelectedIndex=language=="en"?1:0;
                foreach(var (width,height,label) in new[]{(810,580,"compact"),(1240,780,"wide")})
                {
                    ShowDay();var tools=ShowCalendar();
                    root.Width=width;root.Height=height;
                    var m=root.Margin;var size=new Size(width+m.Left+m.Right,height+m.Top+m.Bottom);
                    root.Measure(size);root.Arrange(new Rect(new Point(0,0),size));
                    tools.ScrollToSection(false);tools.AssertResponsiveLayout();
                    if(Math.Abs(root.ActualWidth-width)>0.5||Math.Abs(root.ActualHeight-height)>0.5)
                        throw new Exception("Calendar tools explicit layout size mismatch.");
                    if(tools.ResultColumns!=(label=="wide"?2:1))
                        throw new Exception("Calendar tools compact/wide column count mismatch.");
                    Capture(dir,$"wpf-tools-{theme}-{label}-top.png",96,false);
                    tools.ScrollToSection(true);Capture(dir,$"wpf-tools-{theme}-{label}-bottom.png",96,false);
                }
            }
        }
        finally
        {
            root.Width=oldWidth;root.Height=oldHeight;root.InvalidateMeasure();
            SetNavigation(originalNav);ThemePicker.SelectedIndex=originalTheme;LanguagePicker.SelectedIndex=originalLanguage;
            ShowDay();UpdateLayout();
        }
    }
    private void CaptureLargeViewport(string dir,string name)
    {
        // HWND dimensions can be clamped by the runner display.
        var root=(FrameworkElement)Content;
        double oldWidth=root.Width,oldHeight=root.Height;
        try
        {
            root.Width=1920;root.Height=1080;
            var margin=root.Margin;
            var size=new Size(1920+margin.Left+margin.Right,1080+margin.Top+margin.Bottom);
            root.Measure(size);root.Arrange(new Rect(new Point(0,0),size));
            if(Math.Abs(root.ActualWidth-1920)>0.5||Math.Abs(root.ActualHeight-1080)>0.5)
                throw new Exception($"Explicit viewport layout failed: {root.ActualWidth} x {root.ActualHeight}");
            AssertHeaderLayout(false);Capture(dir,name,192,false);
        }
        finally{root.Width=oldWidth;root.Height=oldHeight;root.InvalidateMeasure();UpdateLayout();}
    }
    private void Capture(string dir,string name,int dpi=96,bool update=true)
    {
        if(update)UpdateLayout();var root=(FrameworkElement)Content;
        double scale=dpi/96d;
        var bmp=new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth*scale),(int)Math.Ceiling(root.ActualHeight*scale),dpi,dpi,PixelFormats.Pbgra32);
        bmp.Render(root);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
        using var stream=File.Create(Path.Combine(dir,name));encoder.Save(stream);
    }
    public void Dispose(){if(_disposed)return;_disposed=true;ContentRendered-=FinishStartupPresentation;HideStartupSplash();Activated-=RefreshWindowsAppearance;Loaded-=StartStartupCheck;_startupUpdate?.Cancel();StopFeed();_model.PropertyChanged-=ModelChanged;ReleaseDayImages();ClearWorkspace();_personalDraft=null;_theme?.Dispose();_theme=null;if(_smokeRoot is not null&&Directory.Exists(_smokeRoot))Directory.Delete(_smokeRoot,true);}
}