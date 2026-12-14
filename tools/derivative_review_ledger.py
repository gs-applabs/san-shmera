"""Offline derivative review ledger. No decision grants redistribution rights."""
import argparse
from collections import Counter
import csv
from datetime import date
import hashlib
import json
from pathlib import Path
import re
from urllib.parse import urlsplit

STATUSES = ("defer", "identity-supported", "identity-rejected", "replace-proposed", "exclude-proposed")
HEX = re.compile(r"[0-9a-f]{64}")

def sha(raw):
    return hashlib.sha256(raw).hexdigest()

def unique_object(pairs):
    result = {}
    for key, value in pairs:
        if key in result:
            raise ValueError("Duplicate JSON key: " + key)
        result[key] = value
    return result

def load(raw):
    return json.loads(raw, object_pairs_hook=unique_object)

def index_queue(raw):
    q = load(raw)
    if q.get("purpose") != "manual-derivative-review-only" or q.get("publicReleaseApproved") is not False:
        raise ValueError("Not a pending derivative queue")
    tasks = q["tasks"]
    if not isinstance(tasks, list) or not tasks or q["reviewTasks"] != len(tasks):
        raise ValueError("Invalid task count")
    result = {}
    refs = set()
    for task in tasks:
        page, digest = task["sourcePageId"], task["localSha256"]
        if type(page) is not int or page <= 0 or not isinstance(digest, str) or not HEX.fullmatch(digest):
            raise ValueError("Invalid task identity")
        key = f"{page}:{digest}"
        if key in result or task.get("reviewStatus") != "pending" or task.get("publicReleaseApproved") is not False:
            raise ValueError("Duplicate or approved task")
        if type(task["priority"]) is not int or task["priority"] not in range(4):
            raise ValueError("Invalid task priority")
        files = task["files"]
        if not isinstance(files, list) or not files:
            raise ValueError("Missing local references")
        for name in files:
            if not isinstance(name, str) or not name or (page, name) in refs:
                raise ValueError("Duplicate or invalid local reference")
            refs.add((page, name))
        result[key] = task
    if len(refs) != q["localReferences"] or len({t["sourcePageId"] for t in tasks}) != q["sourceGroups"]:
        raise ValueError("Queue coverage mismatch")
    return result

def new_ledger(raw):
    index_queue(raw)
    return {"schemaVersion": 1, "purpose": "derivative-identity-review-only",
            "queueSha256": sha(raw), "publicReleaseApproved": False, "decisions": []}

def plain(value, limit):
    if not isinstance(value, str) or not value.strip() or len(value) > limit or any(ord(c) < 32 or ord(c) == 127 for c in value):
        raise ValueError("Missing or invalid review text")
    return value

def evidence_url(value):
    plain(value, 2048)
    url = urlsplit(value)
    if url.scheme != "https" or not url.hostname or url.username or url.password or any(c.isspace() for c in value):
        raise ValueError("Evidence must be an HTTPS URL without credentials")
    return value

def validate(raw, ledger):
    tasks = index_queue(raw)
    expected = new_ledger(raw)
    if set(ledger) != set(expected) or type(ledger["schemaVersion"]) is not int or any(ledger[k] != expected[k] for k in expected if k != "decisions") or ledger["publicReleaseApproved"] is not False:
        raise ValueError("Ledger does not bind to this pending queue")
    if not isinstance(ledger["decisions"], list):
        raise ValueError("Invalid decisions")
    decisions = {}
    fields = {"taskId", "status", "reviewer", "reviewedOn", "evidenceUrls", "notes"}
    for row in ledger["decisions"]:
        if not isinstance(row, dict) or set(row) != fields:
            raise ValueError("Invalid decision fields")
        key = row["taskId"]
        if key not in tasks or key in decisions or row["status"] not in STATUSES:
            raise ValueError("Unknown task, duplicate decision or unsupported status")
        plain(row["reviewer"], 120)
        reviewed = plain(row["reviewedOn"], 10)
        if date.fromisoformat(reviewed).isoformat() != reviewed:
            raise ValueError("Invalid review date")
        plain(row["notes"], 4000)
        urls = row["evidenceUrls"]
        if not isinstance(urls, list) or len(urls) > 20:
            raise ValueError("Invalid evidence list")
        if len(set(evidence_url(u) for u in urls)) != len(urls):
            raise ValueError("Duplicate evidence URL")
        if row["status"] != "defer" and not urls:
            raise ValueError("Non-deferred decisions require evidence")
        decisions[key] = row["status"]
    return {"purpose": "review-progress-only", "queueSha256": sha(raw),
            "totalTasks": len(tasks), "recordedDecisions": len(decisions),
            "withoutDecision": len(tasks) - len(decisions),
            "statusCounts": dict(sorted(Counter(decisions.values()).items())),
            "publicReleaseApproved": False}

def safe_cell(value):
    # Prevent spreadsheet formula evaluation even after leading whitespace.
    value = str(value).replace("\r", " ").replace("\n", " ").replace("\t", " ")
    return "'" + value if value.lstrip().startswith(("=", "+", "-", "@")) else value

def write_csv(raw, output):
    tasks = index_queue(raw)
    with output.open("x", encoding="utf-8-sig", newline="") as stream:
        writer = csv.writer(stream)
        writer.writerow(["task_id", "priority", "source_page", "declared_license", "reasons",
                         "local_sha256", "local_files", "review_status"])
        for key, task in tasks.items():
            writer.writerow([safe_cell(v) for v in (key, task["priority"], task["sourceUrl"],
                task["declaredLicense"], "; ".join(task["reasons"]), task["localSha256"],
                "; ".join(task["files"]), "pending")])

def write_json(path, value):
    with path.open("x", encoding="utf-8") as stream:
        json.dump(value, stream, ensure_ascii=False, indent=2)
        stream.write("\n")

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("queue", type=Path)
    sub = parser.add_subparsers(dest="command", required=True)
    export = sub.add_parser("export")
    export.add_argument("--out", type=Path, required=True)
    check = sub.add_parser("validate")
    check.add_argument("ledger", type=Path)
    check.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()
    raw = args.queue.read_bytes()
    if args.command == "export":
        args.out.mkdir(parents=True, exist_ok=True)
        for name in ("review.csv", "decisions.json"):
            if (args.out / name).exists():
                raise FileExistsError("Refusing to overwrite review file")
        ledger = new_ledger(raw)
        write_csv(raw, args.out / "review.csv")
        write_json(args.out / "decisions.json", ledger)
    else:
        report = validate(raw, load(args.ledger.read_bytes()))
        write_json(args.out, report)
        print(json.dumps(report, indent=2))

if __name__ == "__main__":
    main()
