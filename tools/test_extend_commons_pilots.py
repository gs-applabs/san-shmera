import unittest
from unittest.mock import patch
from extend_commons_pilots import verify_archive, verify_batch, extend
class ExtendTests(unittest.TestCase):
    def test_bad_archive(self):
        with self.assertRaisesRegex(ValueError,"digest mismatch"):
            verify_archive(b"",b"bad",{},{},[],[])
    def test_bad_queue(self):
        with self.assertRaisesRegex(ValueError,"Queue or prior"):
            extend(b"",{},[],[])
    def test_incomplete_originals(self):
        report={"purpose":"offline-image-comparison-evidence-only","queueSha256":"bad","publicReleaseApproved":False}
        with patch("extend_commons_pilots.index_queue",return_value={}),patch("extend_commons_pilots.plan",return_value=[]):
            with self.assertRaisesRegex(ValueError,"Batch identity"):
                verify_batch(b"",report,[])
if __name__=="__main__":unittest.main()
