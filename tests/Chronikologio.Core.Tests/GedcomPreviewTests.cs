using Chronikologio.Core;
using Xunit;

namespace Chronikologio.Core.Tests;

public sealed class GedcomPreviewTests
{
    private const string Header="0 HEAD\n1 GEDC\n2 VERS 5.5.1\n1 CHAR UTF-8\n";
    private const string Data="0 @I1@ INDI\n1 NAME Αλέξανδρος /Δοκιμή/\n1 BIRT\n2 DATE ABT 1900\n1 OBJE\n2 FILE https://example.invalid/private\n0 @I2@ INDI\n1 NAME Β /Δοκιμή/\n0 @I3@ INDI\n1 NAME Γ /Δοκιμή/\n0 @F1@ FAM\n1 HUSB @I1@\n1 WIFE @I2@\n1 CHIL @I3@\n0 TRLR\n";
    [Fact]
    public void SearchUsesOnlySelectedLiteralFieldsAndPreservesIds()
    {
        var doc=GedcomPreview.Parse(Header+Data);
        var culture=System.Globalization.CultureInfo.GetCultureInfo("el-GR");
        Assert.Equal("@I1@",Assert.Single(doc.Search("αλεξανδρος",GedcomPreview.SearchField.NameOrId,culture)).Id);
        Assert.Equal("@I1@",Assert.Single(doc.Search("ABT 1900",GedcomPreview.SearchField.Birth,culture)).Id);
        Assert.Empty(doc.Search("1900",GedcomPreview.SearchField.Death,culture));
        Assert.Equal("@I1@",Assert.Single(doc.Search("1900",GedcomPreview.SearchField.All,culture)).Id);
        Assert.Equal("@I2@",Assert.Single(doc.Search("@I2@",GedcomPreview.SearchField.NameOrId,culture)).Id);
    }

    [Theory]
    [InlineData("29 FEB 2000",GenealogyReview.DateCheck.Valid)]
    [InlineData("29 FEB 1900",GenealogyReview.DateCheck.Invalid)]
    [InlineData("31 APR 2001",GenealogyReview.DateCheck.Invalid)]
    [InlineData("@#DGREGORIAN@ 1 JAN 1900",GenealogyReview.DateCheck.Valid)]
    [InlineData("ABT 1900",GenealogyReview.DateCheck.NotComparable)]
    [InlineData("FEB 1900",GenealogyReview.DateCheck.NotComparable)]
    [InlineData("@#DJULIAN@ 29 FEB 1900",GenealogyReview.DateCheck.NotComparable)]
    [InlineData("1 JAN 1500",GenealogyReview.DateCheck.NotComparable)]
    public void GenealogyChecksOnlyCompleteModernGregorianDates(string literal,GenealogyReview.DateCheck expected)
        =>Assert.Equal(expected,GenealogyReview.CheckExactDate(literal,out _));

    [Fact]
    public void GenealogyFlagsImpossibleAndReversedDatesWithoutChangingLiteral()
    {
        var doc=GedcomPreview.Parse(Header+
            "0 @I1@ INDI\n1 NAME Synthetic /Fixture/\n1 BIRT\n2 DATE 1 JAN 2000\n1 DEAT\n2 DATE 31 DEC 1999\n"+
            "0 @I2@ INDI\n1 NAME Second /Fixture/\n1 BIRT\n2 DATE 29 FEB 1900\n1 DEAT\n2 DATE ABT 1980\n0 TRLR\n");
        var findings=GenealogyReview.Build(doc).Findings;
        Assert.Contains(findings,f=>f.Kind==GenealogyReview.Kind.DeathBeforeBirth&&f.People[0].Id=="@I1@");
        Assert.Contains(findings,f=>f.Kind==GenealogyReview.Kind.InvalidExactBirth&&f.People[0].Id=="@I2@");
        Assert.DoesNotContain(findings,f=>f.Kind==GenealogyReview.Kind.InvalidExactDeath);
        Assert.Equal("29 FEB 1900",doc.People[1].Birth);
        Assert.Equal("ABT 1980",doc.People[1].Death);
    }

