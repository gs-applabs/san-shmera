namespace Chronikologio.Core;

/// <summary>Read-only projection of the existing DayStore. No secondary historical database.</summary>
public sealed class HistoryCatalog
{
    public sealed record Entry(string Key,string Kind,int Month,int Day,int? Year,string Title,string Summary,
        string Region,Verification? Status,IReadOnlyList<SourceRef> Sources,string? Details)
    {
        public string TimelineDateLabel => (Year?.ToString(System.Globalization.CultureInfo.InvariantCulture)??"—")+$" · {Day:D2}/{Month:D2}";
        public string ChronologyLabel => TimelineDateLabel+" · "+Title;
    }
    private sealed record Indexed(Entry Value,string SearchText);
    private readonly Indexed[] _entries;
    private readonly Dictionary<string,string> _eventIdAliases;
    private readonly Dictionary<string,Entry> _byId;
    public HistoryCatalog(DayStore store,string language)
    {
        _eventIdAliases=new Dictionary<string,string>(store.EventIdAliases,StringComparer.Ordinal);
        var list=new List<Entry>();
        // A leap-year template includes every month/day, not invented historical dates.
        for (var date=new DateOnly(2000,1,1);date.Year==2000;date=date.AddDays(1))
        {
            var day=store.GetDayIn(date.Month,date.Day,language);
            foreach (var e in day.Events)
                list.Add(new(e.Id??EntryIds.Make("event",date.Month,date.Day,e.Year,e.Title),"event",date.Month,date.Day,e.Year,e.Title,e.Summary,e.Region,e.Status,e.Sources,e.Details));
            void People(IEnumerable<Person> people,string kind)
            {
                foreach (var p in people)
                    list.Add(new(p.Id??EntryIds.Make(kind,date.Month,date.Day,p.Year,p.Name),kind,date.Month,date.Day,p.Year,p.Name,p.Description,p.Region,null,Array.Empty<SourceRef>(),p.Details));
            }
            People(day.People,"birth");
            People(day.DeathList,"death");
        }
        _entries=list.GroupBy(x=>x.Key,StringComparer.Ordinal).Select(g=>g.First())
            .OrderBy(x=>x.Year??int.MaxValue).ThenBy(x=>x.Month).ThenBy(x=>x.Day).ThenBy(x=>x.Title,StringComparer.OrdinalIgnoreCase)
            .Select(x=>new Indexed(x,TextNorm.Fold(x.Title+" "+x.Summary+" "+x.Region+
                (x.Kind=="event"?" "+string.Join(" ",store.EventTitleAliases(x.Key)):"")))).ToArray();
        _byId=_entries.ToDictionary(x=>x.Value.Key,x=>x.Value,StringComparer.Ordinal);
    }
    public IReadOnlyList<string> Regions => _entries.Select(x=>x.Value.Region).Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.CurrentCultureIgnoreCase).ToArray();
    private string ResolveAlias(string id)
    {
        string current=id;
        // Exact existing IDs win; bounded traversal also protects corrupt cycles.
        if(_byId.ContainsKey(id))return id;
        for(int i=0;i<_eventIdAliases.Count;i++)
        {
            if(!_eventIdAliases.TryGetValue(current,out var next)||next==current)return current;
            current=next;
        }
        return current;
    }
    public Entry? FindById(string id)
    {
        string resolved=ResolveAlias(id);
        return _byId.TryGetValue(resolved,out var entry)?entry:null;
    }
    public sealed record Page(int Total,IReadOnlyList<Entry> Entries);

    // Search lenses are transparent bilingual keywords, NOT editorial classifications.
    // Use the existing title/summary/region index; never persist inferred metadata.
    public sealed record Theme(string Id,string Greek,string English,IReadOnlyList<string> Terms);
    private static Theme Lens(string id,string el,string en,params string[] terms)=>new(id,el,en,Array.AsReadOnly(terms));
    public static IReadOnlyList<Theme> Themes{get;}=Array.AsReadOnly(new[]
    {
        Lens("science","Επιστήμη και τεχνολογία","Science and technology","επιστήμη","επιστημον","αστρονομ","φυσικ","χημεία","τεχνολογ","εφεύρε","science","scientific","astronomy","physics","chemistry","technology","invention"),
        Lens("arts","Τέχνες και λογοτεχνία","Arts and literature","λογοτεχν","ποιητ","ζωγραφ","μουσικ","θέατρο","κινηματογρ","literature","poet","painting","music","theatre","theater","cinema"),
        Lens("politics","Πολιτική και θεσμοί","Politics and institutions","κυβέρνη","εκλογ","βουλή","σύνταγμα","δημοκρατ","government","election","parliament","constitution","democracy"),
        Lens("economy","Οικονομία και εμπόριο","Economy and trade","οικονομ","εμπόρι","τράπεζ","νομισμ","βιομηχαν","economy","economic","trade","bank","currency","industry"),
        Lens("education","Εκπαίδευση","Education","εκπαίδευ","πανεπιστήμ","σχολεί","παιδεία","education","university","school"),
        Lens("exploration","Εξερευνήσεις και μεταφορές","Exploration and transport","εξερευν","ναυσιπλο","σιδηροδρ","αεροπορ","διαστημ","exploration","navigation","railway","aviation","spaceflight")
    });
    private static string[] FoldedTerms(Theme theme)=>theme.Terms.Select(TextNorm.Fold).Where(t=>t.Length>0).Distinct(StringComparer.Ordinal).ToArray();
    public static IReadOnlyList<string> ThemeMatches(Entry entry,string themeId)
    {
        var theme=Themes.SingleOrDefault(x=>x.Id==themeId)??throw new ArgumentException("Unknown theme.",nameof(themeId));
        var text=TextNorm.Fold(entry.Title+" "+entry.Summary+" "+entry.Region);
        return theme.Terms.Where(t=>text.Contains(TextNorm.Fold(t),StringComparison.Ordinal)).ToArray();
    }
    public const string SourceQueryPrefix="source:";
    public static bool IsSourceQuery(string? query)=>
        (query??"").Trim().StartsWith(SourceQueryPrefix,StringComparison.OrdinalIgnoreCase);
    public static Uri? SourceQueryUri(string? query)=>IsSourceQuery(query)
        ?HistoryLink.SourceUri(query!.Trim()[SourceQueryPrefix.Length..].Trim()):null;

    private IEnumerable<Entry> Matching(string? text,string kind,int? fromYear,int? toYear,bool verifiedOnly,string? region,string? themeId)
    {
        if (fromYear.HasValue && toYear.HasValue && fromYear>toYear) throw new ArgumentException("Reversed year range.");
        if (kind is not ("all" or "event" or "birth" or "death")) throw new ArgumentException("Unknown kind.");
        bool bySource=IsSourceQuery(text);
        var source=SourceQueryUri(text);
        if(bySource&&source is null)yield break;
        var query=TextNorm.Fold((text??"").Trim());
        string exactId=HistoryLink.IsValidId((text??"").Trim())?ResolveAlias((text??"").Trim()):(text??"").Trim();
        var terms=string.IsNullOrEmpty(themeId)?Array.Empty<string>():FoldedTerms(Themes.SingleOrDefault(x=>x.Id==themeId)??throw new ArgumentException("Unknown theme.",nameof(themeId)));
        foreach(var x in _entries)
        {
            var e=x.Value;
            if (kind!="all" && e.Kind!=kind || verifiedOnly && e.Status!=Verification.Verified ||
                !string.IsNullOrEmpty(region) && !string.Equals(region,e.Region,StringComparison.Ordinal) ||
                fromYear.HasValue && (!e.Year.HasValue || e.Year.Value<fromYear.Value) ||
                toYear.HasValue && (!e.Year.HasValue || e.Year.Value>toYear.Value) ||
                terms.Length>0&&!terms.Any(t=>x.SearchText.Contains(t,StringComparison.Ordinal)) ||
                (bySource?!e.Sources.Any(s=>HistoryLink.SourceUri(s.Url)?.AbsoluteUri==source!.AbsoluteUri):
                    query.Length>0&&!x.SearchText.Contains(query,StringComparison.Ordinal)&&!string.Equals(e.Key,exactId,StringComparison.Ordinal))) continue;
            yield return e;
        }
    }

    public Page Search(string? text,string kind,int? fromYear,int? toYear,bool verifiedOnly,int offset=0,int limit=100,string? region=null,string? themeId=null)
    {
        if (offset<0 || limit<1 || limit>500) throw new ArgumentOutOfRangeException(nameof(limit));
        var result=new List<Entry>(limit);
        int total=0;
        foreach(var e in Matching(text,kind,fromYear,toYear,verifiedOnly,region,themeId))
        {
            if(total>=offset&&result.Count<limit)result.Add(e);
            total++;
        }
        return new(total,result.AsReadOnly());
    }

    public sealed record JourneyStop(Entry Record,IReadOnlyList<string> MatchedTerms)
    {
        public string Label=>Record.ChronologyLabel;
    }
    public sealed record Journey(string ThemeId,int Eligible,IReadOnlyList<JourneyStop> Stops);
    /// <summary>Distance between recorded year labels, not exact elapsed time.
    /// The historical BCE/CE numbering has no year zero.</summary>
    public static long JourneyYearGap(int earlier,int later)
    {
        if(earlier==0||later==0||later<earlier)throw new ArgumentOutOfRangeException(nameof(later));
        return (long)later-earlier-(earlier<0&&later>0?1:0);
    }

    /// <summary>A deterministic reading route through verified, dated events with an admissible source.
    /// The route is a keyword-based selection, not an editorial chronology or an inferred causal relationship.</summary>
    public Journey BuildJourney(string themeId,string? query=null,int? fromYear=null,int? toYear=null,string? region=null,int limit=12)
    {
        if(limit is <2 or >30)throw new ArgumentOutOfRangeException(nameof(limit));
        if(!Themes.Any(t=>t.Id==themeId))throw new ArgumentException("Unknown theme.",nameof(themeId));
        var eligible=Matching(query,"event",fromYear,toYear,true,region,themeId)
            .Where(e=>e.Year is not null and not 0&&e.Sources.Any(s=>HistoryLink.SourceUri(s.Url) is not null))
            .Select(e=>new JourneyStop(e,ThemeMatches(e,themeId))).Where(x=>x.MatchedTerms.Count>0).ToArray();
        // Cover the ordered eligible records, keeping endpoints and avoiding duplicate positions.
        var stops=eligible.Length<=limit?eligible:Enumerable.Range(0,limit)
            .Select(i=>eligible[(int)((long)i*(eligible.Length-1)/(limit-1))]).ToArray();
        return new(themeId,eligible.Length,Array.AsReadOnly(stops));
    }

    public sealed record YearCount(int Year,int Events,int Births,int Deaths,int Verified,int WithSources)
    {
        public int Total=>Events+Births+Deaths;
    }
    public sealed record ChronologyProfile(IReadOnlyList<YearCount> Years,int Unknown,int Total);

    /// <summary>Counts the same complete matching records as Search, including explicit unknown dates.
    /// No interpolated years, guessed dates or geographic inference.</summary>
    public ChronologyProfile Chronology(string? text,string kind,int? fromYear,int? toYear,bool verifiedOnly,string? region=null,string? themeId=null)
    {
        var years=new SortedDictionary<int,int[]>();int unknown=0,total=0;
        foreach(var e in Matching(text,kind,fromYear,toYear,verifiedOnly,region,themeId))
        {
            total++;
            if(e.Year is not int year||year==0){unknown++;continue;}
            if(!years.TryGetValue(year,out var counts))years[year]=counts=new int[5];
            counts[e.Kind=="event"?0:e.Kind=="birth"?1:2]++;
            if(e.Status==Verification.Verified)counts[3]++;
            if(e.Sources.Any(s=>HistoryLink.SourceUri(s.Url) is not null))counts[4]++;
        }
        return new(Array.AsReadOnly(years.Select(p=>new YearCount(p.Key,p.Value[0],p.Value[1],p.Value[2],p.Value[3],p.Value[4])).ToArray()),unknown,total);
    }
    /// <summary>Candidate references by exact folded recorded name only. Never resolves identity.</summary>
    public Page SameRecordedName(string key,int offset=0,int limit=100)
    {
        if(offset<0||limit<1||limit>500)throw new ArgumentOutOfRangeException(nameof(limit));
        var selected=FindById(key);
        if(selected is null||selected.Kind is not ("birth" or "death"))return new(0,Array.Empty<Entry>());
        var name=TextNorm.Fold(selected.Title);
        if(string.IsNullOrWhiteSpace(name))return new(0,Array.Empty<Entry>());
        var rows=new List<Entry>(limit);int total=0;
        foreach(var x in _entries)
        {
            var e=x.Value;
            if(e.Key==key||e.Kind is not ("birth" or "death")||TextNorm.Fold(e.Title)!=name)continue;
            if(total++>=offset&&rows.Count<limit)rows.Add(e);
        }
        return new(total,rows.AsReadOnly());
    }
    // Shared exact source URI is a navigation aid, not proof of a historical relationship.
    private static HashSet<string> SourceKeys(Entry entry)=>entry.Sources.Select(s=>HistoryLink.SourceUri(s.Url))
        .OfType<Uri>().Select(uri=>uri.AbsoluteUri).ToHashSet(StringComparer.Ordinal);
    public static IReadOnlyList<string> SharedSourceUrls(Entry first,Entry second)
    {
        var keys=SourceKeys(first);keys.IntersectWith(SourceKeys(second));
        return keys.OrderBy(x=>x,StringComparer.Ordinal).ToArray();
    }
    public Page SameSource(string key,int offset=0,int limit=100)
    {
        if(offset<0||limit<1||limit>500)throw new ArgumentOutOfRangeException(nameof(limit));
        var selected=FindById(key);
        if(selected is null)return new(0,Array.Empty<Entry>());
        var keys=SourceKeys(selected);
        if(keys.Count==0)return new(0,Array.Empty<Entry>());
        var rows=new List<Entry>(limit);int total=0;
        foreach(var x in _entries)
        {
            // An old link may resolve through an event alias. Exclude the
            // canonical selected record, not just the original link string.
            if(x.Value.Key==selected.Key||!x.Value.Sources.Any(s=>HistoryLink.SourceUri(s.Url) is Uri uri&&keys.Contains(uri.AbsoluteUri)))continue;
            if(total++>=offset&&rows.Count<limit)rows.Add(x.Value);
        }
        return new(total,rows.AsReadOnly());
    }
    public sealed record CitationNode(string Url,IReadOnlyList<Entry> Records)
    {
        public string Label=>$"{Records.Count} · {Url}";
    }
    public sealed record CitationGraph(Entry? Root,int Total,IReadOnlyList<Entry> PageRecords,IReadOnlyList<CitationNode> Sources);
    /// <summary>Bounded citation adjacency, not historical causation or identity.</summary>
    public CitationGraph BuildCitationGraph(string key,int offset=0,int limit=100)
    {
        var root=FindById(key);
        var page=SameSource(key,offset,limit);
        if(root is null)return new(null,0,Array.Empty<Entry>(),Array.Empty<CitationNode>());
        var groups=new SortedDictionary<string,List<Entry>>(StringComparer.Ordinal);
        foreach(var record in page.Entries)
            foreach(var url in SharedSourceUrls(root,record))
            {
                if(!groups.TryGetValue(url,out var records))groups[url]=records=new();
                records.Add(record);
            }
        return new(root,page.Total,page.Entries,groups.Select(g=>new CitationNode(g.Key,g.Value.AsReadOnly())).ToArray());
    }
    public sealed record QuizQuestion(Entry Evidence,IReadOnlyList<int> Choices,int AnswerYear);

    /// <summary>Questions use only uniquely titled, explicitly verified, dated events with an HTTPS source.
    /// Distractors are years from other eligible records, not invented claims.
    /// Verification status is inherited from the library, not independent legal clearance.</summary>
    public IReadOnlyList<QuizQuestion> CreateYearQuiz(int count,Random random,string? region=null,int? fromYear=null,int? toYear=null)
    {
        if(count<1||count>20) throw new ArgumentOutOfRangeException(nameof(count));
        if(fromYear.HasValue&&toYear.HasValue&&fromYear>toYear) throw new ArgumentException("Reversed year range.");
        var candidates=_entries.Select(x=>x.Value).Where(e=>e.Kind=="event"&&!string.IsNullOrWhiteSpace(e.Title))
            .GroupBy(e=>TextNorm.Fold(e.Title),StringComparer.Ordinal)
            .Where(g=>g.Select(e=>e.Year).Distinct().Count()==1)
            .Select(g=>g.FirstOrDefault(e=>e.Status==Verification.Verified&&e.Year is int y&&y!=0&&
                e.Sources.Any(s=>Uri.TryCreate(s.Url,UriKind.Absolute,out var uri)&&uri.Scheme=="https"&&string.IsNullOrEmpty(uri.UserInfo))))
            .OfType<Entry>().ToArray();
        var pool=candidates.Select(e=>e.Year!.Value).Distinct().ToArray();
        if(pool.Length<4)return Array.Empty<QuizQuestion>();
        var eligible=candidates.Where(e=>(string.IsNullOrEmpty(region)||e.Region==region)&&
            (!fromYear.HasValue||e.Year!.Value>=fromYear.Value)&&(!toYear.HasValue||e.Year!.Value<=toYear.Value)).ToArray();
        random.Shuffle(eligible);
        var result=new List<QuizQuestion>();
        foreach(var e in eligible.Take(count))
        {
            var year=e.Year!.Value;
            var options=pool.Where(x=>x!=year).ToArray();
            random.Shuffle(options);
            var choices=options.Take(3).Append(year).ToArray();
            random.Shuffle(choices);
            result.Add(new(e,Array.AsReadOnly(choices),year));
        }
        return result.AsReadOnly();
    }

}
