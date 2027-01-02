using System.Security.Cryptography;
using System.Text.Json;
using Chronikologio.Core;
using Xunit;

namespace Chronikologio.Core.Tests;

public sealed class CulturalPackTests
{
    private static void WithPack(Action<string,string> test)
    {
        var root=Path.Combine(Path.GetTempPath(),"chron-cultural-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var bytes=new byte[]{1,2,3};
            File.WriteAllBytes(Path.Combine(root,"met.json"),bytes);
            var manifest=JsonSerializer.Serialize(new{schemaVersion=1,purpose="development-preview",publicReleaseApproved=false,
                files=new[]{new{file="met.json",sha256=Convert.ToHexString(SHA256.HashData(bytes)),bytes=3,attribution="Synthetic fixture",license="Fixture only"}}});
            File.WriteAllText(Path.Combine(root,"manifest.json"),manifest);
            test(root,manifest);
        }
        finally{Directory.Delete(root,true);}
    }

    [Fact]
    public void ChecksDeclaredLengthAndHashIndependently()
    {
        WithPack((root,manifest)=>
        {
            var entry=Assert.IsType<CulturalPack.Entry>(CulturalPack.Find(root,"met.json",1024));
            Assert.Equal(new byte[]{1,2,3},CulturalPack.ReadVerified(entry,1024));
            Assert.Null(CulturalPack.Find(root,"places.csv",1024));
            File.WriteAllText(Path.Combine(root,"manifest.json"),manifest.Replace("\"bytes\":3","\"bytes\":4"));
            entry=Assert.IsType<CulturalPack.Entry>(CulturalPack.Find(root,"met.json",1024));
            Assert.Throws<InvalidDataException>(()=>CulturalPack.ReadVerified(entry,1024));
            File.WriteAllText(Path.Combine(root,"manifest.json"),manifest);
            entry=Assert.IsType<CulturalPack.Entry>(CulturalPack.Find(root,"met.json",1024));
            File.WriteAllBytes(entry.Path,new byte[]{1,2,4});
            Assert.Throws<InvalidDataException>(()=>CulturalPack.ReadVerified(entry,1024));
        });
    }

    [Fact]
    public void IntegrityReportDistinguishesMissingInvalidAndVerifiedWithoutExposingPaths()
    {
        WithPack((root,manifest)=>
        {
            var report=CulturalPack.Inspect(root);
            Assert.Equal(1,report.Verified);
            Assert.Equal(3,report.Rows.Count);
            Assert.Equal(CulturalPack.IntegrityState.NotDeclared,report.Rows.Single(r=>r.Name=="places.csv").State);
            var path=Path.Combine(root,"met.json");
            File.WriteAllBytes(path,new byte[]{1,2,4});
            Assert.Equal(CulturalPack.IntegrityState.InvalidFile,CulturalPack.Inspect(root).Rows.Single(r=>r.Name=="met.json").State);
            File.Delete(path);
            Assert.Equal(CulturalPack.IntegrityState.MissingFile,CulturalPack.Inspect(root).Rows.Single(r=>r.Name=="met.json").State);
            var mf=Path.Combine(root,"manifest.json");
            File.WriteAllText(mf,manifest.Replace("\"publicReleaseApproved\":false","\"publicReleaseApproved\":true"));
            Assert.All(CulturalPack.Inspect(root).Rows,r=>Assert.Equal(CulturalPack.IntegrityState.InvalidManifest,r.State));
            Assert.Throws<InvalidDataException>(()=>CulturalPack.Find(root,"met.json",1024));
            File.Delete(mf);
            Assert.All(CulturalPack.Inspect(root).Rows,r=>Assert.Equal(CulturalPack.IntegrityState.MissingManifest,r.State));
            Assert.All(report.Rows,r=>Assert.DoesNotContain(root,r.Name));
        });
    }

    [Fact]
    public void RejectsAmbiguousAndMalformedManifest()
    {
        WithPack((root,manifest)=>
        {
            var path=Path.Combine(root,"manifest.json");
            foreach(var invalid in new[]{
                manifest.Replace("\"schemaVersion\":1","\"schemaVersion\":2,\"schemaVersion\":1"),
                manifest.Replace("\"bytes\":3","\"bytes\":2,\"bytes\":3"),
                manifest.Replace("\"bytes\":3","\"bytes\":\"3\""),
                manifest.Replace("\"files\":[","\"files\":[{\"file\":\"MET.JSON\"},"),
                "{", "[]",new string(' ',65537)})
            {
                File.WriteAllText(path,invalid);
                Assert.Throws<InvalidDataException>(()=>CulturalPack.Find(root,"met.json",1024));
            }
        });
    }
}