    [Fact]
    public void VerifiedOriginalCopyRetainsUnsupportedFieldsAndRejectsChangedSourceOrOverwrite()
    {
        var root=Path.Combine(Path.GetTempPath(),"chron-ged-copy-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var source=Path.Combine(root,"source.ged");var target=Path.Combine(root,"copy.ged");
            var original=Header+Data;
            File.WriteAllText(source,original,new System.Text.UTF8Encoding(true));
            var bytes=File.ReadAllBytes(source);
            var document=GedcomPreview.Read(source);
            GedcomPreview.CopyVerifiedOriginal(document,source,target);
            Assert.Equal(bytes,File.ReadAllBytes(target));
            Assert.Equal(document.People,GedcomPreview.Read(target).People);
            Assert.Throws<IOException>(()=>GedcomPreview.CopyVerifiedOriginal(document,source,target));
            Assert.Equal(bytes,File.ReadAllBytes(target));
            var changedBom=Path.Combine(root,"changed-bom.ged");
            File.WriteAllText(source,original,new System.Text.UTF8Encoding(false));
            Assert.Throws<InvalidDataException>(()=>GedcomPreview.CopyVerifiedOriginal(document,source,changedBom));
            Assert.False(File.Exists(changedBom));
            Assert.Throws<InvalidDataException>(()=>GedcomPreview.CopyVerifiedOriginal(GedcomPreview.Parse(original),source,changedBom));
            Assert.False(File.Exists(changedBom));
            File.WriteAllText(source,original.Replace("ABT 1900","ABT 1901"));
            var refused=Path.Combine(root,"refused.ged");
            Assert.Throws<InvalidDataException>(()=>GedcomPreview.CopyVerifiedOriginal(document,source,refused));
            Assert.False(File.Exists(refused));
        }
        finally{Directory.Delete(root,true);}
    }

    [Fact]
    public void EditedLeafRoundTripsWithoutChangingOtherBytes()
    {
        var root=Path.Combine(Path.GetTempPath(),"chron-ged-edit-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var source=Path.Combine(root,"source.ged");var target=Path.Combine(root,"edit.ged");
            var original=(Header+Data).Replace("\n","\r\n");
            var encoding=new System.Text.UTF8Encoding(true);
            File.WriteAllText(source,original,encoding);
            var doc=GedcomPreview.Read(source);
            var value=GedcomPreview.ReadEditableValue(doc,source,"@I1@",GedcomPreview.EditableField.Name);
            Assert.Equal("Αλέξανδρος /Δοκιμή/",value);
            GedcomPreview.ExportEditedValue(doc,source,target,"@I1@",GedcomPreview.EditableField.Name,value,"Νέο /Όνομα/");
            var expected=encoding.GetPreamble().Concat(encoding.GetBytes(original.Replace(value,"Νέο /Όνομα/"))).ToArray();
            Assert.Equal(expected,File.ReadAllBytes(target));
            Assert.Equal(original,File.ReadAllText(source));
            Assert.Equal("Νέο  Όνομα",GedcomPreview.Read(target).People[0].Name);
            Assert.Throws<IOException>(()=>GedcomPreview.ExportEditedValue(doc,source,target,"@I1@",GedcomPreview.EditableField.Name,value,"Άλλο /Όνομα/"));
            var dateTarget=Path.Combine(root,"date.ged");
            GedcomPreview.ExportEditedValue(doc,source,dateTarget,"@I1@",GedcomPreview.EditableField.BirthDate,"ABT 1900","1 JAN 1900");
            Assert.Equal("1 JAN 1900",GedcomPreview.Read(dateTarget).People[0].Birth);
            Assert.Throws<ArgumentException>(()=>GedcomPreview.ExportEditedValue(doc,source,Path.Combine(root,"bad.ged"),"@I1@",GedcomPreview.EditableField.Name,value,"Bad\n1 NAME Injection"));
            Assert.Throws<ArgumentException>(()=>GedcomPreview.ExportEditedValue(doc,source,Path.Combine(root,"bad.ged"),"@I1@",GedcomPreview.EditableField.BirthDate,"ABT 1900","29 FEB 1900"));
            File.WriteAllText(source,original.Replace("1 NAME Αλέξανδρος /Δοκιμή/","1 NAME Αλέξανδρος /Δοκιμή/\r\n2 GIVN Αλέξανδρος"),encoding);
            Assert.Throws<InvalidDataException>(()=>GedcomPreview.ReadEditableValue(doc,source,"@I1@",GedcomPreview.EditableField.Name));
            var changed=GedcomPreview.Read(source);
            Assert.Throws<InvalidDataException>(()=>GedcomPreview.ReadEditableValue(changed,source,"@I1@",GedcomPreview.EditableField.Name));
            Assert.False(File.Exists(Path.Combine(root,"bad.ged")));
        }
        finally{Directory.Delete(root,true);}
    }

