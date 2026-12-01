using System.Text.Json;
using Chronikologio.Core;
using OpsisNewsCrawler.Windows;
using OpsisNewsCrawler.Plugin.Abstractions;

if(args.Length!=1)throw new ArgumentException("Expected public data folder.");
var folder=Path.Combine(Path.GetTempPath(),"chron-crawler-contract-"+Guid.NewGuid().ToString("N"));
var date=new DateOnly(2026,3,25);
try
{
    foreach(var (region,language) in new[]{("gr","el"),("cy","en")})
    {
        Loc.Set(language);
        var store=DayStore.Load(Path.GetFullPath(args[0]),region);
        if(store.DayCount==0||store.Errors.Count>0)throw new Exception("Invalid public library.");
        FamilyFeedBridge.Reset();
        PluginFeeds.Unregister(FamilyFeedBridge.FeedKey);
        using var owner=new FeedPublication(folder);
        if(owner.Publish(store,date)!=FeedWriteResult.Written)throw new Exception("Producer write failed.");
        using var competing=new FeedPublication(folder);
        if(competing.Publish(store,date.AddDays(1))!=FeedWriteResult.Busy)throw new Exception("Concurrent owner not blocked.");
        using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(folder,FeedExchange.FileName)));
        var root=doc.RootElement;
        if(root.GetProperty("region").GetString()!=region||root.GetProperty("language").GetString()!=language||root.GetProperty("days").GetArrayLength()!=7)
            throw new Exception("Producer metadata mismatch.");
        var first=root.GetProperty("days")[0];
        var expected=first.GetProperty("lines").EnumerateArray().Select(l=>Clean(l.GetString()!)).Where(l=>l.Length>0).ToArray();
        if(expected.Length==0)throw new Exception("Empty public fixture.");
        if(!FamilyFeedBridge.Sync(date,folder))throw new Exception("Actual crawler bridge did not register producer file.");
        var actual=PluginFeeds.Find(FamilyFeedBridge.FeedKey)!.GetItems().Select(i=>i.Text).ToArray();
        if(!expected.SequenceEqual(actual))throw new Exception("Consumer lines differ from producer.");
        if(owner.Publish(store,date)!=FeedWriteResult.Unchanged||FamilyFeedBridge.Sync(date,folder))throw new Exception("Unchanged content churn.");
        if(!FamilyFeedBridge.Sync(date.AddDays(8),folder)||PluginFeeds.Find(FamilyFeedBridge.FeedKey)!=null)throw new Exception("Stale feed retained.");
        var plugin=new PluginFeed(FamilyFeedBridge.FeedKey,"Σαν σήμερα","On this day",()=>new[]{new PluginFeedItem("in-process test")});
        PluginFeeds.Register(plugin);
        if(FamilyFeedBridge.Sync(date,folder)||!ReferenceEquals(PluginFeeds.Find(FamilyFeedBridge.FeedKey),plugin))throw new Exception("In-process precedence failed.");
        Console.WriteLine($"PASS {region}/{language}: {actual.Length} producer lines, actual crawler bridge, stale removal, plugin precedence");
    }
}
finally
{
    FamilyFeedBridge.Reset();PluginFeeds.Unregister(FamilyFeedBridge.FeedKey);
    if(Directory.Exists(folder))Directory.Delete(folder,true);
}
static string Clean(string text)
{
    var cleaned=string.Join(' ',new string(text.Select(c=>char.IsControl(c)?' ':c).ToArray()).Split(' ',StringSplitOptions.RemoveEmptyEntries));
    return cleaned.Length>300?cleaned[..300].TrimEnd()+"…":cleaned;
}
