"""Rebuild certified comparison history offline, then optionally run one bounded acquisition.

A new successful cycle requires only a pinned registry entry, not another verifier.
No identity, licence or redistribution decisions are generated.
"""
import argparse
from collections import Counter
import io
import json
from pathlib import Path
import zipfile
from combine_commons_pilots import combine, SECOND_PLAN, HEX
from retain_original_pilot import PLAN, QUEUE_SHA
from cumulative_commons_pilots import read_third, THIRD_PLAN, bounded
from multi_commons_pilot import verify_fourth, batches, write
from extend_commons_pilots import verify_archive, verify_batch
from next_commons_pilot import select
from commons_original_pilot import run
from derivative_review_ledger import index_queue, load, sha

ROOT=Path("source-evidence")
REGISTRY=Path("tools/commons-cycle-registry.json")

def retained(run_id):
    return ROOT/f"commons-pilot-{run_id}"/"pilot-reports.zip"

def summary(raw,rows):
    return {"purpose":"comparison-evidence-only","queueSha256":sha(raw),"totalTasks":len(index_queue(raw)),"comparedTasks":len(rows),"uncomparedTasks":len(index_queue(raw))-len(rows),"sourcePagesCompared":len({r["sourcePageId"] for r in rows.values()}),"localReferencesCompared":sum(r["localReferences"] for r in rows.values()),"statusCounts":dict(Counter(r["status"] for r in rows.values())),"publicReleaseApproved":False,"rows":[rows[k] for k in sorted(rows)]}

def baseline(raw):
    if sha(raw)!=QUEUE_SHA:raise ValueError("Exact queue mismatch")
    first=combine(bounded(retained(46910414107)),raw,load(PLAN.read_bytes()),load(SECOND_PLAN.read_bytes()))
    rows=read_third(bounded(retained(46912819783)),raw,first,load(THIRD_PLAN.read_bytes()))
    third={"purpose":"comparison-evidence-only","queueSha256":QUEUE_SHA,"thirdArtifactId":15623407685,"thirdArtifactSha256":"183d47c622273dc9b14459002910589755a4a51070f7600115b45465818f2c91","priorArtifactSha256":first["artifactSha256"],"totalTasks":591,"sourcePagesCompared":56,"comparedTasks":60,"uncomparedTasks":531,"localReferencesCompared":78,"statusCounts":dict(Counter(r["status"] for r in rows.values())),"publicReleaseApproved":False,"rows":[rows[k] for k in sorted(rows)]}
    fourth_plan,_=select(raw,{r["sourcePageId"] for r in rows.values()})
    fourth=verify_fourth(bounded(retained(46942091594)),raw,third,fourth_plan)
    plans=batches(raw,{r["sourcePageId"] for r in fourth["rows"]})
    sixth=verify_archive(raw,bounded(retained(46947241337)),fourth,third,fourth_plan,plans)
    return third,fourth,fourth_plan,plans,sixth

def merge_cycle(raw,prior,plans,reports):
    rows={r["taskId"]:r for r in prior["rows"]}
    pages={r["sourcePageId"] for r in rows.values()}
    if not plans or plans!=batches(raw,pages) or len(reports)!=len(plans):
        raise ValueError("Unexpected cycle plan")
    for pins,report in zip(plans,reports,strict=True):
        new_pages={p["pageId"] for p in pins}
        if pages&new_pages:raise ValueError("Overlapping source pages")
        new=verify_batch(raw,report,pins)
        if rows.keys()&new.keys():raise ValueError("Overlapping tasks")
        rows.update(new);pages.update(new_pages)
    return summary(raw,rows)

