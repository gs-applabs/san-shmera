"""Retain exact validated expansion and field-level atlas evidence, no corpus replacement."""
import csv
import io
import json
from pathlib import Path
import tempfile
import zipfile
import argparse
from retain_giga2_evidence import member, digest, json_bytes, verify_retained, SHA as FIRST_SHA
from expand_giga2_review import AUTHORITY_IDS
from review_wikidata import project

RUN=46571820545
ARTIFACT=15450298648
SHA="a83b656dac8423ead53a065f181da3c418a5e138428732d4e6540fcb9f33966d"
FILES={
    "authority/candidates.json":"1dcbfb105a33035060d5d03f3978772aa631a248082da7a029fdba827d1eb80a",
    "museum/met.json":"c7eed19b40bd946d1abef96c3942e750535ad0cc13949947b610158d47943392",
    "commons/commons-evidence.json":"c2180e54c0858f57f00f900eea1cd110b0a145d6c9ea18cef9ca673f30e1f029"}
RAW=("608a8986ab75c58ccfef9680ad663f509281d1dc2eea7a7c396b341d34efe80d","ce0cbbad57025c13c18d44e9fadb600d2d7f7557dbb11bfbf4663d77a4d99e25","0508ccadb4319f9cda9b3c30c8fe2c76932c91de0ebc33058cd97a7c09b1f5db","cf3302959b29bd8ecd539a4837bb2350051e52c903a6b023d55f862de59618b1")
RETAINED_FILES={
    "authority-candidates.json":(2478985,FILES["authority/candidates.json"]),
    "commons-rights-index.json":(137917,"db999f960aa87aba89398bd934d9a996111ff28e1bf1c26daa2a2cf3b4bc5db9"),
    "met.json":(15325,FILES["museum/met.json"]),
    "pleiades-field-delta.json":(15180,"9482f603e3e25528fce06e043bde1628d822538c9ca2322e70ff6b8b0f576dd8")}
def verify_expanded(root):
    root=Path(root)
    if root.is_symlink() or not root.is_dir() or {p.name for p in root.iterdir()}!=set(RETAINED_FILES)|{"manifest.json"}:
        raise ValueError("Invalid expanded evidence directory")
    def read(name,limit):
        p=root/name
        if p.is_symlink() or not p.is_file():raise ValueError("Missing or linked evidence file")
        with p.open("rb") as stream:data=stream.read(limit+1)
        if len(data)>limit:raise ValueError("Oversized evidence file: "+name)
        return data
    manifest=json.loads(read("manifest.json",65536))
    expected={"schemaVersion":1,"purpose":"review-only","runId":RUN,"artifactId":ARTIFACT,"artifactSha256":SHA,
              "publicReleaseApproved":False,"identityAssignmentApproved":False,
              "files":[{"file":k,"bytes":size,"sha256":hash_} for k,(size,hash_) in sorted(RETAINED_FILES.items())]}
    if manifest!=expected:raise ValueError("Expanded evidence manifest mismatch")
    for name,(size,hash_) in RETAINED_FILES.items():
        data=read(name,size)
        if len(data)!=size or digest(data)!=hash_:raise ValueError("Expanded evidence bytes mismatch: "+name)
    return manifest

def checked_zip(path,expected):
    path=Path(path)
    if path.stat().st_size>64*1024*1024 or digest(path.read_bytes())!=expected:raise ValueError("Artifact digest mismatch")
    return zipfile.ZipFile(path)
def checked_member(z,name,expected):
    data=member(z,name)
    if digest(data)!=expected:raise ValueError("Member digest mismatch: "+name)
    return data
def place_rows(raw):
    reader=csv.DictReader(io.StringIO(raw.decode("utf-8-sig"),newline=""))
    if not reader.fieldnames or "id" not in reader.fieldnames or len(set(reader.fieldnames))!=len(reader.fieldnames):raise ValueError("Invalid place schema")
    rows={}
    for row in reader:
        key=row["id"]
        if not key or key in rows or None in row or any(v is None for v in row.values()):raise ValueError("Malformed place row")
        rows[key]=row
    return rows
def field_delta(old,new):
    a,b=place_rows(old),place_rows(new)
    if a.keys()!=b.keys():raise ValueError("Unexpected changed ID set")
    result=[]
    for key in sorted(a):
        if a[key].keys()!=b[key].keys():raise ValueError("Changed schema")
        changes=[{"field":k,"oldSha256":digest(a[key][k].encode()),"newSha256":digest(b[key][k].encode())} for k in sorted(a[key]) if a[key][k]!=b[key][k]]
        if changes:result.append({"id":key,"fields":changes})
    return result
