using Chronikologio.Core;
using Xunit;

namespace Chronikologio.Core.Tests;

public sealed class GenealogyReviewTests
{
    private static GedcomPreview.Document Parse(string body) => GedcomPreview.Parse("0 HEAD\n1 GEDC\n2 VERS 7.0\n" + body + "0 TRLR\n");
    private static string Person(string id, string name, string birth = "") =>
        $"0 @{id}@ INDI\n1 NAME {name}\n" + (birth.Length > 0 ? $"1 BIRT\n2 DATE {birth}\n" : "");
    private static string[] Ids(GenealogyReview.Finding f) => f.People.Select(p => p.Id).ToArray();

    [Fact]
    public void SameNameAndBirthIsReportedDespiteAccentsCaseAndSpacing()
    {
        var report = GenealogyReview.Build(Parse(Person("I1", "Γιώργος  /Παπάς/", "1900") + Person("I2", "ΓΙΩΡΓΟΣ /ΠΑΠΑΣ/", "1900")));
        var finding = Assert.Single(report.Findings, f => f.Kind == GenealogyReview.Kind.SameNameAndBirth);
        Assert.Equal(["@I1@", "@I2@"], Ids(finding));
    }

    [Fact]
    public void NamesakesWithDifferentBirthsAreNotSuspects()
    {
        var report = GenealogyReview.Build(Parse(Person("I1", "Νίκος /Α/", "1900") + Person("I2", "Νίκος /Α/", "1950")));
        Assert.DoesNotContain(report.Findings, f => f.Kind is GenealogyReview.Kind.SameName or GenealogyReview.Kind.SameNameAndBirth);
    }

    [Fact]
    public void ANamesakeWithoutABirthStaysOpen()
    {
        var report = GenealogyReview.Build(Parse(Person("I1", "Νίκος /Α/", "1900") + Person("I2", "Νίκος /Α/")));
        Assert.Single(report.Findings, f => f.Kind == GenealogyReview.Kind.SameName);
    }

    [Fact]
    public void ChildOfTwoFamiliesAndUnlinkedPeopleAreReported()
    {
        var report = GenealogyReview.Build(Parse(Person("I1", "A") + Person("I2", "B") + Person("I3", "C") + Person("I4", "D") +
            "0 @F1@ FAM\n1 HUSB @I1@\n1 CHIL @I3@\n0 @F2@ FAM\n1 HUSB @I2@\n1 CHIL @I3@\n"));
        Assert.Equal(["@I3@"], Ids(Assert.Single(report.Findings, f => f.Kind == GenealogyReview.Kind.SeveralParentFamilies)));
        Assert.Equal(["@I4@"], Ids(Assert.Single(report.Findings, f => f.Kind == GenealogyReview.Kind.NoFamily)));
        Assert.Equal(2, report.Total);
    }

    [Fact]
    public void TheListIsBoundedButTheTotalIsKept()
    {
        var report = GenealogyReview.Build(Parse(string.Concat(Enumerable.Range(1, 600).Select(i => Person("I" + i, "P" + i)))));
        Assert.Equal(GenealogyReview.MaximumFindings, report.Findings.Count);
        Assert.Equal(600, report.Total);
    }
}
