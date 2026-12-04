"""Validate exact fourth report; plan and execute at most two new bounded batches."""
import argparse
from collections import Counter
import io
import json
from pathlib import Path
import zipfile
from combine_commons_pilots import merge_rows, HEX
from commons_original_pilot import original_url, report_url, MAX_TOTAL, run
from derivative_review_ledger import index_queue, load, sha
from next_commons_pilot import select
from retain_original_pilot import QUEUE_SHA
from cumulative_commons_pilots import bounded

FOURTH_SHA="68227502319c4099756d7fe79e44de866652181e3127f0f65cb1f4aef148593a"

def verify_fourth(archive,raw,prior,pins):
    if sha(raw)!=QUEUE_SHA or len(archive)>1024*1024 or sha(archive)!=FOURTH_SHA:
        raise ValueError("Fourth archive or queue digest mismatch")
    with zipfile.ZipFile(io.BytesIO(archive)) as z:
        if len(z.namelist())!=3 or set(z.namelist())!={"report.json","prior-combined.json","fourth-plan.json"} or any(x.file_size>2*1024*1024 for x in z.infolist()):
            raise ValueError("Unexpected fourth archive members")
        if load(z.read("prior-combined.json"))!=prior or load(z.read("fourth-plan.json"))!=pins:
            raise ValueError("Prior evidence or fourth plan mismatch")
        report=load(z.read("report.json"))
    tasks=index_queue(raw)
    pages={p["pageId"]:p for p in pins}
    if (len(pages)!=24 or report["purpose"]!="offline-image-comparison-evidence-only" or report["queueSha256"]!=QUEUE_SHA or report["publicReleaseApproved"] is not False or report["totalTasks"]!=591 or report["pilotPages"]!=24 or report["originalsSupplied"]!=24 or report["providerStop"] is not None):
        raise ValueError("Fourth report identity mismatch")
    received=report["downloadedOriginals"]
    if len(received)!=24 or {x["pageId"] for x in received}!=set(pages):
        raise ValueError("Fourth original coverage mismatch")
    hashes={}
    for x in received:
        if x["bytes"]!=pages[x["pageId"]]["bytes"] or not HEX.fullmatch(x["sha256"]) or original_url(x["url"])!=report_url(x["url"]):
            raise ValueError("Fourth original pin mismatch")
        hashes[x["pageId"]]=x["sha256"]
    observed=merge_rows(tasks,[report])
    expected={k for k,t in tasks.items() if t["sourcePageId"] in pages}
    if set(observed)!=expected or len(expected)!=26 or report["statusCounts"]!={"different-decoded-pixels":26,"original-not-supplied":565}:
        raise ValueError("Fourth task coverage mismatch")
    if any(row["originalSha256"]!=hashes[row["sourcePageId"]] for row in observed.values()):
        raise ValueError("Fourth original digest mismatch")
    previous={row["taskId"]:row for row in prior["rows"]}
    if len(previous)!=60 or set(previous)&set(observed) or {r["sourcePageId"] for r in previous.values()}&set(pages):
        raise ValueError("Overlapping or incomplete prior coverage")
    all_rows=previous|observed
    if len(all_rows)!=86 or len({r["sourcePageId"] for r in all_rows.values()})!=80 or sum(r["localReferences"] for r in all_rows.values())!=110:
        raise ValueError("Unexpected cumulative coverage")
    return {"purpose":"comparison-evidence-only","queueSha256":QUEUE_SHA,"fourthArtifactId":15638137674,"fourthArtifactSha256":FOURTH_SHA,"totalTasks":591,"sourcePagesCompared":80,"comparedTasks":86,"uncomparedTasks":505,"localReferencesCompared":110,"statusCounts":dict(Counter(r["status"] for r in all_rows.values())),"publicReleaseApproved":False,"rows":[all_rows[k] for k in sorted(all_rows)]}

def batches(raw,completed):
    completed=set(completed);remaining=MAX_TOTAL;result=[]
    for _ in range(2):
        selected,_=select(raw,completed,budget=remaining)
        if not selected:break
        remaining-=sum(p["bytes"] for p in selected)
        completed.update(p["pageId"] for p in selected)
        result.append(selected)
    return result

def write(path,value):
    with path.open("x",encoding="utf-8") as f:json.dump(value,f,ensure_ascii=False,indent=2);f.write("\n")

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("queue",type=Path);p.add_argument("prior",type=Path);p.add_argument("fourth_plan",type=Path);p.add_argument("fourth_archive",type=Path);p.add_argument("--out",type=Path,required=True);p.add_argument("--retrieve",action="store_true")
    a=p.parse_args();raw=a.queue.read_bytes()
    result=verify_fourth(bounded(a.fourth_archive),raw,load(a.prior.read_bytes()),load(a.fourth_plan.read_bytes()))
    a.out.mkdir(parents=True,exist_ok=True)
    write(a.out/"cumulative.json",result)
    selected=batches(raw,{r["sourcePageId"] for r in result["rows"]})
    write(a.out/"next-plans.json",selected)
    tasks=index_queue(raw)
    chosen={p["pageId"] for batch in selected for p in batch}
    print(json.dumps({"comparedTasks":86,"uncomparedTasks":505,"nextBatches":len(selected),"nextPages":len(chosen),"nextBytes":sum(p["bytes"] for b in selected for p in b),"nextTasks":sum(t["sourcePageId"] in chosen for t in tasks.values())},indent=2))
    if a.retrieve:
        for i,batch in enumerate(selected,5):
            run(raw,batch,Path("data/images"),a.out/f"batch-{i:02}-report.json")

if __name__=="__main__":main()
