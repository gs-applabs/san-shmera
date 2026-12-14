"""Independent offline byte audit of the two priority review packages."""
import argparse
import hashlib
import json
import stat
import zipfile
from pathlib import Path, PurePosixPath
from replace_final_nine_images import read_prior
from pack_media import check_unlinked


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def sha(body):
    return hashlib.sha256(body).hexdigest()


def inventory(root):
    check_unlinked(root)
    result = {}
    for p in root.rglob("*"):
        check_unlinked(p)
        if p.is_file():
            result[p.relative_to(root).as_posix()] = digest(p)
        elif not p.is_dir():
            raise ValueError(f"Unexpected filesystem entry: {p}")
    return result


def require(condition, message):
    if not condition:
        raise ValueError(message)


def verify_zip(archive, expected, report):
    with zipfile.ZipFile(archive) as z:
        infos = z.infolist()
        names = [i.filename for i in infos]
        require(len(names) == len(set(names)), "Duplicate archive member")
        require(set(names) == set(expected) | {"manifest.json"}, "Archive membership mismatch")
        for i in infos:
            p = PurePosixPath(i.filename)
            require(not p.is_absolute() and ".." not in p.parts and "\\" not in i.filename
                    and not i.is_dir() and not stat.S_ISLNK(i.external_attr >> 16),
                    "Unsafe archive member")
            limit = 2 * 1024 * 1024 if i.filename == "manifest.json" else len(expected[i.filename])
            require(i.file_size <= limit, "Unexpected archive member length")
        require(json.loads(z.read("manifest.json")) == report, "Manifest mismatch")
        for name, body in expected.items():
            require(z.read(name) == body, f"Archive bytes mismatch: {name}")


def verify_profile(source, root, name, targets, acquired, baseline, museum_only, expected_count=None):
    selected = {p: v for p, v in acquired.items()
                if not museum_only or v[0]["classification"].startswith("museum-")}
    count = expected_count if expected_count is not None else (14 if museum_only else 22)
    require(len(targets) == 31 and len({t["path"] for t in targets}) == 31
            and len(selected) == count, "Unexpected review scope")
    expected = {}
    actions = {}
    row_edits = {}
    final_inventory = dict(baseline)
    old_hashes = {t["oldSha256"] for t in targets}
    for t in targets:
        p = t["path"]
        rel = p.removeprefix("data/")
        catalog = t["tsv"].removeprefix("data/")
        require(p.startswith("data/images/") and catalog.startswith("images/"),
                "Unexpected target scope")
        require(baseline.get(rel) == t["oldSha256"], f"Baseline changed: {p}")
        fields = t["oldRow"].split("|")
        k = t["pathIndex"]
        require(len(fields) == k + 5 and fields[k] == p.removeprefix("data/images/"),
                "Invalid source row")
        old = t["oldRow"].encode("utf-8")
        changes = row_edits.setdefault(catalog, {})
        require(old not in changes, "Duplicate catalogue row")
        if p in selected:
            s, webp, evidence = selected[p]
            require(sha(webp) == evidence["webpSha256"], "Unexpected replacement hash")
            fields[k+1:] = [s["caption"], s["credit"], s["rights"], evidence["objectUrl"]]
            require(all("|" not in f and "\n" not in f and "\r" not in f for f in fields),
                    "Invalid replacement fields")
            changes[old] = "|".join(fields).encode("utf-8")
            expected["overlay/" + p] = webp
            final_inventory[rel] = sha(webp)
            actions[p] = {"path": p, "status": "replaced-review-only",
                          "newSha256": sha(webp), "source": evidence}
        else:
            changes[old] = None
            del final_inventory[rel]
            actions[p] = {"path": p, "status": "excluded-image-only", "oldSha256": t["oldSha256"]}
    for rel, changes in row_edits.items():
        seen = set()
        parts = []
        for line in (source / rel).read_bytes().splitlines(keepends=True):
            body = line.rstrip(b"\r\n")
            if body not in changes:
                parts.append(line)
                continue
            require(body not in seen, "Duplicate baseline catalogue row")
            seen.add(body)
            if changes[body] is not None:
                parts.append(changes[body] + line[len(body):])
        require(seen == set(changes), "Missing baseline catalogue row")
        raw = b"".join(parts)
        expected["overlay/data/" + rel] = raw
        final_inventory[rel] = sha(raw)
    actual = inventory(root / name / "data")
    require(actual == final_inventory, f"Full review tree differs: {name}")
    require(not any(h in old_hashes for p, h in actual.items() if p.lower().endswith(".webp")),
            "An old priority image survives in the isolated copy")
    archive = root / (name + ".zip")
    with zipfile.ZipFile(archive) as z:
        require(z.getinfo("manifest.json").file_size <= 2 * 1024 * 1024, "Manifest too large")
        report = json.loads(z.read("manifest.json"))
    require(report.get("purpose") == "isolated-priority-image-review-only"
            and report.get("publicReleaseApproved") is False
            and report.get("originalCorpusChanged") is False
            and report.get("all31OriginalPathsAddressed") is True
            and report.get("replaced") == count and report.get("excluded") == 31 - count
            and report.get("otherOldByteMatches") == [], "Incorrect manifest status")
    require(len(report["actions"]) == 31
            and {a["path"]: a for a in report["actions"]} == actions, "Incorrect manifest actions")
    verify_zip(archive, expected, report)
    return {"profile": name, "replaced": count, "excluded": 31-count,
            "sourceFiles": len(baseline), "reviewFiles": len(actual),
            "unchangedFiles": sum(baseline.get(p) == h for p, h in actual.items()),
            "catalogueFiles": len(row_edits), "archiveSha256": digest(archive),
            "archiveBytes": archive.stat().st_size, "publicReleaseApproved": False}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--prior", type=Path, required=True)
    parser.add_argument("--profiles", type=Path, required=True)
    parser.add_argument("--report", type=Path, required=True)
    args = parser.parse_args()
    base = Path("source-evidence/priority-image-replacement")
    targets = json.loads((base / "targets.json").read_bytes())["targets"]
    pin = json.loads((base / "final-nine.json").read_bytes())["priorArtifact"]
    acquired = read_prior(args.prior, pin, targets)
    source = Path("data")
    baseline = inventory(source)
    profiles = [verify_profile(source, args.profiles, name, targets, acquired, baseline, museum)
                for name, museum in (("research-22", False), ("museum-14", True))]
    require(inventory(source) == baseline, "Original data changed during audit")
    result = {"purpose": "independent-offline-byte-audit", "publicReleaseApproved": False,
              "originalCorpusChanged": False, "profiles": profiles}
    with args.report.open("x", encoding="utf-8") as f:
        json.dump(result, f, ensure_ascii=False, indent=2)
        f.write("\n")
    print(json.dumps(result, indent=2))


if __name__ == "__main__":
    main()
