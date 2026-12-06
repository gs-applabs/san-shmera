"""Verify the third exact pilot and derive a bounded fourth plan without duplicate pages."""
import argparse
from collections import Counter
import io
import json
from pathlib import Path
import zipfile
from combine_commons_pilots import combine, merge_rows, HEX
from commons_original_pilot import original_url, report_url
from derivative_review_ledger import index_queue, load, sha
from next_commons_pilot import validate, select
from retain_original_pilot import PLAN, QUEUE_SHA
from combine_commons_pilots import SECOND_PLAN

THIRD_SHA="183d47c622273dc9b14459002910589755a4a51070f7600115b45465818f2c91"
THIRD_PLAN=Path("tools/commons-original-pilot.json")
THIRD_ARCHIVE=Path("source-evidence/commons-pilot-46912819783/pilot-reports.zip")

def verify_third(raw, prior, third, pins):
    validate(raw,prior,pins)
    tasks=index_queue(raw)
    pages={p["pageId"]:p for p in pins}
    if (third["purpose"]!="offline-image-comparison-evidence-only" or third["queueSha256"]!=QUEUE_SHA or third["publicReleaseApproved"] is not False or third["totalTasks"]!=591 or third["pilotPages"]!=24 or third["originalsSupplied"]!=24 or third["providerStop"] is not None):
        raise ValueError("Third report identity mismatch")
    received=third["downloadedOriginals"]
    if len(received)!=24 or {x["pageId"] for x in received}!=set(pages):
        raise ValueError("Third original coverage mismatch")
    hashes={}
    for x in received:
        if x["bytes"]!=pages[x["pageId"]]["bytes"] or not HEX.fullmatch(x["sha256"]) or original_url(x["url"])!=report_url(x["url"]):
            raise ValueError("Third original pin mismatch")
        hashes[x["pageId"]]=x["sha256"]
    observed=merge_rows(tasks,[third])
    expected={k for k,t in tasks.items() if t["sourcePageId"] in pages}
    if set(observed)!=expected or len(expected)!=28 or third["statusCounts"]!={"different-decoded-pixels":28,"original-not-supplied":563}:
        raise ValueError("Third task coverage mismatch")
    if any(row["originalSha256"]!=hashes[row["sourcePageId"]] for row in observed.values()):
        raise ValueError("Third original digest mismatch")
    previous={row["taskId"]:row for row in prior["rows"]}
    if set(previous)&set(observed) or {r["sourcePageId"] for r in previous.values()}&set(pages):
        raise ValueError("Overlapping pilot coverage")
    all_rows=previous|observed
    if len(all_rows)!=60 or sum(r["localReferences"] for r in all_rows.values())!=78:
        raise ValueError("Unexpected cumulative coverage")
    return all_rows

def read_third(archive,raw,prior,pins):
    if len(archive)>1024*1024 or sha(archive)!=THIRD_SHA:
        raise ValueError("Third archive digest mismatch")
    with zipfile.ZipFile(io.BytesIO(archive)) as z:
        if len(z.namelist())!=2 or set(z.namelist())!={"report.json","prior-combined.json"} or any(x.file_size>2*1024*1024 for x in z.infolist()):
            raise ValueError("Unexpected third archive members")
        if load(z.read("prior-combined.json"))!=prior:
            raise ValueError("Prior combined report mismatch")
        third=load(z.read("report.json"))
    return verify_third(raw,prior,third,pins)

def bounded(path):
    with path.open("rb") as f:return f.read(1024*1024+1)

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("queue",type=Path);p.add_argument("prior_archive",type=Path);p.add_argument("third_archive",type=Path)
    p.add_argument("--out",type=Path,required=True);p.add_argument("--next-plan",type=Path)
    a=p.parse_args()
    raw=a.queue.read_bytes()
    prior=combine(bounded(a.prior_archive),raw,load(PLAN.read_bytes()),load(SECOND_PLAN.read_bytes()))
    rows=read_third(bounded(a.third_archive),raw,prior,load(THIRD_PLAN.read_bytes()))
    pages={r["sourcePageId"] for r in rows.values()}
    selected,eligible=select(raw,pages)
    selected_pages={p["pageId"] for p in selected}
    tasks=[t for t in index_queue(raw).values() if t["sourcePageId"] in selected_pages]
    if (len(pages),eligible,len(selected),sum(p["bytes"] for p in selected),len(tasks),sum(len(t["files"]) for t in tasks))!=(56,359,24,1058389,26,32):
        raise ValueError("Unexpected fourth selection")
    result={"purpose":"comparison-evidence-only","queueSha256":QUEUE_SHA,"thirdArtifactId":15623407685,"thirdArtifactSha256":THIRD_SHA,"priorArtifactSha256":prior["artifactSha256"],"totalTasks":591,"sourcePagesCompared":56,"comparedTasks":60,"uncomparedTasks":531,"localReferencesCompared":78,"statusCounts":dict(Counter(r["status"] for r in rows.values())),"publicReleaseApproved":False,"rows":[rows[k] for k in sorted(rows)]}
    with a.out.open("x",encoding="utf-8") as f:json.dump(result,f,ensure_ascii=False,indent=2);f.write("\n")
    if a.next_plan:
        with a.next_plan.open("x",encoding="utf-8") as f:json.dump(selected,f,ensure_ascii=False,indent=2);f.write("\n")
    print(json.dumps({k:v for k,v in result.items() if k!="rows"},indent=2))
    print("Fourth batch: 24 pages, 26 tasks, 32 references, 1058389 bytes")

if __name__=="__main__":main()
