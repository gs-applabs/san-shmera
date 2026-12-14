import tempfile
from pathlib import Path
import unittest
from audit_asset_formats import audit,webm_signature
class AssetTests(unittest.TestCase):
    def test_legacy_is_reported_new_files_fail_and_technical_formats_exempted(self):
        with tempfile.TemporaryDirectory() as d:
            root=Path(d)
            names=["data/old.jpg","data/new.png","data/fake.webp","data/still.webp","data/clip.webm","installer/header.bmp","src/app.ico","vendor/stock.png"]
            for name in names:
                p=root/name;p.parent.mkdir(parents=True,exist_ok=True);p.write_bytes(b"fixture")
            (root/"data/still.webp").write_bytes(b"RIFF"+(16).to_bytes(4,"little")+b"WEBPVP8L"+(4).to_bytes(4,"little")+b"abcd")
            (root/"data/clip.webm").write_bytes(bytes.fromhex("1a45dfa387428284")+b"webm")
            result=audit(root,names,{"data/new.png","data/fake.webp"})
            self.assertEqual(2,result["blockingCount"])
            self.assertEqual(3,len(result["issues"]))
            self.assertEqual(3,sum(result["technicalOrEvidenceExceptions"].values()))
            self.assertEqual(3,audit(root,names,set(),True)["blockingCount"])
    def test_webm_not_arbitrary_ebml_or_matroska(self):
        self.assertTrue(webm_signature(bytes.fromhex("1a45dfa387428284")+b"webm"))
        self.assertFalse(webm_signature(bytes.fromhex("1a45dfa38b428288")+b"matroska"))
        self.assertFalse(webm_signature(bytes.fromhex("1a45dfa3ff")))
    def test_missing_asset_is_not_grandfathered(self):
        with tempfile.TemporaryDirectory() as d:
            self.assertEqual(1,audit(Path(d),["data/missing.webp"],set())["blockingCount"])
if __name__=="__main__":unittest.main()
