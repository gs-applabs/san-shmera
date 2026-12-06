"""Preserve verified partial Commons review without contacting the source again."""
import argparse
import json
from pathlib import Path
import tempfile
from urllib.parse import urlsplit, parse_qs
from retain_giga2_evidence import verify_retained, digest, json_bytes
from retain_giga2_expanded import verify_expanded, checked_zip, checked_member
from review_commons_rights import project
from review_remaining_rights import select, FIELDS
from audit_content_rights import audit

RUN=46574317994
ARTIFACT=15452441298
ZIP_SHA="ef90741a737dd099e2ec1b5d6856654b18ca09942bc0a22b0009defe18121a69"
ROWS_SHA="51b650e62d8d6897fc95f94ca4ca02345381de753c4c2d1248eaeac25c2a5f3d"
RAW=("299565780319522c457d27c803961dbc2e3090e2f6e14788ebdb1e2c8f3ad47a",
"3b81fb9afb32e8d6a57de8ad87cf24e945531114b12c9bb9165b1d75f71b9d87",
"8e2bdc3c777325fcc0cd6ca3ef97075e7cd31b20253b8c1f15f5042b88c70ff1",
"6b3505364a973b15b096b9fb09d2612f60b44fdee617c2e2aee304d24a84b97c",
"2108fb0e645a31cfab68a3c59578ccec6c24f41251857434c0647aa578df51d4",
"0bff4720853a10dd442f26eaa2d45d238eee919fd673e26165c3cc675672b158",
"83cf74128541469fb6379d4faa426bf22aab62d30f814322b8bb668fb433e09a",
"dccba10747648a53644799c5399cca029098745c0ab1aa82ffc60eba727668e0",
"8a8fd94bc3cb4068d772a710bb19de08631b9eba7d5904aeb233207b774ac9e5",
"b8cd2dc3e93f47c23e793ec86ff234bc8fd37f24281e42a364cd73197e1b2b18")
FIRST=Path("source-evidence/giga2-46505903627")
SECOND=Path("source-evidence/giga2-46571820545")
DEST=Path("source-evidence/giga2-46574317994")
PARTIAL_FILES={"commons-evidence.json":(465657,ROWS_SHA),"remaining-titles.json":(10235,"0213bbdda4078d3124a8ff0251d2327de5923a4797b9d83f40969b768f40dcba")}
def verify_partial(root):
    root=Path(root)
    if root.is_symlink() or not root.is_dir() or {p.name for p in root.iterdir()}!=set(PARTIAL_FILES)|{"manifest.json"}:
        raise ValueError("Invalid partial evidence directory")
    def read(name,limit):
        p=root/name
        if p.is_symlink() or not p.is_file():raise ValueError("Missing or linked evidence file")
        with p.open("rb") as stream:data=stream.read(limit+1)
        if len(data)>limit:raise ValueError("Oversized evidence file")
        return data
    manifest=json.loads(read("manifest.json",65536))
    expected={"schemaVersion":1,"purpose":"review-only","runId":RUN,"artifactId":ARTIFACT,"artifactSha256":ZIP_SHA,
        "publicReleaseApproved":False,"sourceStatus":"blocked-partial-http-429","reviewed":200,"remaining":228,
        "files":[{"file":k,"sha256":hash_,"bytes":size} for k,(size,hash_) in sorted(PARTIAL_FILES.items())]}
    if manifest!=expected:raise ValueError("Partial manifest mismatch")
    for name,(size,hash_) in PARTIAL_FILES.items():
        data=read(name,size)
        if len(data)!=size or digest(data)!=hash_:raise ValueError("Partial evidence hash mismatch")
    return manifest

