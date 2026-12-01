"""Retain pinned review evidence; never authorize distribution or replace the offline corpus."""
import argparse
import csv
import hashlib
import io
import json
from pathlib import Path, PurePosixPath
import re
import tempfile
import zipfile

RUN=46505903627
ARTIFACT=15420317246
SHA="a5a7b8350efb2cc44b31d64fc42a6c19979a2719fd81b7e0a654b3d00f1fda10"
HASHES={
    "wikidata-review/upstream.json":"9b5fb43419451885b16acfbc808d13c4df0f2fe1d1bb5dca1ad4b31a5b5d8e19",
    "wikidata-review/candidates.json":"9c252c675fd557e073fc4f14a580a7939c7a100f17b2cc59219af515b1e47a76",
    "rights-review/commons-upstream.json":"c85ff228bd1d146f579f89e6db688e960894c16e1ee1b57024b43982bdbe757c",
    "cultural-data/places.csv":"3baeb602f9376d933722e563f154bdf5f3e8b078ec350e4e49cb99bec2d13ccd",
    "cultural-data/coastline.shp":"797d675af9613f80b51ab6049fa32e589974d7a97c6497ca56772965f179ed26",
    "cultural-data/met.json":"e799bb34b4511678d90580c07a2ac5086dedded6bdd1c5b1ca47b1ebeef5433e"}
LIMIT=32*1024*1024
RETAINED={
    "authority-candidates.json":(253779,"9c252c675fd557e073fc4f14a580a7939c7a100f17b2cc59219af515b1e47a76"),
    "commons-rights-index.json":(18817,"71b9da5081e908403a31e21d2aa2c2ce83861907ce4bf8aa1e727bd44f96a641"),
    "pleiades-delta.json":(736,"68085505f3b810d3eb35af426cff42178850ad1fb1ee106d88a8359893554d50")}
def verify_retained(root):
    root=Path(root)
    if root.is_symlink() or not root.is_dir():raise ValueError("Invalid retained directory")
    if {p.name for p in root.iterdir()}!=set(RETAINED)|{"manifest.json"}:raise ValueError("Unexpected retained files")
    def read(name,limit):
        p=root/name
        if p.is_symlink() or not p.is_file() or p.stat().st_size>limit:raise ValueError("Invalid retained file: "+name)
        with p.open("rb") as stream:data=stream.read(limit+1)
        if len(data)>limit:raise ValueError("Oversized retained file")
        return data
    manifest=json.loads(read("manifest.json",65536))
    expected={"schemaVersion":1,"purpose":"review-only","publicReleaseApproved":False,
              "identityAssignmentApproved":False,"runId":RUN,"artifactId":ARTIFACT,"artifactSha256":SHA,
              "upstreamMemberHashes":HASHES,"files":[{"file":name,"bytes":size,"sha256":hash_} for name,(size,hash_) in sorted(RETAINED.items())]}
    if manifest!=expected:raise ValueError("Retained manifest mismatch")
    for name,(size,hash_) in RETAINED.items():
        data=read(name,size)
        if len(data)!=size or digest(data)!=hash_:raise ValueError("Retained bytes mismatch: "+name)
    return manifest
def digest(b):return hashlib.sha256(b).hexdigest()
def json_bytes(value):return (json.dumps(value,ensure_ascii=False,indent=2,sort_keys=True)+"\n").encode()
def member(archive,suffix):
    matches=[]
    for item in archive.infolist():
        parts=PurePosixPath(item.filename).parts
        if not item.is_dir() and len(parts)>=2 and "/".join(parts[-2:])==suffix:matches.append(item)
    if len(matches)!=1 or matches[0].file_size>LIMIT:raise ValueError("Missing, ambiguous or oversized member: "+suffix)
    with archive.open(matches[0]) as stream:
        data=stream.read(LIMIT+1)
    if len(data)!=matches[0].file_size or len(data)>LIMIT:raise ValueError("Invalid member length")
    return data

def places(raw):
    reader=csv.DictReader(io.StringIO(raw.decode("utf-8-sig"),newline=""))
    if not reader.fieldnames or not {"id","title","provenance","uri"}.issubset(reader.fieldnames) or len(set(reader.fieldnames))!=len(reader.fieldnames):
        raise ValueError("Unexpected place schema")
    result={}
    for row in reader:
        key=row["id"]
        if not key or key in result or None in row or any(v is None for v in row.values()):raise ValueError("Malformed/duplicate place")
        result[key]=digest(json_bytes(row))
    if not result:raise ValueError("Empty place dataset")
    return result

def compare_places(old,new):
    a,b=places(old),places(new)
    shared=a.keys()&b.keys()
    return {"oldCount":len(a),"newCount":len(b),"addedIds":sorted(b.keys()-a.keys()),
            "removedIds":sorted(a.keys()-b.keys()),"changedIds":sorted(k for k in shared if a[k]!=b[k]),
            "unchangedCount":sum(a[k]==b[k] for k in shared),"oldSha256":digest(old),"newSha256":digest(new)}

