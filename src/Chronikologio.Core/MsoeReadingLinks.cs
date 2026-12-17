namespace Chronikologio.Core;

/// <summary>Publisher-hosted reading links only. No fetching, storage, text import or verification of local calendar records.</summary>
public static class MsoeReadingLinks
{
    // Exact indexed public monthly URLs identified on 14 December 2026.
    // Do not infer the URLs of the individual days: their suffixes are not uniform.
    private static readonly string[] Months =
    {
        "https://www.msoe.gr/min-ianouarios",
        "https://msoe.gr/min-fevrouarios",
        "https://msoe.gr/min-martios",
        "https://www.msoe.gr/min-aprilios",
        "https://www.msoe.gr/min-maios",
        "https://www.msoe.gr/min-iounios",
        "https://www.msoe.gr/min-ioulios",
        "https://www.msoe.gr/min-augoustos",
        "https://www.msoe.gr/min-septemvrios",
        "https://www.msoe.gr/min-oktovrios",
        "https://www.msoe.gr/min-noemvrios",
        "https://www.msoe.gr/min-dekemvrios"
    };

    private static readonly IReadOnlyDictionary<(int Month,int Day),string> Days =
        new Dictionary<(int Month,int Day),string>
        {
            [(1,1)]="https://www.msoe.gr/min-ianouarios/ianouariou-1h",
            [(1,21)]="https://msoe.gr/min-ianouarios/ianouariou-21h",
            [(1,24)]="https://www.msoe.gr/min-ianouarios/ianouariou-24h",
            [(2,12)]="https://msoe.gr/min-fevrouarios/fevrouariou-12h",
            [(2,22)]="https://msoe.gr/min-fevrouarios/fevrouariou-22a",
            [(7,24)]="https://msoe.gr/min-ioulios/iouliou-24h"
        };

    public static IReadOnlyList<SourceRef> ForDate(DateOnly date)
    {
        var links=new List<SourceRef>(4);
        if(Days.TryGetValue((date.Month,date.Day),out var daily))
            links.Add(new SourceRef("external-reading","Μέγας Συναξαριστής — ημέρα / day",daily));
        links.Add(new SourceRef("external-reading","Μέγας Συναξαριστής — μήνας / month",Months[date.Month-1]));
        links.Add(new SourceRef("external-reading","Πανάγιον — αλφαβητικό ευρετήριο / alphabetical index","https://msoe.gr/panagion"));
        links.Add(new SourceRef("external-reading","Πρόλογος — εκδότης και δικαιώματα / publisher and rights","https://www.msoe.gr/prologos"));
        return links.AsReadOnly();
    }
}
