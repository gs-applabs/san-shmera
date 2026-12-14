import json
import tempfile
import unittest
import zipfile
from pathlib import Path
from verify_priority_review_profiles import verify_zip


class ArchiveTests(unittest.TestCase):
    def check(self, members, report=None, expected=None):
        with tempfile.TemporaryDirectory() as d:
            p = Path(d) / "review.zip"
            with zipfile.ZipFile(p, "w") as z:
                z.writestr("manifest.json", json.dumps({"publicReleaseApproved": False}))
                for name, body in members:
                    z.writestr(name, body)
            verify_zip(p, expected if expected is not None else {"overlay/data/x.webp": b"abc"},
                       report if report is not None else {"publicReleaseApproved": False})

    def test_exact(self):
        self.check([("overlay/data/x.webp", b"abc")])

    def test_changed_bytes(self):
        with self.assertRaises(ValueError):
            self.check([("overlay/data/x.webp", b"xyz")])

    def test_missing(self):
        with self.assertRaises(ValueError):
            self.check([])

    def test_extra(self):
        with self.assertRaises(ValueError):
            self.check([("overlay/data/x.webp", b"abc"), ("extra", b"a")])

    def test_duplicate(self):
        with self.assertWarns(UserWarning):
            with self.assertRaises(ValueError):
                self.check([("overlay/data/x.webp", b"abc"), ("overlay/data/x.webp", b"abc")])

    def test_approval_flip(self):
        with self.assertRaises(ValueError):
            self.check([("overlay/data/x.webp", b"abc")], {"publicReleaseApproved": True})

    def test_traversal(self):
        with self.assertRaises(ValueError):
            self.check([("../x", b"a")], expected={"../x": b"a"})


if __name__ == "__main__":
    unittest.main()
