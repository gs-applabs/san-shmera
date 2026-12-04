import json
import tempfile
import unittest
from pathlib import Path
import zipfile
from release_payload import verify_packed,stage
from release_content_scope import make_inventory
from derivative_review_ledger import sha

class PayloadTests(unittest.TestCase):
    def setUp(self):
        self.temp=tempfile.TemporaryDirectory();self.addCleanup(self.temp.cleanup)
        self.root=Path(self.temp.name)
        for folder in ("data/images","data/saints","cultural-data","source-staging","packed"):
            (self.root/folder).mkdir(parents=True)
        self.image=b"image"
        (self.root/"data/images/a.webp").write_bytes(self.image)
        (self.root/"data/images/b.webp").write_bytes(self.image)
        self.text=b"01-01|Test|Summary|Source\n"
        (self.root/"data/saints/saints-syn-01.tsv").write_bytes(self.text)
        (self.root/"data/readme.txt").write_bytes(b"loose")
        (self.root/"cultural-data/catalog.json").write_bytes(b"{}")
        self.inv=make_inventory(self.root);self.raw=json.dumps(self.inv).encode()
        self.packed=self.root/"packed"
        (self.packed/"media.pack").write_bytes(self.image)
        self.index={n:{"Offset":0,"Length":len(self.image),"Sha256":sha(self.image)} for n in ("a.webp","b.webp")}
        self.write_index()
        with zipfile.ZipFile(self.packed/"texts.pack","w") as z:z.writestr("saints/saints-syn-01.tsv",self.text)
        (self.packed/"readme.txt").write_bytes(b"loose")
        self.ledger={"schemaVersion":1,"inventorySha256":sha(self.raw),"publicReleaseApproved":False,"decisions":[]}
    def write_index(self):
        (self.packed/"media.index").write_text(json.dumps(self.index))
    def row(self,name):
        return {"path":name,"sha256":next(x["sha256"] for x in self.inv["files"] if x["path"]==name),"disposition":"retain-proposed","reviewer":"test","reason":"fixture","evidenceUrls":["https://example.org/evidence"]}
    def test_exact_pack(self):
        result=verify_packed(self.packed,self.inv)
        self.assertEqual((result["dataFiles"],result["mediaFiles"],result["uniqueMediaRanges"]),(4,2,1))
        self.assertFalse(result["publicReleaseApproved"])
    def test_extra_loose(self):
        (self.packed/"unexpected.txt").write_bytes(b"x")
        with self.assertRaisesRegex(ValueError,"loose payload"):verify_packed(self.packed,self.inv)
    def test_hidden_media(self):
        (self.packed/"media.pack").write_bytes(self.image+b"x")
        with self.assertRaisesRegex(ValueError,"Unindexed"):verify_packed(self.packed,self.inv)
    def test_mutated_media(self):
        (self.packed/"media.pack").write_bytes(b"other")
        with self.assertRaisesRegex(ValueError,"Media byte"):verify_packed(self.packed,self.inv)
    def test_missing_text(self):
        with zipfile.ZipFile(self.packed/"texts.pack","w"):pass
        with self.assertRaisesRegex(ValueError,"Text coverage"):verify_packed(self.packed,self.inv)
    def test_empty_stage(self):
        with self.assertRaisesRegex(ValueError,"No explicit"):stage(self.root,self.raw,self.ledger,self.root/"source-staging/candidate")
    def test_proposed_stage(self):
        self.ledger["decisions"]=[self.row("data/images/a.webp")]
        out=self.root/"source-staging/candidate"
        self.assertEqual(stage(self.root,self.raw,self.ledger,out)["selectedFiles"],1)
        self.assertEqual((out/"data/images/a.webp").read_bytes(),self.image)
        self.assertFalse((out/"data/saints").exists())
        self.assertTrue((self.root/"data/saints/saints-syn-01.tsv").exists())
    def test_reject_outside(self):
        self.ledger["decisions"]=[self.row("data/images/a.webp")]
        with self.assertRaisesRegex(ValueError,"Output"):stage(self.root,self.raw,self.ledger,self.root/"data/candidate")
    def test_stale_source(self):
        self.ledger["decisions"]=[self.row("data/images/a.webp")]
        (self.root/"data/images/a.webp").write_bytes(b"stale")
        with self.assertRaisesRegex(ValueError,"changed"):stage(self.root,self.raw,self.ledger,self.root/"source-staging/candidate")
if __name__=="__main__":unittest.main()
