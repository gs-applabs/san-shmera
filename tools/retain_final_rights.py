"""Retain the final exact Commons review and derive a non-authorizing coverage summary."""
import argparse
from collections import Counter, defaultdict
import json
from pathlib import Path
import tempfile
from retain_giga2_evidence import digest, json_bytes, local_identity, member
from retain_giga2_expanded import checked_zip
from retain_fourth_rights import prior, verify_fourth, DEST as FOURTH
from review_commons_rights import project
from review_remaining_rights import select, FIELDS
from audit_content_rights import audit

RUN=46579465038
ARTIFACT=15453818683
ZIP_SHA="e6fdc352b4dfacef9cea714d05c9329feb1a4cae48fd1e935d5fa108c618503e"
ROWS_SHA="b0979d83fa2e86b94c0e52c08a3cdc2679abb38e25273a1cad9eea00bf3db2d1"
RAW=("a7076ca0db8cad043ad525fe483c7c8952ca5d7714c66a30bf8cbe528673fa53",
"e0669be2b0f48bfa82e4172e651bc275a3aa1004dafa291cda3540c2a82d7749",
"4849c677ac0051d0cb445a8e7ec49ddb2d20ce7ca91f2a514943e0fa66498528",
"b955fa31836ae456bcfa5afc4357d6a2a5dd5f9e17f2e7216d1b0f98ce2b184b",
"30abb309675067278dd7d1b77a71da6ff71a61f0ad22c0bef821d6b62984c789",
"ffad2aa88049003a31d77a0f1125d595b20f12e93e18bd8b1cfe752177a362ed",
"ed1217a0da7095309a2f4d7b2df46340942f5a73794e6aa095c3981d19aab29c")
DEST=Path("source-evidence/giga2-46579465038")

def previous_and_queue():
    previous,_=prior()
    previous+=verify_fourth()
    if len(previous)!=418 or len({r["pageId"] for r in previous})!=418:raise ValueError("Invalid previous review")
    queue,total,other=select(audit(Path("data")),previous)
    if total!=128 or other or sorted(queue)!=json.loads((FOURTH/"remaining-titles.json").read_bytes()):raise ValueError("Final queue changed")
    return previous,queue

def value(row,key):
    v=row.get("rights",row.get("metadata",{})).get(key)
    if isinstance(v,dict):v=v.get("value")
    return v.strip() if isinstance(v,str) else ""

def coverage(rows):
    if len(rows)!=546 or len({r["pageId"] for r in rows})!=546:
        raise ValueError("Incomplete or duplicate source coverage")
    licenses=Counter();states=Counter();paths=defaultdict(set);hashes=defaultdict(set)
    attribution=Counter();restrictions=0;unknown_artist=0
    for row in rows:
        if row.get("publicReleaseApproved") is not False or row.get("localAssetMatchVerified") is not False:
            raise ValueError("Unexpected approval in source evidence")
        label=value(row,"LicenseShortName") or "(missing)"
        licenses[label]+=1
        attribution[value(row,"AttributionRequired").lower() or "(missing)"]+=1
        restrictions+=bool(value(row,"Restrictions"))
        artist=value(row,"Artist")
        unknown_artist+=not artist or artist.lower().startswith(("unknown","anonymous","άγνωστ"))
        for check in row["localByteChecks"]:
            states[check["status"]]+=1
            paths[check["file"]].add(row["pageId"])
            if check.get("sha256"):hashes[check["sha256"]].add(check["file"])
    if sum(states.values())!=736:raise ValueError("Unexpected comparison count")
    return {"purpose":"inventory-only-not-legal-clearance","publicReleaseApproved":False,
            "sourceGroups":546,"remainingSourceGroups":0,"localComparisons":sum(states.values()),
            "distinctLocalPaths":len(paths),"localByteStatuses":dict(states),
            "sourceDeclaredLicenses":dict(licenses),"sourceDeclaredAttributionRequired":dict(attribution),
            "sourceRowsWithRestrictions":restrictions,"sourceRowsMissingOrUnknownArtist":unknown_artist,
            "localPathsWithMultipleSourcePages":{p:sorted(ids) for p,ids in paths.items() if len(ids)>1},
            "exactLocalContentDuplicateGroups":sum(len(p)>1 for p in hashes.values()),
            "note":"Source declarations, not derivative identification or redistribution approval. All 546 are review candidates; not all 3267 local images."}