def retain(expanded,first,output):
    output=Path(output)
    if output.exists():raise ValueError("Refusing to overwrite evidence")
    oldroot=Path("source-evidence/giga2-46505903627")
    verify_retained(oldroot)
    with checked_zip(expanded,SHA) as z:
        data={k:checked_member(z,k,v) for k,v in FILES.items()}
        people=json.loads(data["authority/candidates.json"])
        reconstructed=[]
        for i,expected in enumerate(RAW):
            raw=checked_member(z,f"authority/upstream-{i*5:02}.json",expected)
            reconstructed.extend(project(raw,AUTHORITY_IDS[i*5:i*5+5]))
        if people!=reconstructed or len(people)!=20:raise ValueError("Authority projection mismatch")
        if {p["id"] for p in people}&{p["id"] for p in json.loads((oldroot/"authority-candidates.json").read_bytes())}:raise ValueError("Duplicate authority IDs")
        museum=json.loads(data["museum/met.json"])
        ids={r["objectID"] for r in museum}
        if len(museum)!=31 or len(ids)!=31 or any(r["isPublicDomain"] is not True for r in museum) or ids&{r["objectID"] for r in json.loads(Path("cultural-data/met.json").read_bytes())}:raise ValueError("Museum projection invalid")
        rights=json.loads(data["commons/commons-evidence.json"])
        if len(rights)!=100 or any(r["status"]!="evidence-only" or r["publicReleaseApproved"] is not False or r["localAssetMatchVerified"] is not False for r in rights):raise ValueError("Rights status mismatch")
        oldrights=json.loads((oldroot/"commons-rights-index.json").read_bytes())
        if len({r["pageId"] for r in rights})!=100 or {r["pageId"] for r in rights}&{r["pageId"] for r in oldrights}:raise ValueError("Duplicate Commons page")
        # Preserve source attribution evidence only, not descriptions or HTML content beyond factual credit strings.
        stripped=[]
        for row in rights:
            metadata={k:v.get("value") for k,v in row.get("metadata",{}).items() if k in ("Artist","Credit","LicenseShortName","LicenseUrl","AttributionRequired","Copyrighted","Restrictions") and isinstance(v,dict) and isinstance(v.get("value"),str) and len(v["value"])<=4000}
            stripped.append({k:row[k] for k in ("pageId","canonicalTitle","originalSha1","originalBytes","descriptionUrl","localByteChecks","localAssetMatchVerified","publicReleaseApproved")}|{"metadata":metadata,"localFiles":sorted({name for r in row["sourceRefs"] for name in r["files"]})})
        old=Path("cultural-data/places.csv").read_bytes()
        with checked_zip(first,FIRST_SHA) as oldzip:
            new=checked_member(oldzip,"cultural-data/places.csv","3baeb602f9376d933722e563f154bdf5f3e8b078ec350e4e49cb99bec2d13ccd")
        if digest(old)!="6fff6c7643fa3e0fd5ec24ae6d9755150f154bea9610d343a04ad21bdf7e5474":raise ValueError("Old atlas changed")
        delta=field_delta(old,new)
        expected=json.loads((oldroot/"pleiades-delta.json").read_bytes())
        if len(delta)!=31 or {r["id"] for r in delta}!=set(expected["changedIds"]):raise ValueError("Atlas delta mismatch")
        payload={"authority-candidates.json":data["authority/candidates.json"],"met.json":data["museum/met.json"],"commons-rights-index.json":json_bytes(stripped),"pleiades-field-delta.json":json_bytes(delta)}
        payload["manifest.json"]=json_bytes({"schemaVersion":1,"purpose":"review-only","runId":RUN,"artifactId":ARTIFACT,"artifactSha256":SHA,"publicReleaseApproved":False,"identityAssignmentApproved":False,"files":[{"file":k,"bytes":len(v),"sha256":digest(v)} for k,v in sorted(payload.items())]})
        output.parent.mkdir(parents=True,exist_ok=True)
        with tempfile.TemporaryDirectory(dir=output.parent) as tmp:
            stage=Path(tmp)/"evidence";stage.mkdir()
            for k,v in payload.items():(stage/k).write_bytes(v)
            stage.rename(output)
    print(json.dumps({"authority":len(people),"museum":len(museum),"commons":len(stripped),"changedPlaces":len(delta),"changedFields":sorted({c["field"] for row in delta for c in row["fields"]})},indent=2))
if __name__=="__main__":
    p=argparse.ArgumentParser(description=__doc__);p.add_argument("expanded",nargs="?");p.add_argument("first",nargs="?");p.add_argument("--out",required=True);p.add_argument("--verify-only",action="store_true");a=p.parse_args()
    if a.verify_only:print(json.dumps(verify_expanded(a.out),indent=2))
    elif a.expanded and a.first:retain(a.expanded,a.first,a.out)
    else:p.error("two artifacts required unless --verify-only")
