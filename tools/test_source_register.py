import copy
import json
import unittest
from pathlib import Path
from check_source_register import validate, load_register
from tempfile import TemporaryDirectory

class SourceRegisterTests(unittest.TestCase):
    def setUp(self):
        self.data=load_register(Path(__file__).with_name("source-register.json"))
    def test_candidate_register_is_valid(self):
        result=validate(self.data)
        self.assertEqual(sum(result.values()),len(self.data["sources"]))
    def test_missing_workstream(self):
        # The register is extensible. Remove each mandatory ID explicitly,
        # not the last (possibly optional) source in the current ordering.
        for number in range(1, 13):
            required_id = f"EXT-{number:02}"
            with self.subTest(required_id=required_id):
                data = copy.deepcopy(self.data)
                data["sources"] = [s for s in data["sources"] if s["id"] != required_id]
                with self.assertRaisesRegex(ValueError, "Required source workstreams missing"):
                    validate(data)

    def test_optional_workstreams_and_order_do_not_affect_required_coverage(self):
        required = {f"EXT-{number:02}" for number in range(1, 13)}
        data = copy.deepcopy(self.data)
        data["sources"] = [s for s in data["sources"] if s["id"] in required]
        self.assertEqual(sum(validate(data).values()), 12)
        data["sources"].reverse()
        self.assertEqual(sum(validate(data).values()), 12)
        data["sources"] = list(reversed(self.data["sources"]))
        self.assertEqual(sum(validate(data).values()), len(self.data["sources"]))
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
    def test_ambiguous_or_nonpublic_url_syntax(self):
        for url in (" https://example.org", "https://exa\\nmple.org", "https://example.org/a b",
                    "https://example.org\\\\@evil.org", "https://127.0.0.1",
                    "https://[::1]", "https://localhost", "https://service.local",
                    "https://127.1", "https://%65xample.org", "https://example..org",
                    "https://-example.org"):
            with self.subTest(url=url):
                data=copy.deepcopy(self.data)
                data["sources"][0]["url"]=url
                with self.assertRaisesRegex(ValueError,"unsafe url"):
                    validate(data)
    def test_invalid_record_types_and_ids(self):
        for value in (None, [], {"schemaVersion":True,"sources":[]}, {"schemaVersion":1,"sources":[None]}):
            with self.subTest(value=value), self.assertRaises(ValueError):
                validate(value)
        for key,value in (("id",""),("id"," EXT-01"),("status",[]),("accessBlocker"," ")):
            with self.subTest(key=key):
                data=copy.deepcopy(self.data)
                data["sources"][0][key]=value
                with self.assertRaises(ValueError):
                    validate(data)
    def test_duplicate_json_keys_rejected_before_validation(self):
        with TemporaryDirectory() as directory:
            path=Path(directory)/"register.json"
            path.write_text('{"schemaVersion":1,"sources":[{"status":"restricted","status":"approved"}]}',encoding="utf-8")
            with self.assertRaisesRegex(ValueError,"Duplicate JSON key"):
                load_register(path)
    def test_duplicate(self):
        self.data["sources"].append(copy.deepcopy(self.data["sources"][0]))
        with self.assertRaises(ValueError): validate(self.data)
    def test_blocker_must_have_reason(self):
        self.data["sources"][0]["status"]="blocked"
        self.data["sources"][0]["accessBlocker"]=None
        with self.assertRaises(ValueError): validate(self.data)

if __name__=="__main__":
    unittest.main()
