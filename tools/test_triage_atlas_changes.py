import unittest
from triage_atlas_changes import classify, exact_format_change, build

def record(changes, old=(1,2), new=(1,2), km=0):
    return {"id":"123","uri":"https://pleiades.stoa.org/places/123","oldPoint":old,"newPoint":new,
            "distanceKm":km,"changes":[{"field":f,"before":b,"after":a} for f,b,a in changes]}

class AtlasTriageTests(unittest.TestCase):
    def test_exact_format_only(self):
        r=classify(record([("created","a","b"),("details","text","<p>text</p>"),("description","text","text.")]))
        self.assertEqual("format-or-metadata",r["category"])
        self.assertEqual([],r["currentRuntimeFields"])
        self.assertFalse(r["replacementApproved"])
    def test_no_arbitrary_markup_normalization(self):
        self.assertFalse(exact_format_change({"field":"details","before":"text","after":"<p>other</p>"}))
        self.assertEqual("content",classify(record([("details","text","<p>other</p>")]))["category"])
    def test_title_qualifier(self):
        r=classify(record([("title","Chalkis","Chalkis (Elis)")]))
        self.assertEqual("title-disambiguation",r["category"])
        self.assertEqual(["title"],r["currentRuntimeFields"])
    def test_new_coordinate_always_priority_zero(self):
        r=classify(record([("representative_latitude","","1")],None,(1,2),None))
        self.assertEqual(("new-position",0),(r["category"],r["priority"]))
    def test_geometry_small_and_large(self):
        for km,priority in ((0.014,1),(17.492,0)):
            r=classify(record([("representative_latitude","1","2")],(1,2),(2,2),km))
            self.assertEqual(("geometry",priority),(r["category"],r["priority"]))
    def test_substantive_description_requires_review(self):
        r=classify(record([("description","old","new claim")]))
        self.assertEqual("content",r["category"])
        self.assertEqual("keep-baseline-until-reviewed",r["recommendation"])
    def test_unpinned_payload_rejected(self):
        with self.assertRaises(ValueError):build(b"{}")
if __name__=="__main__":unittest.main()
