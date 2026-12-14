"""Create a separate review-only data package with risk exclusions and independent feast sample."""
import argparse
import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
from collections import Counter
from datetime import date
from derivative_review_ledger import load
from release_content_scope import make_inventory, validate, write
from release_payload import verify_packed, digest, safe_name
from pack_media import check_unlinked

def generate_feasts(facts):
    if facts.get("purpose")!="independent-fixed-feast-candidate" or facts.get("publicReleaseApproved") is not False:
        raise ValueError("Invalid feast scope")
    entries=facts["entries"]
    expected={"01-06","02-02","03-25","08-06","08-15","09-08","09-14","11-21","12-25"}
    if len(entries)!=9 or {r["date"] for r in entries}!=expected:raise ValueError("Unexpected feast coverage")
    for r in entries:
        for v in r.values():
            if not isinstance(v,str) or not v.strip() or any(c in v for c in "|\r\n"):raise ValueError("Invalid feast field")
    rows=["# Independent fixed-feast candidate, nine days only; see provenance JSON."]
    for r in sorted(entries,key=lambda r:r["date"]):rows.append("|".join((r["date"],r["titleEl"],r["textEl"],"")))
    return ("\n".join(rows)+"\n").encode("utf-8")

def rehearse(repo,raw,ledger,facts,out):
    inv=load(raw);validate(raw,ledger)
    if make_inventory(repo)!=inv:raise ValueError("Stale content inventory")
    if out.exists() or out.is_symlink():raise ValueError("New staging directory required")
    proposed={r["path"] for r in ledger["decisions"] if r["disposition"]=="exclude"}
    image_hashes={r["sha256"] for r in inv["files"] if r["path"] in proposed and r["path"].startswith("data/images/")}
    # Exclude exact duplicates too, even if a different local filename lacks a decision.
    expanded={r["path"] for r in inv["files"] if r["path"].startswith("data/images/") and r["sha256"] in image_hashes}
    omitted=proposed|expanded
    # Keep explicit restricted/derived text candidates out of this review rehearsal too;
    # naming is conservative triage, not a finding of infringement.
    related={r["path"] for r in inv["files"] if r["path"].startswith(("data/lives/lives-syn","data/lives/lives-msoe","data/i18n/en-lives"))}
    omitted|=related
    filtered=dict(inv)
    filtered["files"]=[r for r in inv["files"] if r["path"] not in omitted]
    filtered["synaxarionRows"]=0
    alternative=generate_feasts(facts)
    # Independent sample stays outside packed legacy data to avoid duplicate feast records.
    out.parent.mkdir(parents=True,exist_ok=True)
    with tempfile.TemporaryDirectory(dir=out.parent) as tmp:
        target=Path(tmp)/"candidate";target.mkdir()
        for row in filtered["files"]:
            name=safe_name(row["path"])
            if not name.startswith("data/"):continue
            src=repo/name;dst=target/name;dst.parent.mkdir(parents=True,exist_ok=True)
            check_unlinked(src)
            if digest(src)!=row["sha256"]:raise ValueError("Source changed")
            shutil.copyfile(src,dst)
            if digest(dst)!=row["sha256"]:raise ValueError("Copy changed")
        subprocess.run([sys.executable,str(repo/"tools/pack_media.py"),str(target/"data"),"--remove-loose"],check=True)
        packed=verify_packed(target/"data",filtered)
        if make_inventory(repo)!=inv:raise ValueError("Source inventory changed")
        sample=target/"independent-feasts";sample.mkdir()
        (sample/"saints-independent.tsv").write_bytes(alternative)
        write(sample/"provenance.json",facts)
        write(target/"rehearsal.json",{"purpose":"partial-exclusion-review-only","publicReleaseApproved":False,
            "originalFiles":len(inv["files"]),"explicitExcludedPaths":sorted(proposed),
            "additionalDuplicateImagePaths":sorted(expanded-proposed),"relatedTextHoldPaths":sorted(related-proposed),
            "omittedDataFiles":len(omitted),"independentFeastRows":9,"independentFeastsIncludedInPackedData":False,
            "independentFeastSha256":hashlib.sha256(alternative).hexdigest(),
            "remainingPacked":packed,"remainingContentRights":"not-reviewed",
            "note":"Not an approved scope. Metadata may reference removed images; UI coverage and all remaining rights still need review."})
        target.rename(out)
    print(f"Review rehearsal: omitted {len(omitted)} paths; {len(expanded-proposed)} exact duplicate image paths; {len(related-proposed)} related text holds; 9 independent feast rows outside pack")

def main():
    p=argparse.ArgumentParser(description=__doc__)
    for name in ("inventory","decisions","facts","out"):p.add_argument("--"+name,type=Path,required=True)
    a=p.parse_args();repo=Path(".").resolve();staging=repo/"source-staging";check_unlinked(staging)
    out=a.out.absolute()
    if not out.parent.resolve().is_relative_to(staging) or out.parent.resolve()!=out.parent:raise ValueError("Output must be in staging")
    rehearse(repo,a.inventory.read_bytes(),load(a.decisions.read_bytes()),load(a.facts.read_bytes()),out)
if __name__=="__main__":main()
