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
    }
}
