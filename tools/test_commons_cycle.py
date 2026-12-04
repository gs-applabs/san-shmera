import json
import unittest
from unittest.mock import patch
from commons_cycle import registry, merge_cycle, read_cycle
from test_derivative_review_ledger import fixture

ENTRY={"runId":46951945079,"artifactId":15642239845,"sha256":"cb0875e7b9687cb30247e1557ee5b59c0094b1c2c99e85231e9642e92c8738c5","layout":"legacy-78"}
class CycleTests(unittest.TestCase):
    def test_registry(self):
        self.assertEqual(registry(json.dumps([ENTRY]).encode()),[ENTRY])
    def test_duplicate_run(self):
        with self.assertRaisesRegex(ValueError,"Duplicate run"):
            registry(json.dumps([ENTRY,ENTRY|{"layout":"cycle-v1"}]).encode())
    def test_changed_initial_pin(self):
        with self.assertRaisesRegex(ValueError,"Initial cycle pin"):
            registry(json.dumps([ENTRY|{"artifactId":1}]).encode())
    def test_invalid_archive(self):
        with self.assertRaisesRegex(ValueError,"digest mismatch"):
            read_cycle(b"",b"bad",ENTRY,{})
    def test_unexpected_plan(self):
        with patch("commons_cycle.batches",return_value=[[{"pageId":1}]]):
            with self.assertRaisesRegex(ValueError,"Unexpected cycle plan"):
                merge_cycle(b"",{"rows":[]},[],[])
    def test_overlap(self):
        pins=[[{"pageId":1}]]
        with patch("commons_cycle.batches",return_value=pins):
            with self.assertRaisesRegex(ValueError,"Overlapping source"):
                merge_cycle(b"",{"rows":[{"taskId":"a","sourcePageId":1}]},pins,[{}])
if __name__=="__main__":unittest.main()