def payload(raw,previous,queue):
    if digest(raw)!=ROWS_SHA:raise ValueError("Final rows hash mismatch")
    rows=json.loads(raw);seen={r["pageId"] for r in previous}
    if len(rows)!=128 or [r["requestedTitle"] for r in rows]!=list(queue):raise ValueError("Final coverage/order mismatch")
    for row in rows:
        if row["pageId"] in seen or row.get("status")!="evidence-only" or row.get("publicReleaseApproved") is not False or row.get("localAssetMatchVerified") is not False or row.get("previouslyReviewedPage") is not False or row["sourceRefs"]!=queue[row["requestedTitle"]]:raise ValueError("Invalid final evidence")
        seen.add(row["pageId"])
    if sum(len(r["localByteChecks"]) for r in rows)!=173:raise ValueError("Final local comparison count")
    if len(seen)!=546 or select(audit(Path("data")),previous+rows)[1]!=0:raise ValueError("Final source queue incomplete")
    data={"commons-evidence.json":raw,"coverage.json":json_bytes(coverage(previous+rows))}
    data["manifest.json"]=json_bytes({"schemaVersion":1,"purpose":"review-only","runId":RUN,"artifactId":ARTIFACT,"artifactSha256":ZIP_SHA,"publicReleaseApproved":False,"reviewed":128,"remaining":0,
        "files":[{"file":k,"sha256":digest(v),"bytes":len(v)} for k,v in sorted(data.items())]})
    return data

def verify_final(dest=DEST):
    previous,queue=previous_and_queue()
    dest=Path(dest)
    if dest.is_symlink() or not dest.is_dir() or {p.name for p in dest.iterdir()}!={"commons-evidence.json","coverage.json","manifest.json"}:raise ValueError("Invalid final directory")
    for p in dest.iterdir():
        if p.is_symlink() or not p.is_file() or p.stat().st_size>8*1024*1024:raise ValueError("Invalid retained file")
    data=payload((dest/"commons-evidence.json").read_bytes(),previous,queue)
    if any((dest/k).read_bytes()!=v for k,v in data.items()):raise ValueError("Final retained evidence changed")
    return json.loads(data["coverage.json"])

def retain(archive,dest):
    previous,queue=previous_and_queue()
    with checked_zip(archive,ZIP_SHA) as z:
        def get(name,expected):
            data=member(z,"remaining-rights/"+name)
            if digest(data)!=expected:raise ValueError("Final member mismatch "+name)
            return data
        original=get("commons-evidence.json",ROWS_SHA)
        rows=json.loads(original);data=payload(original,previous,queue)
        for offset,expected in enumerate(RAW):
            subset=rows[offset*20:(offset+1)*20]
            raw=get(f"upstream-{offset*20:03}.json",expected)
            requested={r["requestedTitle"]:queue[r["requestedTitle"]] for r in subset}
            for stored,actual in zip(subset,project(raw,requested),strict=True):
                actual["metadata"]={k:v for k,v in actual.get("metadata",{}).items() if k in FIELDS}
                actual["previouslyReviewedPage"]=False
                names=sorted({n for ref in actual["sourceRefs"] for n in ref["files"]})
                actual["localByteChecks"]=[local_identity(Path("data/images"),n,actual["originalSha1"],actual["originalBytes"]) for n in names]
                if actual!=stored:raise ValueError("Projection or local byte mismatch")
        dest=Path(dest)
        if dest.exists():return verify_final(dest)
        dest.parent.mkdir(parents=True,exist_ok=True)
        with tempfile.TemporaryDirectory(dir=dest.parent) as temp:
            path=Path(temp)/"review";path.mkdir()
            for k,v in data.items():(path/k).write_bytes(v)
            path.rename(dest)
        return verify_final(dest)
if __name__=="__main__":
    p=argparse.ArgumentParser(description=__doc__);p.add_argument("archive",nargs="?");p.add_argument("--out",type=Path,default=DEST);p.add_argument("--verify-only",action="store_true");a=p.parse_args()
    if a.verify_only:result=verify_final(a.out)
    elif a.archive:result=retain(a.archive,a.out)
    else:p.error("archive required unless --verify-only")
    print(json.dumps(result,indent=2,ensure_ascii=True))
