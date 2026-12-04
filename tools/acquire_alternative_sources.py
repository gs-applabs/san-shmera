"""Bounded, review-only acquisitions via documented public endpoints. No access bypass."""
import argparse
import hashlib
import json
from pathlib import Path
import re
import time
import urllib.request
import urllib.error
import urllib.parse
import urllib.robotparser
import xml.etree.ElementTree as ET

AGENT="Chronikologio-SourceReview"
UA=AGENT+"/2.0 (GS App Labs)"
HOSTS={"api.artic.edu","www.artic.edu","openaccess-api.clevelandart.org",
       "www.loc.gov","archive.org","smithsonian-open-access.s3.amazonaws.com"}
class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self,*args,**kwargs):return None
class Client:
    def __init__(self):
        self.opener=urllib.request.build_opener(NoRedirect())
        self.robots={};self.stopped=set();self.requests=0
    def raw(self,url,limit):
        p=urllib.parse.urlsplit(url)
        if p.scheme!="https" or p.hostname not in HOSTS or p.username or p.password or p.port not in (None,443) or p.fragment:
            raise ValueError("Endpoint outside approved public routes")
        if p.hostname in self.stopped:raise ValueError("Provider stopped earlier")
        if self.requests>=32:raise ValueError("Request budget reached")
        self.requests+=1
        time.sleep(2)
        req=urllib.request.Request(url,headers={"User-Agent":UA,"Accept-Encoding":"identity"})
        try:
            with self.opener.open(req,timeout=20) as r:
                if r.status!=200:raise ValueError("Unexpected status")
                n=r.headers.get("Content-Length")
                if n is not None and int(n)>limit:raise ValueError("Content length exceeds bound")
                raw=r.read(limit+1)
                if len(raw)>limit:raise ValueError("Response exceeds bound")
                return raw,r.headers.get_content_type()
        except urllib.error.HTTPError as e:
            if e.code!=404 or not p.path=="/robots.txt":self.stopped.add(p.hostname)
            raise
        except (OSError,ValueError):
            self.stopped.add(p.hostname)
            raise
    def get(self,url,limit):
        p=urllib.parse.urlsplit(url);host=p.hostname
        if host not in HOSTS:raise ValueError("Unknown host")
        if host not in self.robots:
            parser=urllib.robotparser.RobotFileParser()
            try:
                raw,_=self.raw("https://"+host+"/robots.txt",512*1024)
                txt=raw.decode("utf-8-sig")
                if "<html" in txt.lower()[:2000]:raise ValueError("Unexpected robots response")
                parser.parse(txt.splitlines())
            except urllib.error.HTTPError as e:
                if e.code!=404:raise
                parser.parse(["User-agent: *","Disallow:"])
            self.robots[host]=parser
        parser=self.robots[host]
        if not parser.can_fetch(AGENT,url):raise ValueError("robots.txt disallows endpoint")
        delay=parser.crawl_delay(AGENT) or parser.crawl_delay("*") or 0
        if delay>15:raise ValueError("Provider crawl delay outside budget")
        if delay>2:time.sleep(delay-2)
        return self.raw(url,limit)

def record_json(c,url,limit=2*1024*1024):
    raw,kind=c.get(url,limit)
    if kind not in ("application/json","text/json","application/octet-stream"):raise ValueError("Not a JSON response: "+kind)
    obj=json.loads(raw)
    if not isinstance(obj,dict):raise ValueError("Expected object")
    return raw,obj

def aic(c,out):
    base="https://api.artic.edu/api/v1/artworks/23"
    raw,obj=record_json(c,base+"?fields=id,title,is_public_domain,image_id,artist_title,credit_line")
    row=obj["data"]
    if row["id"]!=23 or row["is_public_domain"] is not True or not re.fullmatch(r"[a-f0-9-]{36}",row["image_id"]):raise ValueError("Unexpected AIC object")
    (out/"artic-23.json").write_bytes(raw)
    # Fetch only one verified PD image, after current item eligibility.
    url="https://www.artic.edu/iiif/2/"+row["image_id"]+"/full/843,/0/default.jpg"
    try:
        jpg,kind=c.get(url,2*1024*1024)
        if kind!="image/jpeg" or not jpg.startswith(b"\xff\xd8") or not jpg.endswith(b"\xff\xd9"):raise ValueError("Invalid JPEG")
        (out/"artic-23.jpg").write_bytes(jpg)
        return {"metadataRows":1,"images":1,"imageUrl":url,"imageSha256":hashlib.sha256(jpg).hexdigest()}
    except (OSError,ValueError) as e:
        return {"metadataRows":1,"images":0,"imageBlocker":str(e)[:250]}

