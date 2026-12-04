import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch
from retain_atlas_review import category, manifest, retain, verify_directory, ARTIFACT
class AtlasRetentionTests(unittest.TestCase):
    def test_priority(self):
        self.assertEqual("geometry",category(["created","representative_latitude"]))
        self.assertEqual("content",category(["created","description"]))
        self.assertEqual("metadata-only",category(["created"]))
    def test_manifest_binds_bytes_and_never_approves(self):
        m=json.loads(manifest(b"abc"))
        self.assertEqual(ARTIFACT,m["artifactId"])
        self.assertFalse(m["replacementApproved"])
        self.assertFalse(m["publicReleaseApproved"])
        self.assertNotEqual(manifest(b"abc"),manifest(b"abd"))
    def test_bad_archive_and_no_destination(self):
        with TemporaryDirectory() as d:
            root=Path(d); z=root/"bad.zip";z.write_bytes(b"bad")
            with self.assertRaises(ValueError):retain(z,root/"out")
            self.assertFalse((root/"out").exists())
    def test_changed_retained_bytes_rejected(self):
        with TemporaryDirectory() as d:
            root=Path(d)
            (root/"records.json").write_bytes(b"original")
            (root/"manifest.json").write_bytes(manifest(b"original"))
            with patch("retain_atlas_review.verify") as verify:
                self.assertEqual(b"original",verify_directory(root))
                verify.assert_called_once_with(b"original")
                (root/"records.json").write_bytes(b"modified")
                with self.assertRaises(ValueError):verify_directory(root)
                self.assertEqual(1,verify.call_count)
    def test_unexpected_files_rejected(self):
        with TemporaryDirectory() as d:
            root=Path(d)
            (root/"extra.json").write_text("{}")
            with self.assertRaises(ValueError):verify_directory(root)
if __name__=="__main__":unittest.main()
