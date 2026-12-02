"""Offline comparison with supplied, source-pinned original raster images.

No downloads, image changes, ledger decisions or distribution approvals.
"""
import argparse
from collections import Counter
import hashlib
import io
import json
from pathlib import Path, PurePosixPath
import re
import stat
from PIL import Image, ImageOps
from derivative_review_ledger import index_queue, evidence_url, sha
from pack_media import check_unlinked

LIMIT = 32 * 1024 * 1024
PIXELS = 20_000_000
ORIGINAL_SUFFIXES = {".jpg", ".jpeg", ".png", ".webp", ".tif", ".tiff", ".gif", ".bmp"}
FORMATS = {"JPEG", "PNG", "WEBP", "TIFF", "GIF", "BMP"}

def read(path):
    path = Path(path)
    for p in [*reversed(path.absolute().parents), path.absolute()]:
        check_unlinked(p)
    if not stat.S_ISREG(path.stat().st_mode):
        raise ValueError("Not a regular file")
    with path.open("rb") as stream:
        raw = stream.read(LIMIT+1)
    if not raw or len(raw)>LIMIT:
        raise ValueError("Image length outside supported bounds")
    return raw

def source_pin(raw, expected, size):
    h = hashlib.sha1(raw).hexdigest()
    n=int(h,16); base36=""
    while n:
        n,rem=divmod(n,36); base36="0123456789abcdefghijklmnopqrstuvwxyz"[rem]+base36
    return type(size) is int and len(raw)==size and isinstance(expected,str) and expected.lower() in (h,base36.rjust(31,"0"))

def pixels(raw):
    with Image.open(io.BytesIO(raw)) as im:
        if im.format not in FORMATS or im.width*im.height>PIXELS or getattr(im,"n_frames",1)!=1:
            raise ValueError("Unsupported raster, pixel count or animated image")
        if im.mode not in ("1","L","LA","P","RGB","RGBA"):
            raise ValueError("Unsupported color depth or mode")
        # No ICC conversion or transfer-curve guess. Even equal raw samples are
        # only a candidate when interpretation of color could differ.
        icc=im.info.get("icc_profile")
        transfer=tuple((key,im.info.get(key)) for key in ("gamma","chromaticity","srgb"))
        oriented=ImageOps.exif_transpose(im)
        rgba=oriented.convert("RGBA")
        return rgba.size,sha(rgba.tobytes()),icc,transfer

def local_path(root, name):
    if not isinstance(name,str) or "\\" in name or ":" in name or any(ord(c)<32 for c in name):
        raise ValueError("Invalid local path")
    p=PurePosixPath(name)
    if p.is_absolute() or any(x in ("",".","..") for x in name.split("/")) or p.suffix.lower()!=".webp":
        raise ValueError("Invalid local image path")
    return root.joinpath(*p.parts)

def compare(raw, originals, images):
    tasks=index_queue(raw)
    originals=Path(originals); images=Path(images)
    for root in (originals,images):
        for p in [*reversed(root.absolute().parents),root.absolute()]:
            check_unlinked(p)
        if not root.is_dir():
            raise ValueError("Missing input directory")
    pages={}
    for task in tasks.values():
        page=task["sourcePageId"]
        pin=(task["originalSha1"],task["originalBytes"])
        if page in pages and pages[page]!=pin:
            raise ValueError("Conflicting original source pin")
        pages[page]=pin
    supplied={}
    for path in originals.iterdir():
        check_unlinked(path)
        if not path.is_file() or path.suffix.lower() not in ORIGINAL_SUFFIXES or not re.fullmatch(r"[1-9][0-9]*",path.stem):
            raise ValueError("Use source page ID filenames, one original per page")
        page=int(path.stem)
        if page not in pages or page in supplied:
            raise ValueError("Unknown or duplicate original page ID")
        supplied[page]=path
    decoded={}
    for page,path in supplied.items():
        try:
            data=read(path)
            if not source_pin(data,*pages[page]):
                decoded[page]=("source-pin-mismatch",None,None)
                continue
            original_sha=sha(data)
            try:
                decoded[page]=("source-pin-verified",original_sha,pixels(data))
            except (OSError,ValueError,Image.DecompressionBombError):
                decoded[page]=("unsupported-original-raster",original_sha,None)
        except (OSError,ValueError):
            decoded[page]=("unreadable-original",None,None)
    rows=[]
    for key,task in tasks.items():
        page=task["sourcePageId"]
        status,original_sha,original_pixels=decoded.get(page,("original-not-supplied",None,None))
        row={"taskId":key,"sourcePageId":page,"sourceUrl":evidence_url(task["sourceUrl"]),
             "priority":task["priority"],"status":status,"originalSha256":original_sha,
             "localSha256":task["localSha256"],"localReferences":len(task["files"]),
             "publicReleaseApproved":False}
        if original_pixels is not None:
            # All references must still match the exact pinned local SHA-256.
            local=None
            for name in task["files"]:
                data=read(local_path(images,name))
                if sha(data)!=task["localSha256"]:
                    raise ValueError("Local bytes changed: "+name)
                local=data
            try:
                lp=pixels(local)
                op=original_pixels
                row.update(originalDimensions=list(op[0]),localDimensions=list(lp[0]),
                           originalRgbaSha256=op[1],localRgbaSha256=lp[1])
                if op[:2]!=lp[:2]:
                    row["status"]="different-decoded-pixels"
                elif op[2:]!=lp[2:]:
                    row["status"]="equal-samples-color-review"
                else:
                    row["status"]="equal-oriented-rgba-samples"
            except (OSError,ValueError,Image.DecompressionBombError):
                row["status"]="unsupported-local-raster"
        rows.append(row)
    counts=Counter(r["status"] for r in rows)
    return {"purpose":"offline-image-comparison-evidence-only","queueSha256":sha(raw),
            "totalTasks":len(rows),"sourceGroups":len(pages),"originalsSupplied":len(supplied),
            "statusCounts":dict(sorted(counts.items())),"publicReleaseApproved":False,
            "note":"Equal decoded samples are technical evidence only. No authorship, attribution, rights or identity decision is made. Different samples can still be derivatives.",
            "rows":rows}

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("queue",type=Path);p.add_argument("--originals",type=Path,required=True)
    p.add_argument("--images",type=Path,default=Path("data/images"));p.add_argument("--out",type=Path,required=True)
    a=p.parse_args()
    report=compare(a.queue.read_bytes(),a.originals,a.images)
    with a.out.open("x",encoding="utf-8") as f:
        json.dump(report,f,ensure_ascii=False,indent=2);f.write("\n")
    print(json.dumps({k:v for k,v in report.items() if k!="rows"},indent=2))
if __name__=="__main__":
    main()
