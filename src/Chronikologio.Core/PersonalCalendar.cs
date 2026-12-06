using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Chronikologio.Core;

public enum PersonalEventKind { Birthday, NameDay, Anniversary, Reminder, Other }
// EndDate is inclusive for all-day spans, and the end timestamp date for timed spans.
public sealed record PersonalEventSpan(DateOnly EndDate,TimeOnly? StartTime=null,TimeOnly? EndTime=null,bool Utc=false);
public sealed record PersonalEvent(Guid Id, DateOnly Date, string Title, PersonalEventKind Kind, bool Yearly, string Notes = "")
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PersonalEventSpan? Span{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PersonalRecurrence? Recurrence{get;init;}
}
public sealed record PersonalOccurrence(PersonalEvent Event, DateOnly Date)
{
    public DateOnly? SeriesStart{get;init;}
}
public sealed record PersonalCalendarSnapshot(string Revision, IReadOnlyList<PersonalEvent> Events);

/// <summary>Local-only private calendar. Never used by the public day store, feed or plugin widget.
/// Corrupt or oversized files are reported, never silently replaced.</summary>
public sealed class PersonalCalendar
{
    public const int MaxEvents = 5000, MaxTitle = 160, MaxNotes = 1000, MaxBytes = 16 * 1024 * 1024;
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private sealed record Document(int Version, string Revision, PersonalEvent[] Events);
    private readonly string _path;
    private readonly bool _extended;
    public PersonalCalendar(string path,bool allowExtended=false){_path=Path.GetFullPath(path);_extended=allowExtended;}

    public PersonalCalendarSnapshot Load() => ReadSnapshot(_path,true,_extended);

