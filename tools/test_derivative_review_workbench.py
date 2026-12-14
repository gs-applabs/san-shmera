import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
from derivative_review_ledger import new_ledger, sha
from derivative_review_workbench import render, model
from test_derivative_review_ledger import fixture

class WorkbenchTests(unittest.TestCase):
    def setUp(self):
        self.temp=TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root=Path(self.temp.name)
        self.images=self.root/"images";self.images.mkdir()
        self.out=self.root/"review.html"
        self.q=fixture()
        for task in self.q["tasks"]:
            raw=b"synthetic-image"
            (self.images/task["files"][0]).write_bytes(raw)
            task["localSha256"]=sha(raw)
    def raw(self):return json.dumps(self.q).encode()
    def test_exact_local_paths_no_images_embedded(self):
        self.assertEqual(2,render(self.raw(),self.images,self.out))
        html=self.out.read_text(encoding="utf-8")
        self.assertIn("images/1.webp",html)
        self.assertNotIn("synthetic-image",html)
        self.assertIn("connect-src 'none'",html)
        with self.assertRaises(FileExistsError):render(self.raw(),self.images,self.out)
    def test_script_data_escaped(self):
        self.q["tasks"][0]["sourceTitle"]="</script><img src=x>"
        render(self.raw(),self.images,self.out)
        self.assertNotIn("</script><img src=x>",self.out.read_text(encoding="utf-8"))
    def test_reject_changed_image_and_path(self):
        (self.images/"1.webp").write_bytes(b"changed")
        with self.assertRaises(ValueError):model(self.raw(),self.images,self.out)
        for path in ("../1.webp","/1.webp","C:1.webp","folder\\1.webp","1.png"):
            self.q["tasks"][0]["files"]=[path]
            with self.subTest(path=path),self.assertRaises(ValueError):model(self.raw(),self.images,self.out)
    def test_reject_non_https_source(self):
        self.q["tasks"][0]["sourceUrl"]="javascript:alert(1)"
        with self.assertRaises(ValueError):model(self.raw(),self.images,self.out)
    def test_resume_exact_validated_ledger(self):
        raw=self.raw();ledger=new_ledger(raw)
        task=self.q["tasks"][0]
        ledger["decisions"]=[{"taskId":"1:"+task["localSha256"],"status":"defer","reviewer":"Reviewer","reviewedOn":"2026-12-02","notes":"Pending","evidenceUrls":[]}]
        self.assertEqual(ledger,model(raw,self.images,self.out,ledger)["ledger"])
        with self.assertRaises(ValueError):model(raw+b" ",self.images,self.out,ledger)
if __name__=="__main__":
    unittest.main()
