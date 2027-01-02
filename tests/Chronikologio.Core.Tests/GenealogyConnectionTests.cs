using Chronikologio.Core;
using Xunit;

namespace Chronikologio.Core.Tests;

public sealed class GenealogyConnectionTests
{
    [Fact]
    public void SessionNotesAreBoundedSeparateAndCleared()
    {
        var notes=new GenealogySessionNotebook();
        Assert.True(notes.TrySet("@I1@","Check the recorded birth date"));
        Assert.Equal("Check the recorded birth date",notes.Get("@I1@"));
        Assert.Empty(notes.Get("@I2@"));
        Assert.False(notes.TrySet("@I1@",new string('x',GenealogySessionNotebook.MaxTextLength+1)));
        for(int i=1;i<GenealogySessionNotebook.MaxNotes;i++)Assert.True(notes.TrySet("fixture-"+i,"note"));
        Assert.False(notes.TrySet("extra","note"));
        Assert.True(notes.TrySet("@I1@",""));
        Assert.True(notes.TrySet("extra","note"));
        notes.Clear();Assert.Equal(0,notes.Count);Assert.Empty(notes.Get("extra"));
    }

    [Fact]
    public void EvidenceLinksArePrivateBoundedAndRejectedAtomically()
    {
        var notes=new GenealogySessionNotebook();
        var url="https://example.invalid/archive/1";
        Assert.True(notes.TrySet("@I1@","Source to review",new[]{url,url}));
        Assert.Equal(url,Assert.Single(notes.GetEvidence("@I1@")));
        Assert.Empty(notes.GetEvidence("@I2@"));
        foreach(var invalid in new[]{"file:///private.txt","http://example.invalid/a","https://user:pass@example.invalid/a","https://example.invalid:8443/a"})
        {
            Assert.False(notes.TrySet("@I1@","replacement",new[]{invalid}));
            Assert.Equal("Source to review",notes.Get("@I1@"));
            Assert.Equal(url,Assert.Single(notes.GetEvidence("@I1@")));
        }
        Assert.False(notes.TrySet("@I1@","replacement",Enumerable.Range(1,9).Select(i=>url+i)));
        Assert.True(notes.TrySet("@I2@","",new[]{url}));
        Assert.Equal(2,notes.Count);
        Assert.True(notes.TrySet("@I1@",""));
        Assert.Empty(notes.GetEvidence("@I1@"));
        notes.Clear();Assert.Empty(notes.GetEvidence("@I2@"));Assert.Equal(0,notes.Count);
    }

    [Fact]
    public void NotebookOverviewSearchesActualNotesAndLinksWithoutLeakingOrphanRecords()
    {
        var doc=GedcomPreview.Parse("0 HEAD\n1 GEDC\n2 VERS 7.0\n0 @I1@ INDI\n1 NAME Γιώργος /Δοκιμή/\n0 @I2@ INDI\n1 NAME Άννα /Δοκιμή/\n0 @I3@ INDI\n1 NAME Other\n0 TRLR\n");
        var notes=new GenealogySessionNotebook();
        Assert.True(notes.TrySet("@I1@","Ελέγξτε την ημερομηνία",new[]{"https://example.invalid/A","https://example.invalid/a"}));
        Assert.True(notes.TrySet("@I2@","Private text"));
        Assert.True(notes.TrySet("@orphan@","Do not expose",new[]{"https://example.invalid/orphan"}));
        var culture=System.Globalization.CultureInfo.GetCultureInfo("el-GR");
        var all=notes.Browse(doc,"",false,culture);
        Assert.Equal(2,all.TotalPeople);Assert.Equal(2,all.TotalLinks);Assert.Equal(2,all.Entries.Count);
        Assert.Equal("@I1@",Assert.Single(notes.Browse(doc,"γιωργος",false,culture).Entries).Person.Id);
        Assert.Equal("@I1@",Assert.Single(notes.Browse(doc,"ημερομηνια",false,culture).Entries).Person.Id);
        Assert.Equal("@I1@",Assert.Single(notes.Browse(doc,"https://example.invalid/A",true,culture).Entries).Person.Id);
        Assert.Empty(notes.Browse(doc,"https://example.invalid/ORPHAN",false,culture).Entries);
        Assert.Empty(notes.Browse(doc,"@I3@",false,culture).Entries);
        var evidence=notes.Browse(doc,"",true,culture);
        Assert.Single(evidence.Entries);Assert.Equal(2,evidence.MatchingLinks);Assert.Equal(2,evidence.TotalPeople);
        Assert.Empty(notes.Browse(doc,"Private",true,culture).Entries);
        Assert.Throws<ArgumentException>(()=>notes.Browse(doc,new string('x',GedcomPreview.MaxSearchLength+1),false,culture));
        Assert.True(notes.TrySet("@I1@",""));
        Assert.Empty(notes.Browse(doc,"",true,culture).Entries);
        notes.Clear();Assert.Empty(notes.Browse(doc,"",false,culture).Entries);
    }