def review_commons(raw,projected):
    # Derive only factual rights fields from pinned upstream evidence. Do not retain
    # article-like descriptions, HTML or original image bytes in the repository.
    upstream=json.loads(raw)["query"]["pages"]
    by_id={p["pageid"]:p for p in upstream.values() if type(p.get("pageid")) is int}
    if not isinstance(projected,list) or len(projected)!=18:raise ValueError("Unexpected review count")
    result=[];seen=set()
    for row in projected:
        pid=row["pageId"];page=by_id[pid]
        if pid in seen or row.get("status")!="evidence-only" or row.get("localAssetMatchVerified") is not False or row.get("publicReleaseApproved") is not False:raise ValueError("Invalid evidence state")
        seen.add(pid)
        info,=page["imageinfo"]
        if row.get("originalSha1")!=info.get("sha1") or row.get("canonicalTitle")!=page["title"]:raise ValueError("Evidence mismatches upstream")
        refs=sorted({file for ref in row["sourceRefs"] for file in ref["files"]})
        meta=info.get("extmetadata",{})
        rights={}
        for key in ("LicenseShortName","LicenseUrl","AttributionRequired","Copyrighted","Restrictions"):
            value=meta.get(key,{}).get("value")
            if isinstance(value,str) and len(value)<=1000 and not re.search(r"[<>]",value):rights[key]=value
        result.append({"pageId":pid,"title":page["title"],"originalSha1":info.get("sha1"),"originalBytes":info.get("size"),
                       "descriptionUrl":info.get("descriptionurl"),"localFiles":refs,"rights":rights,
                       "localAssetMatchVerified":False,"publicReleaseApproved":False})
    return result

def local_identity(root,name,expected,size):
    root=Path(root)
    path=PurePosixPath(name)
    if path.is_absolute() or not path.parts or ".." in path.parts or ":" in name or "\\" in name:
        return {"file":name,"status":"unsafe-path"}
    target=root
    for part in path.parts:
        target=target/part
        if target.is_symlink():return {"file":name,"status":"link-not-reviewed"}
    if not target.is_file():return {"file":name,"status":"missing"}
    try:
        if target.stat().st_size>LIMIT:return {"file":name,"status":"oversized"}
        with target.open("rb") as stream:data=stream.read(LIMIT+1)
        if len(data)>LIMIT:return {"file":name,"status":"oversized"}
        hexhash=hashlib.sha1(data).hexdigest()
        # MediaWiki SHA-1 can appear in hex or base36.
        n=int(hexhash,16);chars="0123456789abcdefghijklmnopqrstuvwxyz";base36=""
        while n:
            n,r=divmod(n,36);base36=chars[r]+base36
        base36=base36.rjust(31,"0")
        same=type(size) is int and len(data)==size and isinstance(expected,str) and expected.lower() in (hexhash,base36)
        return {"file":name,"status":"exact-original-bytes" if same else "different-bytes-review-derivative",
                "bytes":len(data),"sha256":digest(data)}
    except OSError:return {"file":name,"status":"unreadable"}

def retain(zip_path,old_places,out):
    zip_path=Path(zip_path);out=Path(out)
    if out.exists():raise ValueError("Evidence destination already exists")
    if zip_path.stat().st_size>64*1024*1024 or digest(zip_path.read_bytes())!=SHA:raise ValueError("Pinned artifact digest mismatch")
    with zipfile.ZipFile(zip_path) as archive:
        data={name:member(archive,name) for name in HASHES}
        if any(digest(data[name])!=expected for name,expected in HASHES.items()):raise ValueError("Pinned member digest mismatch")
        wd=json.loads(data["wikidata-review/candidates.json"])
        from review_wikidata import project
        if wd!=project(data["wikidata-review/upstream.json"]):raise ValueError("Authority projection mismatch")
        rights=review_commons(data["rights-review/commons-upstream.json"],json.loads(member(archive,"rights-review/commons-evidence.json")))
        original=Path(old_places).read_bytes()
        if digest(original)!="6fff6c7643fa3e0fd5ec24ae6d9755150f154bea9610d343a04ad21bdf7e5474":raise ValueError("Retained Pleiades changed")
        delta=compare_places(original,data["cultural-data/places.csv"])
        for row in rights:
            row["localByteChecks"]=[local_identity(Path("data/images"),name,row["originalSha1"],row["originalBytes"]) for name in row["localFiles"]]
        # Even exact original bytes are only evidence, never automatic release approval.
        evidence={"authority-candidates.json":data["wikidata-review/candidates.json"],
                  "commons-rights-index.json":json_bytes(rights),"pleiades-delta.json":json_bytes(delta)}
        evidence["manifest.json"]=json_bytes({"schemaVersion":1,"purpose":"review-only","publicReleaseApproved":False,
            "identityAssignmentApproved":False,"runId":RUN,"artifactId":ARTIFACT,"artifactSha256":SHA,"upstreamMemberHashes":HASHES,
            "files":[{"file":name,"bytes":len(payload),"sha256":digest(payload)} for name,payload in sorted(evidence.items())]})
        out.parent.mkdir(parents=True,exist_ok=True)
        with tempfile.TemporaryDirectory(dir=out.parent) as temp:
            path=Path(temp)/"evidence";path.mkdir()
            for name,payload in evidence.items():(path/name).write_bytes(payload)
            path.rename(out)
    print(json.dumps({"authorityCount":len(wd),"commonsCount":len(rights),"pleiades":{k:len(v) if isinstance(v,list) else v for k,v in delta.items()}},indent=2))

if __name__=="__main__":
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("zip",type=Path,nargs="?");p.add_argument("--verify-only",action="store_true");p.add_argument("--old",type=Path,default=Path("cultural-data/places.csv"));p.add_argument("--out",type=Path,required=True)
    a=p.parse_args()
    if a.verify_only:print(json.dumps(verify_retained(a.out),indent=2))
    elif a.zip is not None:retain(a.zip,a.old,a.out)
    else:p.error("zip required unless --verify-only")
