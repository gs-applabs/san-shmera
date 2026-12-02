"""One bounded Commons original-byte pilot; review evidence only, no redistribution."""
import argparse
import json
from pathlib import Path
import tempfile
import time
from urllib.parse import urlencode, urlsplit
from urllib.request import Request, build_opener, HTTPRedirectHandler
from compare_derivative_originals import compare, source_pin
from derivative_review_ledger import index_queue, load, sha

PLAN=Path(__file__).with_name("commons-original-pilot.json")
UA="ChronikologioSourceReview/1.0 (https://github.com/gs-applabs/san-shmera; source evidence audit)"
API="https://commons.wikimedia.org/w/api.php"
MAX_BYTES=2*1024*1024
MAX_TOTAL=4*1024*1024

class NoRedirect(HTTPRedirectHandler):
    def redirect_request(self,req,fp,code,msg,headers,newurl):
        return None

def original_url(value):
    p=urlsplit(value)
    if (p.scheme!="https" or p.netloc!="upload.wikimedia.org" or
        not p.path.startswith("/wikipedia/commons/") or "/thumb/" in p.path or
        p.query or p.fragment or any(x in (".","..") for x in p.path.split("/"))):
        raise ValueError("Not a direct Commons original URL")
    return value

def get(url,limit):
    with build_opener(NoRedirect()).open(Request(url,headers={"User-Agent":UA,"Accept-Encoding":"identity"}),timeout=30) as r:
        if r.status!=200:raise ValueError("Unexpected provider status")
        size=r.headers.get("Content-Length")
        if size is not None and int(size)>limit:raise ValueError("Response exceeds limit")
        data=r.read(limit+1)
        if not data or len(data)>limit:raise ValueError("Invalid response size")
        return data

def plan(raw, rows):
    tasks=index_queue(raw); pages={}
    for task in tasks.values():
        key=task["sourcePageId"]
        pages.setdefault(key,[]).append(task)
    if not isinstance(rows,list) or not 1<=len(rows)<=8 or len({p["pageId"] for p in rows})!=len(rows):
        raise ValueError("Invalid pilot count")
    for p in rows:
        if type(p["bytes"]) is not int or not 0<p["bytes"]<=MAX_BYTES or p["pageId"] not in pages:
            raise ValueError("Invalid pilot pin")
        for t in pages[p["pageId"]]:
            if (t["sourceTitle"],t["originalSha1"],t["originalBytes"])!=(p["title"],p["sha1"],p["bytes"]) or t["declaredLicense"]!="Public domain" or "source-restrictions" in t["reasons"]:
                raise ValueError("Pilot does not match exact non-restricted source queue")
    if sum(p["bytes"] for p in rows)>MAX_TOTAL:raise ValueError("Pilot exceeds total budget")
    return rows

def project(response, rows):
    if "error" in response or "warnings" in response:
        raise ValueError("Provider returned error or warning; stop")
    actual=response["query"]["pages"]
    if len(actual)!=len(rows):raise ValueError("Unexpected provider page count")
    pages={p["pageid"]:p for p in actual}
    if set(pages)!={r["pageId"] for r in rows}:raise ValueError("Provider page identity mismatch")
    result=[]
    for r in rows:
        p=pages[r["pageId"]]
        info=p["imageinfo"]
        if p["title"]!=r["title"] or len(info)!=1:raise ValueError("Provider original changed")
        i=info[0]
        if i["sha1"]!=r["sha1"] or i["size"]!=r["bytes"] or i["mime"]!="image/jpeg":
            raise ValueError("Provider original pin changed; stop")
        meta=i["extmetadata"]
        if meta["LicenseShortName"]["value"]!="Public domain" or meta.get("Restrictions",{}).get("value","").strip():
            raise ValueError("Current source declaration changed; stop")
        result.append(r|{"url":original_url(i["url"])})
    return result

def run(raw, rows, images, out):
    rows=plan(raw,rows)
    query=API+"?"+urlencode({"action":"query","format":"json","formatversion":2,
        "maxlag":5,"pageids":"|".join(str(r["pageId"]) for r in rows),"prop":"imageinfo",
        "iiprop":"url|sha1|size|mime|extmetadata","iiextmetadatafilter":"LicenseShortName|Restrictions"})
    received=[];error=None
    with tempfile.TemporaryDirectory() as tmp:
        originals=Path(tmp)
        try:
            response=load(get(query,MAX_BYTES))
            for p in project(response,rows):
                time.sleep(2)
                data=get(p["url"],p["bytes"])
                if not source_pin(data,p["sha1"],p["bytes"]):raise ValueError("Downloaded bytes do not match pin")
                (originals/(str(p["pageId"])+".jpg")).write_bytes(data)
                received.append({"pageId":p["pageId"],"sha256":sha(data),"bytes":len(data),"url":p["url"]})
        except (OSError,ValueError,KeyError,TypeError) as ex:
            error=type(ex).__name__+": "+str(ex)[:500]
        report=compare(raw,originals,images)
    report.update(pilotPages=len(rows),downloadedOriginals=received,providerStop=error)
    # Retain hashes/comparison only; no original bytes uploaded or committed.
    with out.open("x",encoding="utf-8") as f:json.dump(report,f,ensure_ascii=False,indent=2);f.write("\n")
    print(json.dumps({k:v for k,v in report.items() if k not in ("rows","downloadedOriginals")},indent=2))
    if error:raise SystemExit("Provider pilot stopped; inspect report; no retry")

if __name__=="__main__":
    p=argparse.ArgumentParser(description=__doc__);p.add_argument("queue",type=Path)
    p.add_argument("--images",type=Path,default=Path("data/images"));p.add_argument("--out",type=Path,required=True)
    a=p.parse_args();run(a.queue.read_bytes(),load(PLAN.read_bytes()),a.images,a.out)
