import hashlib
import json
import tempfile
import unittest
import zipfile
from pathlib import Path
from materialize_certified_priority_profile import extract_certified

def sha(b): return hashlib.sha256(b).hexdigest()

class ArchiveTests(unittest.TestCase):
    def exercise(self, *, extra=False, approval=False, wrong_hash=False, duplicate=False):
        with tempfile.TemporaryDirectory() as d:
            root=Path(d)
            body=b"synthetic inner zip bytes"
            profiles={"research-22":(False,22,sha(body))}
            audit={"purpose":"independent-offline-byte-audit","publicReleaseApproved":approval,
                   "originalCorpusChanged":False,"profiles":[{"profile":"research-22",
                   "replaced":22,"excluded":9,"archiveSha256":sha(body),"archiveBytes":len(body),
                   "publicReleaseApproved":False}]}
            archive=root/"outer.zip"
            with zipfile.ZipFile(archive,"w") as z:
                z.writestr("research-22.zip",body)
                z.writestr("audit.json",json.dumps(audit))
                if extra: z.writestr("../extra",b"x")
                if duplicate: z.writestr("audit.json",json.dumps(audit))
            pin=sha(archive.read_bytes()) if not wrong_hash else "0"*64
            dest=root/"inner.zip"
            extract_certified(archive,"research-22",dest,pin,profiles)
            self.assertEqual(dest.read_bytes(),body)
    def test_exact(self): self.exercise()
    def test_outer_digest(self):
        with self.assertRaises(ValueError): self.exercise(wrong_hash=True)
    def test_extra_member(self):
        with self.assertRaises(ValueError): self.exercise(extra=True)
    def test_approval_flip(self):
        with self.assertRaises(ValueError): self.exercise(approval=True)
    def test_duplicate(self):
        with self.assertWarns(UserWarning):
            with self.assertRaises(ValueError): self.exercise(duplicate=True)

if __name__=="__main__": unittest.main()
