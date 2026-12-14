import json
import tempfile
import unittest
from pathlib import Path
from compare_installed_payload import compare
from rehearse_restricted_scope import exclusion_ledger

class Tests(unittest.TestCase):
    def test_exact_upgrade_payload(self):
        with tempfile.TemporaryDirectory() as d:
            root=Path(d); a=root/"a";b=root/"b";a.mkdir();b.mkdir()
            (a/"app.dll").write_bytes(b"abc");(b/"app.dll").write_bytes(b"abc");(b/"user.txt").write_bytes(b"x")
            r=compare(a,b);self.assertEqual(r["matchedFiles"],1);self.assertEqual(len(r["extraFiles"]),1)
            (b/"app.dll").write_bytes(b"def")
            self.assertEqual(compare(a,b)["changed"],["app.dll"])
            (b/"app.dll").unlink()
            self.assertEqual(compare(a,b)["missing"],["app.dll"])
    def test_explicit_restricted_only(self):
        files=[{"path":f"data/saints/saints-syn-{m:02}.tsv","sha256":"a"*64,"reviewClass":"synaxarion-permission-not-established"} for m in range(1,13)]
        files.append({"path":"data/other.tsv","sha256":"b"*64,"reviewClass":"provenance-and-scope-review"})
        inv={"purpose":"release-content-inventory-only","publicReleaseApproved":False,"files":files,"synaxarionRows":3450}
        raw=json.dumps(inv).encode();r=exclusion_ledger(raw,inv)
        self.assertEqual(len(r["decisions"]),12)
        self.assertTrue(all(x["disposition"]=="exclude" for x in r["decisions"]))
        self.assertFalse(r["publicReleaseApproved"])
        inv["files"].pop(0)
        with self.assertRaises(ValueError):exclusion_ledger(json.dumps(inv).encode(),inv)
if __name__=="__main__":unittest.main()
