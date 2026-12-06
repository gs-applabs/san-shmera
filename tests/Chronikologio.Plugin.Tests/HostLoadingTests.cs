using System.Reflection;
using System.Runtime.Loader;
using Chronikologio.UI;
using OpsisNewsCrawler.Plugin.Abstractions;
using Xunit;

namespace Chronikologio.Plugin.Tests;

/// <summary>
/// Loads the plugin the way Opsis does (PluginHost): a context of its own per plugin folder, the contract assembly shared with the host,
/// every type of the DLL read with GetTypes (which throws when the host's contract lacks a type the plugin uses), the first class that implements
/// IOpsisNewsCrawlerPlugin created with its parameterless constructor.
/// </summary>
[Collection("theme")]
public class HostLoadingTests
{
    private sealed class PluginContext : AssemblyLoadContext
    {
        private readonly AssemblyDependencyResolver _resolver;
        public PluginContext(string dll) : base(isCollectible: true) => _resolver = new AssemblyDependencyResolver(dll);

        protected override Assembly? Load(AssemblyName name)
        {
            // the contract assembly is the host's instance: never load a second copy
            if (name.Name == "OpsisNewsCrawler.Plugin.Abstractions") return null;
            var path = _resolver.ResolveAssemblyToPath(name);
            return path is null ? null : LoadFromAssemblyPath(path);
        }
    }

    private static string PluginDll() => Path.Combine(AppContext.BaseDirectory, "Chronikologio.OpsisPlugin.dll");