def validate_rows(rows,previous,queue):
    seen={r["pageId"] for r in previous}
    if len(seen)!=118 or len(rows)!=200:raise ValueError("Unexpected coverage")
    for row in rows:
        pid=row["pageId"]
        if pid in seen or row.get("status")!="evidence-only" or row.get("publicReleaseApproved") is not False or row.get("localAssetMatchVerified") is not False or row.get("previouslyReviewedPage") is not False:raise ValueError("Invalid or duplicate rights evidence")
        if row["requestedTitle"] not in queue or row["sourceRefs"]!=queue[row["requestedTitle"]]:raise ValueError("Source queue mismatch")
        seen.add(pid)
    if sum(len(r["localByteChecks"]) for r in rows)!=274:raise ValueError("Unexpected local comparison count")
def retain(archive,dest):
    verify_retained(FIRST);verify_expanded(SECOND)
    previous=json.loads((FIRST/"commons-rights-index.json").read_bytes())+json.loads((SECOND/"commons-rights-index.json").read_bytes())
    queue,total,other=select(audit(Path("data")),previous)
    if total!=428 or other:raise ValueError("Queue changed")
    with checked_zip(archive,ZIP_SHA) as z:
        def get(name,expected):
            # Artifact may have a single root; match the basename strictly and uniquely.
            matches=[i for i in z.infolist() if not i.is_dir() and Path(i.filename).name==name]
            if len(matches)!=1 or matches[0].file_size>32*1024*1024:raise ValueError("Invalid artifact member "+name)
            with z.open(matches[0]) as stream:data=stream.read(32*1024*1024+1)
            if len(data)!=matches[0].file_size or digest(data)!=expected:raise ValueError("Artifact member mismatch "+name)
            return data
        original=get("commons-evidence.json",ROWS_SHA)
        rows=json.loads(original)
        validate_rows(rows,previous,queue)
        from retain_giga2_evidence import local_identity
        for offset,expected in enumerate(RAW):
            subset=rows[offset*20:(offset+1)*20]
            raw=get(f"upstream-{offset*20:03}.json",expected)
            requested={r["requestedTitle"]:queue[r["requestedTitle"]] for r in subset}
            reconstructed=project(raw,requested)
            for stored,actual in zip(subset,reconstructed,strict=True):
                actual["metadata"]={k:v for k,v in actual.get("metadata",{}).items() if k in FIELDS}
                actual["previouslyReviewedPage"]=False
                names=sorted({n for ref in actual["sourceRefs"] for n in ref["files"]})
                actual["localByteChecks"]=[local_identity(Path("data/images"),n,actual["originalSha1"],actual["originalBytes"]) for n in names]
                if actual!=stored:raise ValueError("Projection or local byte mismatch")
        payload={"commons-evidence.json":original,"remaining-titles.json":json_bytes(sorted(set(queue)-{r["requestedTitle"] for r in rows}))}
        payload["manifest.json"]=json_bytes({"schemaVersion":1,"purpose":"review-only","runId":RUN,"artifactId":ARTIFACT,"artifactSha256":ZIP_SHA,
            "publicReleaseApproved":False,"sourceStatus":"blocked-partial-http-429","reviewed":200,"remaining":228,
            "files":[{"file":k,"sha256":digest(v),"bytes":len(v)} for k,v in sorted(payload.items())]})
        dest=Path(dest)
        if dest.exists():
            if {p.name for p in dest.iterdir()}!=set(payload) or any((dest/k).read_bytes()!=v for k,v in payload.items()):raise ValueError("Existing evidence differs")
            return
        dest.parent.mkdir(parents=True,exist_ok=True)
        with tempfile.TemporaryDirectory(dir=dest.parent) as temp:
            path=Path(temp)/"review";path.mkdir()
            for k,v in payload.items():(path/k).write_bytes(v)
            path.rename(dest)
        print("Verified 200 additional groups; 228 remain. No release approval.")
if __name__=="__main__":
    p=argparse.ArgumentParser(description=__doc__);p.add_argument("archive",nargs="?");p.add_argument("--out",type=Path,default=DEST);p.add_argument("--verify-only",action="store_true");a=p.parse_args()
    if a.verify_only:print(json.dumps(verify_partial(a.out),indent=2))
    elif a.archive:retain(a.archive,a.out)
    else:p.error("archive required unless --verify-only")
