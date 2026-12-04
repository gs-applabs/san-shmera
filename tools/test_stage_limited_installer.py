"""Regression tests for the conservative limited installer file selection."""
import hashlib
from pathlib import Path
import tempfile
import unittest
from stage_limited_installer import stage
from derivative_review_ledger import load

FACTS=load(Path("docs/independent-fixed-feasts.json").read_bytes())
def report(root):
    files=[{"path":p.relative_to(root).as_posix(),"bytes":p.stat().st_size,"sha256":hashlib.sha256(p.read_bytes()).hexdigest()} for p in root.rglob("*") if p.is_file()]
    return {"purpose":"embedded-and-loose-preview-inventory-only","publicReleaseApproved":False,"fileCount":len(files),"files":files}
class Tests(unittest.TestCase):
    def test_exact_license_and_legacy_exclusion(self):
        with tempfile.TemporaryDirectory() as d:
            root=Path(d);pub=root/"pub";pub.mkdir();(pub/"Chronikologio.Wpf.Preview.exe").write_bytes(b"fixture")
            (pub/"data").mkdir();(pub/"data"/"secret.tsv").write_bytes(b"not included")
            lic=root/"src/Chronikologio.Core/AstronomyEngine-LICENSE.txt";lic.parent.mkdir(parents=True);lic.write_bytes(b"license")
            (pub/lic.name).write_bytes(b"license")
            notice=root/"notice";notice.write_bytes(b"review")
            result=stage(pub,report(pub),FACTS,notice,root/"out",root)
            self.assertFalse(result["publicReleaseApproved"]);self.assertEqual(result["feastRows"],9)
            self.assertFalse((root/"out/data/secret.tsv").exists())
            self.assertEqual((root/"out"/lic.name).read_bytes(),b"license")
            (pub/lic.name).write_bytes(b"changed")
            with self.assertRaises(ValueError):stage(pub,report(pub),FACTS,notice,root/"bad",root)
            (pub/lic.name).write_bytes(b"license");(pub/"unexpected.txt").write_bytes(b"unknown")
            with self.assertRaises(ValueError):stage(pub,report(pub),FACTS,notice,root/"bad2",root)
if __name__=="__main__":unittest.main()
