"""Replay the exact bulk evidence, stage one real matched image and target priority LOC candidates.
Development/review only. No original data edits, no approval or publication.
"""
import argparse
import hashlib
import io
import json
from pathlib import Path
import zipfile
import re
from PIL import Image
from acquire_alternative_sources import Client, HOSTS, record_json

ROOT=Path("source-evidence/alternatives-giga-03")
def sha(raw):return hashlib.sha256(raw).hexdigest()
def blob(raw):return hashlib.sha1(f"blob {len(raw)}\0".encode()+raw).hexdigest()

def verified_zip(path):
    pin=json.loads((ROOT/"artifact-pin.json").read_bytes())
    raw=path.read_bytes()
    if len(raw)!=pin["bytes"] or sha(raw)!=pin["sha256"]:raise ValueError("Artifact digest mismatch")
    with zipfile.ZipFile(io.BytesIO(raw)) as z:
        if len(z.infolist())!=17 or any(i.file_size>6*1024*1024 for i in z.infolist()):raise ValueError("Artifact bounds")
        report=json.loads(z.read("report.json"))
        if report["publicReleaseApproved"] is not False or len(report["files"])!=16:raise ValueError("Unexpected report")
        names={r["file"] for r in report["files"]}
        if len(names)!=16 or set(z.namelist())!=names|{"report.json"} or any(not re.fullmatch(r"[a-zA-Z0-9._-]+",n) for n in names):raise ValueError("Artifact membership")
        data={n:z.read(n) for n in names}
        if any(len(data[r["file"]])!=r["bytes"] or sha(data[r["file"]])!=r["sha256"] for r in report["files"]):raise ValueError("Member integrity")
    for row in report["sources"]["cleveland-images"]["result"]:
        if row["declaredLicense"]!="CC0" or row["status"]!="candidate-bytes-verified":raise ValueError("Unexpected image evidence")
        with Image.open(io.BytesIO(data[f'cma-{row["id"]}.jpg'])) as a, Image.open(io.BytesIO(data[f'cma-{row["id"]}.webp'])) as b:
            x=a.convert("RGB");y=b.convert("RGB")
            if x.size!=y.size or x.tobytes()!=y.tobytes():raise ValueError("Pixel mismatch")
    return data

def stage(repo,out,data,manifest):
    if manifest["purpose"]!="review-only-exact-row-replacement" or manifest["publicReleaseApproved"] is not False:raise ValueError("Invalid replacement")
    target=repo/manifest["target"];source=repo/"data/images/icons/04-23-s14.webp"
    raw=target.read_bytes()
    if blob(raw)!=manifest["originalTsvGitBlob"] or blob(source.read_bytes())!=manifest["originalImageGitBlob"]:raise ValueError("Original pins changed")
    old=manifest["oldRow"].encode("utf-8");new=manifest["newRow"].encode("utf-8")
    if raw.splitlines().count(old)!=1 or len(new.split(b"|"))!=7 or old.split(b"|")[:2]!=new.split(b"|")[:2]:raise ValueError("Exact row mismatch")
    webp=data["cma-135909.webp"]
    if sha(webp)!=manifest["newImageSha256"]:raise ValueError("Replacement bytes changed")
    if (repo/manifest["newImagePath"]).exists():raise ValueError("New path already exists")
    dest=out/"overlay";dest.mkdir()
    for path,body in ((manifest["target"],raw.replace(old,new,1)),(manifest["newImagePath"],webp)):
        f=dest/path;f.parent.mkdir(parents=True,exist_ok=True);f.write_bytes(body)
    (out/"replacement.json").write_text(json.dumps(manifest,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
    if target.read_bytes()!=raw:raise ValueError("Original modified")
    return {"stagedRows":1,"priorityRiskRowsReplaced":0,"originalPreserved":True}

def loc_candidates(c,out):
    ids=("2014715268","2012650100","2004672792","2020732498","2021640261")
    rows=[]
    for ident in ids:
        try:
            url=f"https://www.loc.gov/item/{ident}/?fo=json"
            raw,obj=record_json(c,url,2*1024*1024)
            item=obj.get("item")
            if not isinstance(item,dict):raise ValueError("No item")
            (out/f"loc-{ident}.json").write_bytes(raw)
            rows.append({"id":ident,"status":"catalogue-retrieved-review-only","title":item.get("title"),"rightsAdvisory":item.get("rights_advisory",item.get("rights",[]))})
            if ident=="2014715268":
                # Exact image URL published on this LOC catalogue page. No substitution
                # of a 1919 event photograph: only biographical candidate.
                media="https://tile.loc.gov/storage-services/service/pnp/ggbain/35100/35116v.jpg"
                evidence=json.dumps(item,ensure_ascii=False)
                if "Mussolini" not in evidence or "No known restrictions" not in json.dumps(obj,ensure_ascii=False):
                    raise ValueError("LOC subject or rights advisory missing")
                jpg,kind=c.get(media,2*1024*1024)
                if kind!="image/jpeg" or not jpg.startswith(b"\xff\xd8"):raise ValueError("Invalid media")
                with Image.open(io.BytesIO(jpg)) as im:
                    if im.format!="JPEG" or im.width*im.height>16000000:raise ValueError("Unexpected image")
                    a=im.convert("RGB");buf=io.BytesIO();a.save(buf,format="WEBP",lossless=True);webp=buf.getvalue()
                    with Image.open(io.BytesIO(webp)) as check:
                        if check.size!=a.size or check.convert("RGB").tobytes()!=a.tobytes():raise ValueError("Pixel mismatch")
                (out/"loc-2014715268.webp").write_bytes(webp)
                (out/"loc-2014715268.jpg").write_bytes(jpg)
                rows[-1]["imageCandidate"]={"url":media,"originalSha256":sha(jpg),"webpSha256":sha(webp),"targetPaths":["photos/people/07-29-b-1883-e954cd.webp","photos/people/04-28-d-1945-b00e9b.webp"],"status":"candidate-only-jurisdiction-review-required","event1919Replacement":False}
        except (OSError,ValueError,TypeError,KeyError,AttributeError) as e:
            rows.append({"id":ident,"status":"blocked-or-unavailable","reason":str(e)[:250]})
    return rows

def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument("--prior",type=Path,required=True);p.add_argument("--out",type=Path,required=True);a=p.parse_args()
    data=verified_zip(a.prior)
    a.out.mkdir(parents=True,exist_ok=False)
    m=json.loads((ROOT/"replacement.json").read_bytes())
    staged=stage(Path("."),a.out,data,m)
    HOSTS.add("tile.loc.gov")
    c=Client()
    result={"purpose":"alternative-image-replacement-review-only","publicReleaseApproved":False,"stage":staged,"locCandidates":loc_candidates(c,a.out),"requests":c.requests}
    result["files"]=[{"file":f.relative_to(a.out).as_posix(),"bytes":f.stat().st_size,"sha256":sha(f.read_bytes())} for f in sorted(a.out.rglob("*")) if f.is_file()]
    (a.out/"report.json").write_text(json.dumps(result,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
    print(json.dumps(result,ensure_ascii=True,indent=2))
if __name__=="__main__":main()
