"""Deterministic bounded next-batch selection from the exact derivative queue."""
import argparse
from collections import defaultdict
import json
from pathlib import Path
from commons_original_pilot import plan, MAX_PAGES, MAX_BYTES, MAX_TOTAL
from derivative_review_ledger import index_queue, load, sha
from retain_original_pilot import QUEUE_SHA

def select(raw, completed, budget=MAX_TOTAL):
    if type(budget) is not int or not 0<=budget<=MAX_TOTAL:
        raise ValueError("Invalid selection budget")
    groups=defaultdict(list)
    for task in index_queue(raw).values():
        groups[task["sourcePageId"]].append(task)
    candidates=[]
    for page, tasks in groups.items():
        t=tasks[0]
        if page in completed or not t["sourceTitle"].lower().endswith((".jpg",".jpeg")):
            continue
        if type(t["originalBytes"]) is not int or not 0<t["originalBytes"]<=MAX_BYTES:
            continue
        pin={"pageId":page,"title":t["sourceTitle"],"sha1":t["originalSha1"],"bytes":t["originalBytes"]}
        if any((x["sourceTitle"],x["originalSha1"],x["originalBytes"],x["declaredLicense"])!=(pin["title"],pin["sha1"],pin["bytes"],"Public domain") or "source-restrictions" in x["reasons"] for x in tasks):
            continue
        candidates.append(pin)
    selected=[]; total=0
    for p in sorted(candidates,key=lambda p:(p["bytes"],p["pageId"])):
        if len(selected)==MAX_PAGES:break
        if total+p["bytes"]<=budget:
            selected.append(p);total+=p["bytes"]
    if selected:plan(raw,selected)
    return selected,len(candidates)

def validate(raw, previous, current):
    if sha(raw)!=QUEUE_SHA or previous["queueSha256"]!=QUEUE_SHA or previous["publicReleaseApproved"] is not False:
        raise ValueError("Unexpected queue or prior report")
    if previous["purpose"]!="comparison-evidence-only" or previous["comparedTasks"]!=32 or previous["sourcePagesCompared"]!=32:
        raise ValueError("Unexpected prior coverage")
    rows=previous["rows"]
    completed={r["sourcePageId"] for r in rows}
    if len(rows)!=32 or len(completed)!=32 or any(r["publicReleaseApproved"] is not False for r in rows):
        raise ValueError("Invalid completed pages")
    expected,eligible=select(raw,completed)
    if current!=expected or len(current)!=24:
        raise ValueError("Next plan differs from deterministic disjoint selection")
    chosen={p["pageId"] for p in current}
    tasks=[t for t in index_queue(raw).values() if t["sourcePageId"] in chosen]
    return {"eligiblePages":eligible,"pages":len(current),"bytes":sum(p["bytes"] for p in current),"tasks":len(tasks),"localReferences":sum(len(t["files"]) for t in tasks),"publicReleaseApproved":False}

if __name__=="__main__":
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("queue",type=Path);p.add_argument("previous",type=Path);p.add_argument("plan",type=Path);a=p.parse_args()
    print(json.dumps(validate(a.queue.read_bytes(),load(a.previous.read_bytes()),load(a.plan.read_bytes())),indent=2))
