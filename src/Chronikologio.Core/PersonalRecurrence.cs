using System.Globalization;

namespace Chronikologio.Core;

// RFC 5545 single all-day DTSTART cadence, without BYxxx or detached exceptions; explicit date sets supported.
// Invalid dates are skipped, not clamped. COUNT counts actual occurrences.
public enum PersonalFrequency { Daily, Weekly, Monthly, Yearly }
public sealed record PersonalRecurrence(PersonalFrequency Frequency,int Interval=1,int? Count=null,DateOnly? Until=null,string ExcludedDates="",string AdditionalDates="",string ByDay="",string ByMonthDay="")
{
    public const int MaxCount=1000,MaxInterval=366,MaxDateSet=366;
    public bool IsValid(DateOnly start)=>Enum.IsDefined(Frequency)&&Interval is >=1 and <=MaxInterval&&
        (!Count.HasValue||Count.Value is >=1 and <=MaxCount)&&
        (!Until.HasValue||Until.Value>=start)&&!(Count.HasValue&&Until.HasValue)&&
        TryDateSet(ExcludedDates,out var excluded)&&excluded==ExcludedDates&&
        TryDateSet(AdditionalDates,out var added)&&added==AdditionalDates&&ValidSelectors(start);
    public string RuleText=>"FREQ="+Frequency.ToString().ToUpperInvariant()+
        (Interval==1?"":";INTERVAL="+Interval.ToString(CultureInfo.InvariantCulture))+
        (Count.HasValue?";COUNT="+Count.Value.ToString(CultureInfo.InvariantCulture):"")+
        (Until.HasValue?";UNTIL="+Until.Value.ToString("yyyyMMdd",CultureInfo.InvariantCulture):"")+
        (ByDay.Length==0?"":";BYDAY="+ByDay)+(ByMonthDay.Length==0?"":";BYMONTHDAY="+ByMonthDay);

