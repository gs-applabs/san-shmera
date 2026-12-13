"""Non-destructive Synaxarion exclusion rehearsal for the packed preview.

Other content remains unreviewed. Never produces a public release or installer.
"""
import argparse
import hashlib
import json
from pathlib import Path
import re
import shutil
import tempfile
import zipfile
from release_content_scope import make_inventory, validate, write
from release_payload import verify_packed, digest
from pack_media import check_unlinked

def exclusion_ledger(raw, inv):
    excluded=[r for r in inv["files"] if r["reviewClass"]=="synaxarion-permission-not-established"]
    expected={f"data/saints/saints-syn-{m:02}.tsv" for m in range(1,13)}
    removed=not excluded and inv["synaxarionRows"]==0
    if not removed and ({r["path"] for r in excluded}!=expected or len(excluded)!=12 or inv["synaxarionRows"]<=0):
        raise ValueError("Unexpected restricted dataset scope")
    ledger={"schemaVersion":1,"inventorySha256":hashlib.sha256(raw).hexdigest(),
      "publicReleaseApproved":False,"decisions":[{"path":r["path"],"sha256":r["sha256"],
      "disposition":"exclude","reviewer":"P0 conservative scope proposal",
      "reason":"Redistribution permission not established; exclude from proposed public scope only.",
      "evidenceUrls":["https://www.synaxarion.gr/"]} for r in excluded]}
    validate(raw,ledger)
    return ledger

def rehearse(repo, packed, out):
    if out.exists() or out.is_symlink(): raise ValueError("New rehearsal directory required")
    inv=make_inventory(repo)
    raw=(json.dumps(inv,ensure_ascii=False,indent=2)+"\n").encode("utf-8")
    ledger=exclusion_ledger(raw,inv)
    original=verify_packed(packed,inv)
    excluded={r["path"][5:] for r in ledger["decisions"]}
    filtered=dict(inv)
    filtered["files"]=[r for r in inv["files"] if r["path"] not in {"data/"+x for x in excluded}]
    filtered["synaxarionRows"]=0
    out.parent.mkdir(parents=True,exist_ok=True)
    with tempfile.TemporaryDirectory(dir=out.parent) as tmp:
        target=Path(tmp)/"candidate";target.mkdir()
        shutil.copytree(packed,target/"data")
        data=target/"data"
        original_zip=data/"texts.pack"
        replacement=data/"texts.rehearsal"
        with zipfile.ZipFile(original_zip) as src,zipfile.ZipFile(replacement,"w",compression=zipfile.ZIP_DEFLATED) as dest:
            if not excluded.issubset(src.namelist()):raise ValueError("Restricted members missing from original")
            for item in src.infolist():
                if item.filename not in excluded:
                    dest.writestr(item,src.read(item))
        replacement.replace(original_zip)
        result=verify_packed(data,filtered)
        if verify_packed(packed,inv)!=original or make_inventory(repo)!=inv:raise ValueError("Original data changed")
        (target/"inventory.json").write_bytes(raw)
        write(target/"exclusion-ledger.json",ledger)
        write(target/"rehearsal.json",{"purpose":"synaxarion-exclusion-rehearsal-only",
            "publicReleaseApproved":False,"excludedFiles":len(excluded),"excludedRows":inv["synaxarionRows"],
            "remainingDataFiles":result["dataFiles"],"remainingContentRights":"not-reviewed",
            "originalPacked":original,"filteredPacked":result})
        target.rename(out)
    print(f"Excluded {len(excluded)} files / {inv['synaxarionRows']} rows in isolated rehearsal; remaining content NOT cleared")

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("--repo",type=Path,default=Path("."))
    p.add_argument("--packed",type=Path,required=True)
    p.add_argument("--out",type=Path,required=True)
    a=p.parse_args()
    root=a.repo.resolve()
    staging=root/"source-staging";staging.mkdir(exist_ok=True);check_unlinked(staging)
    out=a.out.absolute()
    if not out.parent.resolve().is_relative_to(staging) or out.parent.resolve()!=out.parent:
        raise ValueError("Rehearsal must remain inside source-staging")
    rehearse(root,a.packed,out)
if __name__=="__main__":main()
