using Chronikologio.Core;
using Xunit;
namespace Chronikologio.Core.Tests;
public sealed class AuthorityReviewTests
{
    [Fact]
    public void PinnedActualEvidencePreservesConflictingDatesAndPrecision()
    {
        DirectoryInfo? directory=new(AppContext.BaseDirectory);
        string? path=null;
        while(directory is not null)
        {
            var candidate=Path.Combine(directory.FullName,"source-evidence","giga2-46505903627","authority-candidates.json");
            if(File.Exists(candidate)){path=candidate;break;}
            directory=directory.Parent;
        }
        Assert.NotNull(path);
        var review=AuthorityReview.ReadPinned(path!);
        Assert.Equal(5,review.People.Count);
        var aristotle=Assert.Single(review.Search("Q868"));
        Assert.Equal("Αριστοτέλης",aristotle.Greek);
        Assert.Equal(aristotle,Assert.Single(review.NameCandidates("ΑΡΙΣΤΟΤΕΛΗΣ")));
        Assert.Equal(aristotle,Assert.Single(review.Search("Aristotle")));
        var births=aristotle.Claims.Where(c=>c.Property=="P569").ToArray();
        Assert.Equal(2,births.Length);
        Assert.Contains(births,c=>c.Rank=="preferred"&&c.Precision==9&&c.Value.StartsWith("-0384"));
        Assert.Contains(births,c=>c.Rank=="normal"&&c.Value.StartsWith("-0383"));
        Assert.All(births,c=>Assert.NotEmpty(c.Calendar));
        Assert.Empty(review.NameCandidates("Αριστο"));
        Assert.Empty(review.Search("nonexistent-fixture"));
        var temp=Path.GetTempFileName();
        try{
            File.WriteAllText(temp,"[]");Assert.Throws<InvalidDataException>(()=>AuthorityReview.ReadPinned(temp));
            Assert.Same(review,review.WithOptionalPinnedExpansion(temp,out var warning));Assert.NotNull(warning);
        }
        finally{File.Delete(temp);}
    }
    [Fact]
    public void DuplicateFieldsAndNonhumanEntitiesRejected()
    {
        Assert.Throws<InvalidDataException>(()=>AuthorityReview.Parse(System.Text.Encoding.UTF8.GetBytes("[{\"id\":\"Q1\",\"id\":\"Q2\"}]")));
        Assert.Throws<InvalidDataException>(()=>AuthorityReview.Parse(System.Text.Encoding.UTF8.GetBytes("[{\"id\":\"Q1\",\"revision\":1,\"labels\":{\"en\":\"Fixture\"},\"claims\":{}}]")));
    }
}
