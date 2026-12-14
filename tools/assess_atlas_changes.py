"""Verify the documented atlas assessment against exact retained evidence, offline."""
import argparse
from collections import Counter
import json
from pathlib import Path
from derivative_review_ledger import evidence_url, load, plain
from retain_atlas_review import DEST, verify_directory
from retain_giga2_evidence import json_bytes
from triage_atlas_changes import build, RECORDS_SHA

ASSESSMENT = Path(__file__).resolve().parents[1] / "source-evidence/atlas-assessment-46846462659/assessment.json"
ALLOWED = {
    "geometry": {"retain-negligible", "coordinate-deferred"},
    "new-position": {"coordinate-deferred"},
    "content": {"retain-editorial", "fact-supported", "title-supported"},
    "title-disambiguation": {"title-supported", "title-source-supported"},
}
def validate(raw, assessment):
    triage = build(raw)
    expected = {r["id"]: r for r in triage["records"] if r["category"] != "format-or-metadata"}
    if (assessment["schemaVersion"] != 1 or assessment["purpose"] != "atlas-evidence-assessment-only"
            or assessment["recordsSha256"] != RECORDS_SHA or assessment["replacementApproved"] is not False
            or assessment["publicReleaseApproved"] is not False):
        raise ValueError("Invalid assessment scope")
    plain(assessment["reviewer"], 120)
    from datetime import date
    date.fromisoformat(assessment["reviewedOn"])
    found = set()
    counts = Counter()
    for row in assessment["decisions"]:
        key, status = row["id"], row["status"]
        if key not in expected or key in found or status not in ALLOWED[expected[key]["category"]]:
            raise ValueError("Invalid or duplicate assessment identity")
        if row["baselineAction"] != "retain" or row["replacementApproved"] is not False:
            raise ValueError("Assessment may not authorize replacement")
        urls = row["evidenceUrls"]
        if not isinstance(urls, list) or len(urls) > 10 or len(set(evidence_url(u) for u in urls)) != len(urls):
            raise ValueError("Invalid evidence URLs")
        if status in {"fact-supported", "title-supported", "title-source-supported"} and not urls:
            raise ValueError("Source required")
        if status == "retain-negligible" and not (expected[key]["distanceKm"] is not None and 0 <= expected[key]["distanceKm"] < .02):
            raise ValueError("Movement is not within the assessment threshold")
        if status == "retain-editorial" and expected[key]["currentRuntimeFields"]:
            raise ValueError("Editorial decision changes current runtime")
        plain(row["notes"], 2000)
        found.add(key)
        counts[status] += 1
    if found != set(expected):
        raise ValueError("Incomplete assessment")
    return {"purpose": "atlas-evidence-assessment-only", "recordsSha256": RECORDS_SHA,
            "assessed": len(found), "statusCounts": dict(sorted(counts.items())),
            "coordinateReviewOpen": counts["coordinate-deferred"],
            "baselineRetained": 31, "replacementApproved": False, "publicReleaseApproved": False}

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()
    report = validate(verify_directory(DEST), load(ASSESSMENT.read_bytes()))
    with args.out.open("xb") as stream:
        stream.write(json_bytes(report))
    print(json.dumps(report, indent=2))
if __name__ == "__main__":
    main()
