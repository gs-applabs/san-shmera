using System.Globalization;

namespace Chronikologio.Core;

// RFC 5545 single all-day DTSTART cadence, without BYxxx or exception sets.
// Invalid dates are skipped, not clamped. COUNT counts actual occurrences.
public enum PersonalFrequency { Daily, Weekly, Monthly, Yearly }
public sealed record PersonalRecurrence(PersonalFrequency Frequency,int Interval=1,int? Count=null,DateOnly? Until=null)
{
    public const int MaxCount=1000,MaxInterval=366;
    public bool IsValid(DateOnly start)=>Enum.IsDefined(Frequency)&&Interval is >=1 and <=MaxInterval&&
        (!Count.HasValue||Count.Value is >=1 and <=MaxCount)&&
        (!Until.HasValue||Until.Value>=start)&&!(Count.HasValue&&Until.HasValue);
    public string RuleText=>"FREQ="+Frequency.ToString().ToUpperInvariant()+
        (Interval==1?"":";INTERVAL="+Interval.ToString(CultureInfo.InvariantCulture))+
        (Count.HasValue?";COUNT="+Count.Value.ToString(CultureInfo.InvariantCulture):"")+
        (Until.HasValue?";UNTIL="+Until.Value.ToString("yyyyMMdd",CultureInfo.InvariantCulture):"");

    public static bool TryParse(string text,DateOnly start,out PersonalRecurrence? rule)
    {
        rule=null;if(text.Length>200)return false;
        var fields=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var part in text.ToUpperInvariant().Split(';'))
        {
            var pair=part.Split('=',2);
            if(pair.Length!=2||!fields.TryAdd(pair[0],pair[1])||
                pair[0] is not ("FREQ" or "INTERVAL" or "COUNT" or "UNTIL"))return false;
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
        var result=new PersonalRecurrence(frequency,interval,count,until);
        if(!result.IsValid(start))return false;
        rule=result;return true;
    }

    public DateOnly? Next(DateOnly start,DateOnly reference)
    {
        if(!IsValid(start))throw new InvalidDataException("Invalid recurrence.");
        if(reference<start)reference=start;
        if(Until.HasValue&&reference>Until.Value)return null;
        if(Frequency is PersonalFrequency.Daily or PersonalFrequency.Weekly)
        {
            long step=Interval*(Frequency==PersonalFrequency.Weekly?7L:1L);
            long n=(reference.DayNumber-start.DayNumber+step-1)/step;
            if(Count.HasValue&&n>=Count.Value)return null;
            long day=start.DayNumber+n*step;
            if(day>DateOnly.MaxValue.DayNumber)return null;
            var hit=DateOnly.FromDayNumber((int)day);
            return Until.HasValue&&hit>Until.Value?null:hit;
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
            if(hit>=reference)return hit;
        }
        return null;
    }
}
