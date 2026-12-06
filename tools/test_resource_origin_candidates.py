import hashlib
import tempfile
import unittest
from pathlib import Path
from resource_origin_candidates import correlate

def row(name,data):
    return {"path":name,"bytes":len(data),"sha256":hashlib.sha256(data).hexdigest(),"resources":[]}

def inventory(files):
    return {"purpose":"embedded-and-loose-preview-inventory-only","publicReleaseApproved":False,
            "fileCount":len(files),"resourceCount":sum(len(r["resources"]) for r in files),"files":files}

class Tests(unittest.TestCase):
    def test_exact_candidates_not_approval(self):
        with tempfile.TemporaryDirectory() as d:
            root=Path(d); (root/"src").mkdir()
            (root/"src/a").write_bytes(b"abc"); (root/"src/b").write_bytes(b"abc")
            inv=inventory([row("a.dll",b"abc"),row("z.dll",b"def")])
            r=correlate(root,inv,["src/a","src/b"])
            self.assertEqual((r["matchedEntries"],r["unmappedEntries"]),(1,1))
            self.assertEqual(r["rows"][0]["status"],"multiple-exact-byte-candidates")
            self.assertFalse(r["publicReleaseApproved"])
            self.assertEqual(r["rows"][0]["rightsStatus"],"not-reviewed")
    def test_resource_and_unique_match(self):
        with tempfile.TemporaryDirectory() as d:
            root=Path(d); (root/"data").mkdir(); (root/"data/asset").write_bytes(b"x")
            f=row("p.dll",b"PE"); r=row("ignored",b"x"); r.update(kind="managed-resource-entry",name="r/key")
            f["resources"]=[r]
            out=correlate(root,inventory([f]),["data/asset"])
            self.assertEqual(out["rows"][1]["candidatePaths"],["data/asset"])
            self.assertEqual(out["rows"][1]["status"],"exact-byte-candidate")
    def test_unsafe_and_duplicate(self):
        with tempfile.TemporaryDirectory() as d:
            root=Path(d)
            for paths in [["../secret"],["src/a","src/a"]]:
                with self.assertRaises((ValueError,FileNotFoundError)):
                    correlate(root,inventory([row("a",b"abc")]),paths)
            with self.assertRaises(ValueError):
                correlate(root,inventory([row("a",b"x"),row("A",b"y")]),[])
    def test_stale_coverage_and_approval(self):
        with tempfile.TemporaryDirectory() as d:
            root=Path(d); inv=inventory([row("a",b"x")])
            inv["resourceCount"]=1
            with self.assertRaises(ValueError): correlate(root,inv,[])
            inv["resourceCount"]=0; inv["publicReleaseApproved"]=True
            with self.assertRaises(ValueError): correlate(root,inv,[])

if __name__=="__main__": unittest.main()
