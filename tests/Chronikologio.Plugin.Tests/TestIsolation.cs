using System.Runtime.CompilerServices;

namespace Chronikologio.Plugin.Tests;

/// <summary>The plugin under test publishes a feed and writes a log. Neither may land in the folders of the person who runs the tests.</summary>
internal static class TestIsolation
{
    [ModuleInitializer]
    internal static void KeepUserFoldersUntouched()
    {
        var root = Path.Combine(Path.GetTempPath(), "chronikologio-plugin-tests", Environment.ProcessId.ToString());
        foreach (var (name, folder) in new[] { ("OPSIS_FEEDS_DIR", "feeds"), ("CHRONIKOLOGIO_LOG_DIR", "log") })
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(name)))
                Environment.SetEnvironmentVariable(name, Path.Combine(root, folder));
    }
}
