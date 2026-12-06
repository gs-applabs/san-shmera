"""Retain the fourth, exact Commons evidence batch before the final source scan."""
import argparse
import json
from pathlib import Path
import tempfile
from retain_giga2_evidence import verify_retained, digest, json_bytes, local_identity
from retain_giga2_expanded import verify_expanded, checked_zip
from retain_partial_rights import verify_partial
from review_commons_rights import project
from review_remaining_rights import select, FIELDS
from audit_content_rights import audit

RUN=46578493114
ARTIFACT=15454067138
ZIP_SHA="d1c006a99cb84c9234bb5d24577c69a30a2704045482609a7cedbb2aa5ef59e2"
ROWS_SHA="385b474da8811bb4cffad91c7464d0c42bef275ca39fdc6c59cfdc7f28ef18fc"
RAW=("a9f8beef398a4df5f1bd6397129cce44bae234e31bdbacbc0d60012fd2704a24",
"86978e6ae09345bf91681ef7ae7f4cb565aa7863d27969e93473f92c35ec1d16",
"5fa27a0cd34f095bc3fc5d23c3f0b2608e35bda507398ce2bec0d1133a79014f",
"bf6cd5acb3a07b363748bb5b9aa6d6c29b2dbc96911c3f10b496112482b03db8",
"a6018f44d8002ca825f58b8d95a91738e21b24f6226ba274fa9dce9a23c3209e")
FIRST=Path("source-evidence/giga2-46505903627")
SECOND=Path("source-evidence/giga2-46571820545")
THIRD=Path("source-evidence/giga2-46574317994")
DEST=Path("source-evidence/giga2-46578493114")
def prior():
    verify_retained(FIRST);verify_expanded(SECOND);verify_partial(THIRD)
    previous=json.loads((FIRST/"commons-rights-index.json").read_bytes())+json.loads((SECOND/"commons-rights-index.json").read_bytes())+json.loads((THIRD/"commons-evidence.json").read_bytes())
    if len(previous)!=318 or len({r["pageId"] for r in previous})!=318:raise ValueError("Invalid previous review")
    queue,total,other=select(audit(Path("data")),previous)
    if total!=228 or other or sorted(queue)!=json.loads((THIRD/"remaining-titles.json").read_bytes()):raise ValueError("Queue changed")
    return previous,queue

def validate_rows(rows,previous,queue):
    seen={r["pageId"] for r in previous}
    if len(seen)!=318 or len(rows)!=100 or [r["requestedTitle"] for r in rows]!=list(queue)[:100]:raise ValueError("Unexpected coverage/order")
    for row in rows:
        pid=row["pageId"]
        if pid in seen or row.get("status")!="evidence-only" or row.get("publicReleaseApproved") is not False or row.get("localAssetMatchVerified") is not False or row.get("previouslyReviewedPage") is not False:raise ValueError("Invalid or duplicate rights evidence")
        if row["sourceRefs"]!=queue[row["requestedTitle"]]:raise ValueError("Source queue mismatch")
        seen.add(pid)
    if sum(len(r["localByteChecks"]) for r in rows)!=134:raise ValueError("Unexpected local comparison count")
def payload(original,previous,queue):
    if digest(original)!=ROWS_SHA:raise ValueError("Evidence digest mismatch")
    rows=json.loads(original);validate_rows(rows,previous,queue)
    data={"commons-evidence.json":original,"remaining-titles.json":json_bytes(sorted(set(queue)-{r["requestedTitle"] for r in rows}))}
    data["manifest.json"]=json_bytes({"schemaVersion":1,"purpose":"review-only","runId":RUN,"artifactId":ARTIFACT,"artifactSha256":ZIP_SHA,"publicReleaseApproved":False,"reviewed":100,"remaining":128,"files":[{"file":k,"sha256":digest(v),"bytes":len(v)} for k,v in sorted(data.items())]})
    return data
def verify_fourth(dest=DEST):
    previous,queue=prior()
    dest=Path(dest)
    if dest.is_symlink() or not dest.is_dir() or {p.name for p in dest.iterdir()}!={"commons-evidence.json","remaining-titles.json","manifest.json"}:raise ValueError("Invalid evidence directory")
    for p in dest.iterdir():
        if p.is_symlink() or not p.is_file() or p.stat().st_size>8*1024*1024:raise ValueError("Invalid evidence file")
    original=(dest/"commons-evidence.json").read_bytes()
    if any((dest/k).read_bytes()!=v for k,v in payload(original,previous,queue).items()):raise ValueError("Retained evidence changed")
    return json.loads(original)
def retain(archive,dest):
    previous,queue=prior()
    with checked_zip(archive,ZIP_SHA) as z:
        def get(name,expected):
            matches=[i for i in z.infolist() if not i.is_dir() and Path(i.filename).name==name]
            if len(matches)!=1 or matches[0].file_size>32*1024*1024:raise ValueError("Invalid artifact member "+name)
            with z.open(matches[0]) as stream:data=stream.read(32*1024*1024+1)
            if len(data)!=matches[0].file_size or digest(data)!=expected:raise ValueError("Artifact member mismatch "+name)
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
        if dest.exists():
            verify_fourth(dest);return
        dest.parent.mkdir(parents=True,exist_ok=True)
        with tempfile.TemporaryDirectory(dir=dest.parent) as temp:
            path=Path(temp)/"review";path.mkdir()
            for k,v in data.items():(path/k).write_bytes(v)
            path.rename(dest)
        verify_fourth(dest)
        print("Verified 100 additional groups; 128 remain. No release approval.")
if __name__=="__main__":
    p=argparse.ArgumentParser(description=__doc__);p.add_argument("archive",nargs="?");p.add_argument("--out",type=Path,default=DEST);p.add_argument("--verify-only",action="store_true");a=p.parse_args()
    if a.verify_only:print("Verified",len(verify_fourth(a.out)),"rows")
    elif a.archive:retain(a.archive,a.out)
    else:p.error("archive required unless --verify-only")