    public static bool TryParse(string text,DateOnly start,out PersonalRecurrence? rule)
    {
        rule=null;if(text.Length>200)return false;
        var fields=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var part in text.ToUpperInvariant().Split(';'))
        {
            var pair=part.Split('=',2);
            if(pair.Length!=2||!fields.TryAdd(pair[0],pair[1])||
                pair[0] is not ("FREQ" or "INTERVAL" or "COUNT" or "UNTIL" or "BYDAY" or "BYMONTHDAY"))return false;
        }
        if(!fields.TryGetValue("FREQ",out var freq))return false;
        var frequency=freq switch{"DAILY"=>PersonalFrequency.Daily,"WEEKLY"=>PersonalFrequency.Weekly,
            "MONTHLY"=>PersonalFrequency.Monthly,"YEARLY"=>PersonalFrequency.Yearly,_=>(PersonalFrequency)(-1)};
        int interval=1;int? count=null;DateOnly? until=null;
        if(fields.TryGetValue("INTERVAL",out var iv)&&!int.TryParse(iv,NumberStyles.None,CultureInfo.InvariantCulture,out interval))return false;
        if(fields.TryGetValue("COUNT",out var cv))
        {
            if(!int.TryParse(cv,NumberStyles.None,CultureInfo.InvariantCulture,out var parsed))return false;
            count=parsed;
        }
        if(fields.TryGetValue("UNTIL",out var uv))
        {
            if(!DateOnly.TryParseExact(uv,"yyyyMMdd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var date))return false;
            until=date;
        }
        var result=new PersonalRecurrence(frequency,interval,count,until,ByDay:fields.GetValueOrDefault("BYDAY",""),ByMonthDay:fields.GetValueOrDefault("BYMONTHDAY",""));
        if(fields.ContainsKey("BYDAY")&&result.ByDay.Length==0||fields.ContainsKey("BYMONTHDAY")&&result.ByMonthDay.Length==0)return false;
        if(!result.IsValid(start))return false;
        rule=result;return true;
    }

    private static readonly string[] DayNames=["MO","TU","WE","TH","FR","SA","SU"];
    private static int MondayIndex(DateOnly d)=>((int)d.DayOfWeek+6)%7;
    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasSelectors=>!string.IsNullOrEmpty(ByDay)||!string.IsNullOrEmpty(ByMonthDay);
    private bool ValidSelectors(DateOnly start)
    {
        if(ByDay is null||ByMonthDay is null||ByDay.Length>20||ByMonthDay.Length>124)return false;
        if(ByDay.Length>0)
        {
            var days=ByDay.Split(',');
            if(Frequency!=PersonalFrequency.Weekly||days.Distinct().Count()!=days.Length||days.Any(d=>!DayNames.Contains(d))||
                !days.Contains(DayNames[MondayIndex(start)]))return false;
        }
        if(ByMonthDay.Length>0)
        {
            if(Frequency!=PersonalFrequency.Monthly)return false;
            var tokens=ByMonthDay.Split(',');
            var values=new HashSet<int>();
            foreach(var token in tokens)
                if(!int.TryParse(token,NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out var day)||day is < -31 or >31 or 0||!values.Add(day))return false;
            var length=DateTime.DaysInMonth(start.Year,start.Month);
            if(!values.Any(day=>(day>0?day:length+1+day)==start.Day))return false;
        }
        return true;
    }
    private DateOnly? NextSelected(DateOnly start,DateOnly reference,HashSet<DateOnly> excluded)
    {
        // RFC default week start is Monday. DTSTART must match the selector.
        long origin=ByDay.Length>0?start.DayNumber-MondayIndex(start):(start.Year-1)*12L+start.Month-1;
        long target=ByDay.Length>0?reference.DayNumber-MondayIndex(reference):(reference.Year-1)*12L+reference.Month-1;
        long step=Interval*(ByDay.Length>0?7L:1L);
        long limit=ByDay.Length>0?DateOnly.MaxValue.DayNumber:9999L*12-1;
        long first=Count.HasValue?0:Math.Max(0,(target-origin)/step);
        int valid=0;
        var weekdays=ByDay.Length==0?Array.Empty<int>():ByDay.Split(',').Select(d=>Array.IndexOf(DayNames,d)).Order().ToArray();
        var monthDays=ByMonthDay.Length==0?Array.Empty<int>():ByMonthDay.Split(',').Select(d=>int.Parse(d,CultureInfo.InvariantCulture)).ToArray();
        for(long n=first;origin+n*step<=limit;n++)
        {
            long period=origin+n*step;
            IEnumerable<long> candidates;
            if(weekdays.Length>0)candidates=weekdays.Select(d=>period+d);
            else
            {
                int year=(int)(period/12)+1,month=(int)(period%12)+1,length=DateTime.DaysInMonth(year,month);
                long day0=new DateOnly(year,month,1).DayNumber-1L;
                candidates=monthDays.Select(d=>d>0?d:length+1+d).Where(d=>d>=1&&d<=length).Distinct().Order().Select(d=>day0+d);
            }
            foreach(var number in candidates)
            {
                if(number<start.DayNumber||number>DateOnly.MaxValue.DayNumber)continue;
                var hit=DateOnly.FromDayNumber((int)number);
                if(Until.HasValue&&hit>Until.Value)return null;
                if(Count.HasValue&&++valid>Count.Value)return null;
                if(hit>=reference&&!excluded.Contains(hit))return hit;
            }
        }
        return null;
    }

    // A canonical string gives record value equality across JSON/ICS roundtrips.
    public static bool TryDateSet(string? value,out string canonical)
    {
        canonical="";if(value is null||value.Length>MaxDateSet*9)return false;
        if(value.Length==0)return true;
        var dates=new SortedSet<DateOnly>();
        var tokens=value.Split(',');
        if(tokens.Length>MaxDateSet)return false;
        foreach(var token in tokens)
        {
            if(!DateOnly.TryParseExact(token.Trim(),"yyyyMMdd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var date))return false;
            dates.Add(date);
        }
        canonical=string.Join(",",dates.Select(d=>d.ToString("yyyyMMdd",CultureInfo.InvariantCulture)));return true;
    }
    private static HashSet<DateOnly> Dates(string canonical)=>canonical.Length==0?new():
        canonical.Split(',').Select(s=>DateOnly.ParseExact(s,"yyyyMMdd",CultureInfo.InvariantCulture)).ToHashSet();
    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasDateSets=>!string.IsNullOrEmpty(ExcludedDates)||!string.IsNullOrEmpty(AdditionalDates);
    public DateOnly? Next(DateOnly start,DateOnly reference)
    {
        if(!IsValid(start))throw new InvalidDataException("Invalid recurrence.");
        var excluded=Dates(ExcludedDates);
        var added=Dates(AdditionalDates).Where(d=>d>=reference&&!excluded.Contains(d)).Order().Select(d=>(DateOnly?)d).FirstOrDefault();
        var next=NextRule(start,reference,excluded);
        return added.HasValue&&(!next.HasValue||added.Value<next.Value)?added:next;
    }
    private DateOnly? NextRule(DateOnly start,DateOnly reference,HashSet<DateOnly> excluded)
    {
        if(!IsValid(start))throw new InvalidDataException("Invalid recurrence.");
        if(reference<start)reference=start;
        if(Until.HasValue&&reference>Until.Value)return null;
        if(HasSelectors)return NextSelected(start,reference,excluded);
        if(Frequency is PersonalFrequency.Daily or PersonalFrequency.Weekly)
        {
            long step=Interval*(Frequency==PersonalFrequency.Weekly?7L:1L);
            long n=(reference.DayNumber-start.DayNumber+step-1)/step;
            for(;;n++)
            {
                if(Count.HasValue&&n>=Count.Value)return null;
                long day=start.DayNumber+n*step;
                if(day>DateOnly.MaxValue.DayNumber)return null;
                var hit=DateOnly.FromDayNumber((int)day);
                if(Until.HasValue&&hit>Until.Value)return null;
                if(!excluded.Contains(hit))return hit;
            }
        }
        // At most the Gregorian date domain, with a direct jump for unbounded rules.
        long months=Interval*(Frequency==PersonalFrequency.Yearly?12L:1L);
        long origin=(start.Year-1)*12L+start.Month-1;
        long target=(reference.Year-1)*12L+reference.Month-1;
        long first=Count.HasValue?0:Math.Max(0,(target-origin)/months);
        int valid=0;
        for(long n=first;origin+n*months<9999L*12;n++)
        {
            long month=origin+n*months;int y=(int)(month/12)+1,m=(int)(month%12)+1;
            if(start.Day>DateTime.DaysInMonth(y,m))continue;
            var hit=new DateOnly(y,m,start.Day);
            if(Until.HasValue&&hit>Until.Value)return null;
            if(Count.HasValue&&++valid>Count.Value)return null;
            if(hit>=reference&&!excluded.Contains(hit))return hit;
        }
        return null;
    }
}
