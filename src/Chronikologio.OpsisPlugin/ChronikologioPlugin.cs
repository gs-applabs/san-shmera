using System.Reflection;
using Chronikologio.Core;
using Chronikologio.UI;
using OpsisNewsCrawler.Plugin.Abstractions;

namespace Chronikologio.OpsisPlugin;

/// <summary>
/// Opsis plugin: offers the calendar widget (replacing the built-in one) and the "Σαν σήμερα" feed for the bars of the News Crawler.
/// </summary>
public sealed class ChronikologioPlugin : IOpsisNewsCrawlerPlugin, IPluginWidgetProvider, IPluginUpdateSource, IPluginHostSettingsAware
{
    public const string FeedKey = "san-simera";

    private volatile DailySnapshotService? _service;
    private string _language = "el";
    private readonly object _lifecycle = new();
    private readonly object _publicationGate = new();
    private bool _started, _paused;

    /// <summary>True when Opsis itself manages the updates of its plugins: the plugin then runs no update check of its own and shows no update card.</summary>
    public bool HostManagesUpdates { get; private set; }

    // Contract 1.0.0.0: where the update button of Opsis looks for new versions (the release asset is a zip of the plugin folder).
    public PluginUpdateSource GetUpdateSource() => new("gs-applabs/san-shmera", "Chronikologio-Plugin.zip");

    // Contract 1.0.0.0: the settings of the host. The interface language follows Opsis (the language of the contents, gr/cy x el/en, stays the plugin's own).
    public void SetHostSettings(PluginHostSettings settings)
    {
        HostManagesUpdates = settings.HostManagesUpdates;
        if (!string.IsNullOrEmpty(settings.Language)) SetLanguage(settings.Language);
    }

    public string Id => "chronikologio";
    public string Name => "Χρονικολόγιο — Timeline Calendar";
    private static string ProductVersion => typeof(ChronikologioPlugin).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "1.2.1";
    // The host uses System.Version, not SemVer. Never advertise a prerelease as stable.
    public string Version
    {
        get
        {
            var value = typeof(ChronikologioPlugin).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                .SingleOrDefault(a => a.Key == "OpsisHostVersion")?.Value ?? ProductVersion;
            if (!System.Version.TryParse(value, out _)) throw new InvalidOperationException("Invalid numeric OPSIS host version.");
            return value;
        }
    }

    public event Action<string>? NavigationRequested { add { } remove { } }

    // The calendar (Greece or Cyprus) is the one chosen in the stand-alone app's View menu; it is stored in the same settings file.
    // The service reads the data and makes the lines of the day on a background thread, so the bars never wait for the files.
    private DailySnapshotService Service => _service ??= new DailySnapshotService(
        PluginDataRoot.Resolve(Path.GetDirectoryName(typeof(ChronikologioPlugin).Assembly.Location) ?? AppContext.BaseDirectory, ProductVersion),
        UiSettings.Load().Region);

    public void Start()
    {
        lock (_lifecycle)
        {
        if (_started) return;
        _started = true;
        PluginLog.Write($"Start: plugin {Version}, language {_language}, host contract {typeof(PluginFeeds).Assembly.Location}");
        var service = Service;
        PluginFeeds.Register(new PluginFeed(FeedKey, "Σαν σήμερα", "On this day", BuildFeed));
        // a new snapshot (midnight, another country, another language): register the feed again, which tells the bars to ask for the lines again
        service.Changed += () => 
        {
            PluginLog.Write($"snapshot ready: {service.Current?.Items.Count} lines for {service.Current?.Date}, region {service.Current?.Region}; feeds registered now: {PluginFeeds.All().Count}");
            // Serialize publication with Stop's barrier without holding the
            // lifecycle lock during file generation or disk I/O.
            lock (_publicationGate)
            {
                lock (_lifecycle)
                {
                    if (!_started || _paused || !ReferenceEquals(_service, service)) return;
                    PluginFeeds.Register(new PluginFeed(FeedKey, "Σαν σήμερα", "On this day", BuildFeed));
                    if (service.Current is { } snapshot) TryPublishRich(snapshot);
                }
                try { FeedExchange.TryWrite(service.Store); }
                catch (ObjectDisposedException) { /* Stop raced with feed publication. */ }
            }
        };
        service.Start();
        PluginLog.Write($"feed '{FeedKey}' registered; feeds known to the host: {string.Join(", ", PluginFeeds.All().Select(f => f.Key))}");
        }
    }

    public void Stop()
    {
        DailySnapshotService? old;
        lock (_lifecycle)
        {
            _started = false;
            _paused = false;
            PluginFeeds.Unregister(FeedKey);
            old = _service;
            _service = null;
            _cached = null;
            _asked = 0;
        }
        // A callback that already passed the lifecycle check must finish before
        // Stop returns; later callbacks see the retired service and cannot write.
        lock (_publicationGate) { }
        old?.Dispose();
    }

    public void Pause()
    {
        lock (_lifecycle)
        {
            if (!_started || _paused) return;
            _paused = true;
            _service?.Pause();
        }
        // A publication already underway finishes before pause returns.
        lock (_publicationGate) { }
    }

    public void Resume()
    {
        lock (_lifecycle)
        {
            if (!_started || !_paused) return;
            _paused = false;
            _service?.Resume();
        }
    }
    public void Refresh() => _service?.Refresh();
    public void SetMode(string mode) { }
    public void SetPosition(string position) { }
    public void SetLanguage(string code)
    {
        _language = code;
        if (Loc.Set(code)) _service?.LanguageChanged();   // the interface language follows Opsis when the app has that language; otherwise it keeps its own
    }

