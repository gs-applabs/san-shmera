"""Exact byte candidate matching only; never infer licence or origin from a match."""
import argparse
import hashlib
import json
from pathlib import Path, PurePosixPath
import re
import subprocess
from collections import defaultdict
from pack_media import check_unlinked

HEX = re.compile(r"[0-9a-f]{64}")
ROOTS = ("src/", "vendor/", "data/", "cultural-data/", "installer/")
MAX_SOURCE = 128 * 1024 * 1024
MAX_REPORT = 128 * 1024 * 1024

def pin(row):
    h, n = row["sha256"], row["bytes"]
    if not isinstance(h,str) or not HEX.fullmatch(h) or type(n) is not int or n < 0:
        raise ValueError("Invalid byte pin")
    return h,n

def safe_path(name):
    if not isinstance(name,str) or not name or "\\" in name or ":" in name or any(ord(x)<32 for x in name):
        raise ValueError("Unsafe path")
    p=PurePosixPath(name)
    if p.is_absolute() or ".." in p.parts or p.as_posix()!=name or name==".":
        raise ValueError("Unsafe path")
    return name

def tracked_sources(repo):
    raw=subprocess.check_output(["git","-C",str(repo),"ls-files","-z","--","src","vendor","data","cultural-data","installer"])
    for item in raw.split(b"\0"):
        if item:
            yield item.decode("utf-8",errors="strict")

def index_sources(repo, names, wanted):
    index=defaultdict(list)
    sizes={n for _,n in wanted}
    seen=set()
    for name in sorted(names):
        safe_path(name)
        if name in seen or not name.startswith(ROOTS):
            raise ValueError("Duplicate or unexpected source path")
        seen.add(name)
        path=repo/name
        # Check all descendants from the trusted repository root before reading.
        current=repo
        for part in PurePosixPath(name).parts:
            current=current/part
            check_unlinked(current)
        if not path.is_file():
            raise ValueError("Tracked source missing or not a file")
        n=path.stat().st_size
        if n>MAX_SOURCE or n not in sizes:
            continue
        with path.open("rb") as f:
            h=hashlib.file_digest(f,"sha256").hexdigest()
        if path.stat().st_size!=n:
            raise ValueError("Source changed during hashing")
        if (h,n) in wanted:
            index[h,n].append(name)
    return index

def collect(inv):
    if inv.get("purpose")!="embedded-and-loose-preview-inventory-only" or inv.get("publicReleaseApproved") is not False:
        raise ValueError("Unexpected inventory purpose")
    rows=[]; paths=set()
    for file in inv["files"]:
        path=safe_path(file["path"])
        if path.casefold() in paths:
            raise ValueError("Duplicate file")
        paths.add(path.casefold())
        rows.append((path,"file","",pin(file)))
        keys=set()
        for r in file["resources"]:
            kind,name=r["kind"],r["name"]
            if kind not in ("managed-manifest-resource","managed-resource-entry","native-resource") or not isinstance(name,str) or not name:
                raise ValueError("Invalid resource")
            if (kind,name) in keys: raise ValueError("Duplicate resource")
            keys.add((kind,name))
            rows.append((path,kind,name,pin(r)))
    if len(paths)!=inv["fileCount"] or len(rows)-len(paths)!=inv["resourceCount"] or not paths:
        raise ValueError("Inventory coverage mismatch")
    return rows

def correlate(repo, inv, names):
    rows=collect(inv)
    index=index_sources(repo,names,{key for _,_,_,key in rows})
    result=[]
    for path,kind,name,(h,n) in rows:
        matches=index.get((h,n),[])
        result.append({"path":path,"kind":kind,"name":name,"sha256":h,"bytes":n,
                       "candidatePaths":matches,
                       "status":"exact-byte-candidate" if len(matches)==1 else "multiple-exact-byte-candidates" if matches else "unmapped",
                       "rightsStatus":"not-reviewed"})
    return {"purpose":"resource-origin-candidates-only","publicReleaseApproved":False,
            "totalEntries":len(result),"matchedEntries":sum(bool(r["candidatePaths"]) for r in result),
            "unmappedEntries":sum(not r["candidatePaths"] for r in result),
            "rows":result,
            "limitations":["Exact bytes do not establish authorship, source identity or licence.",
              "Encoded resource entries, compiler output and package dependencies can remain unmapped.",
              "No decoded BAML, NuGet licence resolution or public release decision."]}

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("--repo",type=Path,default=Path("."))
    p.add_argument("--inventory",type=Path,required=True)
    p.add_argument("--out",type=Path,required=True)
    a=p.parse_args()
    if a.inventory.stat().st_size>MAX_REPORT: raise ValueError("Report too large")
    raw=a.inventory.read_bytes()
    repo=a.repo.resolve()
    result=correlate(repo,json.loads(raw),tracked_sources(repo))
    result["inventorySha256"]=hashlib.sha256(raw).hexdigest()
    result["sourceCommit"]=subprocess.check_output(["git","-C",str(repo),"rev-parse","HEAD"],text=True).strip()
    a.out.parent.mkdir(parents=True,exist_ok=True)
    with a.out.open("x",encoding="utf-8") as f: json.dump(result,f,indent=2,ensure_ascii=False)
    print("Origin candidates: %d/%d matched; %d unmapped; no rights approval"%(result["matchedEntries"],result["totalEntries"],result["unmappedEntries"]))

if __name__=="__main__": main()
