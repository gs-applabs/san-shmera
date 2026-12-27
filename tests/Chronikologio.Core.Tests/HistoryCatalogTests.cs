using Chronikologio.Core;
using Xunit;

namespace Chronikologio.Core.Tests;

public sealed class HistoryCatalogTests
{
    private static string FindData()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !Directory.Exists(Path.Combine(dir,"data"))) dir = Path.GetDirectoryName(dir);
        return Path.Combine(dir ?? throw new DirectoryNotFoundException("data folder not found"),"data");
    }

    [Fact]
    public void ExistingLibraryIsProjectedWithoutInventingDatesOrDuplicates()
    {
        var store=DayStore.Load(FindData());
        Assert.Empty(store.Errors);
        var catalog=new HistoryCatalog(store,"el");
        var first=catalog.Search("","all",null,null,false);
        Assert.True(first.Total>100);
        Assert.Equal(100,first.Entries.Count);
        var second=catalog.Search("","all",null,null,false,100);
        Assert.Equal(first.Total,second.Total);
        Assert.Empty(first.Entries.Select(x=>x.Key).Intersect(second.Entries.Select(x=>x.Key)));
        var region=catalog.Regions.First();
        var regional=catalog.Search("","all",null,null,false,0,100,region);
        Assert.True(regional.Total>0);
        Assert.All(regional.Entries,x=>Assert.Equal(region,x.Region));
        Assert.Equal(first.Entries[0],catalog.FindById(first.Entries[0].Key));
        foreach(var entry in first.Entries.Concat(second.Entries))
        {
            Assert.True(HistoryLink.TryParse(HistoryLink.Create(entry.Key),out var id));
            Assert.Equal(entry,catalog.FindById(id));
        }
        Assert.Null(catalog.FindById("absent"));
        var births=catalog.Search("","birth",null,null,false,0,500);
        Assert.True(births.Total>0);
        Assert.All(births.Entries,x=>{Assert.Equal("birth",x.Kind);Assert.Null(x.Status);});
        var verified=catalog.Search("","all",null,null,true,0,500);
        Assert.All(verified.Entries,x=>Assert.Equal(Verification.Verified,x.Status));
        var dated=catalog.Search("","event",1900,1999,false,0,500);
        Assert.All(dated.Entries,x=>Assert.InRange(x.Year!.Value,1900,1999));
        Assert.Throws<ArgumentException>(()=>catalog.Search("","all",2000,1900,false));
    }
    [Theory]
    [InlineData(-2,-1,1L)]
    [InlineData(-1,1,1L)]
    [InlineData(-2,2,3L)]
    [InlineData(1900,1900,0L)]
    [InlineData(1900,2026,126L)]
    public void JourneyGapRespectsHistoricalYearNumbering(int earlier,int later,long expected)
        =>Assert.Equal(expected,HistoryCatalog.JourneyYearGap(earlier,later));

    [Fact]
    public void JourneyGapRejectsZeroAndReverseOrder()
    {
        Assert.Throws<ArgumentOutOfRangeException>(()=>HistoryCatalog.JourneyYearGap(0,1));
        Assert.Throws<ArgumentOutOfRangeException>(()=>HistoryCatalog.JourneyYearGap(2,1));
    }

    [Fact]
    public void ThematicJourneyUsesOnlyActualVerifiedDatedSourcedEvents()
    {
        var catalog=new HistoryCatalog(DayStore.Load(FindData()),"el");
        foreach(var theme in HistoryCatalog.Themes)
        {
            var route=catalog.BuildJourney(theme.Id,limit:8);
            Assert.InRange(route.Stops.Count,0,8);
            Assert.True(route.Eligible>=route.Stops.Count);
            Assert.Equal(route.Stops.Count,route.Stops.Select(s=>s.Record.Key).Distinct().Count());
            Assert.Equal(route.Stops.Select(s=>s.Record.Year).OrderBy(y=>y),route.Stops.Select(s=>s.Record.Year));
            foreach(var stop in route.Stops)
            {
                Assert.Equal("event",stop.Record.Kind);Assert.Equal(Verification.Verified,stop.Record.Status);
                Assert.NotNull(stop.Record.Year);Assert.NotEqual(0,stop.Record.Year);
                Assert.NotEmpty(stop.MatchedTerms);Assert.Contains(stop.Record.Sources,s=>HistoryLink.SourceUri(s.Url)!=null);
                Assert.Equal(stop.Record,catalog.FindById(stop.Record.Key));
            }
            Assert.Equal(route.Stops.Select(s=>s.Record.Key),catalog.BuildJourney(theme.Id,limit:8).Stops.Select(s=>s.Record.Key));
        }
        Assert.Empty(catalog.BuildJourney("science",region:"nonexistent-region").Stops);
    }

    [Fact]
    public void ChronologyCountsAllMatchingRecordsWithoutInventingDates()
    {
        var catalog=new HistoryCatalog(DayStore.Load(FindData()),"el");
        foreach(var verified in new[]{false,true})
        {
            var profile=catalog.Chronology("","all",null,null,verified);
            var expected=catalog.Search("","all",null,null,verified);
            Assert.Equal(expected.Total,profile.Total);
            Assert.Equal(profile.Total,profile.Years.Sum(y=>y.Total)+profile.Unknown);
            Assert.All(profile.Years,y=>{Assert.NotEqual(0,y.Year);Assert.InRange(y.WithSources,0,y.Total);Assert.InRange(y.Verified,0,y.Total);});
            Assert.Equal(profile.Years.Select(y=>y.Year).OrderBy(y=>y),profile.Years.Select(y=>y.Year));
            if(profile.Years.Count>0)
            {
                var y=profile.Years[profile.Years.Count/2];
                Assert.Equal(y.Total,catalog.Search("","all",y.Year,y.Year,verified).Total);
                Assert.Equal(y.Events,catalog.Search("","event",y.Year,y.Year,verified).Total);
            }
        }
        Assert.Empty(catalog.Chronology("","all",null,null,false,"nonexistent-region").Years);
    }

    [Fact]
    public void ThemeLensesUseOnlyRecordedTextAndCombineWithExistingFilters()
    {
        var root=Path.Combine(Path.GetTempPath(),"chron-theme-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            HistoricalEvent Event(int year,string title,string summary,Verification status=Verification.Verified)
                =>new(year,title,summary,null,"Fixture",status,Array.Empty<SourceRef>());
            var events=new[]{Event(1901,"Synthetic Alpha","Astronomy"),Event(1902,"Synthetic Beta","Μουσική"),
                Event(1903,"Synthetic Gamma","Επιστημονικό τεκμήριο",Verification.Unverified),Event(1904,"Synthetic Delta","No lens")};
            File.WriteAllText(Path.Combine(root,"01.json"),System.Text.Json.JsonSerializer.Serialize(new MonthFile("history","gregorian",1,new[]{new DayRecord(1,Events:events)}),DayStore.Json));
            var store=DayStore.Load(root);Assert.Empty(store.Errors);
            var catalog=new HistoryCatalog(store,"el");
            var first=catalog.Search("","event",1900,1999,false,0,1,"Fixture","science");
            Assert.Equal(2,first.Total);
            Assert.Equal(1901,Assert.Single(first.Entries).Year);
            Assert.Contains("astronomy",HistoryCatalog.ThemeMatches(first.Entries[0],"science"));
            var second=catalog.Search("","event",1900,1999,false,1,1,"Fixture","science");
            Assert.Equal(1903,Assert.Single(second.Entries).Year);
            Assert.Single(catalog.Search("","event",null,null,true,themeId:"science").Entries);
            Assert.Empty(catalog.Search("Beta","event",null,null,false,themeId:"science").Entries);
            Assert.Single(catalog.Search("","event",null,null,false,themeId:"arts").Entries);
            Assert.Throws<ArgumentException>(()=>catalog.Search("","all",null,null,false,themeId:"invalid"));
            Assert.Throws<ArgumentException>(()=>HistoryCatalog.ThemeMatches(first.Entries[0],"invalid"));
        }
        finally{Directory.Delete(root,true);}
    }
    [Fact]
    public void SharedSourcesAreExactSafeUrisAndExcludeSelectedRecord()
    {
        var root=Path.Combine(Path.GetTempPath(),"chron-source-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            HistoricalEvent Event(int year,string title,params string[] urls)=>new(year,title,"Synthetic",null,"Fixture",Verification.Reviewed,urls.Select(url=>new SourceRef("test","Synthetic",url)).ToArray());
            const string shared="https://example.invalid/archive/1";
            var events=new[]{Event(1901,"Synthetic Alpha",shared),Event(1902,"Synthetic Beta",shared,shared),
                Event(1903,"Synthetic Gamma",shared+"/other"),Event(1904,"Synthetic Delta","http://example.invalid/archive/1"),
                Event(1905,"Synthetic Epsilon",shared)};
            File.WriteAllText(Path.Combine(root,"01.json"),System.Text.Json.JsonSerializer.Serialize(new MonthFile("history","gregorian",1,new[]{new DayRecord(1,Events:events)}),DayStore.Json));
            var store=DayStore.Load(root);Assert.Empty(store.Errors);
            var catalog=new HistoryCatalog(store,"el");
            var selected=Assert.Single(catalog.Search("Alpha","event",null,null,false).Entries);
            var first=catalog.SameSource(selected.Key,0,1);
            Assert.Equal(2,first.Total);
            var graph=catalog.BuildCitationGraph(selected.Key,0,1);
            Assert.Equal(selected.Key,graph.Root!.Key);
            Assert.Equal(2,graph.Total);
            var node=Assert.Single(graph.Sources);
            Assert.Equal(shared,node.Url);
            Assert.Equal(1902,Assert.Single(node.Records).Year);
            Assert.Equal(1905,Assert.Single(Assert.Single(catalog.BuildCitationGraph(selected.Key,1,1).Sources).Records).Year);
            Assert.Empty(catalog.BuildCitationGraph("missing").Sources);
            Assert.Equal(1902,Assert.Single(first.Entries).Year);
            Assert.Equal(shared,Assert.Single(HistoryCatalog.SharedSourceUrls(selected,first.Entries[0])));
            Assert.Equal(1905,Assert.Single(catalog.SameSource(selected.Key,1,1).Entries).Year);
            Assert.Empty(catalog.SameSource(selected.Key,2,1).Entries);
            Assert.Empty(catalog.SameSource("missing").Entries);
            var cited=catalog.Search("source:"+shared,"all",null,null,false);
            Assert.Equal(3,cited.Total);
            Assert.Equal(new[]{1901,1902,1905},cited.Entries.Select(e=>e.Year!.Value));
            Assert.Single(catalog.Search("source:"+shared+"/other","event",null,null,false).Entries);
            Assert.Empty(catalog.Search("source:https://example.invalid/archive","all",null,null,false).Entries);
            Assert.Empty(catalog.Search("source:http://example.invalid/archive/1","all",null,null,false).Entries);
            Assert.Empty(catalog.Search("source:file:///private","all",null,null,false).Entries);
            Assert.Equal(2,catalog.Search("source:"+shared,"all",1902,null,false).Total);
            var unsafeEntry=Assert.Single(catalog.Search("Delta","event",null,null,false).Entries);
            Assert.Empty(catalog.SameSource(unsafeEntry.Key).Entries);
        }
        finally{Directory.Delete(root,true);}
    }
    [Fact]
    public void ReviewedAliasLinksExcludeCanonicalRecordFromSharedSources()
    {
        var root=Path.Combine(Path.GetTempPath(),"chron-alias-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            const string shared="https://example.invalid/archive/1";
            HistoricalEvent Event(string title, string summary, int year=1989)
                =>new(year,title,summary,null,"ΗΠΑ",Verification.Reviewed,new[]{new SourceRef("test","Synthetic",shared)});
            const string first="Ξεκινά η σειρά «Οι Σίμπσονς»", second="Πρεμιέρα των Σίμψονς";
            var events=new[]{Event(first,"Short"),Event(second,"Longer synthetic summary"),Event("Distinct synthetic record","Separate",1990)};
            File.WriteAllText(Path.Combine(root,"12.json"),System.Text.Json.JsonSerializer.Serialize(new MonthFile("history","gregorian",12,new[]{new DayRecord(17,Events:events)}),DayStore.Json));
            var store=DayStore.Load(root);Assert.Empty(store.Errors);
            var catalog=new HistoryCatalog(store,"el");
            var old=EntryIds.Make("event",12,17,1989,first);
            var canonical=EntryIds.Make("event",12,17,1989,second);
            Assert.Equal(canonical,catalog.FindById(old)?.Key);
            var row=Assert.Single(catalog.SameSource(old).Entries);
            Assert.Equal(1990,row.Year);
            Assert.Equal(catalog.SameSource(canonical).Entries,catalog.SameSource(old).Entries);
        }
        finally{Directory.Delete(root,true);}
    }

    [Fact]
    public void DifferentNumberedEventsDoNotCollapseByFuzzyTitle()
    {
        var root=Path.Combine(Path.GetTempPath(),"chron-numbered-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            HistoricalEvent Event(string title)=>new(1901,title,"Synthetic archive records describe separate demonstration flights",null,"Fixture",Verification.Reviewed,Array.Empty<SourceRef>());
            var events=new[]{Event("Experimental aviation demonstration flight 1"),Event("Experimental aviation demonstration flight 2")};
            File.WriteAllText(Path.Combine(root,"01.json"),System.Text.Json.JsonSerializer.Serialize(new MonthFile("history","gregorian",1,new[]{new DayRecord(1,Events:events)}),DayStore.Json));
            var store=DayStore.Load(root);Assert.Empty(store.Errors);
            Assert.Equal(2,new HistoryCatalog(store,"el").Search("","event",1901,1901,false).Total);
        }
        finally{Directory.Delete(root,true);}
    }

    [Fact]
    public void NameReferencesAreCandidatesOnlyAndExcludeEventsAndSelectedRecord()
    {
        var catalog=new HistoryCatalog(DayStore.Load(FindData()),"el");
        var person=catalog.Search("","birth",null,null,false).Entries.First();
        var name=TextNorm.Fold(person.Title);
        var expected=new List<HistoryCatalog.Entry>();
        for(int offset=0;;offset+=500)
        {
            var page=catalog.Search("","all",null,null,false,offset,500);
            expected.AddRange(page.Entries.Where(e=>e.Key!=person.Key&&(e.Kind is "birth" or "death")&&TextNorm.Fold(e.Title)==name));
            if(offset+500>=page.Total)break;
        }
        var actual=catalog.SameRecordedName(person.Key,0,1);
        Assert.Equal(expected.Count,actual.Total);
        Assert.Equal(expected.Take(1),actual.Entries);
        Assert.Equal(expected.Skip(1).Take(1),catalog.SameRecordedName(person.Key,1,1).Entries);
        Assert.Empty(catalog.SameRecordedName("missing").Entries);
        var evt=catalog.Search("","event",null,null,false).Entries.First();
        Assert.Empty(catalog.SameRecordedName(evt.Key).Entries);
    }
    [Fact]
    public void QuizUsesOnlyVerifiedDatedEventsAndDistinctAnswerYears()
    {
        var store=DayStore.Load(FindData());
        Assert.Empty(store.Errors);
        var catalog=new HistoryCatalog(store,"el");
        var questions=catalog.CreateYearQuiz(10,new Random(42));
        // The real library must never fabricate questions when fewer than four distinct verified years exist.
        Assert.InRange(questions.Count,0,10);
        Assert.Equal(questions.Count,questions.Select(x=>x.Evidence.Key).Distinct().Count());
        foreach(var q in questions)
        {
            Assert.Equal(Verification.Verified,q.Evidence.Status);
            Assert.Equal("event",q.Evidence.Kind);
            Assert.Equal(q.Evidence.Year,q.AnswerYear);
            Assert.Equal(4,q.Choices.Distinct().Count());
            Assert.Contains(q.AnswerYear,q.Choices);
            Assert.Contains(q.Evidence.Sources,x=>Uri.TryCreate(x.Url,UriKind.Absolute,out var uri)&&uri.Scheme=="https");
            Assert.Equal(q.Evidence,catalog.FindById(q.Evidence.Key));
        }
        Assert.Empty(catalog.CreateYearQuiz(10,new Random(42),"nonexistent-region"));
        Assert.Throws<ArgumentOutOfRangeException>(()=>catalog.CreateYearQuiz(21,new Random(42)));
    }

    [Fact]
    public void SyntheticVerifiedFixtureGeneratesQuestionsAndExcludesAmbiguousTitles()
    {
        var root=Path.Combine(Path.GetTempPath(),"chron-quiz-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            // Deliberately fictional test fixture; never shipped in the historical library.
            HistoricalEvent Event(int year,string title,Verification status=Verification.Verified,string? url="https://example.invalid/test")
                => new(year,title,"Synthetic test",null,"Fixture",status,new[]{new SourceRef("test","Synthetic",url)});
            var events=new[]{Event(1901,"Alpha"),Event(1902,"Beta"),Event(1903,"Gamma"),Event(1904,"Delta"),
                Event(1905,"Ambiguous"),Event(1906,"Ambiguous",Verification.Unverified),
                Event(1907,"No source",url:null),Event(1908,"Unverified",Verification.Unverified)};
            var data=new MonthFile("history","gregorian",1,new[]{new DayRecord(1,Events:events)});
            File.WriteAllText(Path.Combine(root,"01.json"),System.Text.Json.JsonSerializer.Serialize(data,DayStore.Json));
            var store=DayStore.Load(root);
            Assert.Empty(store.Errors);
            var catalog=new HistoryCatalog(store,"el");
            var questions=catalog.CreateYearQuiz(10,new Random(42),"Fixture");
            Assert.Equal(4,questions.Count);
            Assert.Equal(new[]{1901,1902,1903,1904},questions.Select(x=>x.AnswerYear).Order().ToArray());
            Assert.All(questions,q=>Assert.Equal(4,q.Choices.Distinct().Count()));
            Assert.Empty(catalog.CreateYearQuiz(10,new Random(42),fromYear:2000));
        }
        finally{Directory.Delete(root,true);}
    }

}
