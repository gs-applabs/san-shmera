"""Expand previously verified public-source samples; preserve exact evidence, never publish."""
import argparse
import hashlib
import io
import json
from pathlib import Path
import re
import urllib.parse
import zipfile
import xml.etree.ElementTree as ET
from PIL import Image
from acquire_alternative_sources import Client, HOSTS, record_json

PIN=Path("source-evidence/alternatives-giga-02/artifact-pin.json")
OCR_NAME="Delehaye, Synaxarium Constantinopolitanum_djvu.txt"
OCR_SHA1="95e997a7a9195485afabe13fed9c3abb05ff1195"
OCR_SIZE=5639177
CDN="openaccess-cdn.clevelandart.org"
IA="ia903202.us.archive.org"
ITEM="DelehayeSynaxariumConstantinopolitanum"

def sha(raw):return hashlib.sha256(raw).hexdigest()
def load_prior(path):
    pin=json.loads(PIN.read_bytes())
    raw=path.read_bytes()
    if len(raw)!=pin["bytes"] or sha(raw)!=pin["sha256"]:raise ValueError("Prior artifact pin mismatch")
    with zipfile.ZipFile(io.BytesIO(raw)) as z:
        names={r["file"] for r in pin["files"]}|{"report.json"}
        if len(z.infolist())!=len(names) or set(z.namelist())!=names:raise ValueError("Prior artifact membership mismatch")
        if any(f.file_size>1024*1024 for f in z.infolist()):raise ValueError("Prior artifact member exceeds bound")
        data={}
        for r in pin["files"]:
            raw=z.read(r["file"])
            if len(raw)!=r["bytes"] or sha(raw)!=r["sha256"]:raise ValueError("Prior member changed")
            data[r["file"]]=raw
    return data

def image_url(row):
    if row.get("share_license_status")!="CC0":raise ValueError("Missing explicit CC0 declaration")
    accession=row["accession_number"]
    if not re.fullmatch(r"[0-9.]+",accession):raise ValueError("Unexpected accession")
    url=row["images"]["web"]["url"]
    if url!=f"https://{CDN}/{accession}/{accession}_web.jpg":raise ValueError("Unpinned CDN path")
    return url

def image_rows(c,out,prior):
    rows=json.loads(prior["cleveland.json"])["data"]
    if len(rows)!=5 or {r["id"] for r in rows}!={145192,107310,106709,135909,171075}:raise ValueError("Unexpected prior object set")
    result=[]
    for row in rows:
        try:
            url=image_url(row)
            raw,kind=c.get(url,2*1024*1024)
            if kind!="image/jpeg" or not raw.startswith(b"\xff\xd8"):raise ValueError("Not a JPEG")
            with Image.open(io.BytesIO(raw)) as im:
                if im.format!="JPEG" or im.width*im.height>16000000:raise ValueError("Unexpected image")
                im.load()
                rgb=im.convert("RGB")
                buf=io.BytesIO();rgb.save(buf,format="WEBP",lossless=True)
                webp=buf.getvalue()
                with Image.open(io.BytesIO(webp)) as check:
                    check.load()
                    if check.size!=rgb.size or check.tobytes()!=rgb.tobytes():raise ValueError("Lossless WebP roundtrip mismatch")
                size=list(rgb.size)
            stem="cma-"+str(row["id"])
            (out/(stem+".jpg")).write_bytes(raw)
            (out/(stem+".webp")).write_bytes(webp)
            result.append({"id":row["id"],"title":row["title"],"sourceUrl":url,"objectUrl":row["url"],"credit":row.get("creditline"),"declaredLicense":"CC0","dimensions":size,"originalSha256":sha(raw),"webpSha256":sha(webp),"status":"candidate-bytes-verified","publicReleaseApproved":False})
        except (OSError,ValueError,TypeError,KeyError,AttributeError) as e:
            result.append({"id":row.get("id"),"status":"blocked-or-unavailable","reason":str(e)[:250]})
    return result

def expanded_cma(c,out):
    all_rows=[]
    for q in ("Byzantine","ancient Greek","Roman"):
        query=urllib.parse.urlencode({"q":q,"cc0":1,"has_image":1,"limit":12})
        raw,obj=record_json(c,"https://openaccess-api.clevelandart.org/api/artworks/?"+query,4*1024*1024)
        rows=obj["data"]
        if not isinstance(rows,list) or len(rows)>12:raise ValueError("Unexpected batch")
        (out/("cma-"+q.replace(" ","-")+".json")).write_bytes(raw)
        for r in rows:
            if r.get("share_license_status")=="CC0" and isinstance(r.get("id"),int):
                all_rows.append({"id":r["id"],"title":r.get("title"),"accession":r.get("accession_number"),"objectUrl":r.get("url"),"date":r.get("creation_date"),"credit":r.get("creditline"),"declaredLicense":"CC0"})
    unique={r["id"]:r for r in all_rows}
    (out/"cma-expanded-index.json").write_text(json.dumps(list(unique.values()),ensure_ascii=False,indent=2),encoding="utf-8")
    return {"uniqueEligibleRecords":len(unique),"returnedEligibleReferences":len(all_rows)}

