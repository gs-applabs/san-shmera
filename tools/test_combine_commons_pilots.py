import copy
import unittest
from combine_commons_pilots import merge_rows

class MergeTests(unittest.TestCase):
    def setUp(self):
        self.tasks={"a":{"sourcePageId":1,"localSha256":"a"*64,"sourceUrl":"https://example.org/a","files":["a.webp"],"priority":3}}
        self.row={"taskId":"a","sourcePageId":1,"localSha256":"a"*64,"sourceUrl":"https://example.org/a","localReferences":1,"priority":3,"publicReleaseApproved":False,"status":"different-decoded-pixels","originalSha256":"b"*64,"originalDimensions":[1,1],"localDimensions":[1,1],"originalRgbaSha256":"c"*64,"localRgbaSha256":"d"*64}
    def report(self,row):
        return {"rows":[row],"publicReleaseApproved":False}
    def test_disjoint(self):
        empty=dict(self.row,status="original-not-supplied",originalSha256=None)
        self.assertEqual(merge_rows(self.tasks,[self.report(empty),self.report(self.row)]),{"a":self.row})
    def test_overlap(self):
        with self.assertRaises(ValueError):merge_rows(self.tasks,[self.report(self.row)]*2)
    def test_changed_local_hash(self):
        with self.assertRaises(ValueError):merge_rows(self.tasks,[self.report(dict(self.row,localSha256="e"*64))])
    def test_false_approval(self):
        with self.assertRaises(ValueError):merge_rows(self.tasks,[self.report(dict(self.row,publicReleaseApproved=True))])
    def test_contradictory_pixels(self):
        with self.assertRaises(ValueError):merge_rows(self.tasks,[self.report(dict(self.row,localRgbaSha256="c"*64))])
    def test_missing_task(self):
        with self.assertRaises(ValueError):merge_rows(self.tasks,[{"rows":[],"publicReleaseApproved":False}])
    def test_missing_original_digest(self):
        with self.assertRaises(ValueError):merge_rows(self.tasks,[self.report(dict(self.row,originalSha256=None))])

if __name__=="__main__":unittest.main()
