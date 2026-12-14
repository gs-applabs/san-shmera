import copy
import csv
import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
from derivative_review_ledger import index_queue, new_ledger, validate, write_csv, load

def fixture():
    tasks = []
    for page in (1, 2):
        tasks.append({"sourcePageId": page, "localSha256": "a"*64, "priority": page,
            "sourceUrl": "https://commons.wikimedia.org/wiki/File:Example.jpg",
            "declaredLicense": "=1+1", "reasons": ["derivative-identity-unverified"],
            "files": [f"{page}.webp"], "reviewStatus": "pending", "publicReleaseApproved": False})
    return {"purpose": "manual-derivative-review-only", "publicReleaseApproved": False,
            "reviewTasks": 2, "sourceGroups": 2, "localReferences": 2, "tasks": tasks}

def encode(q):
    return json.dumps(q).encode()

class LedgerTests(unittest.TestCase):
    def setUp(self):
        self.raw = encode(fixture())
        self.ledger = new_ledger(self.raw)
        self.row = {"taskId": "1:"+"a"*64, "status": "identity-supported",
            "reviewer": "Reviewer", "reviewedOn": "2026-12-02",
            "evidenceUrls": ["https://example.org/evidence"], "notes": "Visual comparison recorded."}

    def test_empty_and_reviewed_are_never_approved(self):
        self.assertEqual(2, validate(self.raw, self.ledger)["withoutDecision"])
        self.ledger["decisions"].append(self.row)
        r = validate(self.raw, self.ledger)
        self.assertEqual(1, r["recordedDecisions"])
        self.assertEqual(1, r["withoutDecision"])
        self.assertFalse(r["publicReleaseApproved"])

    def test_modified_bytes_or_approval_rejected(self):
        with self.assertRaises(ValueError):
            validate(self.raw+b" ", self.ledger)
        self.ledger["publicReleaseApproved"] = True
        with self.assertRaises(ValueError):
            validate(self.raw, self.ledger)

    def test_bad_decisions(self):
        for changes in ({"taskId": "unknown"}, {"status": "approved"},
                        {"evidenceUrls": []}, {"evidenceUrls": ["http://example.org"]},
                        {"evidenceUrls": ["https://user:pass@example.org"]},
                        {"reviewedOn": "2026-02-30"}, {"notes": ""}):
            candidate = new_ledger(self.raw)
            candidate["decisions"] = [self.row | changes]
            with self.subTest(changes=changes), self.assertRaises(ValueError):
                validate(self.raw, candidate)
        self.ledger["decisions"] = [self.row, copy.deepcopy(self.row)]
        with self.assertRaises(ValueError):
            validate(self.raw, self.ledger)

    def test_defer_without_evidence(self):
        self.ledger["decisions"] = [self.row | {"status": "defer", "evidenceUrls": []}]
        self.assertEqual({"defer": 1}, validate(self.raw, self.ledger)["statusCounts"])

    def test_queue_duplicates_and_coverage(self):
        q = fixture()
        q["tasks"][1] = copy.deepcopy(q["tasks"][0])
        with self.assertRaises(ValueError):
            index_queue(encode(q))
        q = fixture()
        q["localReferences"] = 1
        with self.assertRaises(ValueError):
            index_queue(encode(q))
        with self.assertRaises(ValueError):
            load(b'{"x":1,"x":2}')

    def test_csv_formula_escaping_and_no_overwrite(self):
        with TemporaryDirectory() as d:
            output = Path(d)/"review.csv"
            write_csv(self.raw, output)
            with output.open(encoding="utf-8-sig", newline="") as stream:
                rows = list(csv.DictReader(stream))
            self.assertEqual(2, len(rows))
            self.assertEqual("'=1+1", rows[0]["declared_license"])
            with self.assertRaises(FileExistsError):
                write_csv(self.raw, output)

if __name__ == "__main__":
    unittest.main()