def cma(c,out):
    url="https://openaccess-api.clevelandart.org/api/artworks/?q=Byzantine&cc0=1&has_image=1&limit=5"
    raw,obj=record_json(c,url);rows=obj["data"]
    if not isinstance(rows,list) or len(rows)>5:raise ValueError("Unexpected CMA row count")
    chosen=[r for r in rows if r.get("share_license_status","").casefold()=="cc0" and r.get("images",{}).get("web",{}).get("url")]
    if not chosen:raise ValueError("No explicitly eligible image records")
    (out/"cleveland.json").write_bytes(raw)
    return {"metadataRows":len(rows),"eligibleImageRecords":len(chosen),"images":0}

def loc(c,out):
    # A single targeted subject candidate, not an asserted replacement.
    url="https://www.loc.gov/item/2005696435/?fo=json"
    raw,obj=record_json(c,url)
    if not isinstance(obj.get("item"),dict):raise ValueError("Missing LOC item")
    (out/"loc-2005696435.json").write_bytes(raw)
    return {"metadataRows":1,"images":0,"rights":"item review pending"}

def archive(c,out):
    url="https://archive.org/metadata/DelehayeSynaxariumConstantinopolitanum"
    raw,obj=record_json(c,url,4*1024*1024)
    if obj.get("metadata",{}).get("identifier")!="DelehayeSynaxariumConstantinopolitanum" or not isinstance(obj.get("files"),list):raise ValueError("Edition identity mismatch")
    (out/"delehaye-catalogue.json").write_bytes(raw)
    files=[f for f in obj["files"] if f.get("name","").endswith((".pdf","_djvu.txt","_djvu.xml"))]
    return {"metadataRows":1,"scanCandidates":[{"name":f["name"],"size":f.get("size"),"sha1":f.get("sha1")} for f in files],"scanDownloaded":False}

def smithsonian(c,out):
    url="https://smithsonian-open-access.s3.amazonaws.com/?list-type=2&delimiter=%2F&max-keys=10"
    raw,kind=c.get(url,512*1024)
    if kind not in ("application/xml","text/xml"):raise ValueError("Unexpected S3 listing format")
    if b"<!DOCTYPE" in raw.upper() or b"<!ENTITY" in raw.upper():raise ValueError("Unsafe XML")
    root=ET.fromstring(raw);ns={"s":"http://s3.amazonaws.com/doc/2006-03-01/"}
    if root.tag!="{"+ns["s"]+"}ListBucketResult":raise ValueError("Unexpected S3 listing")
    prefixes=[x.text for x in root.findall("s:CommonPrefixes/s:Prefix",ns)]
    (out/"smithsonian-list.xml").write_bytes(raw)
    return {"metadataRows":0,"prefixes":prefixes,"images":0}

def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument("--out",type=Path,required=True);a=p.parse_args()
    a.out.mkdir(parents=True,exist_ok=False);c=Client()
    report={"purpose":"alternative-source-access-review-only","publicReleaseApproved":False,"sources":{}}
    for key,fn in (("EXT-14",aic),("EXT-13",cma),("EXT-15",loc),("EXT-17",archive),("EXT-06",smithsonian)):
        try:report["sources"][key]={"status":"retrieved-review-only",**fn(c,a.out)}
        except (OSError,ValueError,TypeError,KeyError,AttributeError,ET.ParseError) as e:
            report["sources"][key]={"status":"blocked-or-unavailable","reason":str(e)[:300]}
    report["requests"]=c.requests
    report["files"]=[{"file":f.name,"bytes":f.stat().st_size,"sha256":hashlib.sha256(f.read_bytes()).hexdigest()} for f in sorted(a.out.iterdir()) if f.is_file()]
    (a.out/"report.json").write_text(json.dumps(report,indent=2,ensure_ascii=False)+"\n",encoding="utf-8")
    print(json.dumps(report,ensure_ascii=True,indent=2))
    if not report["files"]:raise SystemExit("No actual responses retained; access trial not successful")
if __name__=="__main__":main()
