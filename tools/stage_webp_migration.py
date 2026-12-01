"""Lossless PNG to WebP migration staging. Never edits the tracked corpus."""
import argparse
import hashlib
import io
import json
from pathlib import Path, PurePosixPath
import subprocess
import tempfile
from PIL import Image, features
from audit_asset_formats import git, exception, signature

LIMIT=32*1024*1024
PIXELS=40_000_000
TEXT={".cs",".xaml",".csproj",".props",".targets",".iss",".json",".tsv",".xml",".md",".html",".css",".js",".py",".yml",".yaml",".ps1",".txt",".resx",".rc"}
def sha(b):return hashlib.sha256(b).hexdigest()
def convert(raw):
    if not raw or len(raw)>LIMIT:raise ValueError("Invalid input length")
    with Image.open(io.BytesIO(raw)) as im:
        if im.format!="PNG" or im.width*im.height>PIXELS or getattr(im,"n_frames",1)!=1:raise ValueError("Non-static or oversized PNG")
        if im.mode not in ("1","L","LA","P","RGB","RGBA"):raise ValueError("Unsupported PNG depth or mode")
        if any(key in im.info for key in ("gamma","chromaticity","srgb")) and not im.info.get("icc_profile"):
            # Explicit sRGB plus canonical PNG gamma/chromaticity is unambiguous.
            # WebP without an ICC profile uses sRGB. Other PNG transfer functions
            # (including flags with chromaticity only) require independent review.
            gamma=im.info.get("gamma")
            chroma=im.info.get("chromaticity")
            expected=(0.3127,0.329,0.64,0.33,0.3,0.6,0.15,0.06)
            if im.info.get("srgb") not in (0,1,2,3) or (gamma is not None and abs(gamma-0.45455)>0.00001) or (chroma is not None and (len(chroma)!=8 or any(abs(a-b)>0.00001 for a,b in zip(chroma,expected)))):
                raise ValueError("Color profile requires independent review")
        rgba=im.convert("RGBA")
        out=io.BytesIO()
        metadata={key:im.info[key] for key in ("icc_profile","exif","xmp") if isinstance(im.info.get(key),bytes)}
        rgba.save(out,format="WEBP",lossless=True,exact=True,method=6,**metadata)
        payload=out.getvalue()
        with Image.open(io.BytesIO(payload)) as result:
            if result.format!="WEBP" or result.size!=rgba.size or result.convert("RGBA").tobytes()!=rgba.tobytes():raise ValueError("Lossless RGBA verification failed")
            for key,val in metadata.items():
                if result.info.get(key)!=val:raise ValueError("Metadata changed: "+key)
        return payload,rgba.size,sorted(im.info)
def plan(root,out):
    root=root.resolve();out=out.resolve()
    if out.exists():raise ValueError("Output exists")
    if not features.check("webp"):raise ValueError("WebP encoder unavailable")
    names=sorted(set(git(root,"ls-files","-z"))-{""})
    assets=[n for n in names if PurePosixPath(n).suffix.lower()==".png" and not exception(n)]
    textfiles=[]
    for n in names:
        p=root/n
        if p.suffix.lower() not in TEXT or not p.is_file() or p.is_symlink() or p.stat().st_size>LIMIT:continue
        try:textfiles.append((n,p.read_text(encoding="utf-8-sig").casefold()))
        except (UnicodeError,OSError):pass
    rows=[]
    out.parent.mkdir(parents=True,exist_ok=True)
    with tempfile.TemporaryDirectory(dir=out.parent) as tmp:
        stage=Path(tmp)/"candidate";stage.mkdir()
        for name in assets:
            p=root/name;target=str(PurePosixPath(name).with_suffix(".webp"))
            row={"source":name,"candidate":target,"status":"blocked","references":[],
                 "originalPreserved":True,"publicReleaseApproved":False}
            try:
                if p.is_symlink() or not p.is_file() or p.stat().st_size>LIMIT:raise ValueError("Invalid source file")
                raw=p.read_bytes()
                row["originalSha256"]=sha(raw);row["originalBytes"]=len(raw)
                needle=PurePosixPath(name).name.casefold()
                row["references"]=[n for n,text in textfiles if needle in text]
                if (root/target).exists():raise ValueError("Destination already exists; no overwrite")
                converted,dimensions,metadata=convert(raw)
                dest=stage/target;dest.parent.mkdir(parents=True,exist_ok=True);dest.write_bytes(converted)
                if not signature(dest,".webp"):raise ValueError("WebP signature mismatch")
                row.update(status="staged-lossless",candidateSha256=sha(converted),candidateBytes=len(converted),width=dimensions[0],height=dimensions[1],originalMetadataKeys=metadata,rgbaVerified=True)
                # Additional original metadata (e.g. PNG textual credits) remains in
                # original bytes; migration needs explicit sidecar/reference review.
            except (OSError,ValueError) as ex:row["reason"]=str(ex)
            rows.append(row)
        report={"purpose":"migration-review-only","publicReleaseApproved":False,"sourceCount":len(assets),
                "convertedCount":sum(r["status"]=="staged-lossless" for r in rows),
                "blockedCount":sum(r["status"]!="staged-lossless" for r in rows),
                "originalBytes":sum(r.get("originalBytes",0) for r in rows),
                "candidateBytes":sum(r.get("candidateBytes",0) for r in rows),
                "files":rows,"note":"References are filename matches, not proof all runtime references are known. Do not delete originals or promote candidates before reference/rights review."}
        (stage/"manifest.json").write_text(json.dumps(report,indent=2,ensure_ascii=False)+"\n",encoding="utf-8")
        stage.rename(out)
    print(json.dumps(report,indent=2,ensure_ascii=True))
if __name__=="__main__":
    p=argparse.ArgumentParser(description=__doc__);p.add_argument("--root",type=Path,default=Path("."));p.add_argument("--out",type=Path,required=True);a=p.parse_args();plan(a.root,a.out)
