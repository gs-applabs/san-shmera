"""Complete a bounded pass over remaining Commons file-page groups.
Evidence only; no image downloads, derivative approvals, or source changes."""
from collections import Counter
from datetime import datetime, timezone
import json
from pathlib import Path
import time
from urllib.parse import urlencode

from audit_content_rights import audit
from expand_giga2_review import request, save
from retain_giga2_evidence import local_identity, verify_retained
from retain_giga2_expanded import verify_expanded
from review_commons_rights import title_for_url, project

FIRST=Path("source-evidence/giga2-46505903627")
SECOND=Path("source-evidence/giga2-46571820545")
OUT=Path("source-staging/remaining-rights")
MAX_TITLES=450
BATCH=20
FIELDS={"Artist","Credit","LicenseShortName","LicenseUrl","AttributionRequired","Copyrighted","Restrictions"}

def normalized(title):
    title=title.replace("_"," ").strip()
    if title.startswith("File:") and len(title)>5:return "File:"+title[5:6].upper()+title[6:]
    return title

def select(report,previous):
    known={normalized(r.get("canonicalTitle",r.get("title",""))) for r in previous}
    grouped={};other=[]
    for item in report["sourceReviewQueue"]:
        title=title_for_url(item["sourceUrl"])
        if not title:
            other.append({"sourceUrl":item["sourceUrl"],"files":item["files"],"status":"manual-source-review-required"})
            continue
        title=normalized(title)
        if title not in known:grouped.setdefault(title,[]).append(item)
    return dict(list(grouped.items())[:MAX_TITLES]),len(grouped),other

def main():
    verify_retained(FIRST);verify_expanded(SECOND)
    previous=json.loads((FIRST/"commons-rights-index.json").read_bytes())+json.loads((SECOND/"commons-rights-index.json").read_bytes())
    if len(previous)!=118 or len({r["pageId"] for r in previous})!=118:raise ValueError("Invalid previous review")
    third=Path("source-evidence/giga2-46574317994")
    # Resume only after the actual partial batch is permanently retained.
    from retain_partial_rights import verify_partial
    verify_partial(third)
    raw=(third/"commons-evidence.json").read_bytes()
    from retain_giga2_evidence import digest
    if digest(raw)!="51b650e62d8d6897fc95f94ca4ca02345381de753c4c2d1248eaeac25c2a5f3d":
        raise ValueError("Partial snapshot mismatch")
    partial=json.loads(raw)
    if len(partial)!=200 or any(r.get("status")!="evidence-only" or r.get("publicReleaseApproved") is not False for r in partial):
        raise ValueError("Invalid partial snapshot")
    previous+=partial
    if len({r["pageId"] for r in previous})!=318:raise ValueError("Duplicate partial pages")
    report=audit(Path("data"))
    selected,total,other=select(report,previous)
    if total!=228 or sorted(selected)!=json.loads((third/"remaining-titles.json").read_bytes()):raise ValueError("Remaining queue changed; review before resuming")
    from retain_fourth_rights import verify_fourth, DEST
    previous+=verify_fourth()
    if len({r["pageId"] for r in previous})!=418:raise ValueError("Duplicate fourth batch pages")
    selected,total,other=select(report,previous)
    if total!=128 or other or sorted(selected)!=json.loads((DEST/"remaining-titles.json").read_bytes()):raise ValueError("Final queue changed")
    # Final bounded set, no automatic retry after upstream errors.
    OUT.mkdir(parents=True,exist_ok=False)
    save(OUT,"manual-source-queue.json",other)
    titles=list(selected);rows=[];batches=[];seen={r["pageId"] for r in previous}
    status="staged-unreviewed";reason=None
    for offset in range(0,len(titles),BATCH):
        batch={key:selected[key] for key in titles[offset:offset+BATCH]}
        url="https://commons.wikimedia.org/w/api.php?"+urlencode({"action":"query","prop":"imageinfo","iiprop":"sha1|size|url|extmetadata","iilimit":"1","titles":"|".join(batch),"format":"json","maxlag":"5"})
        try:
            raw,_=request(url,8*1024*1024)
            result=project(raw,batch)
            if len(result)!=len(batch):raise ValueError("Incomplete source batch")
            safe=[]
            for row in result:
                row["metadata"]={k:v for k,v in row.get("metadata",{}).items() if k in FIELDS}
                row["publicReleaseApproved"]=False
                row["localAssetMatchVerified"]=False
                if row["status"]=="evidence-only":
                    pid=row["pageId"]
                    row["previouslyReviewedPage"]=pid in seen
                    seen.add(pid)
                    names=sorted({n for ref in row["sourceRefs"] for n in ref["files"]})
                    row["localByteChecks"]=[local_identity(Path("data/images"),n,row["originalSha1"],row["originalBytes"]) for n in names]
                safe.append(row)
            batches.append({"url":url,"sha256":save(OUT,f"upstream-{offset:03}.json",raw),"requested":len(batch)})
            rows.extend(safe)
        except (OSError,ValueError,TypeError,KeyError,AttributeError) as ex:
            status="blocked-partial";reason=str(ex)[:500];break
        time.sleep(8)
    summary={"checkedAt":datetime.now(timezone.utc).isoformat(),"status":status,"reason":reason,
             "publicReleaseApproved":False,"sourceQueueCount":report["sourceReviewQueueCount"],
             "previouslyRetainedPages":len(previous),"remainingEligibleTitles":total,
             "requestedTitles":len(selected),"examinedTitles":len(rows),
             "resolvedTitles":sum(r["status"]=="evidence-only" for r in rows),
             "additionalDistinctPages":len(seen)-len(previous),
             "unresolvedTitles":sum(r["status"]!="evidence-only" for r in rows),
             "manualSourceGroups":len(other),"eligibleTitlesNotExamined":total-len(rows),
             "localByteChecks":dict(Counter(c["status"] for r in rows for c in r.get("localByteChecks",[]))),
             "commonsEvidenceSha256":save(OUT,"commons-evidence.json",rows),"batches":batches,
             "saintsRightsPending":report["saintsSynaxarionRowsRequiringDatasetRightsReview"]}
    save(OUT,"report.json",summary)
    print(json.dumps(summary,indent=2,ensure_ascii=True))
    if status!="staged-unreviewed":raise SystemExit(1)
if __name__=="__main__":main()
