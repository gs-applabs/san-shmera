#!/usr/bin/env python3
"""Offline schema and approval precondition checks. No HTTP, no approval by inference."""
import datetime
import json
import re
import ipaddress
from pathlib import Path
from urllib.parse import urlsplit

STATUSES = {"candidate", "pending", "approved", "restricted", "blocked"}

def https(value):
    # urlsplit silently strips certain controls; reject ambiguous inputs first.
    if not isinstance(value, str) or not value or any(c.isspace() or ord(c)<32 or ord(c)==127 or c=="\\" for c in value):
        return False
    try:
        u = urlsplit(value)
        if u.scheme != "https" or not u.hostname or u.username is not None or u.password is not None or u.port not in (None, 443):
            return False
        host = u.hostname
        # Public-source register accepts DNS names, not literal addresses,
        # single-label hosts, local suffixes or percent-encoded hostnames.
        try:
            ipaddress.ip_address(host)
            return False
        except ValueError:
            pass
        ascii_host=host.encode("idna").decode("ascii").lower()
        labels=ascii_host.split(".")
        return (len(ascii_host)<=253 and len(labels)>=2 and
                labels[-1] not in {"local","localhost","internal","home","lan"} and
                any(c.isalpha() for c in labels[-1]) and
                all(re.fullmatch(r"[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?",label) for label in labels))
    except (ValueError, UnicodeError):
        return False

def validate(data):
    if not isinstance(data, dict) or type(data.get("schemaVersion")) is not int or data["schemaVersion"] != 1 or not isinstance(data.get("sources"), list):
        raise ValueError("Invalid source register schema")
    ids = set()
    for item in data["sources"]:
        if not isinstance(item, dict):
            raise ValueError("Invalid source record")
        ident = item.get("id")
        if not isinstance(ident, str) or not re.fullmatch(r"EXT-[0-9]{2,}",ident) or ident in ids:
            raise ValueError("Missing or duplicate source ID")
        ids.add(ident)
        for key in ("name", "area", "access", "nextAction"):
            if not isinstance(item.get(key), str) or not item[key].strip():
                raise ValueError(f"{ident}: missing {key}")
        status = item.get("status")
        if not isinstance(status, str) or status not in STATUSES:
            raise ValueError(f"{ident}: invalid status")
        for key in ("url", "termsUrl"):
            if item.get(key) is not None and not https(item[key]):
                raise ValueError(f"{ident}: unsafe {key}")
        blocker=item.get("accessBlocker")
        if blocker is not None and (not isinstance(blocker,str) or not blocker.strip()):
            raise ValueError(f"{ident}: invalid access blocker")
        if status == "blocked" and not blocker:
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

def load_register(path):
    def unique_keys(pairs):
        result={}
        for key,value in pairs:
            if key in result:
                raise ValueError("Duplicate JSON key in source register")
            result[key]=value
        return result
    return json.loads(Path(path).read_text(encoding="utf-8"), object_pairs_hook=unique_keys)

if __name__ == "__main__":
    path = Path(__file__).with_name("source-register.json")
    print(json.dumps(validate(load_register(path)), indent=2))
    print("Schema checks only; not rights clearance or a release authorization.")
