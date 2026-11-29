import copy
import json
import unittest
from pathlib import Path
from check_source_register import validate

class SourceRegisterTests(unittest.TestCase):
    def setUp(self):
        self.data=json.loads(Path(__file__).with_name("source-register.json").read_text(encoding="utf-8"))
    def test_candidate_register_is_valid(self):
        result=validate(self.data)
        self.assertEqual(sum(result.values()),len(self.data["sources"]))
    def test_missing_workstream(self):
        self.data["sources"].pop()
        with self.assertRaises(ValueError): validate(self.data)
    def test_unsubstantiated_approval(self):
        self.data["sources"][0]["status"]="approved"
        with self.assertRaises(ValueError): validate(self.data)
    def test_approval_requires_archive_and_reviewer(self):
        item=self.data["sources"][0]
        item.update(status="approved", accessBlocker=None, datasetVersion="fixture", reviewedOn="2026-11-29",
                    termsUrl="https://example.invalid/terms", licenseEvidence="fixture")
        with self.assertRaises(ValueError): validate(self.data)
        item.update(archiveSha256="a"*64, reviewer="Synthetic fixture", attribution="fixture", artifactName="fixture.csv")
        self.assertEqual(validate(self.data)["approved"],1)
        item["archiveSha256"]="invalid"
        with self.assertRaises(ValueError): validate(self.data)
    def test_unsafe_url(self):
        self.data["sources"][0]["url"]="https://user@example.org:444/"
        with self.assertRaises(ValueError): validate(self.data)
    def test_duplicate(self):
        self.data["sources"].append(copy.deepcopy(self.data["sources"][0]))
        with self.assertRaises(ValueError): validate(self.data)
    def test_blocker_must_have_reason(self):
        self.data["sources"][0]["status"]="blocked"
        self.data["sources"][0]["accessBlocker"]=None
        with self.assertRaises(ValueError): validate(self.data)

if __name__=="__main__":
    unittest.main()