    [Fact]
    public void TheHostCanReadEveryTypeOfThePluginAndCreateIt()
    {
        var context = new PluginContext(PluginDll());
        try
        {
            var assembly = context.LoadFromAssemblyPath(PluginDll());
            var types = assembly.GetTypes();   // would throw ReflectionTypeLoadException if the contract lacked a type
            var type = Assert.Single(types, t => !t.IsAbstract && typeof(IOpsisNewsCrawlerPlugin).IsAssignableFrom(t));
            Assert.True(typeof(IPluginWidgetProvider).IsAssignableFrom(type));
            var plugin = Assert.IsAssignableFrom<IOpsisNewsCrawlerPlugin>(Activator.CreateInstance(type));
            Assert.Equal("chronikologio", plugin.Id);
            Assert.True(Version.TryParse(plugin.Version, out var hostVersion), plugin.Version);
            var product = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];
            var stable = Version.Parse(product.Split('-')[0]);
            Assert.Equal(new Version(1,0,0,0), assembly.GetName().Version);
            if (product.Contains('-'))
            {
                Assert.True(hostVersion! < stable, "Prerelease must not outrank the final release.");
                Assert.True(hostVersion! > new Version(1,2,1), "Prerelease must outrank the previous host version.");
            }
            else Assert.Equal(stable, hostVersion);
        }
        finally { context.Unload(); }
    }

    [Fact]
    public void InsideThePluginContextTheImagesInWebpCanBeRead()
    {
        var context = new PluginContext(PluginDll());
        try
        {
            var ui = context.LoadFromAssemblyName(new AssemblyName("Chronikologio.UI"));
            var load = ui.GetType("Chronikologio.UI.ImageLoader")!.GetMethod("Load")!;
            var webp = Directory.EnumerateFiles(Path.Combine(AppContext.BaseDirectory, "data", "images"), "*.webp", SearchOption.AllDirectories).First();
            using var image = (System.Drawing.Image)load.Invoke(null, new object[] { webp })!;
            Assert.True(image.Width > 10 && image.Height > 10);
        }
        finally { context.Unload(); }
    }

    [Fact]
    public void InsideThePluginContextPackedImagesCanBeRead()
    {
        var packed = Environment.GetEnvironmentVariable("CHRON_PACKED_DATA");
        var source = Environment.GetEnvironmentVariable("CHRON_SOURCE_DATA");
        if (string.IsNullOrEmpty(packed) || string.IsNullOrEmpty(source)) return;
        var context = new PluginContext(PluginDll());
        try
        {
            var ui = context.LoadFromAssemblyName(new AssemblyName("Chronikologio.UI"));
            var core = context.LoadFromAssemblyName(new AssemblyName("Chronikologio.Core"));
            var storeType = core.GetType("Chronikologio.Core.DayStore")!;
            var imageType = core.GetType("Chronikologio.Core.ImageRef")!;
            var store = storeType.GetMethod("Load", new[] { typeof(string), typeof(string) })!
                .Invoke(null, new object[] { packed, "gr" });
            var original = Directory.EnumerateFiles(Path.Combine(source, "images"), "*.webp", SearchOption.AllDirectories).First();
            var relative = Path.GetRelativePath(Path.Combine(source, "images"), original);
            var imageRef = Activator.CreateInstance(imageType, new object?[] { relative, "caption", "creator", "Public Domain", "https://example.com", null });
            var loader = ui.GetType("Chronikologio.UI.ImageLoader")!;
            using var loose = (System.Drawing.Image)loader.GetMethod("Load")!.Invoke(null, new object[] { original })!;
            using var image = (System.Drawing.Image)loader.GetMethod("LoadFromStore")!.Invoke(null, new[] { store, imageRef })!;
            Assert.Equal(loose.Size, image.Size);
        }
        finally { context.Unload(); }
    }

    [Fact]
    public void SharedLibraryKeepsCompatibleAppOnlyUpgradesAndIndependentPluginData()
    {
        var root = Path.Combine(Path.GetTempPath(), "chron-resolver-" + Guid.NewGuid().ToString("N"));
        var app = Path.Combine(root, "app");
        var shared = Path.Combine(app, "data");
        var local = Path.Combine(root, "plugin", "data");
        Directory.CreateDirectory(shared);
        Directory.CreateDirectory(local);
        var context = new PluginContext(PluginDll());
        try
        {
            var assembly = context.LoadFromAssemblyPath(PluginDll());
            var select = assembly.GetType("Chronikologio.OpsisPlugin.PluginDataRoot")!
                .GetMethod("Select", BindingFlags.Static | BindingFlags.NonPublic)!;
            string Choose(string appVersion, string pluginVersion) => (string)select.Invoke(null, new object[] { local, app, appVersion, pluginVersion })!;
            foreach (var name in new[] { "texts.pack", "media.pack", "media.index" })
                File.WriteAllText(Path.Combine(shared, name), "");
            File.WriteAllText(Path.Combine(app, "library-format.txt"), "chronikologio-pack-v1");
            Assert.Equal(shared, Choose("1.2.1", "1.2.1"));
            Assert.Equal(shared, Choose("1.2.2", "1.2.1"));
            foreach (var name in new[] { "texts.pack", "media.pack", "media.index" })
                File.WriteAllText(Path.Combine(local, name), "");
            Assert.Equal(local, Choose("1.2.1", "1.2.2"));
            File.WriteAllText(Path.Combine(app, "library-format.txt"), "incompatible");
            Assert.Equal(local, Choose("1.2.1", "1.2.1"));
        }
        finally { context.Unload(); Directory.Delete(root, true); }
    }

    [Fact]
    public void AfterStartTheCrawlerFindsTheFeedAndTheDesktopFindsTheWidgetThatReplacesTheCalendar()
    {
        var context = new PluginContext(PluginDll());
        try
        {
            var assembly = context.LoadFromAssemblyPath(PluginDll());
            var type = assembly.GetTypes().Single(t => !t.IsAbstract && typeof(IOpsisNewsCrawlerPlugin).IsAssignableFrom(t));
            var plugin = (IOpsisNewsCrawlerPlugin)Activator.CreateInstance(type)!;

            // the order the host uses: language and theme, then Start
            plugin.SetLanguage("el");
            plugin.SetTheme(true, unchecked((int)0xFF18181C), unchecked((int)0xFF23232A), unchecked((int)0xFF3A3A44), unchecked((int)0xFFEDEDF2), unchecked((int)0xFF9A9AA8), unchecked((int)0xFF00BCD4), 1.0);
            plugin.Start();

            var feed = PluginFeeds.Find("san-simera");
            Assert.NotNull(feed);
            Assert.Equal("Σαν σήμερα", feed!.TitleEl);
            // the lines are made on a background thread: wait for the first snapshot (the feed is empty until then)
            var items = feed.GetItems();
            for (var waited = 0; items.Count == 0 && waited < 400; waited++) { Thread.Sleep(50); items = feed.GetItems(); }
            Assert.NotEmpty(items);
            Assert.All(items, i => Assert.False(string.IsNullOrWhiteSpace(i.Text)));

            var widget = Assert.Single(((IPluginWidgetProvider)plugin).GetWidgets());
            Assert.Equal("calendar", widget.ReplacesBuiltIn);
            using var content = widget.CreateContent();
            Assert.Equal("Chronikologio.UI.CalendarPanel", content.GetType().FullName);   // a copy of the UI library inside the plugin's own context, not the test's

            var about = plugin.GetAboutInfo();
            Assert.False(string.IsNullOrWhiteSpace(about.DescriptionEl));

            plugin.Stop();
            Assert.Null(PluginFeeds.Find("san-simera"));
            Assert.Empty(feed.GetItems());
            plugin.Stop(); // idempotent retirement
            Assert.Null(PluginFeeds.Find("san-simera"));

            try
            {
                plugin.Start();
                plugin.Start(); // a repeated host notification must not create another service
                var restarted = PluginFeeds.Find("san-simera");
                Assert.NotNull(restarted);
                var restartedItems = restarted!.GetItems();
                for (var waited=0; restartedItems.Count==0 && waited<400; waited++)
                { Thread.Sleep(50); restartedItems=restarted.GetItems(); }
                Assert.NotEmpty(restartedItems);
                Assert.All(restartedItems, i=>Assert.False(string.IsNullOrWhiteSpace(i.Text)));
                plugin.Refresh();
            }
            finally { plugin.Stop(); }
            Assert.Null(PluginFeeds.Find("san-simera"));
            Assert.Empty(feed.GetItems());
        }
        finally { context.Unload(); }
    }

    [Fact]
    public void TheFeedCarriesTheKindOfTheDayAndTheDayItself()
    {
        var store = Chronikologio.Core.DayStore.Load(Path.Combine(AppContext.BaseDirectory, "data"));
        var items = Chronikologio.Core.SanSimeraFeed.Build(store, new DateOnly(2026, 10, 28));
        Assert.Contains(items, i => i.Kind == Chronikologio.Core.FeedKind.Holiday && i.Text.Contains("Όχι"));
        Assert.Contains(items, i => i.Kind == Chronikologio.Core.FeedKind.NameDays && i.Text.Contains("παλαιό ημερολόγιο"));
        Assert.Contains(items, i => i.Kind == Chronikologio.Core.FeedKind.Event);
    }
}
