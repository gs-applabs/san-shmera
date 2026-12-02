import hashlib
import io
import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
from PIL import Image
from derivative_review_ledger import sha
from compare_derivative_originals import compare,source_pin
from test_derivative_review_ledger import fixture

def encoded(format, color, size=(8,8), **kwargs):
    f=io.BytesIO()
    Image.new("RGBA",size,color).save(f,format=format,**kwargs)
    return f.getvalue()

class ComparisonTests(unittest.TestCase):
    def setUp(self):
        temp=TemporaryDirectory();self.addCleanup(temp.cleanup)
        root=Path(temp.name);self.images=root/"images";self.originals=root/"originals"
        self.images.mkdir();self.originals.mkdir()
        self.original=encoded("PNG",(200,40,30,255))
        self.local=encoded("WEBP",(200,40,30,255),lossless=True)
        self.q=fixture()
        for task in self.q["tasks"]:
            task["originalSha1"]=hashlib.sha1(self.original).hexdigest()
            task["originalBytes"]=len(self.original)
            task["localSha256"]=sha(self.local)
            (self.images/task["files"][0]).write_bytes(self.local)
    def run_compare(self):return compare(json.dumps(self.q).encode(),self.originals,self.images)
    def test_empty_originals_are_not_reviewed(self):
        r=self.run_compare()
        self.assertEqual({"original-not-supplied":2},r["statusCounts"])
        self.assertFalse(r["publicReleaseApproved"])
    def test_verified_equal_samples(self):
        (self.originals/"1.png").write_bytes(self.original)
        r=self.run_compare()
        self.assertEqual("equal-oriented-rgba-samples",r["rows"][0]["status"])
        self.assertFalse(r["rows"][0]["publicReleaseApproved"])
        self.assertNotEqual(sha(self.local),sha(self.original))
    def test_source_pin_mismatch(self):
        (self.originals/"1.png").write_bytes(encoded("PNG",(0,0,0,255)))
        self.assertEqual("source-pin-mismatch",self.run_compare()["rows"][0]["status"])
    def test_different_pixels_not_identity_rejection(self):
        (self.originals/"1.png").write_bytes(self.original)
        other=encoded("WEBP",(0,0,0,255),lossless=True)
        (self.images/"1.webp").write_bytes(other);self.q["tasks"][0]["localSha256"]=sha(other)
        self.assertEqual("different-decoded-pixels",self.run_compare()["rows"][0]["status"])
    def test_changed_local_bytes_fail(self):
        (self.originals/"1.png").write_bytes(self.original)
        (self.images/"1.webp").write_bytes(b"changed")
        with self.assertRaises(ValueError):self.run_compare()
    def test_duplicate_originals_fail(self):
        (self.originals/"1.png").write_bytes(self.original)
        (self.originals/"1.webp").write_bytes(self.local)
        with self.assertRaises(ValueError):self.run_compare()
    def test_base36_sha1(self):
        n=int(hashlib.sha1(self.original).hexdigest(),16);s=""
        while n:
            n,r=divmod(n,36);s="0123456789abcdefghijklmnopqrstuvwxyz"[r]+s
        self.assertTrue(source_pin(self.original,s.rjust(31,"0"),len(self.original)))
        self.assertFalse(source_pin(self.original,s.rjust(31,"0"),len(self.original)+1))
if __name__=="__main__":
    unittest.main()
