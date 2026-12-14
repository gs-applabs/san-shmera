import unittest
from unittest.mock import patch
from multi_commons_pilot import batches, verify_fourth, MAX_TOTAL

class MultiTests(unittest.TestCase):
    def test_bad_archive_rejected(self):
        with self.assertRaisesRegex(ValueError,"digest mismatch"):
            verify_fourth(b"bad",b"",{},[])
    def test_shared_budget_and_disjoint(self):
        calls=[]
        def select(raw,done,budget):
            calls.append((set(done),budget))
            return ([{"pageId":len(calls)+1,"bytes":MAX_TOTAL//2}],2)
        with patch("multi_commons_pilot.select",side_effect=select):
            result=batches(b"",{1})
        self.assertEqual(len(result),2)
        self.assertEqual(calls,[({1},MAX_TOTAL),({1,2},MAX_TOTAL//2)])
    def test_empty_stops(self):
        with patch("multi_commons_pilot.select",return_value=([],0)) as s:
            self.assertEqual(batches(b"",set()),[])
            s.assert_called_once()
if __name__=="__main__":unittest.main()
