using Chronikologio.Core;

namespace Chronikologio.Wpf;

// One lazy, read-only annual projection per search workspace. Holds only dates and references
// to the existing calendar records, not another database or a persistent cache.
internal sealed class AnnualSearchProjection
{
    internal sealed record Day(DateOnly Date,IReadOnlyList<Commemoration> Feasts,IReadOnlyList<NameDay> Names);
    private readonly DayStore _store;
    private readonly int _year;
    private Day[]? _days;
    internal AnnualSearchProjection(DayStore store,int year){_store=store;_year=year;}
    internal IReadOnlyList<Day> Days=>_days??=Build();
    private Day[] Build()
    {
        var days=new Day[DateTime.IsLeapYear(_year)?366:365];
        var first=new DateOnly(_year,1,1);
        for(int i=0;i<days.Length;i++)
        {
            var date=first.AddDays(i);var day=_store.GetDay(date);
            days[i]=new Day(date,day.Commemorations.ToArray(),day.Names.ToArray());
        }
        return days;
    }
}
