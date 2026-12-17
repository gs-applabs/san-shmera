namespace Chronikologio.Core;

/// <summary>The "On this day" lines of one date, country and language, ready to be shown. Immutable: a new snapshot replaces it, it is never changed.</summary>
public sealed record DailySnapshot(DateOnly Date, string Region, string Language, IReadOnlyList<FeedItem> Items, DateTimeOffset GeneratedAt);

/// <summary>
/// Makes the snapshot of the day on a background thread, so that the bars of the News Crawler (which ask for the lines on the UI thread and need them at once)
/// never wait for the data files. The snapshot is made when the service starts, again at local midnight, when the country or the language changes and on
/// <see cref="Refresh"/>; <see cref="Changed"/> is raised after each new snapshot. <see cref="Current"/> is null until the first one is ready.
/// </summary>
public sealed class DailySnapshotService : IDisposable
{
    private readonly string _dataRoot;
    private readonly Func<DateOnly> _today;
    private readonly object _gate = new();
    private string _region;
    private DayStore? _store;
    private volatile DailySnapshot? _current;
    private System.Threading.Timer? _midnight;
    private volatile bool _disposed;
    private readonly object _workGate = new();
    private bool _workerRunning, _pending, _pendingReload, _started, _paused;

    public DailySnapshotService(string dataRoot, string region, Func<DateOnly>? today = null)
    {
        _dataRoot = dataRoot;
        _region = region;
        _today = today ?? (() => DateOnly.FromDateTime(DateTime.Now));
    }

    /// <summary>Raised on a background thread after a new snapshot is ready.</summary>
    public event Action? Changed;

    /// <summary>The newest snapshot, or null while the first one is being made.</summary>
    public DailySnapshot? Current => _current;

    /// <summary>The country of the snapshots (the calendar).</summary>
    public string Region { get { lock (_gate) return _region; } }

    /// <summary>The loaded database; waits for the first load (only for the widget, which needs the store itself and is created once).</summary>
    public DayStore Store
    {
        get
        {
            lock (_gate)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                return _store ??= DayStore.Load(_dataRoot, _region);
            }
        }
    }

    /// <summary>Starts the first snapshot and the midnight timer. Returns at once.</summary>
    public void Start()
    {
        lock (_workGate)
        {
            if (_disposed || _started) return;
            _started = true;
        }
        Rebuild(reload: false);
        ScheduleMidnight();
    }

    /// <summary>Pause scheduled work while keeping the last snapshot and loaded store.
    /// A build already in flight may finish; no new background work starts.</summary>
    public void Pause()
    {
        lock (_workGate)
        {
            if (_disposed) return;
            _paused = true;
            _midnight?.Dispose();
            _midnight = null;
        }
    }

    /// <summary>Reconcile deferred refreshes and local date on host resume.</summary>
    public void Resume()
    {
        lock (_workGate)
        {
            if (_disposed || !_paused) return;
            _paused = false;
            if (!_started) return;
        }
        Rebuild(reload: false);
        ScheduleMidnight();
    }

    /// <summary>The user chose another country: new database, new snapshot.</summary>
    public void SetRegion(string region)
    {
        lock (_gate)
        {
            if (_disposed || region == _region) return;
            _region = region;
            _store = null;
        }
        Rebuild(reload: true);
    }

    /// <summary>Reuse the store already loaded by the calendar widget, rather than loading it a second time for the feed.</summary>
    public void UseStore(DayStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        if (!string.Equals(Path.GetFullPath(store.DataRoot), Path.GetFullPath(_dataRoot),
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            throw new ArgumentException("Store belongs to another data library.", nameof(store));
        lock (_gate)
        {
            if (_disposed) return;
            if (ReferenceEquals(_store, store)) return;
            _region = store.Region;
            _store = store;
        }
        Rebuild(reload: false);
    }

    /// <summary>The interface language changed: the same data, new texts.</summary>
    public void LanguageChanged() => Rebuild(reload: false);

    /// <summary>Reads the data files again (and makes a new snapshot).</summary>
    public void Refresh()
    {
        lock (_gate) { if (_disposed) return; _store = null; }
        Rebuild(reload: true);
    }

    /// <summary>If the date of the snapshot is not today's (the clock moved, the computer slept over midnight) a new snapshot is started. Cheap; call it often.</summary>
    public void CheckDate()
    {
        var snapshot = _current;
        if (snapshot is not null && snapshot.Date != _today()) Rebuild(reload: false, onlyIfIdle: true);
    }

    /// <summary>Makes a snapshot now, on the calling thread (for the tests and for callers that can wait).</summary>
    public DailySnapshot BuildNow(bool reload = false)
    {
        DailySnapshot snapshot;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (reload) _store = null;
            _store ??= DayStore.Load(_dataRoot, _region);
            var date = _today();
            snapshot = new DailySnapshot(date, _region, Loc.Language, SanSimeraFeed.BuildForTicker(_store, date), DateTimeOffset.Now);
            if (!_disposed) _current = snapshot;
        }
        if (!_disposed) Changed?.Invoke();
        return snapshot;
    }

    private void Rebuild(bool reload, bool onlyIfIdle = false)
    {
        lock (_workGate)
        {
            if (_disposed || (onlyIfIdle && (_workerRunning || _current?.Date == _today()))) return;
            _pending = true;
            _pendingReload |= reload;
            if (_paused || _workerRunning) return;
            _workerRunning = true;
        }
        _ = Task.Run(ProcessPending);
    }

    private void ProcessPending()
    {
        while (true)
        {
            bool reload;
            lock (_workGate)
            {
                if (_disposed || _paused || !_pending)
                {
                    _workerRunning = false;
                    return;
                }
                reload = _pendingReload;
                _pending = _pendingReload = false;
            }
            try { if (!_disposed) BuildNow(reload); }
            catch (Exception ex) when (ex is not OutOfMemoryException and not StackOverflowException)
            {
                System.Diagnostics.Debug.WriteLine("Chronikologio snapshot failed: " + ex.Message);
            }
        }
    }

    private void ScheduleMidnight()
    {
        lock (_workGate)
        {
            if (_disposed || _paused) return;
            var due = UntilNextMidnight(DateTimeOffset.UtcNow, TimeZoneInfo.Local);
            _midnight?.Dispose();
            _midnight = new System.Threading.Timer(_ =>
            {
                Rebuild(reload: false);
                ScheduleMidnight();
            }, null, due, Timeout.InfiniteTimeSpan);
        }
    }

    /// <summary>Real time from <paramref name="now"/> to just after the next local midnight: a day with a clock change lasts 23 or 25 hours, not 24.</summary>
    internal static TimeSpan UntilNextMidnight(DateTimeOffset now, TimeZoneInfo zone)
    {
        var midnight = DateTime.SpecifyKind(TimeZoneInfo.ConvertTime(now, zone).Date.AddDays(1), DateTimeKind.Unspecified);
        // Some zones skip midnight itself; the new day then starts an hour later.
        if (zone.IsInvalidTime(midnight)) midnight = midnight.AddHours(1);
        var due = new DateTimeOffset(midnight, zone.GetUtcOffset(midnight)).AddSeconds(5) - now;
        return due > TimeSpan.Zero ? due : TimeSpan.FromSeconds(5);
    }

    public void Dispose()
    {
        lock (_workGate)
        {
            _disposed = true;
            _pending = _pendingReload = false;
            _midnight?.Dispose();
            _midnight = null;
        }
        // Never hold the scheduling lock while waiting for an in-flight database load.
        lock (_gate) { _store = null; _current = null; Changed = null; }
    }
}