    [Fact]
    public void EncryptedNotebookRequiresSameSourceAndPreservesCurrentNotesOnFailure()
    {
        const string ged="0 HEAD\n1 GEDC\n2 VERS 7.0\n0 @I1@ INDI\n1 NAME Synthetic /Fixture/\n0 TRLR\n";
        const string password="fixture passphrase 123";
        var doc=GedcomPreview.Parse(ged);
        var changed=GedcomPreview.Parse(ged.Replace("Synthetic","Changed"));
        var dir=Path.Combine(Path.GetTempPath(),"chron-notes-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path=Path.Combine(dir,"notes.chrnotes");
            var source=new GenealogySessionNotebook();
            Assert.True(source.TrySet("@I1@","private fixture evidence",new[]{"https://example.invalid/evidence"}));
            source.SaveEncrypted(path,doc,password);
            var bytes=File.ReadAllBytes(path);
            Assert.DoesNotContain("private fixture evidence",System.Text.Encoding.UTF8.GetString(bytes));
            Assert.Throws<IOException>(()=>source.SaveEncrypted(path,doc,password));
            Assert.Equal(bytes,File.ReadAllBytes(path));
            var loaded=new GenealogySessionNotebook();
            Assert.True(loaded.TrySet("@I1@","current note"));
            Assert.ThrowsAny<System.Security.Cryptography.CryptographicException>(()=>loaded.LoadEncrypted(path,doc,"wrong password 123"));
            Assert.Throws<InvalidDataException>(()=>loaded.LoadEncrypted(path,changed,password));
            Assert.Equal("current note",loaded.Get("@I1@"));
            loaded.LoadEncrypted(path,doc,password);
            Assert.Equal("private fixture evidence",loaded.Get("@I1@"));
            Assert.Equal("https://example.invalid/evidence",Assert.Single(loaded.GetEvidence("@I1@")));
            bytes[^1]^=1;File.WriteAllBytes(path,bytes);
            Assert.ThrowsAny<System.Security.Cryptography.CryptographicException>(()=>loaded.LoadEncrypted(path,doc,password));
            Assert.Equal("private fixture evidence",loaded.Get("@I1@"));
            Assert.Single(Directory.GetFiles(dir));
        }
        finally{Directory.Delete(dir,true);}
    }

    [Fact]
    public void AuthenticatedRecoveryPreviewIsCountOnlyAndCancellationPreservesNotes()
    {
        var doc=GedcomPreview.Parse("0 HEAD\n1 GEDC\n2 VERS 7.0\n"+
            string.Concat(Enumerable.Range(1,4).Select(i=>$"0 @I{i}@ INDI\n1 NAME Synthetic /{i}/\n"))+"0 TRLR\n");
        const string password="fixture passphrase 123";
        var root=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var path=Path.Combine(root,"recovery.chrnotes");
            var incoming=new GenealogySessionNotebook();
            incoming.TrySet("@I1@","changed",new[]{"https://example.invalid/a"});
            incoming.TrySet("@I2@","same");incoming.TrySet("@I3@","new");
            incoming.SaveEncrypted(path,doc,password);
            var current=new GenealogySessionNotebook();
            current.TrySet("@I1@","old");current.TrySet("@I2@","same");current.TrySet("@I4@","remove");
            int calls=0;
            bool Approve(GenealogySessionNotebook.RecoveryPreview preview)
            {
                calls++;
                Assert.Equal(new GenealogySessionNotebook.RecoveryPreview(3,3,1,1,1,1,0,1),preview);
                Assert.Equal("old",current.Get("@I1@"));Assert.Equal("remove",current.Get("@I4@"));
                return calls==2;
            }
            Assert.False(current.LoadEncrypted(path,doc,password,Approve));
            Assert.Equal("old",current.Get("@I1@"));Assert.Empty(current.Get("@I3@"));
            Assert.ThrowsAny<System.Security.Cryptography.CryptographicException>(()=>current.LoadEncrypted(path,doc,"wrong password 123",Approve));
            Assert.Equal(1,calls);
            Assert.True(current.LoadEncrypted(path,doc,password,Approve));
            Assert.Equal("changed",current.Get("@I1@"));Assert.Empty(current.Get("@I4@"));
            Assert.Equal("new",current.Get("@I3@"));Assert.Single(current.GetEvidence("@I1@"));
        }
        finally{Directory.Delete(root,true);}
    }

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
