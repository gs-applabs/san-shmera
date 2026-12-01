using System.Globalization;

namespace Chronikologio.Core;

// RFC 5545 single all-day DTSTART cadence, without BYxxx or detached exceptions; explicit date sets supported.
// Invalid dates are skipped, not clamped. COUNT counts actual occurrences.
public enum PersonalFrequency { Daily, Weekly, Monthly, Yearly }
public sealed record PersonalRecurrence(PersonalFrequency Frequency,int Interval=1,int? Count=null,DateOnly? Until=null,string ExcludedDates="",string AdditionalDates="",string ByDay="",string ByMonthDay="",string ByMonth="",string BySetPos="",string WeekStart="MO",string ByYearDay="",string ByWeekNo="",string TimedUntil="")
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
        (Until.HasValue?";UNTIL="+(TimedUntil.Length>0?TimedUntil:Until.Value.ToString("yyyyMMdd",CultureInfo.InvariantCulture)):"")+
        (ByDay.Length==0?"":";BYDAY="+ByDay)+(ByMonthDay.Length==0?"":";BYMONTHDAY="+ByMonthDay)+
        (ByMonth.Length==0?"":";BYMONTH="+ByMonth)+(BySetPos.Length==0?"":";BYSETPOS="+BySetPos)+(WeekStart=="MO"?"":";WKST="+WeekStart)+
        (ByYearDay.Length==0?"":";BYYEARDAY="+ByYearDay)+(ByWeekNo.Length==0?"":";BYWEEKNO="+ByWeekNo);

    public static bool TryParse(string text,DateOnly start,out PersonalRecurrence? rule,PersonalEventSpan? span=null)
    {
        rule=null;if(text.Length>200)return false;
        var fields=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var part in text.ToUpperInvariant().Split(';'))
        {
            var pair=part.Split('=',2);
            if(pair.Length!=2||!fields.TryAdd(pair[0],pair[1])||
                pair[0] is not ("FREQ" or "INTERVAL" or "COUNT" or "UNTIL" or "BYDAY" or "BYMONTHDAY" or "BYMONTH" or "BYSETPOS" or "WKST" or "BYYEARDAY" or "BYWEEKNO"))return false;
        }
        if(!fields.TryGetValue("FREQ",out var freq))return false;
        var frequency=freq switch{"DAILY"=>PersonalFrequency.Daily,"WEEKLY"=>PersonalFrequency.Weekly,
            "MONTHLY"=>PersonalFrequency.Monthly,"YEARLY"=>PersonalFrequency.Yearly,_=>(PersonalFrequency)(-1)};
        int interval=1;int? count=null;DateOnly? until=null;string timedUntil="";
        if(fields.TryGetValue("INTERVAL",out var iv)&&!int.TryParse(iv,NumberStyles.None,CultureInfo.InvariantCulture,out interval))return false;
        if(fields.TryGetValue("COUNT",out var cv))
        {
            if(!int.TryParse(cv,NumberStyles.None,CultureInfo.InvariantCulture,out var parsed))return false;
            count=parsed;
        }
        if(fields.TryGetValue("UNTIL",out var uv))
        {
            if(span?.StartTime is not null)
            {
                if(!TryTimedLimit(uv,start,span,out var limit))return false;
                until=limit;timedUntil=uv;
            }
            else
            {
                if(!DateOnly.TryParseExact(uv,"yyyyMMdd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var date))return false;
                until=date;
            }
        }
        var result=new PersonalRecurrence(frequency,interval,count,until,ByDay:fields.GetValueOrDefault("BYDAY",""),ByMonthDay:fields.GetValueOrDefault("BYMONTHDAY",""),ByMonth:fields.GetValueOrDefault("BYMONTH",""),BySetPos:fields.GetValueOrDefault("BYSETPOS",""),WeekStart:fields.GetValueOrDefault("WKST","MO"),ByYearDay:fields.GetValueOrDefault("BYYEARDAY",""),ByWeekNo:fields.GetValueOrDefault("BYWEEKNO",""),TimedUntil:timedUntil);
        if(fields.Any(kv=>kv.Value.Length==0))return false;
        if(!result.IsValid(start)||!result.IsCompatible(start,span))return false;
        rule=result;return true;
    }

    private static bool TryTimedLimit(string text,DateOnly start,PersonalEventSpan span,out DateOnly date)
    {
        date=default;
        if(span.StartTime is not TimeOnly time||text.EndsWith("Z",StringComparison.Ordinal)!=span.Utc)return false;
        var raw=span.Utc?text[..^1]:text;
        if(!DateTime.TryParseExact(raw,"yyyyMMdd'T'HHmmss",CultureInfo.InvariantCulture,DateTimeStyles.None,out var limit))return false;
        if(limit<start.ToDateTime(time))return false;
        date=DateOnly.FromDateTime(limit);
        if(TimeOnly.FromDateTime(limit)<time)date=date.AddDays(-1);
        return true;
    }
    public bool IsCompatible(DateOnly start,PersonalEventSpan? span)
    {
        if(TimedUntil is null)return false;
        if(span?.StartTime is null)return TimedUntil.Length==0;
        return Until.HasValue?TryTimedLimit(TimedUntil,start,span,out var cutoff)&&cutoff==Until.Value:TimedUntil.Length==0;
    }
    private static readonly string[] DayNames=["MO","TU","WE","TH","FR","SA","SU"];
    private static int MondayIndex(DateOnly d)=>((int)d.DayOfWeek+6)%7;
    private static bool IntList(string? text,int minimum,int maximum,bool nonzero,out int[] values)
    {
        values=[];if(text is null||text.Length>200)return false;
        if(text.Length==0)return true;
        var list=new HashSet<int>();
        foreach(var token in text.Split(','))
            if(!int.TryParse(token,NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out int n)||n<minimum||n>maximum||nonzero&&n==0||!list.Add(n))return false;
        values=list.Order().ToArray();return true;
    }
    private sealed record Selector(int[] Months,int[] MonthDays,(int Day,int Ordinal)[] Weekdays,int[] Positions,int WeekStart,int[] YearDays,int[] WeekNumbers);
    private bool ParseSelectors(out Selector selector)
    {
        selector=null!;
        if(!IntList(ByMonth,1,12,false,out var months)||!IntList(ByMonthDay,-31,31,true,out var monthDays)||
           !IntList(BySetPos,-366,366,true,out var positions)||!IntList(ByYearDay,-366,366,true,out var yearDays)||!IntList(ByWeekNo,-53,53,true,out var weekNumbers)||ByDay is null||ByDay.Length>200)return false;
        int weekStart=Array.IndexOf(DayNames,WeekStart);
        if(weekStart<0||WeekStart!="MO"&&Frequency!=PersonalFrequency.Weekly&&weekNumbers.Length==0||
           monthDays.Length>0&&Frequency==PersonalFrequency.Weekly||
           yearDays.Length>0&&Frequency!=PersonalFrequency.Yearly||weekNumbers.Length>0&&Frequency!=PersonalFrequency.Yearly||
           yearDays.Length>0&&weekNumbers.Length>0)return false;
        var weekdays=new HashSet<(int Day,int Ordinal)>();
        if(ByDay.Length>0)
            foreach(var token in ByDay.Split(','))
            {
                if(token.Length<2)return false;
                int day=Array.IndexOf(DayNames,token[^2..]),ordinal=0;
                if(day<0)return false;
                if(token.Length>2&&(!int.TryParse(token[..^2],NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out ordinal)||
                    ordinal is < -53 or >53 or 0||weekNumbers.Length>0||Frequency is PersonalFrequency.Daily or PersonalFrequency.Weekly||
                    (Frequency==PersonalFrequency.Monthly||months.Length>0)&&Math.Abs(ordinal)>5))return false;
                if(!weekdays.Add((day,ordinal)))return false;
            }
        if(positions.Length>0&&months.Length==0&&monthDays.Length==0&&weekdays.Count==0&&yearDays.Length==0&&weekNumbers.Length==0)return false;
        selector=new(months,monthDays,weekdays.ToArray(),positions,weekStart,yearDays,weekNumbers);return true;
    }
    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasSelectors=>!string.IsNullOrEmpty(ByDay)||!string.IsNullOrEmpty(ByMonthDay)||!string.IsNullOrEmpty(ByMonth)||!string.IsNullOrEmpty(BySetPos)||WeekStart!="MO"||HasYearWeekSelectors;
    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasYearWeekSelectors=>!string.IsNullOrEmpty(ByYearDay)||!string.IsNullOrEmpty(ByWeekNo);
    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasAdvancedSelectors=>!string.IsNullOrEmpty(ByMonth)||!string.IsNullOrEmpty(BySetPos)||WeekStart!="MO"||
        !string.IsNullOrEmpty(ByDay)&&Frequency!=PersonalFrequency.Weekly||!string.IsNullOrEmpty(ByMonthDay)&&Frequency!=PersonalFrequency.Monthly;
    private bool ValidSelectors(DateOnly start)
    {
        if(!ParseSelectors(out var s))return false;
        return !HasSelectors||PeriodCandidates(start,Period(start,s),s).Contains(start);
    }
    private long Period(DateOnly d,Selector s)=>Frequency switch
    {
        PersonalFrequency.Daily=>d.DayNumber,
        PersonalFrequency.Weekly=>d.DayNumber-(MondayIndex(d)-s.WeekStart+7)%7,
        PersonalFrequency.Monthly=>(d.Year-1)*12L+d.Month-1,
        _=>s.WeekNumbers.Length>0?WeekYear(d,s.WeekStart)-1:d.Year-1
    };
    // Week one contains January 4; week-year can differ from civil year.
    // Use day-number arithmetic for week 1 of year 10000 without constructing DateOnly(10000,...).
    private static long WeekOne(int year,int weekStart)
    {
        long jan4=year==10000?(long)DateOnly.MaxValue.DayNumber+4:new DateOnly(year,1,4).DayNumber;
        return jan4-((jan4-weekStart)%7+7)%7;
    }
    private static int WeekYear(DateOnly day,int weekStart)
    {
        int y=day.Year;
        if(day.DayNumber<WeekOne(y,weekStart))return Math.Max(1,y-1);
        if(day.DayNumber>=WeekOne(y+1,weekStart))return Math.Min(9999,y+1);
        return y;
    }
    private IReadOnlyList<DateOnly> PeriodCandidates(DateOnly start,long period,Selector s)
    {
        long low,high;
        switch(Frequency)
        {
            case PersonalFrequency.Daily:low=high=period;break;
            case PersonalFrequency.Weekly:low=period;high=period+6;break;
            case PersonalFrequency.Monthly:
                int y=(int)(period/12)+1,m=(int)(period%12)+1;
                low=new DateOnly(y,m,1).DayNumber;high=low+DateTime.DaysInMonth(y,m)-1;break;
            default:
                int year=(int)period+1;
                if(s.WeekNumbers.Length>0){low=WeekOne(year,s.WeekStart);high=WeekOne(year+1,s.WeekStart)-1;}
                else{low=new DateOnly(year,1,1).DayNumber;high=low+(DateTime.IsLeapYear(year)?365:364);}break;
        }
        var dates=new List<DateOnly>();
        for(long n=Math.Max(0,low);n<=Math.Min(high,DateOnly.MaxValue.DayNumber);n++)
        {
            var d=DateOnly.FromDayNumber((int)n);
            int length=DateTime.DaysInMonth(d.Year,d.Month);
            if(s.Months.Length>0&&!s.Months.Contains(d.Month))continue;
            if(s.YearDays.Length>0&&!s.YearDays.Any(x=>(x>0?x:(DateTime.IsLeapYear(d.Year)?367:366)+x)==d.DayOfYear))continue;
            if(s.WeekNumbers.Length>0)
            {
                int week=(int)((n-low)/7)+1,weeks=(int)((high-low+1)/7);
                if(!s.WeekNumbers.Any(x=>(x>0?x:weeks+1+x)==week))continue;
            }
            if(Frequency==PersonalFrequency.Yearly&&s.Months.Length==0&&s.MonthDays.Length==0&&s.Weekdays.Length==0&&s.YearDays.Length==0&&s.WeekNumbers.Length==0&&d.Month!=start.Month)continue;
            if(s.MonthDays.Length>0&&!s.MonthDays.Any(x=>(x>0?x:length+1+x)==d.Day))continue;
            if(s.Weekdays.Length>0)
            {
                int index=MondayIndex(d);
                int ordinalDay=Frequency==PersonalFrequency.Yearly&&s.Months.Length==0?d.DayOfYear:d.Day;
                int ordinalLength=Frequency==PersonalFrequency.Yearly&&s.Months.Length==0?(DateTime.IsLeapYear(d.Year)?366:365):length;
                if(!s.Weekdays.Any(x=>x.Day==index&&(x.Ordinal==0||x.Ordinal==(ordinalDay-1)/7+1||x.Ordinal==-((ordinalLength-ordinalDay)/7+1))))continue;
            }
            else if(Frequency==PersonalFrequency.Weekly&&MondayIndex(d)!=MondayIndex(start))continue;
            else if(Frequency is PersonalFrequency.Monthly or PersonalFrequency.Yearly&&s.MonthDays.Length==0&&s.YearDays.Length==0&&s.WeekNumbers.Length==0&&d.Day!=start.Day)continue;
            dates.Add(d);
        }
        if(s.Positions.Length==0)return dates;
        return s.Positions.Select(p=>p>0?p-1:dates.Count+p).Where(i=>i>=0&&i<dates.Count).Distinct().Order().Select(i=>dates[i]).ToArray();
    }
    private DateOnly? NextSelected(DateOnly start,DateOnly reference,HashSet<DateOnly> excluded)
    {
        if(!ParseSelectors(out var s))throw new InvalidDataException("Invalid selectors.");
        long origin=Period(start,s),target=Period(reference,s),limit=Frequency==PersonalFrequency.Yearly?9998:Period(DateOnly.MaxValue,s);
        long step=Interval*(Frequency==PersonalFrequency.Weekly?7L:1L);
        long first=Count.HasValue?0:Math.Max(0,(target-origin)/step);
        int valid=0;
        for(long n=first;origin+n*step<=limit;n++)
            foreach(var hit in PeriodCandidates(start,origin+n*step,s))
            {
                if(hit<start)continue;
                if(Until.HasValue&&hit>Until.Value)return null;
                if(Count.HasValue&&++valid>Count.Value)return null;
                if(hit>=reference&&!excluded.Contains(hit))return hit;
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
