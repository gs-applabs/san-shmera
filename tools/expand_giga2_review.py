"""Bounded independent expansion of public-source review. No automatic release or identity assignment."""
import json
from datetime import datetime, timezone
from pathlib import Path
from urllib.parse import urlencode
import time
from collections import Counter
from stage_public_sources import download, sha, MET
from review_wikidata import project as authority_project
from review_commons_rights import title_for_url, project as commons_project
from audit_content_rights import audit
from retain_giga2_evidence import local_identity, verify_retained

PINNED=Path("source-evidence/giga2-46505903627")
OUT=Path("source-staging/expanded-review")
# Explicit QID candidates; actual labels and human status must come from the API.
AUTHORITY_IDS=("Q937","Q935","Q7186","Q5593","Q5592","Q692","Q255","Q254","Q5879","Q9353","Q9317","Q7251","Q9061","Q5582","Q7207","Q307","Q5586","Q1043","Q1339","Q6722")
MAX_TITLES=100
def save(root,name,data):
    if isinstance(data,bytes):payload=data
    else:payload=(json.dumps(data,ensure_ascii=False,indent=2)+"\n").encode()
    if len(payload)>32*1024*1024:raise ValueError("Review file exceeds limit")
    (root/name).write_bytes(payload)
    return sha(payload)
def request(url,limit):
    raw=download(url,limit)
    response=json.loads(raw)
    if not isinstance(response,dict) or "error" in response:
        raise ValueError("API error; stop this source without retry")
    return raw,response
def authority(root):
    rows=[]; hashes=[]
    for offset in range(0,len(AUTHORITY_IDS),5):
        ids=AUTHORITY_IDS[offset:offset+5]
        url="https://www.wikidata.org/w/api.php?"+urlencode({"action":"wbgetentities","ids":"|".join(ids),"props":"info|labels|claims","languages":"el|en","format":"json","maxlag":"5"})
        raw,_=request(url,16*1024*1024)
        batch=authority_project(raw,ids)
        hashes.append({"url":url,"sha256":save(root,f"upstream-{offset:02}.json",raw),"count":len(batch)})
        rows.extend(batch)
        time.sleep(2)
    if len({r["id"] for r in rows})!=len(AUTHORITY_IDS):raise ValueError("Duplicate or absent authority candidates")
    return {"count":len(rows),"sha256":save(root,"candidates.json",rows),"batches":hashes,"identityAssignmentApproved":False}
def museum(root):
    previous=json.loads(Path("cultural-data/met.json").read_bytes())
    existing={r["objectID"] for r in previous}
    ids=[]; hashes=[]
    for offset in (8,16,24,32):
        url=MET+"/v1.1/search?"+urlencode({"departmentId":13,"q":"Greek","hasImages":"true","offset":offset,"limit":8})
        raw,response=request(url,1024*1024)
        page=response.get("objectIDs") or []
        if not isinstance(page,list) or len(page)>8 or any(type(i)!=int or i<=0 for i in page) or len(set(page))!=len(page):raise ValueError("Invalid Met search results")
        hashes.append({"url":url,"sha256":save(root,f"search-{offset}.json",raw)})
        ids.extend(i for i in page if i not in existing and i not in ids)
        time.sleep(1)
    rows=[];excluded=0
    keys=("objectID","isPublicDomain","title","department","culture","objectDate","medium","creditLine","objectURL","primaryImageSmall")
    for ident in ids:
        url=MET+"/v1/objects/"+str(ident)
        raw,obj=request(url,1024*1024)
        if obj.get("objectID")!=ident:raise ValueError("Met ID mismatch")
        if obj.get("isPublicDomain") is not True:excluded+=1
        else:
            if not isinstance(obj.get("title"),str) or not obj["title"].strip():raise ValueError("Missing object title")
            rows.append({k:obj.get(k) for k in keys})
            hashes.append({"url":url,"sha256":sha(raw)})
        time.sleep(1)
    if not rows:raise ValueError("No new eligible museum objects")
    return {"count":len(rows),"excluded":excluded,"sha256":save(root,"met.json",rows),"requests":hashes}
def rights_queue(report,previous):
    known={row["title"].replace("_"," ") for row in previous}
    grouped={}
    for item in report["sourceReviewQueue"]:
        title=title_for_url(item["sourceUrl"])
        if title and title not in known:grouped.setdefault(title,[]).append(item)
    return dict(list(grouped.items())[:MAX_TITLES]),len(grouped)
def commons(root):
    previous=json.loads((PINNED/"commons-rights-index.json").read_bytes())
    report=audit(Path("data"))
    requested,remaining=rights_queue(report,previous)
    titles=list(requested);rows=[];hashes=[]
    for offset in range(0,len(titles),20):
        batch={key:requested[key] for key in titles[offset:offset+20]}
        url="https://commons.wikimedia.org/w/api.php?"+urlencode({"action":"query","prop":"imageinfo","iiprop":"sha1|size|url|extmetadata","iilimit":"1","titles":"|".join(batch),"format":"json","maxlag":"5"})
        raw,_=request(url,8*1024*1024)
        result=commons_project(raw,batch)
        hashes.append({"url":url,"sha256":save(root,f"upstream-{offset:03}.json",raw)})
        for row in result:
            # Evidence metadata stays untrusted. Do not retain free-text description
            # or render HTML; no original images or derivative approvals.
            row.get("metadata",{}).pop("ImageDescription",None)
            if row["status"]=="evidence-only":
                names=sorted({n for ref in row["sourceRefs"] for n in ref["files"]})
                row["localByteChecks"]=[local_identity(Path("data/images"),n,row["originalSha1"],row["originalBytes"]) for n in names]
            rows.append(row)
        time.sleep(2)
    return {"count":len(rows),"remainingEligibleBeforeBatch":remaining,"resolvedCount":sum(r["status"]=="evidence-only" for r in rows),
            "localByteChecks":dict(Counter(c["status"] for r in rows for c in r.get("localByteChecks",[]))),
            "sha256":save(root,"commons-evidence.json",rows),"batches":hashes,
            "sourceQueueCount":report["sourceReviewQueueCount"],"saintsRightsPending":report["saintsSynaxarionRowsRequiringDatasetRightsReview"]}
def main():
    verify_retained(PINNED)
    OUT.mkdir(parents=True,exist_ok=False)
    report={"checkedAt":datetime.now(timezone.utc).isoformat(),"purpose":"review-only","publicReleaseApproved":False,"sources":{}}
    for key,run in (("authority",authority),("museum",museum),("commons",commons)):
        root=OUT/key;root.mkdir()
        try:report["sources"][key]={"status":"staged-unreviewed",**run(root)}
        except (OSError,ValueError,TypeError,KeyError,AttributeError) as ex:report["sources"][key]={"status":"blocked","reason":str(ex)[:500]}
        save(OUT,"report.json",report)
    print(json.dumps(report,indent=2,ensure_ascii=True))
    if any(v["status"]!="staged-unreviewed" for v in report["sources"].values()):raise SystemExit(1)
if __name__=="__main__":main()
