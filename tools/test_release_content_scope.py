import json
import tempfile
import unittest
from pathlib import Path
from release_content_scope import make_inventory, validate, sha

class ScopeTests(unittest.TestCase):
    def setUp(self):
        self.temp=tempfile.TemporaryDirectory();self.addCleanup(self.temp.cleanup)
        self.root=Path(self.temp.name)
        (self.root/"data/saints").mkdir(parents=True)
        (self.root/"data/images").mkdir()
        (self.root/"cultural-data").mkdir()
        (self.root/"data/saints/saints-syn-01.tsv").write_text("01-01|Test|Summary|Source\n",encoding="utf-8")
        (self.root/"data/images/a.webp").write_bytes(b"fixture")
        (self.root/"cultural-data/catalog.json").write_text("{}")
        self.raw=json.dumps(make_inventory(self.root)).encode()
        self.ledger={"schemaVersion":1,"inventorySha256":sha(self.raw),"publicReleaseApproved":False,"decisions":[]}
    def row(self,path,status):
        f=next(r for r in json.loads(self.raw)["files"] if r["path"]==path)
        return {"path":path,"sha256":f["sha256"],"disposition":status,"reviewer":"test","reason":"fixture","evidenceUrls":["https://example.org/evidence"]}
    def test_inventory(self):
        self.assertEqual(json.loads(self.raw)["synaxarionRows"],1)
        self.assertEqual(validate(self.raw,self.ledger)["withoutDecision"],3)
    def test_exclude_proposal(self):
        self.ledger["decisions"]=[self.row("data/images/a.webp","exclude")]
        self.assertEqual(validate(self.raw,self.ledger)["counts"],{"exclude":1})
        self.assertTrue((self.root/"data/images/a.webp").is_file())
    def test_reject_stale_hash(self):
        self.ledger["decisions"]=[self.row("data/images/a.webp","exclude")|{"sha256":"0"*64}]
        with self.assertRaises(ValueError):validate(self.raw,self.ledger)
    def test_reject_approval(self):
        self.ledger["publicReleaseApproved"]=True
        with self.assertRaises(ValueError):validate(self.raw,self.ledger)
    def test_synaxarion_blocked(self):
        self.ledger["decisions"]=[self.row("data/saints/saints-syn-01.tsv","retain-proposed")]
        with self.assertRaisesRegex(ValueError,"Synaxarion"):validate(self.raw,self.ledger)
    def test_retain_requires_evidence(self):
        self.ledger["decisions"]=[self.row("cultural-data/catalog.json","retain-proposed")|{"evidenceUrls":[]}]
        with self.assertRaises(ValueError):validate(self.raw,self.ledger)

if __name__=="__main__":unittest.main()
