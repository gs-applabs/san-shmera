using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Chronikologio.Ics;

// Conservative embedded-zone evaluator. iCal.NET 5 evaluates the transformed
// wall-clock recurrence; the declared custom zone, not system tzdata, converts it.
internal static class EmbeddedZones
{
    internal sealed record Onset(DateTime Utc,TimeSpan From,TimeSpan To);
    internal sealed record Zone(TimeZoneInfo? Rules,DateTime Earliest,Onset[]? Onsets=null)
    {
        private TimeSpan OffsetAt(DateTime utc)
        {
            var entries=Onsets!;
            // Binary search for the latest effective transition.
            int low=0,high=entries.Length;
            while(low<high)
            {
                int mid=low+(high-low)/2;
                if(entries[mid].Utc<=utc)low=mid+1;else high=mid;
            }
            return low==0?entries[0].From:entries[low-1].To;
        }
        internal DateTime Utc(DateTime value)
        {
            value=DateTime.SpecifyKind(value,DateTimeKind.Unspecified);
            if(Onsets is { } entries)
            {
                DateTime? match=null;
                foreach(var offset in entries.SelectMany(e=>new[]{e.From,e.To}).Distinct())
                {
                    var candidate=DateTime.SpecifyKind(value-offset,DateTimeKind.Utc);
                    if(OffsetAt(candidate)!=offset)continue;
                    if(match.HasValue)throw Invalid(); // repeated local time
                    match=candidate;
                }
                // Refuse the unknown period preceding the first declared onset.
                if(!match.HasValue||match.Value<entries[0].Utc)throw Invalid();
                return match.Value;
            }
            if(value<Earliest||Rules!.IsInvalidTime(value)||Rules.IsAmbiguousTime(value))
                throw new InvalidDataException("Embedded zone timestamp precedes supported rules or is ambiguous/invalid.");
            return TimeZoneInfo.ConvertTimeToUtc(value,Rules);
        }
        internal string LocalUntil(string raw)
        {
            if(!DateTime.TryParseExact(raw,"yyyyMMdd'T'HHmmss'Z'",CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out var utc))throw Invalid();
            var local=Onsets is not null?DateTime.SpecifyKind(utc+OffsetAt(utc),DateTimeKind.Unspecified):TimeZoneInfo.ConvertTimeFromUtc(utc,Rules!);
            if(Utc(local)!=utc)throw Invalid();
            return local.ToString("yyyyMMdd'T'HHmmss",CultureInfo.InvariantCulture);
        }
    }
    internal sealed record DeclaredDuration(int Days,TimeSpan Exact)
    {
        internal DateTime End(Zone zone,DateTime wall)
        {
            // Nominal days follow the local calendar; smaller units are elapsed time.
            return zone.Utc(wall.AddDays(Days))+Exact;
        }
    }
    private static DeclaredDuration ParseDuration(string value)
    {
        var match=Regex.Match(value,@"^\+?P(?:(?<w>[0-9]{1,3})W|(?:(?<d>[0-9]{1,3})D)?(?:T(?:(?<h>[0-9]{1,3})H)?(?:(?<m>[0-9]{1,3})M)?(?:(?<s>[0-9]{1,3})S)?)?)$",RegexOptions.CultureInvariant);
        if(!match.Success||value.EndsWith('T'))throw Invalid();
        int Part(string name)=>match.Groups[name].Success?int.Parse(match.Groups[name].Value,CultureInfo.InvariantCulture):0;
        var days=Part("w")*7+Part("d");
        var exact=TimeSpan.FromHours(Part("h"))+TimeSpan.FromMinutes(Part("m"))+TimeSpan.FromSeconds(Part("s"));
        if(TimeSpan.FromDays(days)+exact<=TimeSpan.Zero||TimeSpan.FromDays(days)+exact>TimeSpan.FromDays(366))throw Invalid();
        return new(days,exact);
    }
    internal sealed record Prepared(string Text,IReadOnlyDictionary<string,string> EventZones,IReadOnlyDictionary<string,Zone> Zones,
        IReadOnlyDictionary<(string Uid,string RecurrenceId),DeclaredDuration> Durations,
        IReadOnlyDictionary<(string Uid,DateTime Start),DeclaredDuration> Periods);
    private sealed record Observation(bool Daylight,DateTime Start,TimeSpan From,TimeSpan To,string? Rule,DateTime[] Dates);
    private static InvalidDataException Invalid()=>new("Unsupported or inconsistent embedded VTIMEZONE.");
    private static List<string> Lines(string text)
    {
        if(Encoding.UTF8.GetByteCount(text)>AdvancedIcsImport.MaxBytes)throw Invalid();
        var rows=new List<string>();
        using var r=new StringReader(text);
        while(r.ReadLine() is { } line)
        {
            if(line.StartsWith(' ')||line.StartsWith('\t'))
            {
                if(rows.Count==0||rows[^1].Length+line.Length>8192)throw Invalid();
                rows[^1]+=line[1..];
            }
            else{if(line.Length>8192)throw Invalid();rows.Add(line);}
        }
        return rows;
    }
    private static (string Header,string Value) Split(string line)
    {
        int i=line.IndexOf(':');if(i<=0)throw Invalid();return(line[..i],line[(i+1)..]);
    }
    private static bool Is(string line,string expected)=>line.Equals(expected,StringComparison.OrdinalIgnoreCase);
    private static TimeSpan Offset(string text)
    {
        if(!Regex.IsMatch(text,@"^[+-][0-9]{4}$",RegexOptions.CultureInvariant))throw Invalid();
        int h=int.Parse(text.AsSpan(1,2),CultureInfo.InvariantCulture),m=int.Parse(text.AsSpan(3,2),CultureInfo.InvariantCulture);
        if(h>14||m>59||h==14&&m!=0||text[0]=='-'&&h==0&&m==0)throw Invalid();
        return TimeSpan.FromMinutes((h*60+m)*(text[0]=='-'?-1:1));
    }
    private static DateTime Wall(string text)
    {
        if(!DateTime.TryParseExact(text,"yyyyMMdd'T'HHmmss",CultureInfo.InvariantCulture,DateTimeStyles.None,out var date))throw Invalid();
        return date;
    }
    private static TimeZoneInfo.TransitionTime Transition(Observation o)
    {
        if(o.Rule is null)throw Invalid();
        var fields=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var f in o.Rule.ToUpperInvariant().Split(';'))
        {
            var p=f.Split('=',2);if(p.Length!=2||!fields.TryAdd(p[0],p[1]))throw Invalid();
        }
        if(fields.Count!=3||fields.GetValueOrDefault("FREQ")!="YEARLY"||
            !int.TryParse(fields.GetValueOrDefault("BYMONTH"),NumberStyles.None,CultureInfo.InvariantCulture,out int month)||month is <1 or >12)throw Invalid();
        var start=o.Start;
        var clock=new DateTime(1,1,1).Add(start.TimeOfDay);
        // Fixed annual dates can be represented exactly by TimeZoneInfo, except
        // dates absent in some years (e.g. Feb 29, which RFC recurrence skips).
        if(fields.TryGetValue("BYMONTHDAY",out var monthDay))
        {
            if(!int.TryParse(monthDay,NumberStyles.None,CultureInfo.InvariantCulture,out var dayOfMonth)||
                dayOfMonth<1||dayOfMonth>DateTime.DaysInMonth(2001,month)||start.Month!=month||start.Day!=dayOfMonth)throw Invalid();
            return TimeZoneInfo.TransitionTime.CreateFixedDateRule(clock,month,dayOfMonth);
        }
        if(!fields.TryGetValue("BYDAY",out var byday))throw Invalid();
        var match=Regex.Match(byday,@"^([1-4]|-1)(SU|MO|TU|WE|TH|FR|SA)$",RegexOptions.CultureInvariant);
        if(!match.Success)throw Invalid();
        int week=match.Groups[1].Value=="-1"?5:int.Parse(match.Groups[1].Value,CultureInfo.InvariantCulture);
        var day=(DayOfWeek)Array.IndexOf(new[]{"SU","MO","TU","WE","TH","FR","SA"},match.Groups[2].Value);
        if(start.Month!=month||start.DayOfWeek!=day||
           (week==5?start.Day+7<=DateTime.DaysInMonth(start.Year,month):(start.Day-1)/7+1!=week))throw Invalid();
        return TimeZoneInfo.TransitionTime.CreateFloatingDateRule(clock,month,week,day);
    }
    // Expand only explicitly finite, exact annual rules. No guessed historical
    // transitions or silent truncation. DTSTART counts as the first recurrence.
    private static IEnumerable<DateTime> FiniteDates(Observation o)
    {
        if(o.Rule is null){yield return o.Start;yield break;}
        var fields=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var f in o.Rule.ToUpperInvariant().Split(';'))
        {
            var p=f.Split('=',2);
            if(p.Length!=2||!fields.TryAdd(p[0],p[1]))throw Invalid();
        }
        bool hasCount=fields.Remove("COUNT",out var countText),hasUntil=fields.Remove("UNTIL",out var untilText);
        if(hasCount==hasUntil)throw Invalid();
        int count=128;DateTime? until=null;
        if(hasCount)
        {
            if(!int.TryParse(countText,NumberStyles.None,CultureInfo.InvariantCulture,out count)||count<1||count>128)throw Invalid();
        }
        else
        {
            if(!DateTime.TryParseExact(untilText,"yyyyMMdd'T'HHmmss'Z'",CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out var limit)||
                limit<DateTime.SpecifyKind(o.Start-o.From,DateTimeKind.Utc))throw Invalid();
            until=limit;
        }
        var transition=Transition(o with{Rule=string.Join(";",fields.Select(p=>p.Key+"="+p.Value))});
        int emitted=0;
        for(int year=o.Start.Year;year<=9999;year++)
        {
            int month=transition.Month;
            int day=transition.Day;
            if(!transition.IsFixedDateRule)
            {
                if(transition.Week==5)
                {
                    int last=DateTime.DaysInMonth(year,month);
                    var lastDate=new DateTime(year,month,last);
                    day=last-((7+(int)lastDate.DayOfWeek-(int)transition.DayOfWeek)%7);
                }
                else
                {
                    var first=new DateTime(year,month,1);
                    day=1+((7+(int)transition.DayOfWeek-(int)first.DayOfWeek)%7)+7*(transition.Week-1);
                }
            }
            var date=new DateTime(year,month,day).Add(transition.TimeOfDay.TimeOfDay);
            if(until.HasValue&&DateTime.SpecifyKind(date-o.From,DateTimeKind.Utc)>until.Value)yield break;
            if(emitted>=128)throw Invalid();
            yield return date;
            emitted++;
            if(hasCount&&emitted==count)yield break;
        }
        if(hasCount&&emitted!=count)throw Invalid();
    }
    private static Zone Build(string id,List<Observation> rows)
    {
        if(rows.Count==0)throw Invalid();
        if(rows.Count==1&&!rows[0].Daylight&&rows[0].From==rows[0].To&&rows[0].Rule is null&&rows[0].Dates.Length==0)
            return new(TimeZoneInfo.CreateCustomTimeZone(id,rows[0].To,id,id),rows[0].Start);
        // An explicitly enumerated timeline may also include finite annual rules.
        // Unbounded mixed histories remain unsupported rather than being truncated.
        if(rows.All(o=>o.Rule is null||o.Rule.Split(';').Any(f=>f.StartsWith("COUNT=",StringComparison.OrdinalIgnoreCase)||f.StartsWith("UNTIL=",StringComparison.OrdinalIgnoreCase))))
        {
            var entries=rows.SelectMany(o=>o.Dates.Concat(FiniteDates(o)).Distinct().Select(d=>
                new Onset(DateTime.SpecifyKind(d-o.From,DateTimeKind.Utc),o.From,o.To)))
                .OrderBy(o=>o.Utc).ToArray();
            if(entries.Length>128)throw Invalid();
            for(int i=1;i<entries.Length;i++)
                if(entries[i].Utc==entries[i-1].Utc||entries[i].From!=entries[i-1].To)throw Invalid();
            return new(null,DateTime.MinValue,entries);
        }
        if(rows.Any(o=>o.Dates.Length!=0)||rows.Count!=2||rows.Count(x=>x.Daylight)!=1)throw Invalid();
        var daylight=rows.Single(x=>x.Daylight);var standard=rows.Single(x=>!x.Daylight);
        if(daylight.From!=standard.To||daylight.To!=standard.From||daylight.To<=daylight.From||
            daylight.Start.Year!=standard.Start.Year||daylight.Start.Year>=9998)throw Invalid();
        var start=Transition(daylight);var end=Transition(standard);
        // Only start evaluation once both original observances have occurred.
        var earliest=new DateTime(daylight.Start.Year+1,1,1);
        var rule=TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(earliest,new DateTime(9999,12,31),
            daylight.To-standard.To,start,end);
        return new(TimeZoneInfo.CreateCustomTimeZone(id,standard.To,id,id,id,new[]{rule}),earliest);
    }
    internal static Prepared Prepare(string text)
    {
        var lines=Lines(text);
        var zones=new Dictionary<string,Zone>(StringComparer.Ordinal);
        var outside=new List<string>();
        for(int i=0;i<lines.Count;i++)
        {
            if(!Is(lines[i],"BEGIN:VTIMEZONE")){outside.Add(lines[i]);continue;}
            if(zones.Count>=16||outside.Count==0||!Is(outside[0],"BEGIN:VCALENDAR")||outside.Any(x=>Is(x,"END:VCALENDAR"))||
                outside.Count(x=>Is(x,"BEGIN:VEVENT"))!=outside.Count(x=>Is(x,"END:VEVENT")))throw Invalid();
            string? id=null;var observations=new List<Observation>();bool ended=false;
            while(++i<lines.Count)
            {
                var line=lines[i];
                if(Is(line,"END:VTIMEZONE")){ended=true;break;}
                bool daylight=Is(line,"BEGIN:DAYLIGHT");
                if(daylight||Is(line,"BEGIN:STANDARD"))
                {
                    if(observations.Count>=32)throw Invalid();
                    var fields=new Dictionary<string,string>(StringComparer.Ordinal);var dates=new List<DateTime>();bool closed=false;
                    while(++i<lines.Count)
                    {
                        if(Is(lines[i],daylight?"END:DAYLIGHT":"END:STANDARD")){closed=true;break;}
                        var (h,v)=Split(lines[i]);h=h.ToUpperInvariant();
                        if(h is "TZNAME" or "COMMENT")continue;
                        if(h is "RDATE" or "RDATE;VALUE=DATE-TIME")
                        {
                            foreach(var stamp in v.Split(','))
                            {
                                if(dates.Count>=128)throw Invalid();
                                dates.Add(Wall(stamp));
                            }
                            continue;
                        }
                        if(h is not ("DTSTART" or "TZOFFSETFROM" or "TZOFFSETTO" or "RRULE")||!fields.TryAdd(h,v))throw Invalid();
                    }
                    if(!closed||!fields.TryGetValue("DTSTART",out var start)||!fields.TryGetValue("TZOFFSETFROM",out var from)||!fields.TryGetValue("TZOFFSETTO",out var to))throw Invalid();
                    var anchor=Wall(start);
                    if(dates.Any(d=>d<anchor))throw Invalid();
                    observations.Add(new(daylight,anchor,Offset(from),Offset(to),fields.GetValueOrDefault("RRULE"),dates.ToArray()));
                }
                else
                {
                    var (h,v)=Split(line);h=h.ToUpperInvariant();
                    if(h=="TZID"&&id is null&&Regex.IsMatch(v,@"^[A-Za-z0-9_+/-]{1,128}$",RegexOptions.CultureInvariant))id=v;
                    else if(h is not ("COMMENT" or "LAST-MODIFIED"))throw Invalid();
                }
            }
            if(!ended||id is null||!zones.TryAdd(id,Build(id,observations)))throw Invalid();
        }
        var eventZones=new Dictionary<string,string>(StringComparer.Ordinal);
        var durations=new Dictionary<(string Uid,string RecurrenceId),DeclaredDuration>();
        var periods=new Dictionary<(string Uid,DateTime Start),DeclaredDuration>();
        if(zones.Count==0)return new(text,eventZones,zones,durations,periods);
        var rewritten=new List<string>();
        for(int i=0;i<outside.Count;i++)
        {
            if(!Is(outside[i],"BEGIN:VEVENT")){rewritten.Add(outside[i]);continue;}
            int end=i+1;while(end<outside.Count&&!Is(outside[end],"END:VEVENT"))end++;
            if(end==outside.Count)throw Invalid();
            var component=outside.GetRange(i,end-i+1);
            string? uid=null,zone=null;string recurrenceId="";DateTime? wallStart=null,wallEnd=null;bool unzoned=false;
            var componentPeriods=new Dictionary<DateTime,DeclaredDuration>();
            for(int j=1;j<component.Count-1;j++)
            {
                var (header,value)=Split(component[j]);
                var parameters=header.Split(';');string name=parameters[0].ToUpperInvariant();
                if(name=="UID"&&parameters.Length==1)uid=value;
                if(name is not ("DTSTART" or "DTEND" or "RECURRENCE-ID" or "RDATE" or "EXDATE"))continue;
                var tz=parameters.Skip(1).Where(p=>p.StartsWith("TZID=",StringComparison.OrdinalIgnoreCase)).ToArray();
                if(tz.Length==1&&zones.ContainsKey(tz[0][5..]))
                {
                    var current=tz[0][5..];
                    if(zone is not null&&zone!=current)throw Invalid();
                    zone=current;
                    var isPeriod=name=="RDATE"&&parameters.Any(p=>p.Equals("VALUE=PERIOD",StringComparison.OrdinalIgnoreCase));
                    if(isPeriod)
                    {
                        if(parameters.Count(p=>p.StartsWith("VALUE=",StringComparison.OrdinalIgnoreCase))!=1)throw Invalid();
                        var starts=new List<string>();
                        foreach(var raw in value.Split(','))
                        {
                            var pair=raw.Split('/');
                            if(pair.Length!=2||componentPeriods.Count>=AdvancedIcsImport.MaxScan)throw Invalid();
                            var begin=Wall(pair[0]);
                            var first=zones[current].Utc(begin);
                            DeclaredDuration duration;
                            if(pair[1].StartsWith("P",StringComparison.Ordinal)||pair[1].StartsWith("+P",StringComparison.Ordinal))
                                duration=ParseDuration(pair[1]);
                            else
                            {
                                var finish=Wall(pair[1]);
                                if(finish<=begin)throw Invalid();
                                duration=new(0,zones[current].Utc(finish)-first);
                            }
                            var elapsed=duration.End(zones[current],begin)-first;
                            if(elapsed<=TimeSpan.Zero||elapsed>TimeSpan.FromDays(367)||!componentPeriods.TryAdd(begin,duration))throw Invalid();
                            starts.Add(pair[0]);
                        }
                        // Recurrence evaluator receives only the starts. Exact per-start
                        // durations are applied after recurrence and exclusion evaluation.
                        value=string.Join(",",starts);
                        parameters=parameters.Where(p=>!p.Equals("VALUE=PERIOD",StringComparison.OrdinalIgnoreCase)).ToArray();
                    }
                    else foreach(var stamp in value.Split(','))_ = Wall(stamp);
                    if(name=="RECURRENCE-ID")recurrenceId=value;
                    if(name=="DTSTART")wallStart=Wall(value);
                    if(name=="DTEND")wallEnd=Wall(value);
                    component[j]=string.Join(";",parameters.Where(p=>p!=tz[0]))+":"+value;
                }
                else unzoned=true;
            }
            if(zone is not null)
            {
                if(uid is null||unzoned||eventZones.TryGetValue(uid,out var old)&&old!=zone)throw Invalid();
                eventZones[uid]=zone;
                if(componentPeriods.Count>0&&recurrenceId.Length!=0)throw Invalid();
                foreach(var (start,period) in componentPeriods)
                    if(!periods.TryAdd((uid,start),period))throw Invalid();
                // DTEND defines an exact elapsed duration at the component anchor,
                // not a wall-clock duration to be reinterpreted at every recurrence.
                if(wallEnd is { } anchorEnd)
                {
                    if(wallStart is not { } anchorStart||anchorEnd<=anchorStart)throw Invalid();
                    var exact=zones[zone].Utc(anchorEnd)-zones[zone].Utc(anchorStart);
                    if(exact<=TimeSpan.Zero||exact>TimeSpan.FromDays(366)||
                        !durations.TryAdd((uid,recurrenceId),new DeclaredDuration(0,exact)))throw Invalid();
                }
                // Convert only a UTC UNTIL whose wall-clock boundary is unambiguous.
                // RDATE remains independent of the recurrence termination.
                for(int j=1;j<component.Count-1;j++)
                {
                    var (header,value)=Split(component[j]);
                    if(Is(header,"RRULE"))
                    {
                        var fields=value.Split(';');
                        for(int k=0;k<fields.Length;k++)
                            if(fields[k].StartsWith("UNTIL=",StringComparison.OrdinalIgnoreCase))
                                fields[k]="UNTIL="+zones[zone].LocalUntil(fields[k][6..]);
                        component[j]=header+":"+string.Join(";",fields);
                    }
                    else if(Is(header,"DURATION"))
                    {
                        if(!durations.TryAdd((uid,recurrenceId),ParseDuration(value)))throw Invalid();
                        // The original declaration is retained separately from the wall-clock evaluator.
                    }
                }
            }
            rewritten.AddRange(component);i=end;
        }
        // Every component of a custom UID must use the same embedded zone.
        string? activeUid=null;bool activeCustom=false;
        for(int i=0;i<outside.Count;i++)
        {
            if(Is(outside[i],"BEGIN:VEVENT")){activeUid=null;activeCustom=false;}
            else if(Is(outside[i],"END:VEVENT"))
            {if(activeUid is not null&&eventZones.ContainsKey(activeUid)&&!activeCustom)throw Invalid();}
            else if(outside[i].StartsWith("UID:",StringComparison.OrdinalIgnoreCase))activeUid=outside[i][4..];
            else if(outside[i].Contains(";TZID=",StringComparison.OrdinalIgnoreCase))
            {
                var colon=outside[i].IndexOf(':');
                if(colon>0&&outside[i][..colon].Split(';').Any(p=>p.StartsWith("TZID=",StringComparison.OrdinalIgnoreCase)&&zones.ContainsKey(p[5..])))activeCustom=true;
            }
        }
        return new(string.Join("\r\n",rewritten)+"\r\n",eventZones,zones,durations,periods);
    }
}
