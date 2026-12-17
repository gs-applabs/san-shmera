using Chronikologio.Core;
using Chronikologio.UI;
using Xunit;

namespace Chronikologio.Plugin.Tests;

/// <summary>
/// Automatic look-and-feel audit of the main window: every layout, both themes, several window sizes and busy days are built and the control tree is checked
/// for what a person would see as a defect (a control outside its parent, controls on top of each other, text cut off, unreadable colours, a blank window).
/// </summary>
[Collection("theme")]
public class UiAuditTests : IDisposable
{
    private readonly string _settings = Path.Combine(Path.GetTempPath(), "chronikologio-audit-" + Guid.NewGuid().ToString("N") + ".json");
    private static string DataRoot() => Path.Combine(AppContext.BaseDirectory, "data");

    public void Dispose()
    {
        if (File.Exists(_settings)) File.Delete(_settings);
        Loc.Set("el");
        ChronikologioTheme.Set("dark");
    }

    [Fact]
    public void RepeatedCalendarRestylingReusesOwnedFonts()
    {
        using var mini = new MiniCalendar(DayStore.Load(DataRoot()));
        var title = All(mini).OfType<Label>().Single(c=>c.Font.Bold);
        var font = title.Font;
        for (int i=0;i<60;i++) mini.Restyle();
        Assert.Same(font,title.Font);
        using var panel = new CalendarPanel(DayStore.Load(DataRoot()));
        var heading = (Label)typeof(CalendarPanel).GetField("_title",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(panel)!;
        var bold = heading.Font;
        for(int i=0;i<60;i++) panel.ApplyColors(Color.Black,Color.White,Color.Silver,Color.DeepSkyBlue);
        Assert.Same(bold,heading.Font);
    }

    [Fact]
    public void HiddenTextUpdatesDoNotCreateNativeWindow()
    {
        using var box = new TextBox { Multiline=true, Width=220, Height=50, Visible=false };
        var type=typeof(DayHeader).Assembly.GetType("Chronikologio.UI.TextFit",throwOnError:true)!;
        type.GetMethod("ScrollWhenLonger")!.Invoke(null,new object[]{box});
        for(int i=0;i<100;i++) box.Text=new string('x',100+i);
        Assert.False(box.IsHandleCreated);
    }

    public static IEnumerable<object[]> Sizes() => new[]
    {
        new object[] { 900, 620 }, new object[] { 1100, 700 }, new object[] { 1366, 768 }, new object[] { 1920, 1080 },
    };

    /// <summary>The window really shown (invisible and out of the way), because the controls of a window that was never shown are not laid out.</summary>
    private MainWindow Open(int width, int height)
    {
        var window = new MainWindow(DataRoot(), _settings) { StartPosition = FormStartPosition.Manual, Location = new Point(-32000, -32000), ShowInTaskbar = false, Opacity = 0 };
        window.ClientSize = new Size(width, height);
        window.Show();
        Application.DoEvents();
        return window;
    }

    private static IEnumerable<Control> All(Control root)
    {
        foreach (Control c in root.Controls)
        {
            yield return c;
            foreach (var d in All(c)) yield return d;
        }
    }

    private static bool Shown(Control c)
    {
        for (var p = c; p is not null && p is not Form; p = p.Parent) if (!p.Visible) return false;
        return true;
    }

    private static string Short(string s) => (s.Length > 24 ? s[..24] + "…" : s).Replace("\r", " ").Replace("\n", " ");
    private static string Name(Control c) => $"{c.GetType().Name}{(string.IsNullOrEmpty(c.Name) ? "" : "#" + c.Name)}[{Short(c.Text)}]";

    private static double Luminance(Color c)
    {
        static double Lin(int v) { var s = v / 255.0; return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); }
        return 0.2126 * Lin(c.R) + 0.7152 * Lin(c.G) + 0.0722 * Lin(c.B);
    }

    private static double Contrast(Color a, Color b)
    {
        var l1 = Luminance(a); var l2 = Luminance(b);
        return (Math.Max(l1, l2) + 0.05) / (Math.Min(l1, l2) + 0.05);
    }

    private static Color Back(Control c)
    {
        for (var p = c; p is not null; p = p.Parent) if (p.BackColor.A == 255) return p.BackColor;
        return SystemColors.Control;
    }

