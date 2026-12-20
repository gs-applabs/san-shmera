using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Chronikologio.Core;

/// <summary>Conservative subset of iCalendar; optional one-off all-day spans and UTC/floating timestamps.
/// Never follows URLs, attachments or alarms. Explicit opt-in permits bounded recurrence and conversion of known IANA zones without embedded zone definitions.
/// Optional local notes import and equivalent one-day duration. Unsupported events are counted, not converted into misleading dates.</summary>
public static class PersonalIcsImport
{
    public const int MaxInputBytes = 4 * 1024 * 1024;
    private const int MaxLineLength = 8192;
    public sealed record Preview(IReadOnlyList<PersonalEvent> Events, int Skipped);

    public static Preview Read(string path,bool allowSimpleYearly=false,bool includeNotes=false,bool allowExtended=false,bool allowKnownZones=false)
    {
        using var stream = new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if (stream.Length>MaxInputBytes) throw new InvalidDataException("ICS exceeds its size limit.");
        var bytes=new byte[(int)stream.Length];
        stream.ReadExactly(bytes);
        if(stream.ReadByte()!=-1)throw new InvalidDataException("ICS changed while reading.");
        try { return Parse(new UTF8Encoding(false,true).GetString(bytes).TrimStart('\uFEFF'),allowSimpleYearly,includeNotes,allowExtended,allowKnownZones); }
        catch(DecoderFallbackException ex){throw new InvalidDataException("ICS is not valid UTF-8.",ex);}
    }

