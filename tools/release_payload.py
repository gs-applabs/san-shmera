"""Audit packed preview bytes and stage explicit review-only retention proposals.

This tool does not authorize distribution or alter the original corpus.
"""
import argparse
import hashlib
import json
from pathlib import Path, PurePosixPath
import shutil
import tempfile
import zipfile
from pack_media import check_unlinked, inventory, EXTENSIONS
from release_content_scope import make_inventory, validate, write, MAX_FILE
from derivative_review_ledger import load, sha

PACK_NAMES={"media.pack","media.index","texts.pack"}

def digest(path):
    check_unlinked(path)
    with path.open("rb") as f:return hashlib.file_digest(f,"sha256").hexdigest()

def safe_name(name):
    if not isinstance(name,str) or not name or "\\" in name or ":" in name or any(ord(c)<32 for c in name):
        raise ValueError("Unsafe path")
    p=PurePosixPath(name)
    if p.is_absolute() or ".." in p.parts or p.as_posix()!=name or name==".":raise ValueError("Unsafe path")
    return name

def expected_data(inv):
    if inv["purpose"]!="release-content-inventory-only" or inv["publicReleaseApproved"] is not False:
        raise ValueError("Invalid inventory")
    result={}
    for row in inv["files"]:
        name=safe_name(row["path"])
        if not name.startswith("data/"):continue
        name=name[5:]
        if name in result or name in PACK_NAMES:raise ValueError("Duplicate or reserved data path")
        result[name]=row
    return result

def verify_packed(root,inv):
    root=root.absolute()
    for part in [*reversed(root.parents),root]:check_unlinked(part)
    expected=expected_data(inv)
    media={n[7:]:v for n,v in expected.items() if n.startswith("images/") and PurePosixPath(n).suffix.lower() in EXTENSIONS}
    texts={n:v for n,v in expected.items() if PurePosixPath(n).suffix.lower() in (".json",".tsv")}
    loose=set(expected)-{"images/"+n for n in media}-set(texts)
    actual={p.relative_to(root).as_posix() for p in inventory(root)[0]}
    if actual!=loose|PACK_NAMES:raise ValueError("Unexpected or missing loose payload")
    for n in loose:
        if (root/n).stat().st_size!=expected[n]["bytes"] or digest(root/n)!=expected[n]["sha256"]:raise ValueError("Loose payload mismatch")
    idxpath=root/"media.index"
    if idxpath.stat().st_size>16*1024*1024:raise ValueError("Media index too large")
    index=load(idxpath.read_bytes())
    if not isinstance(index,dict) or set(index)!=set(media):raise ValueError("Media coverage mismatch")
    ranges={}
    size=(root/"media.pack").stat().st_size
    with (root/"media.pack").open("rb") as f:
        for name,entry in index.items():
            safe_name(name)
            if set(entry)!={"Offset","Length","Sha256"}:raise ValueError("Invalid media entry")
            off,length,h=entry["Offset"],entry["Length"],entry["Sha256"]
            if type(off) is not int or type(length) is not int or off<0 or not 0<length<=MAX_FILE or off+length>size or length!=media[name]["bytes"] or h!=media[name]["sha256"]:raise ValueError("Media pin mismatch")
            key=(off,length)
            if key in ranges:
                if ranges[key]!=h:raise ValueError("Conflicting shared media range")
            else:
                f.seek(off)
                if sha(f.read(length))!=h:raise ValueError("Media byte mismatch")
                ranges[key]=h
    cursor=0
    for off,length in sorted(ranges):
        if off!=cursor:raise ValueError("Hidden or overlapping media bytes")
        cursor+=length
    if cursor!=size:raise ValueError("Unindexed media bytes")
    with zipfile.ZipFile(root/"texts.pack") as z:
        members=z.infolist()
        if len(members)!=len(texts) or set(z.namelist())!=set(texts):raise ValueError("Text coverage mismatch")
        for member in members:
            name=safe_name(member.filename);row=texts[name]
            if member.is_dir() or member.file_size!=row["bytes"] or member.file_size>MAX_FILE:raise ValueError("Text pin mismatch")
            if sha(z.read(member))!=row["sha256"]:raise ValueError("Text byte mismatch")
    return {"purpose":"packed-preview-integrity-only","publicReleaseApproved":False,"dataFiles":len(expected),"mediaFiles":len(media),"uniqueMediaRanges":len(ranges),"textFiles":len(texts),"looseFiles":len(loose),"packSha256":{n:digest(root/n) for n in sorted(PACK_NAMES)},"note":"Full existing data payload; not a clearance decision. Embedded resources and installer executable are separate scope."}

def stage(repo,raw,ledger,out):
    validate(raw,ledger)
    inv=load(raw)
    if make_inventory(repo)!=inv:raise ValueError("Source inventory has changed")
    rows={r["path"]:r for r in inv["files"]}
    selected={r["path"] for r in ledger["decisions"] if r["disposition"]=="retain-proposed"}
    if not selected:raise ValueError("No explicit retention proposals; staging refused")
    repo=repo.resolve()
    staging=repo/"source-staging"
    staging.mkdir(exist_ok=True)
    check_unlinked(staging)
    out=out.absolute()
    if not out.parent.resolve().is_relative_to(staging) or out.parent.resolve()!=out.parent or out.exists() or out.is_symlink():raise ValueError("Output must be a new directory within source-staging")
    for part in [*reversed(out.parent.parents),out.parent]:check_unlinked(part)
    with tempfile.TemporaryDirectory(dir=out.parent) as tmp:
        target=Path(tmp)/"candidate";target.mkdir()
        for name in sorted(selected):
            safe_name(name)
            if not name.startswith(("data/","cultural-data/")):raise ValueError("Invalid source root")
            source=repo/name;row=rows[name]
            check_unlinked(source)
            if source.stat().st_size!=row["bytes"] or digest(source)!=row["sha256"]:raise ValueError("Source changed")
            dest=target/name;dest.parent.mkdir(parents=True,exist_ok=True)
            shutil.copyfile(source,dest)
            if digest(dest)!=row["sha256"]:raise ValueError("Copy mismatch")
        actual={p.relative_to(target).as_posix() for p in inventory(target)[0]}
        if actual!=selected:raise ValueError("Staged content mismatch")
        write(target/"REVIEW-ONLY.json",{"purpose":"retention-proposal-staging-only","publicReleaseApproved":False,"inventorySha256":sha(raw),"selectedFiles":len(selected),"omittedFiles":len(rows)-len(selected),"paths":sorted(selected)})
        target.rename(out)
    return {"selectedFiles":len(selected),"omittedFiles":len(rows)-len(selected),"publicReleaseApproved":False}

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("--repo",type=Path,default=Path("."))
    sub=p.add_subparsers(dest="command",required=True)
    audit=sub.add_parser("audit");audit.add_argument("--packed",type=Path,required=True);audit.add_argument("--out",type=Path,required=True)
    s=sub.add_parser("stage");s.add_argument("inventory",type=Path);s.add_argument("decisions",type=Path);s.add_argument("--out",type=Path,required=True)
    a=p.parse_args()
    if a.command=="audit":
        result=verify_packed(a.packed,make_inventory(a.repo))
        a.out.parent.mkdir(parents=True,exist_ok=True);write(a.out,result)
    else:result=stage(a.repo,a.inventory.read_bytes(),load(a.decisions.read_bytes()),a.out)
    print(json.dumps(result,indent=2))

if __name__=="__main__":main()
