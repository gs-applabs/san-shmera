#!/usr/bin/env python3
"""Read-only asset-format audit. New/changed user-facing media must be WebP/WebM.
Signature checks are container checks, not full decoding or visual QA."""
import argparse
from collections import Counter, defaultdict
import hashlib
import json
from pathlib import Path, PurePosixPath
import stat
import subprocess

IMAGES={".webp",".png",".jpg",".jpeg",".jpe",".jfif",".gif",".bmp",".tif",".tiff",".avif",".heic",".heif",".apng",".psd",".raw",".dng"}
VIDEOS={".webm",".mp4",".m4v",".mov",".avi",".mkv",".wmv",".mpeg",".mpg",".ogv",".flv",".m2ts",".tsv-video"}
TECH={".ico",".cur",".svg"}
BASELINE="7eb046d2c03b56ecea0e4ec7e9949d8574460c25"

def exception(name):
    p=PurePosixPath(name)
    if p.parts[0] in ("vendor","tests","source-evidence"):
        return "upstream-vendor/test-fixture/original-evidence"
    if p.suffix.lower() in TECH:
        return "technical-icon/cursor/vector"
    if name=="src/Chronikologio.Windows/chronikologio-256.png":
        return "technical-installer-icon-generator-input"
    if p.parts[0]=="installer" and p.suffix.lower() in (".bmp",".png"):
        return "Inno-Setup-bitmap"
    if name in ("src/Chronikologio.Wpf/Assets/intro/intro.mp4","src/Chronikologio.Wpf/Assets/intro/poster-clean.png"):
        return "WPF-introduction-native-codec"
    return None

def vint(data,offset,identifier=False):
    if offset>=len(data):raise ValueError("truncated EBML")
    lead=data[offset]
    if not lead:raise ValueError("invalid EBML")
    size=1
    while not (lead&(0x80>>(size-1))):size+=1
    if size>(4 if identifier else 8) or offset+size>len(data):raise ValueError("invalid EBML size")
    n=int.from_bytes(data[offset:offset+size],"big")
    if not identifier:
        n&=(1<<(7*size))-1
        if n==(1<<(7*size))-1:raise ValueError("unknown EBML size")
    return n,offset+size

def webm_signature(header):
    try:
        ident,pos=vint(header,0,True)
        if ident!=0x1A45DFA3:return False
        length,pos=vint(header,pos)
        end=pos+length
        if end>len(header):return False
        types=[]
        while pos<end:
            ident,pos=vint(header,pos,True)
            n,pos=vint(header,pos)
            if pos+n>end:return False
            if ident==0x4282:types.append(header[pos:pos+n])
            pos+=n
        return types==[b"webm"]
    except ValueError:return False

def signature(path,suffix):
    with path.open("rb") as stream:header=stream.read(65536)
    if suffix==".webp":
        return (len(header)>=20 and header[:4]==b"RIFF" and header[8:12]==b"WEBP"
                and header[12:16] in (b"VP8 ",b"VP8L",b"VP8X")
                and int.from_bytes(header[4:8],"little")+8==path.stat().st_size
                and int.from_bytes(header[16:20],"little")>0
                and int.from_bytes(header[16:20],"little")+20<=path.stat().st_size)
    if suffix==".webm":return webm_signature(header)
    return False

def git(root,*args):
    return subprocess.check_output(["git","-C",str(root),*args]).decode("utf-8").split("\0")

def audit(root,names,changed,strict=False):
    counts=Counter();sizes=Counter();issues=[];exemptions=Counter();hashes=defaultdict(list)
    for name in sorted(set(names)-{""}):
        p=PurePosixPath(name);suffix=p.suffix.lower()
        if suffix not in IMAGES|VIDEOS|TECH:continue
        reason=exception(name)
        path=root
        unsafe=p.is_absolute() or ".." in p.parts
        if not unsafe:
            for part in p.parts:
                path=path/part
                try:info=path.lstat()
                except OSError:unsafe=True;break
                if stat.S_ISLNK(info.st_mode) or getattr(info,"st_file_attributes",0)&0x400:
                    unsafe=True;break
        if unsafe or not path.is_file():
            issues.append({"path":name,"reason":"missing-or-linked-asset","blocking":True})
            continue
        if reason:
            exemptions[reason]+=1
            continue
        counts[suffix]+=1;sizes[suffix]+=path.stat().st_size
        preferred=".webp" if suffix in IMAGES else ".webm"
        if suffix!=preferred or not signature(path,suffix):
            issues.append({"path":name,"reason":"convert-to-"+preferred if suffix!=preferred else "invalid-container-signature",
                           "blocking":strict or name in changed,"bytes":path.stat().st_size})
        with path.open("rb") as stream:digest=hashlib.file_digest(stream,"sha256").hexdigest()
        hashes[digest].append(name)
    duplicates=[{"sha256":h,"paths":paths} for h,paths in hashes.items() if len(paths)>1]
    return {"byExtension":dict(counts),"bytesByExtension":dict(sizes),"technicalOrEvidenceExceptions":dict(exemptions),
            "issues":issues,"blockingCount":sum(i["blocking"] for i in issues),
            "exactDuplicateGroups":duplicates,"exactDuplicateExtraFiles":sum(len(x["paths"])-1 for x in duplicates),
            "note":"No conversion or deletion performed. Exact duplicates may be required by compatibility; the existing media pack deduplicates payloads. Header checks are not a full decode."}

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root",type=Path,default=Path("."))
    parser.add_argument("--baseline",default=BASELINE)
    parser.add_argument("--strict",action="store_true",help="Require migration of all legacy media before final release")
    parser.add_argument("--output",type=Path,default=Path("audit-metrics/asset-formats.json"))
    args=parser.parse_args()
    root=args.root.resolve()
    names=git(root,"ls-files","-z")
    changed=set(git(root,"diff","--name-only","--no-renames","-z",args.baseline,"HEAD"))
    report=audit(root,names,changed,args.strict)
    report["baseline"]=args.baseline;report["strict"]=args.strict
    args.output.parent.mkdir(parents=True,exist_ok=True)
    args.output.write_text(json.dumps(report,indent=2,ensure_ascii=False)+"\n",encoding="utf-8")
    print(json.dumps({k:v for k,v in report.items() if k not in ("issues","exactDuplicateGroups")}|{"issueCount":len(report["issues"])},indent=2))
    if report["blockingCount"]:raise SystemExit(1)
if __name__=="__main__":main()
