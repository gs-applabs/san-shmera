using System.Net;
using System.Security.Cryptography;
using System.Text;
using Chronikologio.Core;
using Xunit;

namespace Chronikologio.Core.Tests;

public sealed class UpdateTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "chron-update-" + Guid.NewGuid().ToString("N"));
    private static readonly byte[] Installer = Encoding.UTF8.GetBytes("pretend installer " + new string('x', 5000));
    private static string Hash(byte[] b) => Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();

    public UpdateTests() => Directory.CreateDirectory(_dir);
    public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

    [Fact]
    public async Task PreCancelledDownloadDoesNotRequestOrLeaveInstaller()
    {
        var fake = new Fake();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new UpdateInstaller(new HttpClient(fake)).DownloadVerifiedAsync(Info(), _dir, ct: cancellation.Token));
        Assert.Equal(0, fake.Calls);
        Assert.Empty(Directory.GetFileSystemEntries(_dir));
    }

    [Fact]
    public async Task CancellationDuringChecksumRequestPropagatesAndLeavesNoInstaller()
    {
        using var cts = new CancellationTokenSource();
        var fake = new Fake { Reply = _ => { cts.Cancel(); throw new OperationCanceledException(cts.Token); } };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new UpdateInstaller(new HttpClient(fake)).DownloadVerifiedAsync(Info(), _dir, ct: cts.Token));
        Assert.Equal(1, fake.Calls);
        Assert.Empty(Directory.GetFileSystemEntries(_dir));
    }

    [Fact]
    public async Task OversizedChecksumIsRejectedBeforeInstallerRequest()
    {
        var fake = new Fake { Reply = _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Hash(Installer) + new string(' ', 4097)) } };
        var error = await Assert.ThrowsAsync<UpdateException>(() => new UpdateInstaller(new HttpClient(fake)).DownloadVerifiedAsync(Info(), _dir));
        Assert.Equal(UpdateFailure.NoHash, error.Failure);
        Assert.Equal(1, fake.Calls);
        Assert.Empty(Directory.GetFileSystemEntries(_dir));
    }

    private static string Release(string tag, bool draft = false, bool prerelease = false, string installerUrl = "", string hashUrl = "")
    {
        var baseUrl = $"https://github.com/{UpdateChecker.Repository}/releases/download/{tag}";
        installerUrl = installerUrl.Length > 0 ? installerUrl : $"{baseUrl}/ChronikologioSetup.exe";
        hashUrl = hashUrl.Length > 0 ? hashUrl : $"{baseUrl}/ChronikologioSetup.exe.sha256";
        return $$"""
        {"tag_name":"{{tag}}","draft":{{draft.ToString().ToLowerInvariant()}},"prerelease":{{prerelease.ToString().ToLowerInvariant()}},"html_url":"https://github.com/{{UpdateChecker.Repository}}/releases/tag/{{tag}}","body":"notes",
         "assets":[{"name":"ChronikologioSetup.exe","size":{{Installer.Length}},"browser_download_url":"{{installerUrl}}"},{"name":"ChronikologioSetup.exe.sha256","size":90,"browser_download_url":"{{hashUrl}}"}]}
        """;
    }

    private sealed class Fake : HttpMessageHandler
    {
        public Func<HttpRequestMessage, HttpResponseMessage> Reply = _ => new HttpResponseMessage(HttpStatusCode.NotFound);
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            var r = Reply(request);
            r.RequestMessage ??= request;
            return Task.FromResult(r);
        }
    }

    private static HttpResponseMessage Json(string json, string? etag = null)
    {
        var r = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        if (etag is not null) r.Headers.ETag = new System.Net.Http.Headers.EntityTagHeaderValue(etag);
        return r;
    }

    private UpdateChecker Checker(Fake fake) => new(new HttpClient(fake), Path.Combine(_dir, "state.json"));
    private static readonly Version Now = new(0, 8, 0);

    [Fact]
    public async Task ANewerReleaseIsOffered()
    {
        var fake = new Fake { Reply = _ => Json(Release("v0.9.0")) };
        var r = await Checker(fake).CheckAsync(Now);
        Assert.Equal(UpdateOutcome.Available, r.Outcome);
        Assert.Equal(new Version(0, 9, 0), r.Update!.Version);
        Assert.EndsWith("ChronikologioSetup.exe.sha256", r.Update.HashUrl);
    }

    [Fact]
    public async Task TheSameOrAnOlderVersionIsNotOffered()
    {
        Assert.Equal(UpdateOutcome.UpToDate, (await Checker(new Fake { Reply = _ => Json(Release("v0.8.0")) }).CheckAsync(new Version(0, 8, 0, 0), true)).Outcome);   // tag 0.8.0 = assembly 0.8.0.0
        Assert.Equal(UpdateOutcome.UpToDate, (await Checker(new Fake { Reply = _ => Json(Release("v0.7.3")) }).CheckAsync(Now, true)).Outcome);
    }

    [Fact]
    public void HeritageChannelNeverOffersLegacyInstaller()
    {
        var stable = Release("v2.1.0");
        var heritage = stable.Replace(UpdateChecker.InstallerName, UpdateChecker.HeritageInstallerName);
        var current = new Version(2, 0, 0);
        Assert.Equal(UpdateOutcome.NoInstaller, UpdateChecker.Parse(stable, current, UpdateChecker.HeritageInstallerName).Outcome);
        Assert.Equal(UpdateOutcome.Available, UpdateChecker.Parse(heritage, current, UpdateChecker.HeritageInstallerName).Outcome);
        Assert.Equal(UpdateOutcome.NoInstaller, UpdateChecker.Parse(heritage, current).Outcome);
        Assert.Equal(UpdateOutcome.NoInstaller, UpdateChecker.Parse(heritage.Replace(UpdateChecker.HeritageInstallerName + ".sha256", UpdateChecker.InstallerName + ".sha256"), current, UpdateChecker.HeritageInstallerName).Outcome);
        Assert.Equal(UpdateOutcome.NoInstaller, UpdateChecker.Parse(heritage, current, "../Other.exe").Outcome);
    }

    [Fact]
    public async Task HeritageCheckUsesItsOwnAssetSelection()
    {
        var fake = new Fake { Reply = _ => Json(Release("v2.1.0").Replace(UpdateChecker.InstallerName, UpdateChecker.HeritageInstallerName)) };
        var checker = new UpdateChecker(new HttpClient(fake), Path.Combine(_dir, "heritage-state.json"), UpdateChecker.HeritageInstallerName);
        var result = await checker.CheckAsync(new Version(2, 0, 0), true);
        Assert.Equal(UpdateOutcome.Available, result.Outcome);
        Assert.EndsWith(UpdateChecker.HeritageInstallerName, result.Update!.InstallerUrl);
    }

    private static string HeritageRelease(string tag,bool draft=false,bool pre=true)
        =>Release(tag,draft,pre).Replace(UpdateChecker.InstallerName,UpdateChecker.HeritageInstallerName);

    [Fact]
    public async Task HeritageReleaseListOrdersNumericPrereleasesAndIgnoresDraftsAndOtherChannel()
    {
        var fake=new Fake{Reply=req=>{
            Assert.Equal(UpdateChecker.HeritageApiUrl,req.RequestUri!.AbsoluteUri);
            return Json("["+string.Join(",",new[]{HeritageRelease("v2.0.0-alpha.3"),HeritageRelease("v2.0.0-alpha.10"),HeritageRelease("v2.0.0-rc.1",draft:true),Release("v3.0.0"),HeritageRelease("v2.0.0-alpha.2")})+"]");
        }};
        var checker=new UpdateChecker(new HttpClient(fake),Path.Combine(_dir,"preview.json"),UpdateChecker.HeritageInstallerName);
        var result=await checker.CheckHeritageAsync("2.0.0-alpha.2+abcdef",true);
        Assert.Equal(UpdateOutcome.Available,result.Outcome);
        Assert.Equal("v2.0.0-alpha.10",result.Update!.Tag);
        var downloader=new UpdateInstaller(new HttpClient(Server(Hash(Installer),Installer)),UpdateChecker.HeritageInstallerName);
        Assert.Equal(Hash(Installer),(await downloader.DownloadVerifiedAsync(result.Update,_dir)).Sha256);
    }

    [Fact]
    public async Task HeritageStableWinsAndNoDowngradeOrMixedAssetIsOffered()
    {
        var fake=new Fake{Reply=_=>Json("["+HeritageRelease("v2.0.0",pre:false)+","+HeritageRelease("v2.0.0-rc.9")+"]")};
        var checker=new UpdateChecker(new HttpClient(fake),Path.Combine(_dir,"preview.json"),UpdateChecker.HeritageInstallerName);
        Assert.Equal("v2.0.0",(await checker.CheckHeritageAsync("2.0.0-beta.1",true)).Update!.Tag);
        Assert.Equal(UpdateOutcome.UpToDate,(await checker.CheckHeritageAsync("2.0.0",true)).Outcome);
        var mixed=HeritageRelease("v2.1.0-alpha.1").Replace(UpdateChecker.HeritageInstallerName+".sha256",UpdateChecker.InstallerName+".sha256");
        fake.Reply=_=>Json("["+mixed+"]");
        Assert.Equal(UpdateOutcome.NoInstaller,(await checker.CheckHeritageAsync("2.0.0",true)).Outcome);
        Assert.Equal(UpdateOutcome.BadAnswer,(await checker.CheckHeritageAsync("invalid",true)).Outcome);
    }

    [Theory]
    [InlineData("v2.0.0-alpha.01")]
    [InlineData("v2.0.0-preview.1")]
    [InlineData("v2.0.0-rc.0")]
    [InlineData("v2.0.0-alpha.2+sha")]
    public void UnsupportedHeritageTagsRejected(string tag)=>Assert.False(HeritageVersion.TryParse(tag,out _));

    [Fact]
    public void DraftsAndPreReleasesAreIgnored()
    {
        Assert.Equal(UpdateOutcome.UpToDate, UpdateChecker.Parse(Release("v0.9.0", draft: true), Now).Outcome);
        Assert.Equal(UpdateOutcome.UpToDate, UpdateChecker.Parse(Release("v0.9.0", prerelease: true), Now).Outcome);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{\"tag_name\":\"hello\"}")]
    [InlineData("{}")]
    [InlineData("{\"tag_name\":123}")]
    [InlineData("{\"tag_name\":\"v0.9.0\",\"assets\":[42]}")]
    public void ABadAnswerIsReportedNotThrown(string json) => Assert.Equal(UpdateOutcome.BadAnswer, UpdateChecker.Parse(json, Now).Outcome);

    [Fact]
    public void AnInstallerFromAnotherPlaceIsNotAccepted()
    {
        Assert.Equal(UpdateOutcome.NoInstaller, UpdateChecker.Parse(Release("v0.9.0", installerUrl: "https://evil.example/ChronikologioSetup.exe"), Now).Outcome);
        Assert.Equal(UpdateOutcome.NoInstaller, UpdateChecker.Parse(Release("v0.9.0", hashUrl: "http://github.com/x/y/releases/download/v1/a.sha256"), Now).Outcome);
        Assert.Equal(UpdateOutcome.NoInstaller, UpdateChecker.Parse(Release("v0.9.0", installerUrl: $"https://github.com/other/repo/releases/download/v0.9.0/ChronikologioSetup.exe"), Now).Outcome);
        Assert.Equal(UpdateOutcome.NoInstaller, UpdateChecker.Parse("{\"tag_name\":\"v0.9.0\",\"assets\":[]}", Now).Outcome);
    }

    /// <summary>
    /// The bug of 1.2.0 and older: the account was renamed to gs-applabs, GitHub answered with the new addresses and the program accepted only the old ones,
    /// so every update said "cannot be verified". The literal addresses are written here on purpose.
    /// </summary>
    [Theory]
    [InlineData("gs-applabs")]
    [InlineData("giorstergiopoulos-design")]
    public void TheReleaseAddressesOfTheRenamedAccountAreAccepted(string owner)
    {
        var url = $"https://github.com/{owner}/san-shmera/releases/download/v9.9.9/ChronikologioSetup.exe";
        var result = UpdateChecker.Parse(Release("v9.9.9", installerUrl: url, hashUrl: url + ".sha256"), Now);
        Assert.Equal(UpdateOutcome.Available, result.Outcome);
        Assert.False(UpdateChecker.IsTrustedDownloadUrl($"https://github.com/{owner}/other-repo/releases/download/v9.9.9/ChronikologioSetup.exe"));
        Assert.False(UpdateChecker.IsTrustedDownloadUrl($"https://github.com/{owner}-evil/san-shmera/releases/download/v9.9.9/ChronikologioSetup.exe"));
    }

    [Fact]
    public void InstallerAndHashMustBelongToTheExactReleaseAndAsset()
    {
        var root = $"https://github.com/{UpdateChecker.Repository}/releases/download/";
        Assert.Equal(UpdateOutcome.NoInstaller, UpdateChecker.Parse(Release("v0.9.0", installerUrl: root + "v0.8.0/ChronikologioSetup.exe"), Now).Outcome);
        Assert.Equal(UpdateOutcome.NoInstaller, UpdateChecker.Parse(Release("v0.9.0", hashUrl: root + "v0.9.0/Other.exe.sha256"), Now).Outcome);
        Assert.Equal(UpdateOutcome.NoInstaller, UpdateChecker.Parse(Release("v0.9.0", installerUrl: root + "v0.9.0/ChronikologioSetup.exe?x=1"), Now).Outcome);
    }

    [Fact]
    public void InvalidCachedStateIsBoundedAndNullFieldsAreNormalized()
    {
        var file = Path.Combine(_dir, "state.json");
        File.WriteAllText(file, "{\"ETag\":null,\"CachedJson\":null,\"SkippedTag\":null}");
        var state = UpdateState.Load(file);
        Assert.Empty(state.ETag);
        Assert.Empty(state.CachedJson);
        Assert.Empty(state.SkippedTag);
        using (var stream = File.Create(file)) stream.SetLength(17L * 1024 * 1024);
        Assert.Empty(UpdateState.Load(file).CachedJson);
        new UpdateState { ETag = "test" }.Save(file);
        Assert.Equal("test", UpdateState.Load(file).ETag);
        Assert.Empty(Directory.GetFiles(_dir, "*.tmp"));
    }

    [Fact]
    public async Task ParallelDownloadsDoNotOverwriteOrDeleteEachOther()
    {
        var first = new UpdateInstaller(new HttpClient(Server(Hash(Installer), Installer)));
        var second = new UpdateInstaller(new HttpClient(Server(Hash(Installer), Installer)));
        var paths = await Task.WhenAll(first.DownloadAsync(Info(), _dir), second.DownloadAsync(Info(), _dir));
        Assert.NotEqual(paths[0], paths[1]);
        foreach (var path in paths) Assert.Equal(Installer, File.ReadAllBytes(path));
        var invalid = new UpdateInstaller(new HttpClient(Server(Hash(new byte[] { 0 }), Installer)));
        await Assert.ThrowsAsync<UpdateException>(() => invalid.DownloadAsync(Info(), _dir));
        Assert.Equal(2, Directory.GetDirectories(_dir, "download-*").Length);
        foreach (var path in paths) Assert.True(File.Exists(path));
        Assert.Empty(Directory.GetFiles(_dir, "*.part", SearchOption.AllDirectories));
    }

    [Fact]
    public void TheDownloadLimitLeavesRoomForTheInstaller() => Assert.True(UpdateInstaller.MaxInstallerBytes >= 600L * 1024 * 1024);

    [Fact]
    public async Task NoNetworkIsAnAnswerAndTheNextTryMayComeSoon()
    {
        var fake = new Fake { Reply = _ => throw new HttpRequestException("offline") };
        var checker = Checker(fake);
        Assert.Equal(UpdateOutcome.NoNetwork, (await checker.CheckAsync(Now)).Outcome);
        fake.Reply = _ => Json(Release("v0.9.0"));
        Assert.Equal(UpdateOutcome.Available, (await checker.CheckAsync(Now)).Outcome);   // the failed try did not start the 24 hours
    }

    [Fact]
    public async Task ARateLimitedServerIsNoNetworkAndATimeoutToo()
    {
        Assert.Equal(UpdateOutcome.NoNetwork, (await Checker(new Fake { Reply = _ => new HttpResponseMessage(HttpStatusCode.Forbidden) }).CheckAsync(Now)).Outcome);
        Assert.Equal(UpdateOutcome.NoNetwork, (await Checker(new Fake { Reply = _ => throw new TaskCanceledException("timeout") }).CheckAsync(Now)).Outcome);
    }

    [Fact]
    public async Task ItAsksOnlyOnceADayUnlessTheUserAsks()
    {
        var fake = new Fake { Reply = _ => Json(Release("v0.9.0")) };
        var checker = Checker(fake);
        var t0 = new DateTime(2026, 11, 11, 10, 0, 0, DateTimeKind.Utc);
        Assert.Equal(UpdateOutcome.Available, (await checker.CheckAsync(Now, false, t0)).Outcome);
        Assert.Equal(UpdateOutcome.TooSoon, (await checker.CheckAsync(Now, false, t0.AddHours(3))).Outcome);
        Assert.Equal(1, fake.Calls);
        Assert.Equal(UpdateOutcome.Available, (await checker.CheckAsync(Now, true, t0.AddHours(3))).Outcome);   // by hand: no waiting
        Assert.Equal(UpdateOutcome.Available, (await checker.CheckAsync(Now, false, t0.AddHours(30))).Outcome);
    }

    [Fact]
    public async Task TheEtagGivesTheCachedAnswerWhenNothingChanged()
    {
        var fake = new Fake { Reply = _ => Json(Release("v0.9.0"), "\"abc\"") };
        var checker = Checker(fake);
        await checker.CheckAsync(Now, true);
        fake.Reply = req => req.Headers.TryGetValues("If-None-Match", out var v) && v.Single() == "\"abc\"" ? new HttpResponseMessage(HttpStatusCode.NotModified) : Json("{}");
        var again = await checker.CheckAsync(Now, true);
        Assert.Equal(UpdateOutcome.Available, again.Outcome);
    }

    [Fact]
    public async Task ASkippedVersionIsNotOfferedAgainButAManualCheckShowsIt()
    {
        var fake = new Fake { Reply = _ => Json(Release("v0.9.0")) };
        var checker = Checker(fake);
        checker.Skip("v0.9.0");
        Assert.Equal(UpdateOutcome.Skipped, (await checker.CheckAsync(Now, false, DateTime.UtcNow.AddDays(-3))).Outcome);
        Assert.Equal(UpdateOutcome.Available, (await checker.CheckAsync(Now, true)).Outcome);
    }

    [Fact]
    public async Task MalformedReleaseDoesNotPoisonAutomaticCheckOrEtag()
    {
        var fake=new Fake{Reply=_=>Json("{\"tag_name\":123}","\"bad\"")};
        var checker=Checker(fake);
        Assert.Equal(UpdateOutcome.BadAnswer,(await checker.CheckAsync(Now)).Outcome);
        fake.Reply=req=>{
            Assert.False(req.Headers.Contains("If-None-Match"));
            return Json(Release("v0.9.0"));
        };
        Assert.Equal(UpdateOutcome.Available,(await checker.CheckAsync(Now)).Outcome);
        Assert.Equal(2,fake.Calls);
    }

    [Fact]
    public async Task FutureCacheTimestampDoesNotSuppressChecks()
    {
        var fake=new Fake{Reply=_=>Json(Release("v0.9.0"))};
        var checker=Checker(fake);
        var now=DateTime.UtcNow;
        Assert.Equal(UpdateOutcome.Available,(await checker.CheckAsync(Now,true,now.AddDays(2))).Outcome);
        Assert.Equal(UpdateOutcome.Available,(await checker.CheckAsync(Now,false,now)).Outcome);
    }

    [Fact]
    public async Task UnexpectedMetadataEndpointIsRejected()
    {
        var fake=new Fake{Reply=_=>{
            var response=Json(Release("v0.9.0"));
            response.RequestMessage=new HttpRequestMessage(HttpMethod.Get,"https://example.invalid/releases");
            return response;
        }};
        Assert.Equal(UpdateOutcome.BadAnswer,(await Checker(fake).CheckAsync(Now)).Outcome);
    }

    [Fact]
    public void AmbiguousReleaseMetadataAndAssetNamesAreRejected()
    {
        var release=Release("v0.9.0");
        Assert.Equal(UpdateOutcome.BadAnswer,UpdateChecker.Parse(release.Replace("\"tag_name\":","\"tag_name\":\"v0.8.0\",\"tag_name\":"),Now).Outcome);
        Assert.Equal(UpdateOutcome.BadAnswer,UpdateChecker.Parse(release.Replace("\"name\":\"ChronikologioSetup.exe\"","\"name\":\"other.exe\",\"name\":\"ChronikologioSetup.exe\""),Now).Outcome);
        var assets=System.Text.Json.JsonDocument.Parse(release);
        var first=assets.RootElement.GetProperty("assets")[0].GetRawText();
        Assert.Equal(UpdateOutcome.BadAnswer,UpdateChecker.Parse(release.Replace("\"assets\":[","\"assets\":["+first+","),Now).Outcome);
        Assert.Equal(UpdateOutcome.BadAnswer,UpdateChecker.Parse(release.Replace("\"size\":"+Installer.Length,"\"size\":-1"),Now).Outcome);
    }

    // ---- download and verification

    private static UpdateInfo Info(string tag = "v0.9.0") => new(tag, new Version(0, 9, 0), "page",
        $"https://github.com/{UpdateChecker.Repository}/releases/download/{tag}/ChronikologioSetup.exe",
        $"https://github.com/{UpdateChecker.Repository}/releases/download/{tag}/ChronikologioSetup.exe.sha256", "", Installer.Length);

    private static Fake Server(string hashFile, byte[] installer) => new()
    {
        Reply = req => req.RequestUri!.AbsolutePath.EndsWith(".sha256", StringComparison.Ordinal)
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(hashFile) }
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(installer) }
    };

    private static UpdateInfo HeritageInfo()
    {
        var info = Info();
        return info with { InstallerUrl = info.InstallerUrl.Replace(UpdateChecker.InstallerName, UpdateChecker.HeritageInstallerName),
            HashUrl = info.HashUrl.Replace(UpdateChecker.InstallerName, UpdateChecker.HeritageInstallerName) };
    }

    [Fact]
    public async Task MatchingHashDoesNotOverrideWrongDeclaredSize()
    {
        var installer=new UpdateInstaller(new HttpClient(Server(Hash(Installer),Installer)));
        var error=await Assert.ThrowsAsync<UpdateException>(()=>installer.DownloadVerifiedAsync(Info() with {Size=Installer.Length+1},_dir));
        Assert.Equal(UpdateFailure.BadSize,error.Failure);
        Assert.Empty(Directory.GetFiles(_dir,"*",SearchOption.AllDirectories));
    }

    [Fact]
    public async Task OversizedMetadataIsRejectedBeforeNetworkOrDisk()
    {
        var fake=Server(Hash(Installer),Installer);
        var installer=new UpdateInstaller(new HttpClient(fake));
        var error=await Assert.ThrowsAsync<UpdateException>(()=>installer.DownloadVerifiedAsync(Info() with {Size=UpdateInstaller.MaxInstallerBytes+1},_dir));
        Assert.Equal(UpdateFailure.TooLarge,error.Failure);
        Assert.Equal(0,fake.Calls);
        Assert.Empty(Directory.GetFileSystemEntries(_dir));
    }

    [Fact]
    public async Task HeritageDownloadUsesExactAssetAndHash()
    {
        var fake = Server(Hash(Installer), Installer);
        var downloader = new UpdateInstaller(new HttpClient(fake), UpdateChecker.HeritageInstallerName);
        var download = await downloader.DownloadVerifiedAsync(HeritageInfo(), _dir);
        Assert.Equal(UpdateChecker.HeritageInstallerName, Path.GetFileName(download.Path));
        Assert.Equal(Hash(Installer), download.Sha256);
        Assert.Equal(Installer, File.ReadAllBytes(download.Path));
        Assert.Equal(2, fake.Calls);
        var legacy = await Assert.ThrowsAsync<UpdateException>(() => downloader.DownloadAsync(Info(), _dir));
        Assert.Equal(UpdateFailure.Untrusted, legacy.Failure);
        Assert.Equal(2, fake.Calls);
        var mixed = HeritageInfo() with { HashUrl = Info().HashUrl };
        Assert.Equal(UpdateFailure.Untrusted, (await Assert.ThrowsAsync<UpdateException>(() => downloader.DownloadAsync(mixed, _dir))).Failure);
        Assert.Equal(2, fake.Calls);
    }

    [Fact]
    public async Task HeritageHashMismatchAndEmptyPayloadAreRejected()
    {
        var wrong = new UpdateInstaller(new HttpClient(Server(Hash(new byte[] { 1 }), Installer)), UpdateChecker.HeritageInstallerName);
        Assert.Equal(UpdateFailure.HashMismatch, (await Assert.ThrowsAsync<UpdateException>(() => wrong.DownloadAsync(HeritageInfo(), _dir))).Failure);
        var empty = new UpdateInstaller(new HttpClient(Server(Hash(Array.Empty<byte>()), Array.Empty<byte>())), UpdateChecker.HeritageInstallerName);
        Assert.Equal(UpdateFailure.BadSize, (await Assert.ThrowsAsync<UpdateException>(() => empty.DownloadAsync(HeritageInfo(), _dir))).Failure);
        Assert.Empty(Directory.GetFiles(_dir, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task AnInstallerWithTheRightHashIsKept()
    {
        var path = await new UpdateInstaller(new HttpClient(Server(Hash(Installer) + " *ChronikologioSetup.exe\n", Installer))).DownloadAsync(Info(), _dir);
        Assert.True(File.Exists(path));
        Assert.Equal(Installer, File.ReadAllBytes(path));
        Assert.False(File.Exists(path + ".part"));
    }

    [Fact]
    public async Task AnInstallerWithAWrongHashIsDeletedAndNeverRuns()
    {
        var other = Hash(Encoding.UTF8.GetBytes("something else"));
        var ex = await Assert.ThrowsAsync<UpdateException>(() => new UpdateInstaller(new HttpClient(Server(other, Installer))).DownloadAsync(Info(), _dir));
        Assert.Equal(UpdateFailure.HashMismatch, ex.Failure);
        Assert.Empty(Directory.GetFiles(_dir, "ChronikologioSetup*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task WithoutAReadableHashNothingIsDownloaded()
    {
        var ex = await Assert.ThrowsAsync<UpdateException>(() => new UpdateInstaller(new HttpClient(Server("garbage", Installer))).DownloadAsync(Info(), _dir));
        Assert.Equal(UpdateFailure.NoHash, ex.Failure);
        Assert.Empty(Directory.GetFiles(_dir, "ChronikologioSetup*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task AnUntrustedAddressIsRefusedBeforeAnyRequest()
    {
        var fake = Server(Hash(Installer), Installer);
        var bad = Info() with { InstallerUrl = "https://example.com/ChronikologioSetup.exe" };
        var ex = await Assert.ThrowsAsync<UpdateException>(() => new UpdateInstaller(new HttpClient(fake)).DownloadAsync(bad, _dir));
        Assert.Equal(UpdateFailure.Untrusted, ex.Failure);
        Assert.Equal(0, fake.Calls);
    }

    [Fact]
    public async Task ARedirectToAnotherHostIsRefused()
    {
        var fake = new Fake
        {
            Reply = req => req.RequestUri!.AbsolutePath.EndsWith(".sha256", StringComparison.Ordinal)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Hash(Installer)) }
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Installer), RequestMessage = new HttpRequestMessage(HttpMethod.Get, "https://evil.example/x.exe") }
        };
        var ex = await Assert.ThrowsAsync<UpdateException>(() => new UpdateInstaller(new HttpClient(fake)).DownloadAsync(Info(), _dir));
        Assert.Equal(UpdateFailure.Untrusted, ex.Failure);
        Assert.Empty(Directory.GetFiles(_dir, "ChronikologioSetup*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task ANetworkErrorWhileDownloadingIsReportedAndLeavesNothing()
    {
        var fake = new Fake { Reply = req => req.RequestUri!.AbsolutePath.EndsWith(".sha256", StringComparison.Ordinal) ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Hash(Installer)) } : throw new HttpRequestException("cut") };
        var ex = await Assert.ThrowsAsync<UpdateException>(() => new UpdateInstaller(new HttpClient(fake)).DownloadAsync(Info(), _dir));
        Assert.Equal(UpdateFailure.Network, ex.Failure);
        Assert.Empty(Directory.GetFiles(_dir, "ChronikologioSetup*", SearchOption.AllDirectories));
    }

    [Theory]
    [InlineData("e2b85a555cfaea30f33e6c44d54ab85f660a76649d7b6732c5174aa02807cfcc *ChronikologioSetup.exe", true)]
    [InlineData("E2B85A555CFAEA30F33E6C44D54AB85F660A76649D7B6732C5174AA02807CFCC", true)]
    [InlineData("tooshort", false)]
    [InlineData("", false)]
    [InlineData("zzb85a555cfaea30f33e6c44d54ab85f660a76649d7b6732c5174aa02807cfcc", false)]
    public void TheHashFileIsReadStrictly(string text, bool ok) => Assert.Equal(ok, UpdateInstaller.ParseHash(text) is not null);

    [Fact]
    public async Task RedirectIsRejectedBeforeRequestingUntrustedHost()
    {
        var fake = new Fake { Reply = req =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.Redirect);
            response.Headers.Location = new Uri("https://raw.githubusercontent.com/other/project/main/hash");
            return response;
        } };
        var ex = await Assert.ThrowsAsync<UpdateException>(() => new UpdateInstaller(new HttpClient(fake)).DownloadAsync(Info(), _dir));
        Assert.Equal(UpdateFailure.Untrusted, ex.Failure);
        Assert.Equal(1, fake.Calls);
    }

    [Fact]
    public async Task AlteredDownloadCannotReachSignatureOrShell()
    {
        var download = await new UpdateInstaller(new HttpClient(Server(Hash(Installer), Installer))).DownloadVerifiedAsync(Info(), _dir);
        File.WriteAllText(download.Path, "changed");
        var invoked = false;
        Assert.False(UpdateInstaller.LaunchVerified(download, _ => { invoked = true; return SignatureState.Invalid; }));
        Assert.False(invoked);
    }

    [Fact]
    public void PruningLeavesRecentAndUnexpectedFilesUntouched()
    {
        var now = DateTime.UtcNow;
        string Make(bool old, bool unexpected)
        {
            var dir = Directory.CreateDirectory(Path.Combine(_dir, "download-" + Guid.NewGuid().ToString("N")));
            var file = Path.Combine(dir.FullName, UpdateChecker.InstallerName);
            File.WriteAllText(file, "test");
            if (unexpected) File.WriteAllText(Path.Combine(dir.FullName, "personal.txt"), "keep");
            File.SetLastWriteTimeUtc(file, now.AddDays(old ? -35 : -1));
            Directory.SetLastWriteTimeUtc(dir.FullName, now.AddDays(old ? -35 : -1));
            return file;
        }
        var stale = Make(true,false); var recent = Make(false,false); var personal = Make(true,true);
        Assert.Equal(1, UpdateInstaller.PruneOldDownloads(_dir, now));
        Assert.False(File.Exists(stale));
        Assert.True(File.Exists(recent)); Assert.True(File.Exists(personal));
    }

    [Fact]
    public async Task HeritageLaunchRejectsWrongChannelAndInvalidSignature()
    {
        var legacy = await new UpdateInstaller(new HttpClient(Server(Hash(Installer), Installer))).DownloadVerifiedAsync(Info(), _dir);
        var heritage = await new UpdateInstaller(new HttpClient(Server(Hash(Installer), Installer)), UpdateChecker.HeritageInstallerName).DownloadVerifiedAsync(HeritageInfo(), _dir);
        var log = Path.Combine(_dir, "heritage-launch.log");
        var calls = 0;
        SignatureState Invalid(string _) { calls++; return SignatureState.Invalid; }
        Assert.False(UpdateInstaller.LaunchVerified(legacy, Invalid, UpdateChecker.HeritageInstallerName, log));
        Assert.Equal(0, calls);
        Assert.False(UpdateInstaller.LaunchVerified(heritage, Invalid, UpdateChecker.HeritageInstallerName, log));
        Assert.Equal(1, calls);
        File.WriteAllText(heritage.Path, "tampered");
        Assert.False(UpdateInstaller.LaunchVerified(heritage, Invalid, UpdateChecker.HeritageInstallerName, log));
        Assert.Equal(1, calls);
        Assert.Contains("wrong installer channel", File.ReadAllText(log));
    }

    [Fact]
    public void AnInvalidSignatureStopsTheLaunch()
    {
        var file = Path.Combine(_dir, "ChronikologioSetup.exe");
        File.WriteAllText(file, "x");
        Assert.False(UpdateInstaller.Launch(file, _ => SignatureState.Invalid));   // refused: no process is started
    }

    [Fact]
    public void AnUnsignedFileIsNotTreatedAsSigned()
    {
        var file = Path.Combine(_dir, "plain.exe");
        File.WriteAllText(file, "not a program");
        Assert.NotEqual(SignatureState.Valid, Authenticode.Check(file));
    }

    [Fact]
    public void TagsAndAssemblyVersionsAreComparedAsMajorMinorBuild()
    {
        Assert.True(UpdateChecker.TryParseTag("v0.9.0", out var v));
        Assert.Equal(UpdateChecker.Norm(new Version(0, 9, 0, 0)), UpdateChecker.Norm(v));
        Assert.False(UpdateChecker.TryParseTag("latest", out _));
    }
}