    private static List<string> Audit(Control root)
    {
        var problems = new List<string>();
        foreach (var c in All(root).Where(Shown))
        {
            if (c.Parent is null) continue;
            if (c.Width <= 0 || c.Height <= 0) continue;   // collapsed on purpose (the hidden events of a carousel, an empty picture)

            // inside the parent (a scrolling parent may hold more than it shows)
            if (c.Dock == DockStyle.None && c.Parent is not TabControl && c.Parent is not ScrollableControl { AutoScroll: true })
            {
                var area = c.Parent.ClientRectangle;
                var r = c.Bounds;
                if (r.Right > area.Right + 1 || r.Bottom > area.Bottom + 1 || r.Left < -1 || r.Top < -1)
                    problems.Add($"outside parent: {Name(c)} {r} in {Name(c.Parent)} {area.Size}");
            }

            // text that does not fit
            if (c is Label or ButtonBase && !string.IsNullOrWhiteSpace(c.Text) && !(c is Label { AutoSize: true }))
            {
                var oneLine = c is Label { AutoEllipsis: true };   // cut with an ellipsis on purpose, but the line itself must fit
                var size = TextRenderer.MeasureText(c.Text, c.Font, new Size(oneLine ? int.MaxValue : Math.Max(1, c.ClientSize.Width), int.MaxValue), oneLine ? TextFormatFlags.NoPadding | TextFormatFlags.SingleLine : TextFormatFlags.NoPadding | TextFormatFlags.WordBreak);
                if (size.Height > c.ClientSize.Height + 3)
                    problems.Add($"text cut off: {Name(c)} needs {size.Height}px has {c.ClientSize.Height}px");
            }

            // readable colours
            if (c is Label or ButtonBase or TextBoxBase && !string.IsNullOrWhiteSpace(c.Text) && c.ForeColor.A == 255)
            {
                var ratio = Contrast(c.ForeColor, Back(c));
                if (ratio < 3.0) problems.Add($"low contrast {ratio:0.0}: {Name(c)}");
            }
        }

        // siblings on top of each other
        foreach (var parent in new[] { root }.Concat(All(root)).Where(p => p.Controls.Count > 1 && Shown(p) && p is not TabControl))
        {
            var kids = parent.Controls.Cast<Control>().Where(k => k.Visible && k.Width > 0 && k.Height > 0 && k is not Splitter).ToList();
            for (var i = 0; i < kids.Count; i++)
                for (var j = i + 1; j < kids.Count; j++)
                {
                    if (parent is not DayHeader && (kids[i].Dock == DockStyle.Fill || kids[j].Dock == DockStyle.Fill)) continue;
                    var o = Rectangle.Intersect(kids[i].Bounds, kids[j].Bounds);
                    if (o.Width > 3 && o.Height > 3)
                        problems.Add($"overlap: {Name(kids[i])} and {Name(kids[j])} ({o.Width}x{o.Height}) in {Name(parent)}");
                }
        }
        return problems;
    }

    private static int DistinctColours(Control c)
    {
        using var bmp = new Bitmap(c.Width, c.Height);
        c.DrawToBitmap(bmp, new Rectangle(0, 0, c.Width, c.Height));
        var seen = new HashSet<int>();
        for (var x = 0; x < bmp.Width; x += 7)
            for (var y = 0; y < bmp.Height; y += 7) seen.Add(bmp.GetPixel(x, y).ToArgb());
        return seen.Count;
    }

    private static readonly DateOnly[] Days =
    {
        new(2026, 12, 6), new(2026, 8, 15), new(2026, 3, 25), new(2026, 7, 20), new(2026, 2, 28), new(2026, 11, 8), new(2026, 5, 21),
    };

