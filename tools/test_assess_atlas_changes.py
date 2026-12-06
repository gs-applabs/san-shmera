import copy
import unittest
from assess_atlas_changes import ASSESSMENT, validate
from derivative_review_ledger import load
from retain_atlas_review import DEST, verify_directory

class AtlasAssessmentTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.raw = verify_directory(DEST)
        cls.assessment = load(ASSESSMENT.read_bytes())
    def test_immutable_evidence_directory_separate(self):
        self.assertNotEqual(DEST.resolve(), ASSESSMENT.parent.resolve())
        self.assertEqual({'records.json', 'manifest.json'}, {p.name for p in DEST.iterdir()})
    def test_exact_complete_assessment(self):
        r = validate(self.raw, self.assessment)
        self.assertEqual(15, r["assessed"])
        self.assertEqual(4, r["coordinateReviewOpen"])
        self.assertEqual(31, r["baselineRetained"])
        self.assertFalse(r["publicReleaseApproved"])
    def test_incomplete_or_duplicate(self):
        for duplicate in (False, True):
            a = copy.deepcopy(self.assessment)
            a["decisions"].pop()
            if duplicate: a["decisions"].append(a["decisions"][0])
            with self.assertRaises(ValueError): validate(self.raw, a)
    def test_no_approval(self):
        a = copy.deepcopy(self.assessment)
        a["decisions"][0]["replacementApproved"] = True
        with self.assertRaises(ValueError): validate(self.raw, a)
    def test_large_movement_not_negligible(self):
        a = copy.deepcopy(self.assessment)
        a["decisions"][0]["status"] = "retain-negligible"
        with self.assertRaises(ValueError): validate(self.raw, a)
    def test_supported_claim_needs_source(self):
        a = copy.deepcopy(self.assessment)
        next(r for r in a["decisions"] if r["status"] == "fact-supported")["evidenceUrls"] = []
        with self.assertRaises(ValueError): validate(self.raw, a)
if __name__ == "__main__":
    unittest.main()
