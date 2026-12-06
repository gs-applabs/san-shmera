using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Chronikologio.Core;
using Xunit;
using Xunit.Abstractions;

namespace Chronikologio.Core.Tests;

public class HybridPriorityRuntimeTests(ITestOutputHelper output)
{
    private static IEnumerable<ImageRef> VisibleImages(DayStore store)
    {
        for (var date = new DateOnly(2024, 1, 1); date.Year == 2024; date = date.AddDays(1))
        {
            var day = store.GetDayIn(date.Month, date.Day, "el");
            foreach (var image in day.Images.Concat(day.DeathList.SelectMany(p => p.Images ?? Array.Empty<ImageRef>())))
                yield return image;
        }
    }

    [Fact]
    public void CertifiedHybridImageBytesAndExistingCalendarAttachmentsSurvivePacking()
    {
        var root = Environment.GetEnvironmentVariable("CHRON_HYBRID_ROOT");
        if (string.IsNullOrEmpty(root)) return;
        var archive = Environment.GetEnvironmentVariable("CHRON_HYBRID_ARCHIVE") ?? throw new InvalidOperationException("Missing hybrid archive");
        var baseline = Environment.GetEnvironmentVariable("CHRON_HYBRID_BASELINE") ?? throw new InvalidOperationException("Missing baseline");
        using var zip = ZipFile.OpenRead(archive);
        using var manifest = JsonDocument.Parse(zip.GetEntry("manifest.json")!.Open());
        var m = manifest.RootElement;
        Assert.False(m.GetProperty("publicReleaseApproved").GetBoolean());
        Assert.Equal(31, m.GetProperty("replaced").GetInt32());
        Assert.Equal(0, m.GetProperty("excluded").GetInt32());
        Assert.Equal(25, m.GetProperty("archivalReplacements").GetInt32());
        Assert.Equal(6, m.GetProperty("editorialGraphics").GetInt32());
        var expected = new Dictionary<string, (string Sha, string Caption, string Creator, string License, string Source)>(StringComparer.Ordinal);
        var catalogueRows = zip.Entries.Where(e => e.FullName.EndsWith(".tsv", StringComparison.Ordinal))
            .SelectMany(e => { using var reader = new StreamReader(e.Open()); return reader.ReadToEnd().Split('\n').Select(l => l.TrimEnd('\r').Split('|')).ToArray(); }).ToArray();
        foreach (var action in m.GetProperty("actions").EnumerateArray())
        {
            var path = action.GetProperty("path").GetString()!;
            Assert.StartsWith("data/images/", path);
            var file = path["data/images/".Length..];
            var row = Assert.Single(catalogueRows.Where(f => f.Length >= 5 && f[^5] == file));
            expected.Add(file, (action.GetProperty("newSha256").GetString()!, row[^4], row[^3], row[^2], row[^1]));
        }
        Assert.Equal(31, expected.Count);
        foreach (var region in DayStore.Regions)
        {
            var source = DayStore.Load(baseline, region);
            var actual = DayStore.Load(root, region);
            Assert.Empty(actual.Errors);
            Assert.Equal(source.DayCount, actual.DayCount);
            var old = VisibleImages(source).Where(i => expected.ContainsKey(i.File)).GroupBy(i => i.File).ToDictionary(g => g.Key, g => g.Count());
            var attached = VisibleImages(actual).Where(i => expected.ContainsKey(i.File)).GroupBy(i => i.File).ToDictionary(g => g.Key, g => g.ToArray());
            Assert.Equal(old.Keys.OrderBy(p=>p), attached.Keys.OrderBy(p=>p));
            foreach (var (file, entry) in expected)
            {
                var image = new ImageRef(file, entry.Caption, entry.Creator, entry.License, entry.Source);
                var digest = Convert.ToHexString(SHA256.HashData(actual.ReadImageBytes(image))).ToLowerInvariant();
                Assert.Equal(entry.Sha, digest);
                if (!attached.TryGetValue(file, out var references)) continue;
                Assert.Equal(old[file], references.Length);
                foreach (var reference in references)
                {
                    Assert.Equal(entry.Caption.Trim(), reference.Caption);
                    Assert.Equal(entry.Creator.Trim(), reference.Creator);
                    Assert.Equal(entry.License.Trim(), reference.License);
                    Assert.Equal(entry.Source.Trim(), reference.SourceUrl);
                }
            }
            output.WriteLine($"{region}: 31/31 verified media bytes; {attached.Count}/31 linked calendar positions (baseline parity); packed={File.Exists(Path.Combine(root,"media.pack"))}");
        }
    }
}