    [Theory]
    [MemberData(nameof(Sizes))]
    public void NoLayoutHasVisibleDefectsInAnyThemeOrSize(int width, int height)
    {
        var report = new List<string>();
        foreach (var theme in new[] { "dark", "light" })
        {
            ChronikologioTheme.Set(theme);
            foreach (var region in new[] { "gr", "cy" })
                foreach (var layout in new[] { "day" })
                    foreach (var day in Days)
                    {
                        using var window = Open(width, height);
                        window.PerformLayout();
                        window.ChooseTheme(theme);
                        window.ChooseRegion(region);
                        window.SetDate(day);
                        Application.DoEvents();
                        window.PerformLayout();
                        var where = $"{width}x{height} {theme} {region} {layout}";
                        foreach (var p in Audit(window).Distinct()) report.Add($"{where} {day:MM-dd}: {p}");
                        if (DistinctColours(window) < 6) report.Add($"{where} {day:MM-dd}: window looks blank");
                    }
        }
        // the same defect on several days is listed once
        var grouped = report.Select(r => r[..r.IndexOf(' ', r.IndexOf(' ', r.IndexOf(' ') + 1) + 1)] + r[(r.IndexOf(": ", StringComparison.Ordinal))..]).Distinct().ToList();
        Assert.True(grouped.Count == 0, Environment.NewLine + string.Join(Environment.NewLine, grouped.Take(60)) + $"{Environment.NewLine}({grouped.Count} different problems, {report.Count} in total)");
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern uint GetGuiResources(IntPtr process, uint flags);

    [Fact]
    public void RepeatedDayNavigationDoesNotAccumulateGuiHandles()
    {
        using var window = Open(1100, 700);
        window.ChooseTheme("dark");
        var first = new DateOnly(2026, 1, 1);
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        void Navigate(int count)
        {
            for (var i = 0; i < count; i++)
            {
                window.SetDate(first.AddDays(i % 365));
                Application.DoEvents();
            }
            window.SetDate(first);
            Application.DoEvents();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            process.Refresh();
        }
        Navigate(20);
        var beforeGdi = GetGuiResources(process.Handle, 0);
        var beforeUser = GetGuiResources(process.Handle, 1);
        var beforeMemory = process.PrivateMemorySize64;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Navigate(100);
        var afterGdi = GetGuiResources(process.Handle, 0);
        var afterUser = GetGuiResources(process.Handle, 1);
        var result = new { navigations = 100, elapsedMs = watch.ElapsedMilliseconds, beforeGdi, afterGdi, beforeUser, afterUser, beforeMemory, afterMemory = process.PrivateMemorySize64 };
        var dir = Environment.GetEnvironmentVariable("CHRON_METRICS_DIR");
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "navigation-metrics.json"), System.Text.Json.JsonSerializer.Serialize(result));
        }
        Assert.True(beforeGdi > 0 && beforeUser > 0, "Windows resource counters unavailable");
        Assert.True(afterGdi <= beforeGdi + 100, $"GDI handles grew: {beforeGdi} -> {afterGdi}");
        Assert.True(afterUser <= beforeUser + 100, $"USER handles grew: {beforeUser} -> {afterUser}");
    }

    [Fact]
    public void LongNavigationMaintainsABoundedResourcePlateau()
    {
        if (Environment.GetEnvironmentVariable("CHRON_SOAK") != "1") return;
        using var window = Open(1100, 700);
        window.Animations = false;
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        var first = new DateOnly(2026, 1, 1);
        var samples = new List<(long Managed, long Private, uint Gdi, uint User, int Handles, double CpuMs)>();
        void Cycle()
        {
            var startCpu = process.TotalProcessorTime.TotalMilliseconds;
            for (var i = 0; i < 120; i++)
            {
                window.SetDate(first.AddDays(i * 3 % 365));
                if (i % 40 == 0) window.ChooseTheme(i % 80 == 0 ? "dark" : "light");
                Application.DoEvents();
            }
            window.SetDate(first);
            Application.DoEvents();
            process.Refresh();
            samples.Add((GC.GetTotalMemory(false), process.PrivateMemorySize64,
                GetGuiResources(process.Handle, 0), GetGuiResources(process.Handle, 1), process.HandleCount,
                process.TotalProcessorTime.TotalMilliseconds - startCpu));
        }
        // Six identical workloads: no artificial GC between cycles.
        for (var i = 0; i < 6; i++) Cycle();
        var baseline = samples[1];
        var end = samples[^1];
        var dir = Environment.GetEnvironmentVariable("CHRON_METRICS_DIR");
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
            var report = samples.Select((s, i) => new { cycle = i + 1, navigations = (i + 1) * 120,
                managedBytes = s.Managed, privateBytes = s.Private, gdi = s.Gdi, user = s.User,
                handles = s.Handles, cpuMs = s.CpuMs });
            File.WriteAllText(Path.Combine(dir, "soak-metrics.json"), System.Text.Json.JsonSerializer.Serialize(report));
        }
        Assert.True(baseline.Gdi > 0 && baseline.User > 0, "GUI counters unavailable");
        Assert.True(end.Gdi <= baseline.Gdi + 60, $"GDI {baseline.Gdi} -> {end.Gdi}");
        Assert.True(end.User <= baseline.User + 60, $"USER {baseline.User} -> {end.User}");
        Assert.True(end.Handles <= baseline.Handles + 100, $"Handles {baseline.Handles} -> {end.Handles}");
        Assert.True(end.Private <= baseline.Private + 64L * 1024 * 1024, $"Private bytes {baseline.Private} -> {end.Private}");
        Assert.True(end.CpuMs <= Math.Max(baseline.CpuMs * 1.5, baseline.CpuMs + 2000), $"CPU per cycle {baseline.CpuMs} -> {end.CpuMs}");
    }

    [Fact]
    public void TheWindowCannotBeMadeSmallerThanWhatFitsItsControls()
    {
        using var window = Open(1100, 700);
        Assert.True(window.MinimumSize.Width >= 640 && window.MinimumSize.Height >= 480, window.MinimumSize.ToString());
        window.ClientSize = window.MinimumSize;
        Application.DoEvents();
        window.PerformLayout();
        Assert.Empty(Audit(window).Where(p => p.StartsWith("outside parent") || p.StartsWith("text cut off")));
    }

    [Fact]
    public void DarkThemeUsesDarkBackgroundsInEveryLayout()
    {
        new UiSettings { Theme = "dark" }.Save(_settings);
        ChronikologioTheme.Set("dark");
        foreach (var layout in new[] { "day" })
        {
            using var window = Open(1100, 700);
            window.PerformLayout();
            Assert.True(ChronikologioTheme.IsDark, "The persisted dark theme must be applied at startup.");
            foreach (var c in All(window).Where(Shown).OfType<ScrollableControl>().Where(s => s.BackColor.A == 255))
                Assert.True(Luminance(c.BackColor) < 0.25, $"{layout}: {Name(c)} has a light background {c.BackColor} in the dark theme");
            foreach (var tab in All(window).OfType<TabControl>())
                Assert.True(Luminance(tab.BackColor) < 0.25, $"{layout}: tab control {Name(tab)} is light in the dark theme");
        }
    }

    /// <summary>Draws days that have photographs (an event photo and a saint icon) in every layout and in both themes, to look at the margins and the scaling of the pictures.</summary>
    [Fact]
    public void RenderDaysWithPhotos()
    {
        var dir = Environment.GetEnvironmentVariable("CHRON_RENDER_DIR");
        if (string.IsNullOrEmpty(dir)) return;
        Directory.CreateDirectory(dir);
        var store = Chronikologio.Core.DayStore.Load(Path.Combine(AppContext.BaseDirectory, "data"), "gr");
        var days = new List<DateOnly>();
        for (var i = 0; i < 366 && days.Count < 4; i += 23)
        {
            var d = new DateOnly(2026, 1, 1).AddDays(i);
            for (var k = 0; k < 20; k++)
            {
                var day = store.GetDay(d.AddDays(k));
                if (day.SaintImages.Any() && day.Events.Any(e => e.Images is { Length: > 0 }) && !days.Contains(d.AddDays(k))) { days.Add(d.AddDays(k)); break; }
            }
        }
        foreach (var theme in new[] { "dark", "light" })
        {
            ChronikologioTheme.Set(theme);
            foreach (var layout in new[] { "day" })
                foreach (var date in days)
                {
                    using var window = Open(1100, 700);
                    window.ChooseTheme(theme);
                    window.SetDate(date);
                    Application.DoEvents();
                    window.PerformLayout();
                    using var bmp = new Bitmap(window.Width, window.Height);
                    window.DrawToBitmap(bmp, new Rectangle(Point.Empty, window.Size));
                    bmp.Save(Path.Combine(dir, $"photos-{theme}-{layout}-{date:MMdd}.png"), System.Drawing.Imaging.ImageFormat.Png);
                }
        }
    }

    /// <summary>Draws the whole window per layout and theme into PNG files (only when CHRON_RENDER_DIR is set) and reports how many controls the audit looked at.</summary>
    [Fact]
    public void RenderWindows()
    {
        var dir = Environment.GetEnvironmentVariable("CHRON_RENDER_DIR");
        if (string.IsNullOrEmpty(dir)) return;
        Directory.CreateDirectory(dir);
        foreach (var theme in new[] { "dark", "light" })
        {
            ChronikologioTheme.Set(theme);
            foreach (var layout in new[] { "day" })
            {
                using var window = Open(1100, 700);
                window.ChooseTheme(theme);
                window.PerformLayout();
                window.SetDate(new DateOnly(2026, 12, 6));
                Application.DoEvents();
                window.PerformLayout();
                using var bmp = new Bitmap(window.Width, window.Height);
                window.DrawToBitmap(bmp, new Rectangle(Point.Empty, window.Size));
                bmp.Save(Path.Combine(dir, $"window-{theme}-{layout}.png"), System.Drawing.Imaging.ImageFormat.Png);
                File.AppendAllText(Path.Combine(dir, "audit.txt"), $"{theme} {layout}: {All(window).Count()} controls, {All(window).Count(Shown)} shown{Environment.NewLine}");
            }
        }
    }
}
