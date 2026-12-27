using Chronikologio.Core;
using Xunit;

namespace Chronikologio.Core.Tests;

public sealed class AtlasRevisionReviewTests
{
    [Fact]
    public void RetainedRealReviewIsProjectedWithoutReplacementApproval()
    {
        var r=AtlasRevisionReview.Load();
        Assert.Equal(31,r.Rows.Length);
        Assert.False(r.ReplacementApproved);
        Assert.False(r.PublicReleaseApproved);
        Assert.Equal(AtlasRevisionReview.BaselineSha256,r.OldSha256);
        Assert.All(r.Rows,x=>Assert.False(x.ReplacementApproved));
        var disputed=Assert.Single(r.Rows.Where(x=>x.Id=="30223"));
        Assert.Null(disputed.OldPoint);
        Assert.NotNull(disputed.NewPoint);
        Assert.True(disputed.PointChanged);
        Assert.Equal("coordinate-deferred",disputed.Status);
        Assert.Contains(r.Rows,x=>x.DistanceKm>200);
        var dir=AppContext.BaseDirectory;
        while(dir is not null&&!Directory.Exists(Path.Combine(dir,"source-evidence")))dir=Path.GetDirectoryName(dir);
        Assert.NotNull(dir);
        var original=File.ReadAllBytes(Path.Combine(dir!,"source-evidence","atlas-46846462659","records.json"));
        Assert.Equal(AtlasRevisionReview.EvidenceSha256,Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(original)).ToLowerInvariant());
        using var doc=System.Text.Json.JsonDocument.Parse(original);
        foreach(var source in doc.RootElement.GetProperty("records").EnumerateArray())
        {
            var id=source.GetProperty("id").GetString();
            var row=Assert.Single(r.Rows.Where(x=>x.Id==id));
            Assert.Equal(source.GetProperty("oldTitle").GetString(),row.OldTitle);
            Assert.Equal(source.GetProperty("newTitle").GetString(),row.NewTitle);
            Assert.Equal(source.GetProperty("changedFields").EnumerateArray().Select(x=>x.GetString()),row.Fields);
        }
    }
}
