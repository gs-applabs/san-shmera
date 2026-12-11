using Chronikologio.Core;
using Xunit;

namespace Chronikologio.Core.Tests;

public class OneClickUpdateTests
{
    [Fact]
    public void TheSetupRunsQuietlyClosesTheProgramAndOpensItAgain()
    {
        var arguments = UpdateInstaller.UnattendedArguments(@"C:\a folder\install.log");
        foreach (var flag in new[] { "/SILENT", "/CLOSEAPPLICATIONS", "/RELAUNCH=1", "/NORESTART" })
            Assert.Contains(flag, arguments.Split(' '));
        Assert.Contains("/LOG=\"C:\\a folder\\install.log\"", arguments);
    }

    [Theory]
    [InlineData("https://github.com/gs-applabs/san-shmera/releases/tag/v2.0.0", true)]
    [InlineData("https://github.com/giorstergiopoulos-design/san-shmera/releases/tag/v2.0.0", true)]
    [InlineData("https://github.com/someone-else/san-shmera/releases/tag/v2.0.0", false)]
    [InlineData("http://github.com/gs-applabs/san-shmera/releases/tag/v2.0.0", false)]
    [InlineData("https://github.com.evil.test/gs-applabs/san-shmera/releases/tag/v2.0.0", false)]
    [InlineData("", false)]
    public void OnlyOurReleasePageIsOpened(string url, bool trusted) => Assert.Equal(trusted, UpdateChecker.IsTrustedReleasePage(url));
}
