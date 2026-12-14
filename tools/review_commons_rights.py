"""Bounded file-level rights evidence review; never approves local derivatives."""
import json
from pathlib import Path
from urllib.parse import urlsplit, unquote, urlencode
from datetime import datetime, timezone
from audit_content_rights import audit
from stage_public_sources import download, sha

MAX_TITLES=20
FIELDS=("Artist","Credit","LicenseShortName","LicenseUrl","AttributionRequired","Copyrighted","Restrictions","ImageDescription","UsageTerms")
def title_for_url(url):
    try:
        p=urlsplit(url)
        if p.scheme!="https" or p.netloc!="commons.wikimedia.org" or p.query or p.fragment or not p.path.startswith("/wiki/File:"):
            return None
        title=unquote(p.path[6:]).replace("_"," ")
        if len(title)>250 or any(ord(c)<32 or c in "|#" for c in title):return None
        return title
    except (ValueError,TypeError):return None

def queue_from_report(report):
    grouped={}
    for item in report["sourceReviewQueue"]:
        if item["priority"]!="high":continue
        title=title_for_url(item["sourceUrl"])
        if title:grouped.setdefault(title,[]).append(item)
    return dict(list(sorted(grouped.items()))[:MAX_TITLES])

def project(raw,requested):
    root=json.loads(raw)
    query=root["query"]
    normalized={r["from"]:r["to"] for r in query.get("normalized",[])}
    pages=query["pages"]
    if not isinstance(pages,dict) or len(pages)>len(requested):raise ValueError("Unexpected Commons response")
    by_title={p["title"]:p for p in pages.values()}
    output=[]
    for title,refs in requested.items():
        page=by_title.get(normalized.get(title,title),{})
        item={"requestedTitle":title,"sourceRefs":refs,"localAssetMatchVerified":False,"publicReleaseApproved":False}
        info=page.get("imageinfo",[])
        if page.get("ns")!=6 or type(page.get("pageid"))!=int or len(info)!=1:
            item.update(status="unresolved")
        else:
            image=info[0];meta=image.get("extmetadata",{})
            # Retain exact metadata as untrusted evidence; HTML is never rendered or executed.
            item.update(status="evidence-only",pageId=page["pageid"],canonicalTitle=page["title"],originalSha1=image.get("sha1"),
                        originalBytes=image.get("size"),descriptionUrl=image.get("descriptionurl"),
                        metadata={k:meta[k] for k in FIELDS if k in meta})
        output.append(item)
    return output

def main():
    out=Path("source-staging/rights-review");out.mkdir(parents=True,exist_ok=False)
    report=audit(Path("data"))
    (out/"local-inventory.json").write_text(json.dumps(report,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
    requested=queue_from_report(report)
    result={"checkedAt":datetime.now(timezone.utc).isoformat(),"status":"no-eligible-priority-file-pages","publicReleaseApproved":False,
            "highPrioritySourceGroups":report["sourceReviewHighPriorityCount"],"reviewedTitleCount":0}
    if requested:
        url="https://commons.wikimedia.org/w/api.php?"+urlencode({"action":"query","prop":"imageinfo","iiprop":"sha1|size|url|extmetadata","iilimit":"1","titles":"|".join(requested),"format":"json"})
        try:
            raw=download(url,8*1024*1024)
            rows=project(raw,requested)
            (out/"commons-upstream.json").write_bytes(raw)
            (out/"commons-evidence.json").write_text(json.dumps(rows,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
            result.update(status="evidence-only",reviewedTitleCount=len(rows),resolvedCount=sum(x["status"]=="evidence-only" for x in rows),upstreamSha256=sha(raw))
        except (OSError,ValueError,TypeError,KeyError,AttributeError) as ex:
            result.update(status="blocked",reason=str(ex)[:500])
    (out/"report.json").write_text(json.dumps(result,indent=2)+"\n",encoding="utf-8")
    print(json.dumps(result,indent=2))
    if result["status"]=="blocked":raise SystemExit(1)

if __name__=="__main__":main()