    private static PersonalCalendarSnapshot ReadSnapshot(string path,bool allowMissing,bool extended)
    {
        try
        {
            using var input = new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read | FileShare.Delete);
            if (input.Length > MaxBytes) throw new InvalidDataException("Personal calendar exceeds its size limit.");
            var bytes = new byte[(int)input.Length];
            input.ReadExactly(bytes);
            var doc = JsonSerializer.Deserialize<Document>(bytes) ?? throw new InvalidDataException("Invalid calendar.");
            if (doc.Version is not (1 or 2 or 3 or 4 or 5 or 6 or 7 or 8) || doc.Version>=2&&!extended || string.IsNullOrEmpty(doc.Revision) || doc.Events is null) throw new InvalidDataException("Unsupported calendar.");
            Validate(doc.Events);
            if(doc.Version<RequiredVersion(doc.Events))throw new InvalidDataException("Extended event in older calendar schema.");
            return new(doc.Revision,Array.AsReadOnly(doc.Events));
        }
        catch (FileNotFoundException) when (allowMissing) { return new("",Array.Empty<PersonalEvent>()); }
        catch (DirectoryNotFoundException) when (allowMissing) { return new("",Array.Empty<PersonalEvent>()); }
        catch (JsonException ex) { throw new InvalidDataException("Personal calendar cannot be read; original preserved.",ex); }
    }

    private static int RequiredVersion(IEnumerable<PersonalEvent> events)=>events.Any(e=>e.Span?.StartTime is not null&&e.Recurrence is { } r&&(r.Until.HasValue||r.HasDateSets))?8:events.Any(e=>e.Recurrence?.HasYearWeekSelectors==true)?7:events.Any(e=>e.Recurrence?.HasAdvancedSelectors==true)?6:events.Any(e=>e.Recurrence?.HasSelectors==true||e.Recurrence is not null&&e.Span is not null)?5:events.Any(e=>e.Recurrence?.HasDateSets==true)?4:events.Any(e=>e.Recurrence is not null)?3:events.Any(e=>e.Span is not null)?2:1;
    private static void Validate(IReadOnlyCollection<PersonalEvent> events)
    {
        if (events.Count > MaxEvents) throw new InvalidDataException("Too many personal events.");
        var ids = new HashSet<Guid>();
        foreach (var e in events)
        {
            if (e is null || e.Id == Guid.Empty || !ids.Add(e.Id) || string.IsNullOrWhiteSpace(e.Title) ||
                e.Title.Length > MaxTitle || e.Title.Any(char.IsControl) || e.Notes is null ||
                e.Notes.Length > MaxNotes || !Enum.IsDefined(e.Kind))
                throw new InvalidDataException("Invalid or duplicate personal event.");
            if(e.Recurrence is { } recurrence&&(e.Yearly||!recurrence.IsValid(e.Date)||!recurrence.IsCompatible(e.Date,e.Span)))
                throw new InvalidDataException("Invalid personal recurrence.");
            if(e.Span is { } span)
            {
                if(e.Yearly||span.EndDate<e.Date||span.StartTime.HasValue!=span.EndTime.HasValue||
                    (!span.StartTime.HasValue&&(span.Utc||span.EndDate==e.Date||span.EndDate==DateOnly.MaxValue))||
                    (span.StartTime.HasValue&&(span.EndDate==e.Date&&span.EndTime<span.StartTime||
                     span.StartTime.Value.Ticks%TimeSpan.TicksPerSecond!=0||span.EndTime!.Value.Ticks%TimeSpan.TicksPerSecond!=0)))
                    throw new InvalidDataException("Invalid extended personal event.");
            }
        }
    }

    /// <summary>Compare-and-save under an exclusive cross-process lock. No lost updates from stale windows.
    /// The lock file contains no event data. Failed writes leave the previous version intact.</summary>
    public PersonalCalendarSnapshot Save(string expectedRevision,IEnumerable<PersonalEvent> events)
    {
        var items = events.Take(MaxEvents+1).ToArray();
        Validate(items);
        var version=RequiredVersion(items);
        if(version>=2&&!_extended)throw new InvalidDataException("Extended events require Heritage calendar.");
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        using var gate = new FileStream(_path+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
        if (!string.Equals(Load().Revision,expectedRevision,StringComparison.Ordinal))
            throw new InvalidOperationException("The personal calendar was changed elsewhere. Reload before saving.");
        var revision = Guid.NewGuid().ToString("N");
        var data = JsonSerializer.SerializeToUtf8Bytes(new Document(version,revision,items),JsonOptions);
        if (data.Length > MaxBytes) throw new InvalidDataException("Personal calendar exceeds its size limit.");
        var temp = _path+"."+revision+".tmp";
        try
        {
            using (var stream = new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            { stream.Write(data); stream.Flush(true); }
            File.Move(temp,_path,true);
        }
        finally
        {
            try { File.Delete(temp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        return new(revision,Array.AsReadOnly(items));
    }

    /// <summary>Explicit backup contains notes and is not encrypted. Never overwrite the live store.</summary>
    public void WriteBackup(string destination)
    {
        destination = Path.GetFullPath(destination);
        if (string.Equals(destination,_path,StringComparison.OrdinalIgnoreCase) ||
            string.Equals(destination,_path+".lock",StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Choose a separate backup file.");
        var snapshot = Load();
        var data = JsonSerializer.SerializeToUtf8Bytes(new Document(RequiredVersion(snapshot.Events),
            string.IsNullOrEmpty(snapshot.Revision) ? Guid.NewGuid().ToString("N") : snapshot.Revision,
            snapshot.Events.ToArray()),JsonOptions);
        if (data.Length > MaxBytes) throw new InvalidDataException("Backup exceeds its size limit.");
        WriteNewFile(destination,data);
    }

    /// <summary>Explicit export, without notes; refuses to overwrite any existing file.</summary>
    public void WriteUpcomingIcs(string destination,DateOnly reference,DateTime utcNow)
    {
        destination=Path.GetFullPath(destination);
        if (string.Equals(destination,_path,StringComparison.OrdinalIgnoreCase) ||
            string.Equals(destination,_path+".lock",StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Choose a separate export file.");
        var snapshot=Load();
        WriteNewFile(destination,Encoding.UTF8.GetBytes(ExportIcs(Upcoming(snapshot.Events,reference),utcNow)));
    }

    /// <summary>Explicit full export, preserving equivalent yearly recurrence.
    /// A Feb 29 recurrence cannot be represented by standard YEARLY without changing the app's clamp policy.</summary>
    public void WriteFullIcs(string destination,DateTime utcNow,bool includeNotes=false)
    {
        destination=Path.GetFullPath(destination);
        if(string.Equals(destination,_path,StringComparison.OrdinalIgnoreCase)||
           string.Equals(destination,_path+".lock",StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Choose a separate export file.");
        var snapshot=Load();
        if(snapshot.Events.Any(e=>e.Yearly&&e.Date.Month==2&&e.Date.Day==29))
            throw new InvalidOperationException("Annual Feb 29 uses a different recurrence policy. Use upcoming ICS or JSON backup.");
        var text=ExportIcsCore(snapshot.Events.Select(e=>new PersonalOccurrence(e,e.Date)),utcNow,includeNotes,true);
        WriteNewFile(destination,Encoding.UTF8.GetBytes(text));
    }

    private static void WriteNewFile(string destination,byte[] data)
    {
        if (File.Exists(destination)) throw new IOException("Destination already exists; choose a new file.");
        var temp=destination+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            using (var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            { stream.Write(data);stream.Flush(true); }
            File.Move(temp,destination,false);
        }
        finally
        {
            try { File.Delete(temp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    /// <summary>Validate all imported records before saving. Existing local entries win
    /// on conflicting IDs, identical records are skipped; no deletion or replacement.</summary>
    public sealed record ImportResult(PersonalCalendarSnapshot Snapshot,int Added,int Identical,int Conflicts);
    public ImportResult MergeBackup(string source,string expectedRevision)
    {
        var incoming = ReadSnapshot(Path.GetFullPath(source),false,_extended);
        return MergeEntries(incoming.Events,expectedRevision);
    }

    public enum ImportDisposition { New, Identical, Conflict }
    public sealed record ImportCandidate(PersonalEvent Event,ImportDisposition Disposition);
    /// <summary>Classify against the supplied local snapshot without modifying either collection.</summary>
    public static IReadOnlyList<ImportCandidate> InspectIcs(PersonalIcsImport.Preview preview,PersonalCalendarSnapshot snapshot)
    {
        Validate(preview.Events);Validate(snapshot.Events);
        var existing=snapshot.Events.ToDictionary(e=>e.Id);
        return preview.Events.Select(e=>new ImportCandidate(e,
            !existing.TryGetValue(e.Id,out var prior)?ImportDisposition.New:
            prior==e?ImportDisposition.Identical:ImportDisposition.Conflict)).ToArray();
    }
    public ImportResult MergeIcs(PersonalIcsImport.Preview preview,string expectedRevision,IEnumerable<Guid> selectedIds)
    {
        Validate(preview.Events);
        var ids=selectedIds.Take(MaxEvents+1).ToHashSet();
        if(ids.Count>MaxEvents||!ids.IsSubsetOf(preview.Events.Select(e=>e.Id)))
            throw new InvalidDataException("Invalid ICS selection.");
        return MergeEntries(preview.Events.Where(e=>ids.Contains(e.Id)).ToArray(),expectedRevision);
    }
    public ImportResult MergeIcs(PersonalIcsImport.Preview preview,string expectedRevision)
        => MergeEntries(preview.Events,expectedRevision);

    private ImportResult MergeEntries(IReadOnlyCollection<PersonalEvent> incoming,string expectedRevision)
    {
        Validate(incoming);
        var current = Load();
        if (current.Revision != expectedRevision) throw new InvalidOperationException("Reload before importing.");
        var items = current.Events.ToDictionary(x=>x.Id);
        int added=0, identical=0, conflicts=0;
        foreach (var e in incoming)
        {
            if (items.TryGetValue(e.Id,out var prior))
            {
                if (prior == e) identical++; else conflicts++;
            }
            else { items.Add(e.Id,e); added++; }
        }
        // Save checks revision again under the lock.
        var result = added == 0 ? current : Save(expectedRevision,items.Values);
        return new(result,added,identical,conflicts);
    }

    /// <summary>Occurrences starting at reference, including today; yearly Feb 29 uses Feb 28 in common years.
    /// Never generate dates before the original event. Bounded to a single next occurrence per item.</summary>
    public static IReadOnlyList<PersonalOccurrence> Upcoming(IEnumerable<PersonalEvent> events,DateOnly reference)
    {
        var result = new List<PersonalOccurrence>();
        foreach (var e in events)
        {
            if(e.Recurrence is { } recurrence)
            {
                int duration=(e.Span?.EndDate.DayNumber??e.Date.DayNumber)-e.Date.DayNumber;
                var earliest=DateOnly.FromDayNumber(Math.Max(0,reference.DayNumber-duration));
                var start=recurrence.Next(e.Date,earliest);
                if(start is { } hit&&(long)hit.DayNumber+duration<=DateOnly.MaxValue.DayNumber&&
                    !(e.Span is {StartTime:null}&&(long)hit.DayNumber+duration==DateOnly.MaxValue.DayNumber))
                    result.Add(new(e,hit<reference?reference:hit){SeriesStart=hit});
                continue;
            }
            DateOnly? date = e.Yearly ? CalendarTools.TryNextAnniversary(e.Date,reference) : e.Span is { } span&&span.EndDate>=reference ? (e.Date>=reference?e.Date:reference) : e.Date >= reference ? e.Date : null;
            if (date.HasValue) result.Add(new(e,date.Value));
        }
        return result.OrderBy(x=>x.Date).ThenBy(x=>x.Event.Title,StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    public static IReadOnlyList<PersonalOccurrence> DueWithin(IEnumerable<PersonalEvent> events,DateOnly today,int daysAhead)
    {
        if(daysAhead<0||daysAhead>30)throw new ArgumentOutOfRangeException(nameof(daysAhead));
        var last=DateOnly.FromDayNumber(Math.Min(DateOnly.MaxValue.DayNumber,today.DayNumber+daysAhead));
        return Upcoming(events,today).Where(x=>x.Date<=last).ToArray();
    }

    /// <summary>Export concrete all-day occurrences only, not a calendar subscription.
    /// Notes are excluded unless expressly requested; no network, alarms or recipients.</summary>
    public static string ExportIcs(IEnumerable<PersonalOccurrence> occurrences,DateTime utcNow,bool includeNotes=false)
        =>ExportIcsCore(occurrences,utcNow,includeNotes,false);

    private static string ExportIcsCore(IEnumerable<PersonalOccurrence> occurrences,DateTime utcNow,bool includeNotes,bool preserveRecurrence)
    {
        var sb = new StringBuilder();
        void Line(string line)
        {
            int bytes=0;
            foreach (var rune in line.EnumerateRunes())
            {
                if (bytes+rune.Utf8SequenceLength > 75) { sb.Append("\r\n "); bytes=1; }
                sb.Append(rune.ToString()); bytes+=rune.Utf8SequenceLength;
            }
            sb.Append("\r\n");
        }
        string Escape(string value) => value.Replace("\\","\\\\").Replace("\r\n","\\n").Replace("\r","\\n").Replace("\n","\\n").Replace(";","\\;").Replace(",","\\,");
        Line("BEGIN:VCALENDAR"); Line("VERSION:2.0"); Line("PRODID:-//GS App Labs//Chronikologio//EN"); Line("CALSCALE:GREGORIAN");
        foreach (var x in occurrences.Take(MaxEvents))
        {
            var eventDate=preserveRecurrence?x.Event.Date:x.SeriesStart??(x.Event.Span is null?x.Date:x.Event.Date);
            var endDate=x.Event.Span is { } span?eventDate.AddDays(span.EndDate.DayNumber-x.Event.Date.DayNumber):eventDate;
            string date = eventDate.ToString("yyyyMMdd",CultureInfo.InvariantCulture);
            Line("BEGIN:VEVENT"); Line("UID:"+x.Event.Id.ToString("N")+"-"+date+"@chronikologio.local");
            Line("DTSTAMP:"+utcNow.ToUniversalTime().ToString("yyyyMMdd'T'HHmmss'Z'",CultureInfo.InvariantCulture));
            if(x.Event.Span is { StartTime:TimeOnly begin,EndTime:TimeOnly finish } timed)
            {
                string Stamp(DateOnly d,TimeOnly time)=>d.ToString("yyyyMMdd",CultureInfo.InvariantCulture)+"T"+time.ToString("HHmmss",CultureInfo.InvariantCulture)+(timed.Utc?"Z":"");
                Line("DTSTART:"+Stamp(eventDate,begin));
                Line("DTEND:"+Stamp(endDate,finish));
            }
            else
            {
                Line("DTSTART;VALUE=DATE:"+date);
                var last=endDate;
                if(last!=DateOnly.MaxValue)Line("DTEND;VALUE=DATE:"+last.AddDays(1).ToString("yyyyMMdd",CultureInfo.InvariantCulture));
            }
            if(preserveRecurrence&&x.Event.Yearly)Line("RRULE:FREQ=YEARLY");
            if(preserveRecurrence&&x.Event.Recurrence is { } recurrence)
            {
                Line("RRULE:"+recurrence.RuleText);
                                void DateSet(string key,string dates)
                {
                    if(dates.Length==0)return;
                    if(x.Event.Span is {StartTime:TimeOnly clock} timedSpan)
                    {
                        var suffix="T"+clock.ToString("HHmmss",CultureInfo.InvariantCulture)+(timedSpan.Utc?"Z":"");
                        Line(key+":"+string.Join(",",dates.Split(',').Select(d=>d+suffix)));
                    }
                    else Line(key+";VALUE=DATE:"+dates);
                }
                DateSet("EXDATE",recurrence.ExcludedDates);DateSet("RDATE",recurrence.AdditionalDates);
            }
            if(preserveRecurrence)Line("X-CHRONIKOLOGIO-KIND:"+x.Event.Kind.ToString());
            Line("SUMMARY:"+Escape(x.Event.Title));
            if (includeNotes && x.Event.Notes.Length>0) Line("DESCRIPTION:"+Escape(x.Event.Notes));
            Line("CLASS:PRIVATE"); Line("END:VEVENT");
        }
        Line("END:VCALENDAR");
        return sb.ToString();
    }
}
