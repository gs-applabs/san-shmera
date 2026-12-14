"""One bounded Commons original-byte pilot; review evidence only, no redistribution."""
import argparse
import json
import re
from pathlib import Path
import tempfile
import time
from urllib.parse import urlencode, urlsplit, urlunsplit, unquote
from urllib.request import Request, build_opener, HTTPRedirectHandler
from compare_derivative_originals import compare, source_pin
from derivative_review_ledger import index_queue, load, sha

PLAN=Path(__file__).with_name("commons-original-pilot.json")
UA="ChronikologioSourceReview/1.0 (https://github.com/gs-applabs/san-shmera; source evidence audit)"
API="https://commons.wikimedia.org/w/api.php"
MAX_BYTES=2*1024*1024
MAX_TOTAL=4*1024*1024
MAX_PAGES=24

class NoRedirect(HTTPRedirectHandler):
    def redirect_request(self,req,fp,code,msg,headers,newurl):
        return None

def original_url(value):
    # MediaWiki can return protocol-relative URLs. Normalize only the official
    # upload origin, never downgrade TLS, follow redirects or substitute paths.
    if not isinstance(value,str) or any(ord(c)<33 or ord(c)==127 for c in value) or "\\" in value:
        raise ValueError("Invalid original URL characters or type")
    if value.startswith("//upload.wikimedia.org/"):
        value="https:"+value
    p=urlsplit(value)
    if p.scheme!="https" or p.netloc!="upload.wikimedia.org":
        raise ValueError("Original URL rejected: unexpected scheme or origin")
    # Query parameters are provider-supplied: preserve them verbatim for the
    # request. A fragment is never transmitted. Do not retain query values.
    if len(value)>8192 or len(p.query)>4096 or any(ord(c)<32 or ord(c)==127 for c in unquote(p.query)):
        raise ValueError("Original URL rejected: unsafe or oversized query")
    parts=p.path.split("/")
    if (len(parts)!=6 or parts[:3]!=["","wikipedia","commons"] or
        not re.fullmatch(r"[a-f0-9]",parts[3]) or
        not re.fullmatch(r"[a-f0-9]{2}",parts[4]) or
        not parts[4].startswith(parts[3])):
        raise ValueError("Original URL rejected: not a direct hashed Commons path")
    name=unquote(parts[5])
    if not name or name in (".","..") or "/" in name or "\\" in name or any(ord(c)<32 for c in name):
        raise ValueError("Original URL rejected: unsafe filename")
    return urlunsplit((p.scheme,p.netloc,p.path,p.query,""))

def report_url(value):
    p=urlsplit(value)
    return urlunsplit((p.scheme,p.netloc,p.path,"",""))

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
    if not isinstance(rows,list) or not 1<=len(rows)<=MAX_PAGES or len({p["pageId"] for p in rows})!=len(rows):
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
                received.append({"pageId":p["pageId"],"sha256":sha(data),"bytes":len(data),"url":report_url(p["url"]),"providerQueryPresent":bool(urlsplit(p["url"]).query)})
        except (OSError,ValueError,KeyError,TypeError) as ex:
            # Never include arbitrary server bodies, URLs or token values.
            if isinstance(ex,ValueError) and str(ex).startswith("Original URL rejected:"):
                error=type(ex).__name__+": "+str(ex)
            elif isinstance(ex,OSError) and isinstance(getattr(ex,"code",None),int):
                error="HTTPError: "+str(ex.code)
            elif isinstance(ex,ValueError) and str(ex) in ("Downloaded bytes do not match pin","Provider returned error or warning; stop","Provider original pin changed; stop","Current source declaration changed; stop"):
                error=type(ex).__name__+": "+str(ex)
            else:
                error=type(ex).__name__+": provider or input validation stopped"
        report=compare(raw,originals,images)
    report.update(pilotPages=len(rows),downloadedOriginals=received,providerStop=error)
    # Retain hashes/comparison only; no original bytes uploaded or committed.
    with out.open("x",encoding="utf-8") as f:json.dump(report,f,ensure_ascii=False,indent=2);f.write("\n")
    print(json.dumps({k:v for k,v in report.items() if k not in ("rows","downloadedOriginals")},indent=2))
    if error:raise SystemExit("Provider pilot stopped; inspect report; no retry")

if __name__=="__main__":
    p=argparse.ArgumentParser(description=__doc__);p.add_argument("queue",type=Path)
    p.add_argument("--plan",type=Path,default=PLAN);p.add_argument("--images",type=Path,default=Path("data/images"));p.add_argument("--out",type=Path,required=True)
    a=p.parse_args();run(a.queue.read_bytes(),load(a.plan.read_bytes()),a.images,a.out)