    public void SetTheme(bool dark, int background, int surface, int border, int text, int textMuted, int accent, double opacity)
    {
        // The widget follows the colours of Opsis; every open calendar listens to the theme and restyles itself.
        ChronikologioTheme.SetFromHost(dark, background, surface, border, text, textMuted, accent);
    }

    public IReadOnlyList<PluginWidget> GetWidgets() => new[]
    {
        new PluginWidget("calendar", "Ημερολόγιο", "Calendar", CreateCalendar, ReplacesBuiltIn: "calendar")
    };

    public IReadOnlyList<PluginNavigationItem> GetNavigationItems() => Array.Empty<PluginNavigationItem>();
    public IReadOnlyList<PluginMenuItem> GetTrayMenuItems() => Array.Empty<PluginMenuItem>();

    public PluginAboutInfo GetAboutInfo() => new(
        Name, ProductVersion,
        "Εορτολόγιο, ημερολόγιο και «Σαν σήμερα» με βίους αγίων, ετυμολογίες ονομάτων και ιστορικά γεγονότα. Αντικαθιστά το ενσωματωμένο ημερολόγιο και προσθέτει τη ροή «Σαν σήμερα» στις μπάρες.",
        "Name days, calendar and \"on this day\" with saints' lives, name etymologies and history. Replaces the built-in calendar and adds the \"On this day\" feed to the bars.",
        "Χρονικολόγιο", "—",
        new[]
        {
            new PluginAboutSection("Δεδομένα", "Data",
                "Οι εγγραφές έχουν γραφτεί από την αρχή και δείχνουν ποια κατάσταση επαλήθευσης έχουν. Στο τέλος κάθε κειμένου αναφέρονται οι πηγές."),
            new PluginAboutSection("Ενημερώσεις", "Updates",
                "Ως plugin, το Χρονικολόγιο ενημερώνεται μόνο από το κουμπί ενημέρωσης του Opsis, όχι από δικό του έλεγχο. Οι εκδόσεις βρίσκονται στο github.com/gs-applabs/san-shmera (releases) με αρχείο SHA-256· ο εγκαταστάτης Setup ενημερώνει εφαρμογή και plugin μαζί, και ο Opsis μπορεί να ζητήσει νέα έγκριση για το ενημερωμένο plugin.")
        });

    private Control CreateCalendar()
    {
        DailySnapshotService service;
        lock (_lifecycle) service = Service;
        var panel = new CalendarPanel(service.Store);
        // Keep the existing service identity. A late click on a widget from a stopped
        // plugin must not recreate its database or timer.
        panel.StoreChanged += store =>
        {
            lock (_lifecycle)
                if (ReferenceEquals(_service, service)) service.UseStore(store);
        };
        return panel;
    }

    // The pinned contract contains the optional rich API. Keep calls behind a
    // non-inlined boundary so older physical host binaries can still use text.
    private static void TryPublishRich(DailySnapshot snapshot)
    {
        try { PublishRich(snapshot); }
        catch (MissingMethodException) { }
        catch (TypeLoadException) { }
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static void PublishRich(DailySnapshot snapshot)
    {
        var lines = Array.AsReadOnly(RichDayProjection.Project(snapshot).Select(line => new PluginRichFeedItem(
            line.EntryId, line.Text, Url: null, Kind: line.Kind, Summary: line.Text,
            ImageId: null, CountryCode: line.CountryCode, LanguageCode: line.LanguageCode,
            HistoricalYear: line.HistoricalYear, DetailId: null, Priority: line.Priority)).ToArray());
        PluginFeeds.RegisterRich(new PluginRichFeed(FeedKey, "Σαν σήμερα", "On this day", () => lines));
        foreach (var line in lines.Take(60))
            SuiteEventHub.Publish(new SuiteEvent(SuiteEventKind.Calendar, "chronikologio",
                line.EntryId, line.Text, snapshot.GeneratedAt, null, line.Summary, null, line.HistoricalYear));
    }

    // Called by the bars on the UI thread: only reads the ready snapshot (empty for the first moments after Start).
    private int _asked;
    private sealed record CachedFeed(DailySnapshot Snapshot, IReadOnlyList<PluginFeedItem> Items);
    private volatile CachedFeed? _cached;

    private IReadOnlyList<PluginFeedItem> BuildFeed()
    {
        if (Volatile.Read(ref _asked) < 3 && Interlocked.Increment(ref _asked) <= 3) PluginLog.Write($"the bars asked for the lines (time {_asked}); snapshot: {(_service?.Current is { } c ? c.Items.Count + " lines" : "not ready")}");
        var service = _service;
        if (service is null) return Array.Empty<PluginFeedItem>();
        service.CheckDate();
        var snapshot = service.Current;
        if (snapshot is null) return Array.Empty<PluginFeedItem>();
        var cache = _cached;
        if (cache is not null && ReferenceEquals(cache.Snapshot, snapshot)) return cache.Items;
        var items = Array.AsReadOnly(snapshot.Items.Select(i => new PluginFeedItem(i.Text)).ToArray());
        if (ReferenceEquals(_service, service)) _cached = new CachedFeed(snapshot, items);
        return items;
    }
}