    [Fact]
    public void MultipleLeafEditsPreserveEveryUnrelatedByteAndExplicitFamily()
    {
        var root=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var source=Path.Combine(root,"source.ged");var target=Path.Combine(root,"edit.ged");
            var original=(Header+Data.Replace("1 OBJE","1 DEAT\n2 DATE 1 JAN 1980\n1 OBJE")).Replace("\n","\r\n");
            var encoding=new System.Text.UTF8Encoding(true);
            File.WriteAllText(source,original,encoding);
            var doc=GedcomPreview.Read(source);
            var fields=GedcomPreview.ReadEditableValues(doc,source,"@I1@");
            Assert.Equal(3,fields.Count);
            var edits=new[]{new GedcomPreview.FieldEdit(GedcomPreview.EditableField.DeathDate,fields[GedcomPreview.EditableField.DeathDate],"2 JAN 1980"),
                new GedcomPreview.FieldEdit(GedcomPreview.EditableField.Name,fields[GedcomPreview.EditableField.Name],"Νέο /Όνομα/"),
                new GedcomPreview.FieldEdit(GedcomPreview.EditableField.BirthDate,fields[GedcomPreview.EditableField.BirthDate],"1 JAN 1900")};
            GedcomPreview.ExportEditedValues(doc,source,target,"@I1@",edits);
            var expected=original.Replace("Αλέξανδρος /Δοκιμή/","Νέο /Όνομα/").Replace("ABT 1900","1 JAN 1900").Replace("1 JAN 1980","2 JAN 1980");
            Assert.Equal(encoding.GetPreamble().Concat(encoding.GetBytes(expected)).ToArray(),File.ReadAllBytes(target));
            Assert.Equal(original,File.ReadAllText(source));
            var changed=GedcomPreview.Read(target);
            Assert.Equal(doc.People.Skip(1).ToArray(),changed.People.Skip(1).ToArray());
            Assert.Equal(doc.Families[0].Parents,changed.Families[0].Parents);
            Assert.Equal(doc.Families[0].Children,changed.Families[0].Children);
        }
        finally{Directory.Delete(root,true);}
    }

    [Fact]
    public void MultipleLeafEditRefusesEntireExportIfAnyChangeIsInvalidOrUnavailable()
    {
        var root=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var source=Path.Combine(root,"source.ged");var target=Path.Combine(root,"edit.ged");
            File.WriteAllText(source,Header+Data);
            var doc=GedcomPreview.Read(source);
            var fields=GedcomPreview.ReadEditableValues(doc,source,"@I1@");
            Assert.False(fields.ContainsKey(GedcomPreview.EditableField.DeathDate));
            var name=new GedcomPreview.FieldEdit(GedcomPreview.EditableField.Name,fields[GedcomPreview.EditableField.Name],"New /Name/");
            var bad=new GedcomPreview.FieldEdit(GedcomPreview.EditableField.BirthDate,"ABT 1900","29 FEB 1900");
            var absent=new GedcomPreview.FieldEdit(GedcomPreview.EditableField.DeathDate,"","1 JAN 1980");
            Assert.Throws<ArgumentException>(()=>GedcomPreview.ExportEditedValues(doc,source,target,"@I1@",new[]{name,bad}));
            Assert.Throws<InvalidDataException>(()=>GedcomPreview.ExportEditedValues(doc,source,target,"@I1@",new[]{name,absent}));
            Assert.Throws<ArgumentException>(()=>GedcomPreview.ExportEditedValues(doc,source,target,"@I1@",new[]{name,name}));
            Assert.False(File.Exists(target));
            Assert.Equal(Header+Data,File.ReadAllText(source));
        }
        finally{Directory.Delete(root,true);}
    }

    [Fact]
    public void SearchLengthLimitIsSharedAndEnforced()
    {
        var doc=GedcomPreview.Parse(Header+Data);
        var culture=System.Globalization.CultureInfo.InvariantCulture;
        Assert.Empty(doc.Search(new string('x',GedcomPreview.MaxSearchLength),GedcomPreview.SearchField.All,culture));
        Assert.Throws<ArgumentException>(()=>doc.Search(new string('x',GedcomPreview.MaxSearchLength+1),GedcomPreview.SearchField.All,culture));
    }

    [Fact]
    public void ReadRejectsInvalidUtf8AndReleasesFileOnSuccessAndFailure()
    {
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".ged");
        try
        {
            File.WriteAllText(path,Header+Data,new System.Text.UTF8Encoding(false));
            Assert.Equal(3,GedcomPreview.Read(path).People.Count);
            File.WriteAllBytes(path,new byte[]{0xC3,0x28});
            Assert.Throws<InvalidDataException>(()=>GedcomPreview.Read(path));
            using var exclusive=new FileStream(path,FileMode.Open,FileAccess.ReadWrite,FileShare.None);
            Assert.Equal(2L,exclusive.Length);
        }
        finally{File.Delete(path);}
    }

    [Fact]
    public void FamilySearchReturnsOnlyExplicitMembersOfExactId()
    {
        var fixture=Data.Replace("0 @F1@ FAM","0 @I4@ INDI\n0 @F1@ FAM");
        var doc=GedcomPreview.Parse(Header+fixture);
        var culture=System.Globalization.CultureInfo.GetCultureInfo("el-GR");
        Assert.Equal(new[]{"@I1@","@I2@","@I3@"},doc.Search("@F1@",GedcomPreview.SearchField.FamilyId,culture).Select(p=>p.Id).ToArray());
        Assert.Empty(doc.Search("@f1@",GedcomPreview.SearchField.FamilyId,culture));
        Assert.Empty(doc.Search("F1",GedcomPreview.SearchField.FamilyId,culture));
        Assert.Equal(4,doc.Search("",GedcomPreview.SearchField.FamilyId,culture).Length);
    }

    [Fact]
    public void ReadsLiteralDatesAndExplicitFamilyRelationshipsOnly()
    {
        var doc=GedcomPreview.Parse(Header+Data);
        Assert.Equal(3,doc.People.Count);
        Assert.Equal("ABT 1900",doc.People[0].Birth);
        Assert.Equal(2,doc.ParentsOf("@I3@").Count);
        Assert.Single(doc.ChildrenOf("@I1@"));
        Assert.Equal("@I2@",Assert.Single(doc.PartnersOf("@I1@")).Id);
        Assert.True(doc.IgnoredLines>=2);
    }
    [Fact]
    public void SiblingsReflectSharedFamilyMembershipWithoutSelfOrDuplicates()
    {
        var fixture=Data.Replace("0 @F1@ FAM","0 @I4@ INDI\n1 NAME Shared /Fixture/\n0 @F1@ FAM").Replace("0 TRLR","1 CHIL @I4@\n0 @F2@ FAM\n1 CHIL @I3@\n1 CHIL @I4@\n0 TRLR");
        var doc=GedcomPreview.Parse(Header+fixture);
        Assert.Equal("@I4@",Assert.Single(doc.SiblingsOf("@I3@")).Id);
        Assert.Equal("@I3@",Assert.Single(doc.SiblingsOf("@I4@")).Id);
        Assert.Empty(doc.SiblingsOf("@I1@"));
    }
    [Fact]
    public void DisplayLabelDistinguishesHomonymsAndUnnamedPeople()
    {
        var doc=GedcomPreview.Parse(Header+Data.Replace("1 NAME Β /Δοκιμή/","1 NAME Αλέξανδρος /Δοκιμή/").Replace("1 NAME Γ /Δοκιμή/\n",""));
        Assert.Equal(doc.People[0].Name,doc.People[1].Name);
        Assert.NotEqual(doc.People[0].DisplayLabel,doc.People[1].DisplayLabel);
        Assert.Equal("@I3@",doc.People[2].DisplayLabel);
        Assert.Equal("@I3@",Assert.Single(doc.ChildrenOf("@I1@")).DisplayLabel);
    }
    [Fact]
    public void GenerationsUseMinimumDistanceAndDeduplicateExplicitPaths()
    {
        var fixture=Data.Replace("0 @F1@ FAM","0 @I4@ INDI\n1 NAME Fourth /Fixture/\n0 @I5@ INDI\n1 NAME Fifth /Fixture/\n0 @F1@ FAM")
            .Replace("0 TRLR","0 @F2@ FAM\n1 HUSB @I3@\n1 CHIL @I4@\n0 @F3@ FAM\n1 HUSB @I1@\n1 CHIL @I4@\n0 @F4@ FAM\n1 HUSB @I4@\n1 CHIL @I5@\n0 TRLR");
        var doc=GedcomPreview.Parse(Header+fixture);
        var descendants=doc.Generations("@I1@",false);
        Assert.Equal(3,descendants.Count);
        Assert.Equal(1,descendants.Single(x=>x.Person.Id=="@I4@").Generation);
        Assert.Equal(2,descendants.Single(x=>x.Person.Id=="@I5@").Generation);
        var ancestors=doc.Generations("@I5@",true);
        Assert.Equal(4,ancestors.Count);
        Assert.Equal(1,ancestors.Single(x=>x.Person.Id=="@I4@").Generation);
        Assert.Equal(3,ancestors.Single(x=>x.Person.Id=="@I2@").Generation);
        Assert.DoesNotContain(ancestors,x=>x.Person.Id=="@I5@");
        Assert.Empty(doc.Generations("@missing@",true));
    }
    [Fact]
    public void GraphContainsOnlyExplicitEdgesAndBoundsDisplayWithoutLosingCounts()
    {
        var doc=GedcomPreview.Parse(Header+Data);
        var graph=GenealogyGraph.Build(doc,"@I3@",true,1,2);
        Assert.Equal(2,graph.Nodes.Count);
        Assert.Equal(3,graph.ReachablePeople);
        Assert.Equal(1,graph.OmittedPeople);
        Assert.Equal("@I3@",graph.Nodes[0].Person.Id);
        var edge=Assert.Single(graph.Edges);
        Assert.Equal("@I1@",edge.ParentId);
        Assert.Equal("@I3@",edge.ChildId);
        var full=GenealogyGraph.Build(doc,"@I3@",true);
        Assert.Equal(2,full.Edges.Count);
        Assert.Equal(0,full.OmittedPeople);
        Assert.DoesNotContain(full.Edges,e=>e.ParentId=="@I1@"&&e.ChildId=="@I2@");
        Assert.Throws<ArgumentOutOfRangeException>(()=>GenealogyGraph.Build(doc,"@I3@",true,5));
        Assert.Throws<ArgumentException>(()=>GenealogyGraph.Build(doc,"@missing@",true));
        var empty=GenealogyGraph.Build(doc,"@I3@",false);
        Assert.Single(empty.Nodes);Assert.Empty(empty.Edges);
    }
    [Theory]
    [InlineData("0 @I1@ INDI","0 @I1@ INDI unexpected")]
    [InlineData("0 @F1@ FAM","0 @F1@ FAM unexpected")]
    public void RejectsUnexpectedRecordHeaderValues(string original,string replacement)
    {
        Assert.Throws<InvalidDataException>(()=>GedcomPreview.Parse(Header+Data.Replace(original,replacement)));
    }

    [Fact]
    public void RejectsCyclesAcrossFamilies()
    {
        var cyclic=Data.Replace("0 TRLR","0 @F2@ FAM\n1 HUSB @I3@\n1 CHIL @I1@\n0 TRLR");
        Assert.Throws<InvalidDataException>(()=>GedcomPreview.Parse(Header+cyclic));
    }
    [Fact]
    public void RejectsAmbiguousHeaderDeclarations()
    {
        Assert.Throws<InvalidDataException>(()=>GedcomPreview.Parse(Header.Replace("1 CHAR UTF-8","1 CHAR ANSEL\n1 CHAR UTF-8")+Data));
        Assert.Throws<InvalidDataException>(()=>GedcomPreview.Parse(Header.Replace("2 VERS 5.5.1","2 VERS 7.0\n2 VERS 5.5.1")+Data));
        Assert.Throws<InvalidDataException>(()=>GedcomPreview.Parse(Header.Replace("0 HEAD","0 HEAD unexpected")+Data));
    }
    [Fact]
    public void RejectsDanglingDuplicateMalformedAndUnsupportedData()
    {
        Assert.Throws<InvalidDataException>(()=>GedcomPreview.Parse(Header+Data.Replace("1 CHIL @I3@","1 CHIL @MISSING@")));
        Assert.Throws<InvalidDataException>(()=>GedcomPreview.Parse(Header+Data.Replace("0 @I2@ INDI","0 @I1@ INDI")));
        Assert.Throws<InvalidDataException>(()=>GedcomPreview.Parse(Header+Data.Replace("2 DATE","4 DATE")));
        Assert.Throws<InvalidDataException>(()=>GedcomPreview.Parse(Header.Replace("UTF-8","ANSEL")+Data));
        Assert.Throws<InvalidDataException>(()=>GedcomPreview.Parse(Header+Data.Replace("0 TRLR","")));
        Assert.Throws<InvalidDataException>(()=>GedcomPreview.Parse(Header+Data.Replace("1 CHIL @I3@","1 CHIL @I1@")));
    }
    [Theory]
    [InlineData("HUSB")]
    [InlineData("WIFE")]
    public void RejectsDuplicateFamilyRoleEvenForDistinctPeople(string role)
    {
        var fixture=Data.Replace("1 HUSB @I1@\n1 WIFE @I2@", "1 "+role+" @I1@\n1 "+role+" @I2@");
        Assert.Throws<InvalidDataException>(()=>GedcomPreview.Parse(Header+fixture));
    }

    [Fact]
    public void RepeatedFamilyMembershipCannotExpandUnboundedGraph()
    {
        var fixture=new System.Text.StringBuilder(Header);
        fixture.Append("0 @P@ INDI\n");
        for(int i=0;i<100;i++)fixture.Append($"0 @C{i}@ INDI\n");
        for(int f=0;f<300;f++)
        {
            fixture.Append($"0 @F{f}@ FAM\n1 HUSB @P@\n");
            for(int i=0;i<100;i++)fixture.Append($"1 CHIL @C{i}@\n");
        }
        fixture.Append("0 TRLR\n");
        Assert.Throws<InvalidDataException>(()=>GedcomPreview.Parse(fixture.ToString()));
    }
}