def registry(raw):
    entries=load(raw)
    if not isinstance(entries,list) or not 1<=len(entries)<=64:raise ValueError("Registry size")
    seen=set()
    for i,e in enumerate(entries):
        if set(e)!={"runId","artifactId","sha256","layout"} or any(type(e[k]) is not int or e[k]<=0 for k in ("runId","artifactId")) or not HEX.fullmatch(e["sha256"]) or e["layout"]!=("legacy-78" if i==0 else "cycle-v1"):
            raise ValueError("Invalid registry entry")
        if e["runId"] in seen:raise ValueError("Duplicate run")
        seen.add(e["runId"])
    if entries[0]!={"runId":46951945079,"artifactId":15642239845,"sha256":"cb0875e7b9687cb30247e1557ee5b59c0094b1c2c99e85231e9642e92c8738c5","layout":"legacy-78"}:
        raise ValueError("Initial cycle pin changed")
    return entries

def read_cycle(raw,archive,entry,prior,legacy=None):
    if len(archive)>1024*1024 or sha(archive)!=entry["sha256"]:raise ValueError("Cycle archive digest mismatch")
    plans=batches(raw,{r["sourcePageId"] for r in prior["rows"]})
    with zipfile.ZipFile(io.BytesIO(archive)) as z:
        if entry["layout"]=="legacy-78":
            third,fourth,fourth_plan,old_plans=legacy
            expected={"prior-combined.json","fourth-plan.json","multi/cumulative.json","multi/next-plans.json","extended/cumulative.json","extended/next-plans.json","extended/batch-07-report.json","extended/batch-08-report.json"}
            checks={"prior-combined.json":third,"fourth-plan.json":fourth_plan,"multi/cumulative.json":fourth,"multi/next-plans.json":old_plans,"extended/cumulative.json":prior,"extended/next-plans.json":plans}
            reports=["extended/batch-07-report.json","extended/batch-08-report.json"]
        else:
            reports=[f"batch-{i:02}-report.json" for i in range(1,len(plans)+1)]
            expected={"checkpoint.json","plans.json",*reports}
            checks={"checkpoint.json":prior,"plans.json":plans}
        if len(z.namelist())!=len(expected) or set(z.namelist())!=expected or any(x.file_size>2*1024*1024 for x in z.infolist()):
            raise ValueError("Unexpected cycle archive members")
        if any(load(z.read(k))!=v for k,v in checks.items()):raise ValueError("Cycle checkpoint or plan mismatch")
        result=merge_cycle(raw,prior,plans,[load(z.read(k)) for k in reports])
    if entry["layout"]=="legacy-78" and (result["comparedTasks"],result["sourcePagesCompared"])!=(170,159):
        raise ValueError("Unexpected initial cycle coverage")
    return result

def rebuild(raw,entries,last_archive=None):
    third,fourth,fourth_plan,old_plans,prior=baseline(raw)
    for i,e in enumerate(entries):
        path=last_archive if last_archive is not None and i==len(entries)-1 else retained(e["runId"])
        prior=read_cycle(raw,bounded(path),e,prior,(third,fourth,fourth_plan,old_plans) if i==0 else None)
    return prior

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("queue",type=Path);p.add_argument("--last-archive",type=Path);p.add_argument("--out",type=Path,required=True);p.add_argument("--retrieve",action="store_true")
    a=p.parse_args();raw=a.queue.read_bytes();entries=registry(REGISTRY.read_bytes())
    prior=rebuild(raw,entries,a.last_archive)
    plans=batches(raw,{r["sourcePageId"] for r in prior["rows"]})
    a.out.mkdir(parents=True,exist_ok=True)
    write(a.out/"checkpoint.json",prior);write(a.out/"plans.json",plans)
    chosen={p["pageId"] for b in plans for p in b}
    print(json.dumps({k:v for k,v in prior.items() if k!="rows"}|{"nextPages":len(chosen),"nextBytes":sum(p["bytes"] for b in plans for p in b),"nextTasks":sum(t["sourcePageId"] in chosen for t in index_queue(raw).values())},indent=2))
    if a.retrieve:
        if not plans:raise SystemExit("No eligible pages within existing budget; no requests")
        for i,pins in enumerate(plans,1):
            run(raw,pins,Path("data/images"),a.out/f"batch-{i:02}-report.json")

if __name__=="__main__":main()
