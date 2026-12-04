import hashlib
from pathlib import Path
import tempfile
import unittest
import zipfile
from nuget_rights_evidence import inspect_package,audit

def package(path,license='<license type="expression">MIT</license>',extra=None):
    with zipfile.ZipFile(path,"w") as z:
        z.writestr("P.nuspec",'<package><metadata><id>P</id><version>1.0.0</version>'+license+'</metadata></package>')
        z.writestr("lib/net10.0/P.dll",b"fixture")
        for k,v in (extra or {}).items():z.writestr(k,v)

class TestEvidence(unittest.TestCase):
    def test_expression_and_exact_bytes(self):
        with tempfile.TemporaryDirectory() as d:
            p=Path(d)/"p.nupkg";package(p)
            h=hashlib.sha256(b"fixture").hexdigest()
            row=inspect_package(p,"P","1.0.0",["lib/net10.0/P.dll"],{("p.dll",7,h):["P.dll"]})
            self.assertEqual(row["licenseStatus"],"expression-declaration")
            self.assertEqual(row["runtimeAssets"][0]["publishedCandidates"],["P.dll"])
            self.assertEqual(row["rightsStatus"],"not-reviewed")
    def test_license_file_and_notice(self):
        with tempfile.TemporaryDirectory() as d:
            p=Path(d)/"p.nupkg";package(p,'<license type="file">LICENSE.txt</license>',{"LICENSE.txt":"license","NOTICE":"notice"})
            row=inspect_package(p,"P","1.0.0",[],{})
            self.assertEqual(row["licenseEvidence"][0]["text"],"license")
            self.assertEqual(len(row["noticeEvidence"]),2)
    def test_missing_and_legacy(self):
        with tempfile.TemporaryDirectory() as d:
            p=Path(d)/"p.nupkg";package(p,"<licenseUrl>https://example.org/license</licenseUrl>")
            self.assertEqual(inspect_package(p,"P","1.0.0",[],{})["licenseStatus"],"legacy-url-only")
            package(p,'<license type="file">missing.txt</license>')
            self.assertEqual(inspect_package(p,"P","1.0.0",[],{})["licenseStatus"],"declared-file-missing")
    def test_path_and_identity_rejected(self):
        with tempfile.TemporaryDirectory() as d:
            p=Path(d)/"p.nupkg";package(p,extra={"../escape":"x"})
            with self.assertRaises(ValueError):inspect_package(p,"P","1.0.0",[],{})
            package(p)
            with self.assertRaises(ValueError):inspect_package(p,"Other","1.0.0",[],{})
    def test_actual_graph_and_missing_cache(self):
        with tempfile.TemporaryDirectory() as d:
            root=Path(d); cache=root/"cache"; folder=cache/"p/1.0.0";folder.mkdir(parents=True)
            package(folder/"p.1.0.0.nupkg")
            pub=root/"publish";pub.mkdir();(pub/"P.dll").write_bytes(b"fixture")
            deps={"runtimeTarget":{"name":"t"},"targets":{"t":{"P/1.0.0":{"runtime":{"lib/net10.0/P.dll":{}}},"Q/1.0.0":{}}},"libraries":{"P/1.0.0":{"type":"package"},"Q/1.0.0":{"type":"package"}}}
            r=audit(deps,{"packageFolders":{str(cache):{}},"libraries":{}},pub)
            self.assertEqual((r["packageCount"],r["matchedRuntimeAssetCount"]),(2,1))
            self.assertFalse(r["publicReleaseApproved"])
            self.assertEqual(r["packages"][1]["licenseStatus"],"package-archive-unavailable")

if __name__=="__main__":unittest.main()
