using Chronikologio.Core;
using Xunit;

namespace Chronikologio.Core.Tests;

public sealed class GenealogyConnectionTests
{
    [Fact]
    public void LongRecordedPathKeepsTrueDistanceAndBoundsDisplayedPrefix()
    {
        int count=GenealogyConnection.MaximumDisplayedHops+4;
        var doc=GedcomPreview.Parse("0 HEAD\n1 GEDC\n2 VERS 7.0\n"+
            string.Concat(Enumerable.Range(1,count).Select(i=>$"0 @I{i}@ INDI\n1 NAME Synthetic /{i}/\n"))+
            string.Concat(Enumerable.Range(1,count-1).Select(i=>$"0 @F{i}@ FAM\n1 HUSB @I{i}@\n1 CHIL @I{i+1}@\n"))+"0 TRLR\n");
        var result=GenealogyConnection.Find(doc,"@I1@",$"@I{count}@");
        Assert.True(result.Found);
        Assert.Equal(count-1,result.Distance);
        Assert.Equal(GenealogyConnection.MaximumDisplayedHops,result.Hops.Count);
        Assert.Equal("@I1@",result.Hops[0].From.Id);
        Assert.Equal($"@I{GenealogyConnection.MaximumDisplayedHops+1}@",result.Hops[^1].To.Id);
        Assert.NotEqual($"@I{count}@",result.Hops[^1].To.Id);
    }

    [Fact]
    public void ShortestRecordedMembershipPathAndDisconnectedPeople()
    {
        var doc=GedcomPreview.Parse("0 HEAD\n1 GEDC\n2 VERS 7.0\n"+
            string.Concat(Enumerable.Range(1,5).Select(i=>$"0 @I{i}@ INDI\n1 NAME Synthetic /{i}/\n"))+
            "0 @F1@ FAM\n1 HUSB @I1@\n1 CHIL @I2@\n1 CHIL @I3@\n0 @F2@ FAM\n1 HUSB @I3@\n1 CHIL @I4@\n0 TRLR\n");
        var r=GenealogyConnection.Find(doc,"@I2@","@I4@");
        Assert.True(r.Found);Assert.Equal(2,r.Distance);
        Assert.Equal(new[]{"@F1@","@F2@"},r.Hops.Select(h=>h.FamilyId));
        Assert.False(r.Hops[0].FromParent);Assert.False(r.Hops[0].ToParent);
        Assert.True(r.Hops[1].FromParent);Assert.False(r.Hops[1].ToParent);
        Assert.False(GenealogyConnection.Find(doc,"@I1@","@I5@").Found);
        Assert.Equal(0,GenealogyConnection.Find(doc,"@I1@","@I1@").Distance);
    }
}
