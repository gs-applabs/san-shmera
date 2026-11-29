#!/usr/bin/env python3
"""Offline schema and approval precondition checks. No HTTP, no approval by inference."""
import datetime
import json
import re
from pathlib import Path
from urllib.parse import urlsplit

STATUSES = {"candidate", "pending", "approved", "restricted", "blocked"}

def https(value):
    if not isinstance(value, str) or not value:
        return False
    try:
        u = urlsplit(value)
        return u.scheme == "https" and bool(u.hostname) and u.username is None and u.password is None and u.port in (None, 443)
    except ValueError:
        return False

def validate(data):
    if data.get("schemaVersion") != 1 or not isinstance(data.get("sources"), list):
        raise ValueError("Invalid source register schema")
    ids = set()
    for item in data["sources"]:
        ident = item.get("id")
        if not isinstance(ident, str) or ident in ids:
            raise ValueError("Missing or duplicate source ID")
        ids.add(ident)
        for key in ("name", "area", "access", "nextAction"):
            if not isinstance(item.get(key), str) or not item[key].strip():
                raise ValueError(f"{ident}: missing {key}")
        status = item.get("status")
        if status not in STATUSES:
            raise ValueError(f"{ident}: invalid status")
        for key in ("url", "termsUrl"):
            if item.get(key) is not None and not https(item[key]):
                raise ValueError(f"{ident}: unsafe {key}")
        if status == "blocked" and not item.get("accessBlocker"):
            raise ValueError(f"{ident}: blocked without reason")
        if status == "approved":
            if item.get("accessBlocker") or not https(item.get("url")) or not https(item.get("termsUrl")):
                raise ValueError(f"{ident}: unresolved access or missing official terms")
            for key in ("datasetVersion", "licenseEvidence", "reviewedOn"):
                if not isinstance(item.get(key), str) or not item[key].strip():
                    raise ValueError(f"{ident}: approval missing {key}")
            datetime.date.fromisoformat(item["reviewedOn"])
            if not isinstance(item.get("archiveSha256"), str) or not re.fullmatch(r"[a-f0-9]{64}", item["archiveSha256"]):
                raise ValueError(f"{ident}: approval missing exact archive hash")
            for key in ("reviewer", "attribution", "artifactName"):
                if not isinstance(item.get(key), str) or not item[key].strip():
                    raise ValueError(f"{ident}: approval missing {key}")
    expected = {f"EXT-{i:02}" for i in range(1,13)}
    if not expected.issubset(ids):
        raise ValueError("Required source workstreams missing")
    return {s:sum(x["status"]==s for x in data["sources"]) for s in sorted(STATUSES)}

if __name__ == "__main__":
    path = Path(__file__).with_name("source-register.json")
    print(json.dumps(validate(json.loads(path.read_text(encoding="utf-8"))), indent=2))
    print("Schema checks only; not rights clearance or a release authorization.")
