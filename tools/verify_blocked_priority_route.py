"""Reproduce the exact blocked-route evidence offline, never retry Commons."""
import argparse
import json
import zipfile
from pathlib import Path
from replace_final_nine_images import read_prior
from replace_priority_images_review import stage, sha

PIN = "f97c8f98372bef2eb815fbbf95e9e5320f211ca6c6a0ab2b58e99f5fdd240fb7"

def expected_report(sources, records):
    return {"purpose": "priority-image-followup-review-only",
            "publicReleaseApproved": False, "originalCorpusChanged": False,
            "targetCount": 31, "priorReplacements": 22,
            "actualReviewReplacements": 22, "remaining": 9,
            "publicRightsApproved": 0, "requests": 1,
            "attempts": [{"id": s["id"], "status": "blocked-or-unavailable",
                          "paths": s["paths"], "reason": "robots.txt disallows endpoint"}
                         for s in sources], "targets": records}

def compare(archive, expected, report):
    if sha(archive.read_bytes()) != PIN:
        raise ValueError("Pinned failed-run archive changed")
    with zipfile.ZipFile(archive) as z:
        members = [i.filename for i in z.infolist() if not i.is_dir()]
        if len(members) != len(set(members)) or set(members) != set(expected) | {"report.json"}:
            raise ValueError("Unexpected failed-run archive membership")
        if z.getinfo("report.json").file_size > 2 * 1024 * 1024:
            raise ValueError("Report exceeds bound")
        if json.loads(z.read("report.json")) != report:
            raise ValueError("Failed-run report differs")
        for name, body in expected.items():
            if z.getinfo(name).file_size != len(body) or z.read(name) != body:
                raise ValueError("Retained overlay differs: " + name)

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--prior", type=Path, required=True)
    parser.add_argument("--blocked", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    a = parser.parse_args()
    base = Path("source-evidence/priority-image-replacement")
    targets = json.loads((base / "targets.json").read_bytes())["targets"]
    manifest = json.loads((base / "final-nine.json").read_bytes())
    acquired = read_prior(a.prior, manifest["priorArtifact"], targets)
    remaining = {t["path"] for t in targets} - set(acquired)
    sources = manifest["sources"]
    if len(remaining) != 9 or len(sources) != 7 or remaining != {p for s in sources for p in s["paths"]}:
        raise ValueError("Blocked scope differs")
    a.out.mkdir(parents=True, exist_ok=False)
    records = stage(a.out, targets, acquired)
    expected = {p.relative_to(a.out).as_posix(): p.read_bytes()
                for p in (a.out / "overlay").rglob("*") if p.is_file()}
    report = expected_report(sources, records)
    compare(a.blocked, expected, report)
    result = {"purpose": "retained-blocked-route-verification-only",
              "sourceRun": 47329908148, "sourceArtifact": 15839706298,
              "archiveSha256": PIN, "verifiedOverlayFiles": len(expected),
              "originalCorpusChanged": False, "publicReleaseApproved": False,
              "allReplacementsComplete": False, "actualReviewReplacements": 22,
              "remaining": 9, "newAcquisitionRequests": 0, "blockedPaths": sorted(remaining)}
    (a.out / "blocked-route-audit.json").write_text(json.dumps(result, indent=2)+"\n", encoding="utf-8")
    print(json.dumps(result, indent=2))

if __name__ == "__main__":
    main()
