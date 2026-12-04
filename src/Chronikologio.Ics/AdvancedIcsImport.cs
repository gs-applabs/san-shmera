using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Chronikologio.Core;
using IcalCalendar = Ical.Net.Calendar;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;
using Ical.Net.Evaluation;

namespace Chronikologio.Ics;

/// <summary>Explicit finite occurrence import, not a series migration or subscription.
/// Uses the established iCal.NET evaluator, retains the existing private store.
/// No networking, attachment access, invitations or alarm execution.</summary>
public static class AdvancedIcsImport
{
    public const int MaxBytes=128*1024,MaxComponents=100,MaxScan=20000,MaxDays=366;
    public static PersonalIcsImport.Preview Read(string path,DateOnly from,DateOnly through,bool includeNotes=false)
    {
        using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(stream.Length>MaxBytes)throw new InvalidDataException("Advanced ICS exceeds 128 KiB.");
        var bytes=new byte[(int)stream.Length];stream.ReadExactly(bytes);
        if(stream.ReadByte()!=-1)throw new InvalidDataException("ICS changed while reading.");
        try{return Parse(new UTF8Encoding(false,true).GetString(bytes).TrimStart('\uFEFF'),from,through,includeNotes);}
        catch(DecoderFallbackException ex){throw new InvalidDataException("ICS is not valid UTF-8.",ex);}
    }
    internal static void ValidateOriginal(string text)=>Preflight(EmbeddedZones.Prepare(text).Text);
    private static int Preflight(string text)
    {
        if(Encoding.UTF8.GetByteCount(text)>MaxBytes)throw new InvalidDataException("Advanced ICS exceeds 128 KiB.");
        var lines=new List<string>();
        using(var reader=new StringReader(text))
        {
            while(reader.ReadLine() is { } line)
            {
                if(line.StartsWith(' ')||line.StartsWith('\t'))
                {
                    if(lines.Count==0||lines[^1].Length+line.Length>8192)throw new InvalidDataException("Invalid ICS continuation.");
                    lines[^1]+=line[1..];
                }
                else{if(line.Length>8192)throw new InvalidDataException("ICS line exceeds limit.");lines.Add(line);}
            }
        }
        int depth=0,events=0,rules=0;bool closed=false,calendar=false;
        var seen=new HashSet<string>(StringComparer.Ordinal);
        foreach(var line in lines)
        {
            if(line.Length==0)continue;
            int colon=line.IndexOf(':');
            if(colon<=0||closed)throw new InvalidDataException("Malformed ICS structure.");
            string header=line[..colon].ToUpperInvariant(),key=header.Split(';')[0],value=line[(colon+1)..];
            if(key=="BEGIN")
            {
                if(header!="BEGIN")throw new InvalidDataException("Invalid component header.");
                if(depth==0&&!calendar&&value.Equals("VCALENDAR",StringComparison.OrdinalIgnoreCase)){depth=1;calendar=true;}
                else if(depth==1&&value.Equals("VEVENT",StringComparison.OrdinalIgnoreCase))
                {depth=2;rules=0;seen.Clear();if(++events>MaxComponents)throw new InvalidDataException("Too many advanced ICS components.");}
                else throw new InvalidDataException("Advanced import accepts VEVENT only; embedded VTIMEZONE and nested components are not supported.");
                continue;
            }
            if(key=="END")
            {
                if(header!="END")throw new InvalidDataException("Invalid component header.");
                if(depth==2&&value.Equals("VEVENT",StringComparison.OrdinalIgnoreCase))
                {if(!seen.Contains("UID"))throw new InvalidDataException("Missing UID.");if(seen.Contains("DTEND")&&seen.Contains("DURATION"))throw new InvalidDataException("DTEND and DURATION are mutually exclusive.");if(seen.Contains("RECURRENCE-ID")&&(rules>0||seen.Contains("RDATE")||seen.Contains("EXDATE")))throw new InvalidDataException("Detached component contains a recurrence rule or date set.");depth=1;}
                else if(depth==1&&value.Equals("VCALENDAR",StringComparison.OrdinalIgnoreCase)){depth=0;closed=true;}
                else throw new InvalidDataException("Mismatched component.");
                continue;
            }
            if(depth==0)throw new InvalidDataException("Property outside calendar.");
            if(depth==1)
            {
                if(key=="METHOD"&&!value.Equals("PUBLISH",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Scheduling messages are unsupported.");
                if(key=="CALSCALE"&&!value.Equals("GREGORIAN",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Only the Gregorian calendar is supported.");
                if(key=="VERSION"&&value!="2.0")throw new InvalidDataException("Only ICS version 2.0 is supported.");
                continue;
            }
            if(key is "ATTACH" or "EXRULE")throw new InvalidDataException("Attachments and EXRULE are unsupported.");
            var rangeParameters=header.Split(';').Where(x=>x.StartsWith("RANGE=",StringComparison.Ordinal)).ToArray();
            if(rangeParameters.Length>0&&(key!="RECURRENCE-ID"||rangeParameters.Length!=1||rangeParameters[0]!="RANGE=THISANDFUTURE"))
                throw new InvalidDataException("Unsupported recurrence range.");
            if(key is "RDATE" or "EXDATE")seen.Add(key);
            if(key=="UID"&&(header!="UID"||string.IsNullOrWhiteSpace(value)||value.Length>512||value.Any(char.IsControl)))throw new InvalidDataException("Invalid UID.");
            if(key=="STATUS"&&value.ToUpperInvariant() is not ("CONFIRMED" or "TENTATIVE" or "CANCELLED"))throw new InvalidDataException("Unknown event status.");
            if(key is "UID" or "DTSTART" or "DTEND" or "DURATION" or "SUMMARY" or "DESCRIPTION" or "RECURRENCE-ID" or "STATUS")
                if(!seen.Add(key))throw new InvalidDataException("Repeated ICS property: "+key);
            if(key=="RRULE")
            {
                if(++rules>1||value.Length>1024)throw new InvalidDataException("Invalid recurrence rule.");
                // Bound expansion work before library evaluation. Reject unknown or duplicate selectors.
                long combinations=1;var fields=new HashSet<string>(StringComparer.Ordinal);
                foreach(var field in value.ToUpperInvariant().Split(';'))
                {
                    var pair=field.Split('=',2);
                    if(pair.Length!=2||pair[1].Length==0||!fields.Add(pair[0])||pair[0] is not
                        ("FREQ" or "COUNT" or "UNTIL" or "INTERVAL" or "WKST" or "BYDAY" or "BYMONTH" or "BYMONTHDAY" or "BYYEARDAY" or "BYWEEKNO" or "BYSETPOS" or "BYHOUR" or "BYMINUTE" or "BYSECOND"))
                        throw new InvalidDataException("Unsupported recurrence field.");
                    if(pair[0]=="FREQ"&&pair[1] is not ("SECONDLY" or "MINUTELY" or "HOURLY" or "DAILY" or "WEEKLY" or "MONTHLY" or "YEARLY"))throw new InvalidDataException("Unsupported recurrence frequency.");
                    if(pair[0]=="INTERVAL"&&(!int.TryParse(pair[1],NumberStyles.None,CultureInfo.InvariantCulture,out var interval)||interval<1||interval>10000))throw new InvalidDataException("Invalid recurrence interval.");
                    if(pair[0]=="BYSECOND"&&pair[1].Split(',').Any(x=>!int.TryParse(x,NumberStyles.None,CultureInfo.InvariantCulture,out var second)||second>59))throw new InvalidDataException("Unsupported second selector.");
                    if(pair[0]=="COUNT"&&(!int.TryParse(pair[1],NumberStyles.None,CultureInfo.InvariantCulture,out var count)||count<1||count>MaxScan))
                        throw new InvalidDataException("Recurrence count exceeds review limit.");
                    if(pair[0].StartsWith("BY",StringComparison.Ordinal))
                    {
                        combinations*=pair[1].Split(',').Length;
                        if(combinations>256)throw new InvalidDataException("Recurrence expansion is too complex.");
                    }
                }
                if(!fields.Contains("FREQ")||fields.Contains("COUNT")&&fields.Contains("UNTIL"))throw new InvalidDataException("Invalid recurrence termination.");
            }
        }
        if(!closed||depth!=0||events==0)throw new InvalidDataException("Incomplete or empty calendar.");
        return events;
    }
    private static string Key(CalDateTime date)=>date.HasTime?
        date.Value.ToString("yyyyMMdd'T'HHmmss",CultureInfo.InvariantCulture)+"|"+(date.TzId??""):date.Date.ToString("yyyyMMdd",CultureInfo.InvariantCulture);
    private static DateTime Stamp(CalDateTime date)
    {
        if(!date.HasTime||date.IsFloating)return date.Value;
        if(date.IsUtc)return date.AsUtc;
        if(date.TzId is not string id||!id.Contains('/')||!TimeZoneInfo.TryConvertIanaIdToWindowsId(id,out _))
            throw new InvalidDataException("Only recognized IANA time zones are supported.");
        var zone=TimeZoneInfo.FindSystemTimeZoneById(id);
        var local=DateTime.SpecifyKind(date.Value,DateTimeKind.Unspecified);
        if(zone.IsInvalidTime(local)||zone.IsAmbiguousTime(local))throw new InvalidDataException("Ambiguous or invalid DST timestamp.");
        var utc=new DateTimeOffset(local,zone.GetUtcOffset(local)).UtcDateTime;
        if(utc!=date.AsUtc)throw new InvalidDataException("Time zone engines disagree; import stopped.");
        return utc;
    }
    private static bool Cancelled(CalendarEvent e)=>string.Equals(e.Status,"CANCELLED",StringComparison.OrdinalIgnoreCase);
    public static PersonalIcsImport.Preview Parse(string text,DateOnly from,DateOnly through,bool includeNotes=false)
    {
        if(through<from||through.DayNumber-from.DayNumber>=MaxDays||from.Year<2||through.Year>=9999)
            throw new ArgumentException("Choose a date range of at most 366 days, within years 2–9998.");
        try
        {
            var prepared=EmbeddedZones.Prepare(text);
            int components=Preflight(prepared.Text);
            var calendar=IcalCalendar.Load(prepared.Text)??throw new InvalidDataException("Invalid calendar.");
            var events=calendar.Events.ToArray();
            if(events.Length!=components)throw new InvalidDataException("Calendar parser did not retain every component.");
            if(prepared.EventZones.Keys.Any(uid=>!events.Any(e=>e.Uid==uid)))throw new InvalidDataException("Embedded zone UID mismatch.");
            EmbeddedZones.Zone? Custom(CalendarEvent e)=>e.Uid is string uid&&prepared.EventZones.TryGetValue(uid,out var zone)?prepared.Zones[zone]:null;
            DateTime ConvertStamp(CalendarEvent e,CalDateTime stamp)=>Custom(e) is { } zone?zone.Utc(stamp.Value):Stamp(stamp);
            EmbeddedZones.DeclaredDuration? Duration(CalendarEvent e)
            {
                var rid=e.RecurrenceIdentifier is { } identifier?identifier.StartTime.Value.ToString("yyyyMMdd'T'HHmmss",CultureInfo.InvariantCulture):"";
                return prepared.Durations.GetValueOrDefault((e.Uid!,rid));
            }
            var result=new List<PersonalEvent>();var ids=new HashSet<Guid>();int scanned=0,cancelled=0;
            var options=new EvaluationOptions{MaxUnmatchedIncrementsLimit=10000};
            void Add(CalendarEvent source,Occurrence occurrence,CalDateTime identity)
            {
                var start=occurrence.Period.StartTime;
                var end=occurrence.Period.EffectiveEndTime??start;
                if(start.HasTime!=end.HasTime||start.IsFloating!=end.IsFloating)throw new InvalidDataException("Incompatible event endpoints.");
                var first=ConvertStamp(source,start);
                var custom=Custom(source);
                if(custom is not null&&(!start.HasTime||!start.IsFloating))throw new InvalidDataException("Incompatible embedded zone timestamp.");
                var declared=source.RecurrenceIdentifier is null&&custom is not null&&
                    prepared.Periods.TryGetValue((source.Uid!,start.Value),out var periodDuration)?periodDuration:Duration(source);
                var last=custom is not null&&declared is not null?declared.End(custom,start.Value):ConvertStamp(source,end);
                if(custom is not null&&declared is null&&last-first!=end.Value-start.Value)throw new InvalidDataException("Unsupported embedded zone occurrence endpoint.");
                var day=DateOnly.FromDateTime(first);
                if(day<from||day>through)return;
                if(last<first)throw new InvalidDataException("Invalid occurrence duration.");
                PersonalEventSpan? span=null;
                if(start.HasTime)span=new(DateOnly.FromDateTime(last),TimeOnly.FromDateTime(first),TimeOnly.FromDateTime(last),custom is not null||!start.IsFloating);
                else
                {
                    var exclusive=DateOnly.FromDateTime(last);
                    if(exclusive>day.AddDays(1))span=new(exclusive.AddDays(-1));
                }
                var title=source.Summary?.Trim()??"";
                var notes=includeNotes?source.Description??"":"";
                if(string.IsNullOrWhiteSpace(title)||title.Length>PersonalCalendar.MaxTitle||title.Any(char.IsControl)||
                    notes.Length>PersonalCalendar.MaxNotes||notes.Any(ch=>char.IsControl(ch)&&ch!='\n'&&ch!='\r'&&ch!='\t'))
                    throw new InvalidDataException("Invalid title or notes in advanced ICS.");
                var uid=source.Uid!;
                var identityKey=Key(identity)+(custom is not null?prepared.EventZones[uid]:"");
                var id=new Guid(SHA256.HashData(Encoding.UTF8.GetBytes("Chronikologio/ExpandedICS/"+uid+"\n"+identityKey)).AsSpan(0,16));
                if(!ids.Add(id)||result.Count>=PersonalCalendar.MaxEvents)throw new InvalidDataException("Duplicate or too many expanded occurrences.");
                result.Add(new(id,day,title,PersonalEventKind.Other,false,notes){Span=span});
            }
            foreach(var group in events.GroupBy(e=>e.Uid,StringComparer.Ordinal))
            {
                if(string.IsNullOrWhiteSpace(group.Key)||group.Key.Length>512||group.Key.Any(char.IsControl))throw new InvalidDataException("Invalid UID.");
                var masters=group.Where(e=>e.RecurrenceIdentifier is null).ToArray();
                if(masters.Length!=1||masters[0].DtStart is not { } origin)throw new InvalidDataException("Missing or duplicate recurrence master.");
                var master=masters[0];
                if(Cancelled(master)){cancelled++;continue;}
                var overrides=new Dictionary<string,CalendarEvent>(StringComparer.Ordinal);
                var ranges=new Dictionary<string,(CalendarEvent Event,TimeSpan Shift,TimeSpan Duration)>(StringComparer.Ordinal);
                foreach(var entry in group.Where(e=>e.RecurrenceIdentifier is not null))
                {
                    var identifier=entry.RecurrenceIdentifier!;
                    var rid=identifier.StartTime;
                    if(rid.HasTime!=origin.HasTime||rid.TzId!=origin.TzId||!overrides.TryAdd(Key(rid),entry)||
                        entry.RecurrenceRules.Count>0||(!Cancelled(entry)&&entry.DtStart is null))
                        throw new InvalidDataException("Ambiguous detached occurrence.");
                    if(identifier.Range==RecurrenceRange.ThisAndFuture)
                    {
                        // Wall-clock shifts in named zones are accepted only if the
                        // anchor shift and duration agree with elapsed time.
                        var shift=TimeSpan.Zero;var duration=TimeSpan.Zero;
                        if(!Cancelled(entry))
                        {
                            var changed=entry.GetOccurrences(options:options).Take(2).ToArray();
                            if(changed.Length!=1)throw new InvalidDataException("Range override must be a single occurrence.");
                            var begin=changed[0].Period.StartTime;var end=changed[0].Period.EffectiveEndTime??begin;
                            if(begin.HasTime!=rid.HasTime||begin.TzId!=rid.TzId||end.HasTime!=rid.HasTime||end.TzId!=rid.TzId)
                                throw new InvalidDataException("Incompatible range endpoint type.");
                            shift=begin.Value-rid.Value;duration=end.Value-begin.Value;
                            if(ConvertStamp(entry,begin)-ConvertStamp(entry,rid)!=shift||
                                (Duration(entry) is null&&ConvertStamp(entry,end)-ConvertStamp(entry,begin)!=duration))
                                throw new InvalidDataException("Range override crosses an unsupported zone offset change.");
                            if(shift.Duration()>TimeSpan.FromDays(366)||duration<TimeSpan.Zero||duration>TimeSpan.FromDays(366))
                                throw new InvalidDataException("Range shift or duration exceeds bounds.");
                        }
                        ranges.Add(Key(rid),(entry,shift,duration));
                    }
                    else if(identifier.Range!=RecurrenceRange.ThisInstance)throw new InvalidDataException("Unsupported recurrence range.");
                }
                var seen=new HashSet<string>(StringComparer.Ordinal);
                var upper=through.AddDays(1);
                int extra=ranges.Values.Select(r=>r.Shift<TimeSpan.Zero?(int)Math.Ceiling(-r.Shift.TotalDays):0).DefaultIfEmpty().Max();
                upper=DateOnly.FromDayNumber(Math.Min(DateOnly.MaxValue.DayNumber,upper.DayNumber+extra));
                foreach(var entry in overrides.Values)
                    if(entry.RecurrenceIdentifier!.StartTime.Date>upper)upper=entry.RecurrenceIdentifier.StartTime.Date;
                (CalendarEvent Event,TimeSpan Shift,TimeSpan Duration)? active=null;
                CalDateTime Shifted(CalDateTime original,DateTime value)=>new(DateOnly.FromDateTime(value),original.HasTime?TimeOnly.FromDateTime(value):null,original.TzId);
                foreach(var occurrence in master.GetOccurrences(options:options))
                {
                    if(++scanned>MaxScan)throw new InvalidDataException("Occurrence evaluation exceeds review limit.");
                    var start=occurrence.Period.StartTime;
                    if(start.Date>upper)break;
                    string key=Key(start);
                    if(ranges.TryGetValue(key,out var range)){seen.Add(key);active=range;}
                    else if(overrides.TryGetValue(key,out var replacement))
                    {
                        seen.Add(key);
                        if(Cancelled(replacement)){cancelled++;continue;}
                        var replacementOccurrences=replacement.GetOccurrences(options:options).Take(2).ToArray();
                        if(replacementOccurrences.Length!=1)throw new InvalidDataException("Detached component is not a single occurrence.");
                        Add(replacement,replacementOccurrences[0],start);
                        continue;
                    }
                    if(active is { } current)
                    {
                        if(Cancelled(current.Event)){cancelled++;continue;}
                        var begin=start.Value+current.Shift;
                        var shiftedStart=Shifted(start,begin);var shiftedEnd=Shifted(start,begin+current.Duration);
                        if(Duration(current.Event) is null&&ConvertStamp(current.Event,shiftedEnd)-ConvertStamp(current.Event,shiftedStart)!=current.Duration)
                            throw new InvalidDataException("Range duration crosses an unsupported zone offset change.");
                        var period=new Period(shiftedStart,shiftedEnd);
                        Add(current.Event,new Occurrence(current.Event,period),start);
                    }
                    else Add(master,occurrence,start);
                }
                if(seen.Count!=overrides.Count)throw new InvalidDataException("Detached recurrence identity not found; no records imported.");
            }
            // Validate against the same private calendar model before exposing any selectable records.
            var preview=new PersonalIcsImport.Preview(result.OrderBy(x=>x.Date).ThenBy(x=>x.Span?.StartTime).ThenBy(x=>x.Id).ToArray(),cancelled);
            PersonalCalendar.InspectIcs(preview,new PersonalCalendarSnapshot("",Array.Empty<PersonalEvent>()));
            return preview;
        }
        catch(Exception ex) when(ex is not InvalidDataException and not OutOfMemoryException and not StackOverflowException)
        {throw new InvalidDataException("Advanced ICS evaluation failed; no data was imported.",ex);}
    }
}