def ocr(c,out,prior):
    obj=json.loads(prior["delehaye-catalogue.json"])
    if obj["metadata"]["identifier"]!=ITEM or obj["metadata"].get("access-restricted-item") not in (None,False,"false"):
        raise ValueError("Edition restricted or changed")
    files=[f for f in obj["files"] if f["name"]==OCR_NAME]
    if len(files)!=1 or int(files[0]["size"])!=OCR_SIZE or files[0]["sha1"]!=OCR_SHA1:raise ValueError("OCR file pin mismatch")
    if obj.get("d1")!=IA or obj.get("dir")!="/7/items/"+ITEM:raise ValueError("Unexpected documented storage host")
    # Use the public storage location explicitly published in the metadata.
    # No attempt to circumvent an access denial; robots policy applies to this host too.
    url="https://"+IA+obj["dir"]+"/"+urllib.parse.quote(OCR_NAME,safe="")
    raw,kind=c.get(url,6*1024*1024)
    if len(raw)!=OCR_SIZE or hashlib.sha1(raw).hexdigest()!=OCR_SHA1:raise ValueError("OCR bytes differ from catalogue")
    decoded=raw.decode("utf-8-sig")
    if not decoded.strip() or "<html" in decoded[:1000].lower():raise ValueError("Unexpected OCR payload")
    (out/"delehaye-1902-ocr.txt").write_bytes(raw)
    return {"bytes":len(raw),"sha256":sha(raw),"sha1":OCR_SHA1,"lines":len(decoded.splitlines()),"greekCodepoints":sum(0x370<=ord(x)<=0x3ff or 0x1f00<=ord(x)<=0x1fff for x in decoded),"sourceUrl":url,"editorialStatus":"raw OCR; not corrected or modern calendar coverage","rightsStatus":"edition and scan review pending"}

def s3(c,out):
    url="https://smithsonian-open-access.s3.amazonaws.com/?list-type=2&prefix=metadata%2F&delimiter=%2F&max-keys=30"
    raw,kind=c.get(url,512*1024)
    if kind not in ("application/xml","text/xml") or b"<!DOCTYPE" in raw.upper() or b"<!ENTITY" in raw.upper():raise ValueError("Invalid S3 list")
    root=ET.fromstring(raw);ns={"s":"http://s3.amazonaws.com/doc/2006-03-01/"}
    if root.tag!="{"+ns["s"]+"}ListBucketResult":raise ValueError("Invalid listing")
    (out/"smithsonian-metadata-list.xml").write_bytes(raw)
    return {"prefixes":[x.text for x in root.findall("s:CommonPrefixes/s:Prefix",ns)],"keys":[x.text for x in root.findall("s:Contents/s:Key",ns)]}

def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument("--prior",type=Path,required=True);p.add_argument("--out",type=Path,required=True);a=p.parse_args()
    prior=load_prior(a.prior)
    a.out.mkdir(parents=True,exist_ok=False)
    HOSTS.update({CDN,IA})
    c=Client()
    report={"purpose":"alternative-source-bulk-review-only","publicReleaseApproved":False,"sources":{}}
    for key,fn in (("cleveland-images",lambda:image_rows(c,a.out,prior)),("cleveland-expanded",lambda:expanded_cma(c,a.out)),("delehaye-ocr",lambda:ocr(c,a.out,prior)),("smithsonian-metadata",lambda:s3(c,a.out))):
        try:report["sources"][key]={"status":"review-only","result":fn()}
        except (OSError,ValueError,TypeError,KeyError,AttributeError,ET.ParseError) as e:report["sources"][key]={"status":"blocked-or-unavailable","reason":str(e)[:300]}
    report["files"]=[{"file":f.name,"bytes":f.stat().st_size,"sha256":sha(f.read_bytes())} for f in sorted(a.out.iterdir()) if f.is_file()]
    report["requests"]=c.requests
    (a.out/"report.json").write_text(json.dumps(report,indent=2,ensure_ascii=False)+"\n",encoding="utf-8")
    print(json.dumps(report,ensure_ascii=True,indent=2))
    if not report["files"]:raise SystemExit("No new content retrieved")
if __name__=="__main__":main()
