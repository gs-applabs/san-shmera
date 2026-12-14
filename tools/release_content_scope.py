"""Exact-byte release content inventory and disposition validation; never grants rights."""
import argparse
from collections import Counter
import hashlib
import json
from pathlib import Path
import re
from pack_media import check_unlinked, inventory
from derivative_review_ledger import load, evidence_url, plain, sha
from inventory_synaxarion_rights import inspect

HEX=re.compile(r"[0-9a-f]{64}")
ROOTS=("data","cultural-data")
MAX_FILES=20000
MAX_FILE=64*1024*1024

def classify(root, relative):
    if root=="data" and relative.startswith("saints/saints-syn-") and relative.endswith(".tsv"):
        return "synaxarion-permission-not-established"
    if root=="data" and relative.startswith("images/"):
        return "image-or-image-metadata-review"
    return "provenance-and-scope-review"

def make_inventory(repo):
    rows=[]; seen=set()
    for name in ROOTS:
        root=repo/name
        for part in [*reversed(root.absolute().parents),root.absolute()]:check_unlinked(part)
        if not root.is_dir():raise ValueError("Missing content root")
        files,_=inventory(root)
        for path in sorted(files):
            relative=path.relative_to(root).as_posix()
            key=name+"/"+relative
            if key.casefold() in seen or any(ord(c)<32 for c in key) or any(c in key for c in "\\:"):
                raise ValueError("Unsafe or duplicate content path")
            seen.add(key.casefold())
            size=path.stat().st_size
            if size>MAX_FILE:raise ValueError("Content file too large")
            with path.open("rb") as f:digest=hashlib.file_digest(f,"sha256").hexdigest()
            if path.stat().st_size!=size:raise ValueError("Content changed during inventory")
            rows.append({"path":key,"bytes":size,"sha256":digest,"reviewClass":classify(name,relative)})
            if len(rows)>MAX_FILES:raise ValueError("Content count exceeds limit")
    if not rows:raise ValueError("Empty inventory")
    syn=inspect(repo/"data"/"saints")
    return {"schemaVersion":1,"purpose":"release-content-inventory-only","publicReleaseApproved":False,"files":rows,"counts":dict(sorted(Counter(r["reviewClass"] for r in rows).items())),"synaxarionRows":syn["rows"]}

def validate(raw, decisions):
    inv=load(raw)
    if inv["purpose"]!="release-content-inventory-only" or inv["publicReleaseApproved"] is not False:
        raise ValueError("Unexpected inventory")
    if set(decisions)!={"schemaVersion","inventorySha256","publicReleaseApproved","decisions"} or decisions["schemaVersion"]!=1 or decisions["inventorySha256"]!=sha(raw) or decisions["publicReleaseApproved"] is not False:
        raise ValueError("Decision ledger not bound to exact inventory")
    files={r["path"]:r for r in inv["files"]}
    if len(files)!=len(inv["files"]):raise ValueError("Duplicate inventory path")
    seen=set();counts=Counter()
    for row in decisions["decisions"]:
        if set(row)!={"path","sha256","disposition","reviewer","reason","evidenceUrls"}:raise ValueError("Invalid decision fields")
        key=row["path"]
        if key in seen or key not in files or row["sha256"]!=files[key]["sha256"]:raise ValueError("Unknown, stale or duplicate decision")
        seen.add(key)
        status=row["disposition"]
        if status not in ("exclude","retain-proposed","defer"):raise ValueError("Invalid disposition")
        plain(row["reviewer"],120);plain(row["reason"],4000)
        urls=row["evidenceUrls"]
        if not isinstance(urls,list) or len(urls)>20 or len(set(evidence_url(u) for u in urls))!=len(urls):raise ValueError("Invalid evidence URLs")
        if status=="retain-proposed" and not urls:raise ValueError("Retain proposal requires evidence")
        if status=="retain-proposed" and files[key]["reviewClass"]=="synaxarion-permission-not-established":raise ValueError("Synaxarion remains blocked pending separate rights decision")
        counts[status]+=1
    return {"purpose":"release-content-disposition-progress-only","publicReleaseApproved":False,"totalFiles":len(files),"recordedDecisions":len(seen),"withoutDecision":len(files)-len(seen),"counts":dict(counts),"note":"Proposed retention is not clearance; exclusion is not applied to source or package by this tool."}

def write(path,value):
    with path.open("x",encoding="utf-8") as f:json.dump(value,f,ensure_ascii=False,indent=2);f.write("\n")

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("--repo",type=Path,default=Path("."));p.add_argument("--out",type=Path,required=True);p.add_argument("--decisions",type=Path)
    a=p.parse_args();a.out.mkdir(parents=True,exist_ok=True)
    inv=make_inventory(a.repo);path=a.out/"inventory.json";write(path,inv)
    raw=path.read_bytes()
    ledger=load(a.decisions.read_bytes()) if a.decisions else {"schemaVersion":1,"inventorySha256":sha(raw),"publicReleaseApproved":False,"decisions":[]}
    if not a.decisions:write(a.out/"decisions.json",ledger)
    result=validate(raw,ledger);write(a.out/"progress.json",result)
    print(json.dumps({k:v for k,v in inv.items() if k!="files"}|{"dispositionProgress":result},indent=2))

if __name__=="__main__":main()