    public static Preview Parse(string text,bool allowSimpleYearly=false,bool includeNotes=false,bool allowExtended=false,bool allowKnownZones=false)
    {
        if(Encoding.UTF8.GetByteCount(text)>MaxInputBytes)throw new InvalidDataException("ICS exceeds its size limit.");
        // Embedded definitions can override even familiar IANA names. Do not ignore them.
        var hasEmbedded=Unfold(text).Any(line=>line.Equals("BEGIN:VTIMEZONE",StringComparison.OrdinalIgnoreCase));
        var fixedZones=allowKnownZones&&allowExtended&&hasEmbedded?ReadFixedZones(text):new Dictionary<string,TimeSpan>(StringComparer.Ordinal);
        allowKnownZones=allowKnownZones&&allowExtended&&!hasEmbedded;
        var candidates=new List<(string Uid,PersonalEvent Entry)>();
        var blockedUids=new HashSet<string>(StringComparer.Ordinal);
        var cancellations=new Dictionary<string,HashSet<DateOnly>>(StringComparer.Ordinal);
        var uids=new HashSet<string>(StringComparer.Ordinal);
        var components=new Stack<string>();
        var properties=new Dictionary<string,(string Header,string Value)>(StringComparer.OrdinalIgnoreCase);
        bool calendarSeen=false,calendarClosed=false,unsupported=false;
        int skipped=0,seen=0;
        foreach(var line in Unfold(text))
        {
            if(line.Length==0)continue;
            var colon=line.IndexOf(':');
            if(colon<=0)throw new InvalidDataException("Malformed ICS property.");
            var header=line[..colon];
            var key=header.Split(';',2)[0].ToUpperInvariant();
            var value=line[(colon+1)..];
            if(key=="BEGIN")
            {
                if(header!="BEGIN"&&!header.Equals("BEGIN",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Invalid component.");
                var component=value.ToUpperInvariant();
                if(components.Count==0)
                {
                    if(calendarSeen||component!="VCALENDAR")throw new InvalidDataException("Expected one VCALENDAR.");
                    calendarSeen=true;
                }
                else if(component=="VEVENT")
                {
                    if(components.Count!=1||components.Peek()!="VCALENDAR")throw new InvalidDataException("Nested VEVENT.");
                    if(++seen>PersonalCalendar.MaxEvents)throw new InvalidDataException("Too many ICS events.");
                    properties.Clear();unsupported=false;
                }
                else if(components.Contains("VEVENT"))unsupported=true;
                if(components.Count>=8)throw new InvalidDataException("ICS nesting limit exceeded.");
                components.Push(component);
                continue;
            }
            if(key=="END")
            {
                if(!header.Equals("END",StringComparison.OrdinalIgnoreCase)||components.Count==0||
                    components.Pop()!=value.ToUpperInvariant())throw new InvalidDataException("Mismatched ICS component.");
                if(value.Equals("VEVENT",StringComparison.OrdinalIgnoreCase))
                {
                    if(!unsupported&&allowExtended&&allowSimpleYearly&&TryCancellation(properties,out var cancelledUid,out var cancelledDate))
                    {
                        if(!cancellations.TryGetValue(cancelledUid,out var dates))cancellations[cancelledUid]=dates=new();
                        if(!dates.Add(cancelledDate)||dates.Count>PersonalRecurrence.MaxDateSet)blockedUids.Add(cancelledUid);
                        continue;
                    }
                    if(unsupported||properties.ContainsKey("RECURRENCE-ID")||
                       (properties.TryGetValue("STATUS",out var status)&&!status.Value.Equals("CONFIRMED",StringComparison.OrdinalIgnoreCase))||
                       !TryEvent(properties,allowSimpleYearly,includeNotes,allowExtended,allowKnownZones,fixedZones,out var entry,out var uid))
                    {
                        // A detached exception, cancellation or unsupported component
                        // sharing a UID makes its otherwise supported master ambiguous.
                        if(properties.TryGetValue("UID",out var blocked)&&blocked.Value.Length<=512&&!string.IsNullOrWhiteSpace(blocked.Value))
                            blockedUids.Add(blocked.Value);
                        skipped++;continue;
                    }
                    if(!uids.Add(uid))throw new InvalidDataException("Repeated supported ICS UID.");
                    candidates.Add((uid,entry));
                }
                else if(components.Count==0)calendarClosed=true;
                continue;
            }
            if(components.Count==0)throw new InvalidDataException("Property outside calendar.");
            if(components.Peek()=="VCALENDAR"&&key=="METHOD"&&!value.Equals("PUBLISH",StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Scheduling messages are not supported; import a published calendar instead.");
            if(components.Peek()!="VEVENT")continue;
            // Do not import recurrence, exceptions, cancellations, multi-day or timed events.
            if((key=="RRULE"&&!allowSimpleYearly)||key is "EXRULE" or "ATTACH")
                unsupported=true;
            if(key is "RDATE" or "EXDATE")
            {
                if(!allowExtended||!allowSimpleYearly||value.Length==0||
                   !(header.Equals(key+";VALUE=DATE",StringComparison.OrdinalIgnoreCase)||header.Equals(key,StringComparison.OrdinalIgnoreCase)||header.Equals(key+";VALUE=DATE-TIME",StringComparison.OrdinalIgnoreCase)))
                {unsupported=true;continue;}
                var combined=value;
                if(properties.TryGetValue(key,out var previous))
                {
                    if(!previous.Header.Equals(header,StringComparison.OrdinalIgnoreCase)){unsupported=true;continue;}
                    combined=previous.Value+","+value;
                }
                if(combined.Length>PersonalRecurrence.MaxDateSet*17){unsupported=true;continue;}
                properties[key]=(header,combined);
                continue;
            }
            if(key=="STATUS"&&!value.Equals("CONFIRMED",StringComparison.OrdinalIgnoreCase)&&!value.Equals("CANCELLED",StringComparison.OrdinalIgnoreCase))unsupported=true;
            if(key is "UID" or "DTSTART" or "DTEND" or "SUMMARY" or "RRULE" or "DURATION" or "X-CHRONIKOLOGIO-KIND" or "RECURRENCE-ID" or "STATUS" || includeNotes&&key=="DESCRIPTION")
                if(!properties.TryAdd(key,(header,value)))throw new InvalidDataException("Repeated ICS property: "+key);
        }
        if(!calendarSeen||!calendarClosed||components.Count!=0)throw new InvalidDataException("Incomplete ICS calendar.");
        var events=new List<PersonalEvent>(candidates.Count);
        foreach(var candidate in candidates)
        {
            var entry=candidate.Entry;
            cancellations.Remove(candidate.Uid,out var dates);
            if(blockedUids.Contains(candidate.Uid)){skipped+=1+(dates?.Count??0);continue;}
            if(dates is not null)
            {
                var rule=entry.Recurrence??(entry.Yearly?new PersonalRecurrence(PersonalFrequency.Yearly):null);
                if(rule is null||entry.Span?.StartTime is not null)
                {skipped+=1+dates.Count;continue;}
                var original=rule with {ExcludedDates=""};
                if(dates.Any(d=>original.Next(entry.Date,d)!=d))
                {skipped+=1+dates.Count;continue;}
                var extra=string.Join(",",dates.Select(d=>d.ToString("yyyyMMdd",CultureInfo.InvariantCulture)));
                var combined=rule.ExcludedDates.Length==0?extra:rule.ExcludedDates+","+extra;
                if(!PersonalRecurrence.TryDateSet(combined,out var excluded))
                {skipped+=1+dates.Count;continue;}
                entry=entry with {Yearly=false,Recurrence=rule with {ExcludedDates=excluded}};
            }
            events.Add(entry);
        }
        skipped+=cancellations.Values.Sum(x=>x.Count); // orphan cancellation components
        // Own exported occurrence IDs may resolve to the same local event ID.
        // Never allow an ambiguous preview to reach the merge step.
        if(events.Select(e=>e.Id).Distinct().Count()!=events.Count)
            throw new InvalidDataException("Repeated local event identity in ICS.");
        return new(events.AsReadOnly(),skipped);
    }

    private static bool TryCancellation(Dictionary<string,(string Header,string Value)> p,out string uid,out DateOnly date)
    {
        uid="";date=default;
        if(!p.TryGetValue("UID",out var id)||!id.Header.Equals("UID",StringComparison.OrdinalIgnoreCase)||
           string.IsNullOrWhiteSpace(id.Value)||id.Value.Length>512||id.Value.Any(char.IsControl)||
           !p.TryGetValue("STATUS",out var status)||!status.Header.Equals("STATUS",StringComparison.OrdinalIgnoreCase)||
           !status.Value.Equals("CANCELLED",StringComparison.OrdinalIgnoreCase)||
           !p.TryGetValue("RECURRENCE-ID",out var original)||!Date(original,"RECURRENCE-ID",out date)||
           p.ContainsKey("RRULE")||p.ContainsKey("RDATE")||p.ContainsKey("EXDATE"))return false;
        uid=id.Value;return true;
    }

    // Only one STANDARD with identical offsets is equivalent to a fixed offset.
    // Reject the whole embedded-zone map for any unsupported definition, never
    // substitute system rules for custom transitions. No URLs or registry writes.
    private static Dictionary<string,TimeSpan> ReadFixedZones(string text)
    {
        var result=new Dictionary<string,TimeSpan>(StringComparer.Ordinal);
        var empty=new Dictionary<string,TimeSpan>(StringComparer.Ordinal);
        bool inZone=false,inStandard=false,standardSeen=false;
        string? id=null,from=null,to=null,start=null;
        foreach(var line in Unfold(text))
        {
            if(line.Equals("BEGIN:VTIMEZONE",StringComparison.OrdinalIgnoreCase))
            {
                if(inZone||result.Count>=64)return empty;
                inZone=true;inStandard=standardSeen=false;id=from=to=start=null;continue;
            }
            if(!inZone)continue;
            if(line.Equals("BEGIN:STANDARD",StringComparison.OrdinalIgnoreCase))
            {
                if(inStandard||standardSeen)return empty;
                inStandard=standardSeen=true;continue;
            }
            if(line.Equals("END:STANDARD",StringComparison.OrdinalIgnoreCase))
            {if(!inStandard)return empty;inStandard=false;continue;}
            if(line.Equals("END:VTIMEZONE",StringComparison.OrdinalIgnoreCase))
            {
                if(inStandard||!standardSeen||id is null||!ValidZoneId(id)||from is null||from!=to||
                   start is null||!DateTime.TryParseExact(start,"yyyyMMdd'T'HHmmss",CultureInfo.InvariantCulture,DateTimeStyles.None,out _)||
                   !TryOffset(from,out var offset)||!result.TryAdd(id,offset))return empty;
                inZone=false;continue;
            }
            var colon=line.IndexOf(':');if(colon<=0)return empty;
            var key=line[..colon].ToUpperInvariant();var value=line[(colon+1)..];
            if(inStandard)
            {
                switch(key)
                {
                    case "DTSTART" when start is null:start=value;break;
                    case "TZOFFSETFROM" when from is null:from=value;break;
                    case "TZOFFSETTO" when to is null:to=value;break;
                    case "TZNAME":case "COMMENT":break;
                    default:return empty;
                }
            }
            else if(key=="TZID"&&id is null)id=value;
            else if(key is not ("LAST-MODIFIED" or "COMMENT"))return empty;
        }
        return inZone?empty:result;
    }
    private static bool ValidZoneId(string id)=>id.Length is >=1 and <=128&&id.All(c=>char.IsAsciiLetterOrDigit(c)||c is '/' or '_' or '-' or '+');
    private static bool TryOffset(string value,out TimeSpan offset)
    {
        offset=default;
        if(value.Length!=5||value[0] is not ('+' or '-')||
           !int.TryParse(value.AsSpan(1,2),NumberStyles.None,CultureInfo.InvariantCulture,out var hour)||
           !int.TryParse(value.AsSpan(3,2),NumberStyles.None,CultureInfo.InvariantCulture,out var minute)||
           hour>14||minute>59||hour==14&&minute!=0)return false;
        offset=TimeSpan.FromMinutes((hour*60+minute)*(value[0]=='-'?-1:1));return true;
    }

    private static IEnumerable<string> Unfold(string text)
    {
        using var reader=new StringReader(text);
        var current=new StringBuilder();
        bool hasLine=false;
        while(reader.ReadLine() is { } line)
        {
            if(line.StartsWith(' ')||line.StartsWith('\t'))
            {
                if(!hasLine)throw new InvalidDataException("Invalid ICS continuation.");
                current.Append(line.AsSpan(1));
            }
            else
            {
                if(hasLine)yield return current.ToString();
                current.Clear();current.Append(line);hasLine=true;
            }
            if(current.Length>MaxLineLength)throw new InvalidDataException("ICS line exceeds its size limit.");
        }
        if(hasLine)yield return current.ToString();
    }

    private static bool TryEvent(Dictionary<string,(string Header,string Value)> p,bool allowSimpleYearly,bool includeNotes,bool allowExtended,bool allowKnownZones,IReadOnlyDictionary<string,TimeSpan> fixedZones,out PersonalEvent entry,out string uid)
    {
        entry=null!;uid="";
        if(!p.TryGetValue("UID",out var id)||!id.Header.Equals("UID",StringComparison.OrdinalIgnoreCase)||
            string.IsNullOrWhiteSpace(id.Value)||id.Value.Length>512||id.Value.Any(char.IsControl)||
            !p.TryGetValue("DTSTART",out var start)||
            !p.TryGetValue("SUMMARY",out var summary)||!summary.Header.Equals("SUMMARY",StringComparison.OrdinalIgnoreCase))return false;
        PersonalEventSpan? span=null;string? sourceZone=null;
        if(Date(start,"DTSTART",out var date))
        {
            if(p.TryGetValue("DTEND",out var end))
            {
                if(!Date(end,"DTEND",out var exclusive)||exclusive<=date)return false;
                var last=exclusive.AddDays(-1);
                if(last!=date){if(!allowExtended)return false;span=new(last);}
            }
            if(p.TryGetValue("DURATION",out var duration))
            {
                if(p.ContainsKey("DTEND")||!duration.Header.Equals("DURATION",StringComparison.OrdinalIgnoreCase))return false;
                if(!TryAllDayDuration(duration.Value,out var days)||
                    (long)date.DayNumber+days>DateOnly.MaxValue.DayNumber)return false;
                if(days!=1){if(!allowExtended)return false;span=new(date.AddDays(days-1));}
            }
        }
        else
        {
            if(!allowExtended||!Stamp(start,"DTSTART",allowKnownZones,fixedZones,out date,out var begin,out var utc,out var zone))return false;
            var last=date;var finish=begin;
            if(p.TryGetValue("DTEND",out var end)&&(!Stamp(end,"DTEND",allowKnownZones,fixedZones,out last,out finish,out var endUtc,out var endZone)||endUtc!=utc||endZone!=zone))return false;
            if(p.TryGetValue("DURATION",out var duration))
            {
                // RFC 5545 3.3.6: days and weeks are nominal (the same wall clock time on
                // another date, in the event's own zone); hours, minutes and seconds are elapsed time.
                if(p.ContainsKey("DTEND")||
                   !duration.Header.Equals("DURATION",StringComparison.OrdinalIgnoreCase)||
                   !TryTimedDuration(duration.Value,out var length,out var nominalDays))return false;
                try
                {
                    var from=date.ToDateTime(begin);
                    if(nominalDays>0&&zone is not null&&!fixedZones.ContainsKey(zone))
                    {
                        var tz=TimeZoneInfo.FindSystemTimeZoneById(zone);
                        var wall=TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(from,DateTimeKind.Utc),tz).AddDays(nominalDays);
                        // As for DTSTART: a skipped or repeated wall clock time is not guessed.
                        if(tz.IsInvalidTime(wall)||tz.IsAmbiguousTime(wall))return false;
                        from=wall-tz.GetUtcOffset(wall);
                        length-=TimeSpan.FromDays(nominalDays);
                    }
                    var ending=from.Add(length);
                    last=DateOnly.FromDateTime(ending);finish=TimeOnly.FromDateTime(ending);
                }
                catch(ArgumentOutOfRangeException){return false;}
            }
            if(last<date||last==date&&finish<begin)return false;
            span=new(last,begin,finish,utc);sourceZone=zone;
        }
        bool yearly=false;PersonalRecurrence? recurrence=null;
        if(p.TryGetValue("RRULE",out var rule))
        {
            if((span is not null&&!allowExtended)||sourceZone is not null||!allowSimpleYearly||!rule.Header.Equals("RRULE",StringComparison.OrdinalIgnoreCase)||
                !PersonalRecurrence.TryParse(rule.Value,date,out var parsed,span))return false;
            if(!TrySeriesDates(p,"EXDATE",span,out var excluded)||!TrySeriesDates(p,"RDATE",span,out var added))return false;
            if(span is null&&parsed is {Frequency:PersonalFrequency.Yearly,Interval:1,Count:null,Until:null,HasSelectors:false}&&!(date.Month==2&&date.Day==29)&&excluded.Length==0&&added.Length==0)
                yearly=true; // existing equivalent v1 representation
            else if(allowExtended&&parsed is not null)recurrence=parsed with {ExcludedDates=excluded,AdditionalDates=added};
            else return false;
        }
        if(recurrence is null&&(p.ContainsKey("EXDATE")||p.ContainsKey("RDATE")))return false;
        var title=Unescape(summary.Value);
        if(title is null||string.IsNullOrWhiteSpace(title)||title.Length>PersonalCalendar.MaxTitle||title.Any(char.IsControl))return false;
        string notes="";
        if(includeNotes&&p.TryGetValue("DESCRIPTION",out var description))
        {
            if(!description.Header.Equals("DESCRIPTION",StringComparison.OrdinalIgnoreCase))return false;
            var decoded=Unescape(description.Value,true);
            if(decoded is null||decoded.Length>PersonalCalendar.MaxNotes||decoded.Any(c=>char.IsControl(c)&&c!='\n'&&c!='\t'))return false;
            notes=decoded;
        }
        uid=id.Value;
        // The app's own exported occurrence ID retains the original event identity.
        var suffix="-"+date.ToString("yyyyMMdd",CultureInfo.InvariantCulture)+"@chronikologio.local";
        Guid guid;
        var kind=PersonalEventKind.Other;
        if(uid.EndsWith(suffix,StringComparison.Ordinal)&&Guid.TryParseExact(uid[..^suffix.Length],"N",out var own)&&own!=Guid.Empty)
        {
            guid=own;
            if(p.TryGetValue("X-CHRONIKOLOGIO-KIND",out var category))
            {
                if(!category.Header.Equals("X-CHRONIKOLOGIO-KIND",StringComparison.OrdinalIgnoreCase)||
                    !Enum.TryParse<PersonalEventKind>(category.Value,false,out kind)||!Enum.IsDefined(kind)||
                    kind.ToString()!=category.Value)return false;
            }
        }
        else
            guid=new Guid(SHA256.HashData(Encoding.UTF8.GetBytes("Chronikologio/ICS/"+uid)).AsSpan(0,16));
        entry=new PersonalEvent(guid,date,title.Trim(),kind,yearly,notes){Span=span,Recurrence=recurrence};
        return true;
    }

    // RFC 5545 positive day/time durations; no months, years, fractions or signs
    // other than the optional positive marker. Keep bounds before numeric arithmetic.
    private static bool TryAllDayDuration(string value,out int days)
    {
        days=0;
        if(value.Length is <3 or >12)return false;
        var match=System.Text.RegularExpressions.Regex.Match(value,@"\A\+?P(?<n>[0-9]{1,6})(?<unit>[DW])\z",
            System.Text.RegularExpressions.RegexOptions.CultureInvariant|System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if(!match.Success||!int.TryParse(match.Groups["n"].Value,NumberStyles.None,CultureInfo.InvariantCulture,out var count)||count<1)return false;
        days=count*(match.Groups["unit"].Value.Equals("W",StringComparison.OrdinalIgnoreCase)?7:1);
        return true;
    }

    private static bool TryTimedDuration(string value,out TimeSpan duration,out int nominalDays)
    {
        duration=default;nominalDays=0;
        if(value.Length is <3 or >48)return false;
        if(value.EndsWith("W",StringComparison.OrdinalIgnoreCase))
        {
            if(!TryAllDayDuration(value,out var days)||days>366)return false;
            duration=TimeSpan.FromDays(days);nominalDays=days;return true;
        }
        var match=System.Text.RegularExpressions.Regex.Match(value,
            @"\A\+?P(?:(?<d>[0-9]{1,6})D)?(?:T(?:(?<h>[0-9]{1,6})H)?(?:(?<m>[0-9]{1,6})M)?(?:(?<s>[0-9]{1,6})S)?)?\z",
            System.Text.RegularExpressions.RegexOptions.CultureInvariant|System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if(!match.Success)return false;
        int Read(string name)=>match.Groups[name].Success?int.Parse(match.Groups[name].Value,CultureInfo.InvariantCulture):0;
        if(value.Contains("T",StringComparison.OrdinalIgnoreCase)&&
           !match.Groups["h"].Success&&!match.Groups["m"].Success&&!match.Groups["s"].Success)return false;
        long seconds=(long)Read("d")*86400+(long)Read("h")*3600+(long)Read("m")*60+Read("s");
        if(seconds<=0||seconds>TimeSpan.FromDays(366).TotalSeconds)return false;
        duration=TimeSpan.FromSeconds(seconds);nominalDays=Read("d");return true;
    }

    private static bool TrySeriesDates(Dictionary<string,(string Header,string Value)> properties,string key,PersonalEventSpan? span,out string canonical)
    {
        canonical="";
        if(!properties.TryGetValue(key,out var property))return true;
        if(span?.StartTime is not TimeOnly clock)
            return property.Header.Equals(key+";VALUE=DATE",StringComparison.OrdinalIgnoreCase)&&PersonalRecurrence.TryDateSet(property.Value,out canonical);
        if(!property.Header.Equals(key,StringComparison.OrdinalIgnoreCase)&&!property.Header.Equals(key+";VALUE=DATE-TIME",StringComparison.OrdinalIgnoreCase))return false;
        var suffix="T"+clock.ToString("HHmmss",CultureInfo.InvariantCulture)+(span.Utc?"Z":"");
        var tokens=property.Value.Split(',');
        if(tokens.Length>PersonalRecurrence.MaxDateSet||tokens.Any(t=>t.Length!=8+suffix.Length||!t.EndsWith(suffix,StringComparison.Ordinal)))return false;
        return PersonalRecurrence.TryDateSet(string.Join(",",tokens.Select(t=>t[..8])),out canonical);
    }
    private static bool Stamp((string Header,string Value) p,string name,bool allowKnownZones,IReadOnlyDictionary<string,TimeSpan> fixedZones,out DateOnly date,out TimeOnly time,out bool utc,out string? zone)
    {
        date=default;time=default;zone=null;utc=p.Value.EndsWith("Z",StringComparison.Ordinal);
        if(!p.Header.Equals(name,StringComparison.OrdinalIgnoreCase)&&!p.Header.Equals(name+";VALUE=DATE-TIME",StringComparison.OrdinalIgnoreCase))
        {
            if(utc||!p.Header.StartsWith(name+";TZID=",StringComparison.OrdinalIgnoreCase))return false;
            var id=p.Header[(name.Length+6)..];
            if(!ValidZoneId(id)||!fixedZones.ContainsKey(id)&&(!allowKnownZones||!id.Contains('/')||!TimeZoneInfo.TryConvertIanaIdToWindowsId(id,out _)))return false;
            zone=id;
        }
        var raw=utc?p.Value[..^1]:p.Value;
        if(!DateTime.TryParseExact(raw,"yyyyMMdd'T'HHmmss",CultureInfo.InvariantCulture,DateTimeStyles.None,out var value))return false;
        if(zone is not null)
        {
            try
            {
                if(fixedZones.TryGetValue(zone,out var offset))value=new DateTimeOffset(value,offset).UtcDateTime;
                else
                {
                    var tz=TimeZoneInfo.FindSystemTimeZoneById(zone);
                    if(tz.IsInvalidTime(value)||tz.IsAmbiguousTime(value))return false;
                    value=new DateTimeOffset(value,tz.GetUtcOffset(value)).UtcDateTime;
                }
                utc=true;
            }
            catch(Exception ex) when(ex is TimeZoneNotFoundException or InvalidTimeZoneException or ArgumentException or System.Security.SecurityException){return false;}
        }
        date=DateOnly.FromDateTime(value);time=TimeOnly.FromDateTime(value);return true;
    }
    private static bool Date((string Header,string Value) p,string name,out DateOnly date)
    {
        date=default;
        return p.Header.Equals(name+";VALUE=DATE",StringComparison.OrdinalIgnoreCase)&&
            DateOnly.TryParseExact(p.Value,"yyyyMMdd",CultureInfo.InvariantCulture,DateTimeStyles.None,out date);
    }

    private static string? Unescape(string value,bool preserveNewlines=false)
    {
        var sb=new StringBuilder();
        for(int i=0;i<value.Length;i++)
        {
            var c=value[i];
            if(c!='\\'){sb.Append(c);continue;}
            if(++i>=value.Length)return null;
            switch(value[i])
            {
                case '\\':sb.Append('\\');break;
                case ',':sb.Append(',');break;
                case ';':sb.Append(';');break;
                case 'n':case 'N':sb.Append(preserveNewlines?'\n':' ');break;
                default:return null;
            }
        }
        return sb.ToString();
    }
}
