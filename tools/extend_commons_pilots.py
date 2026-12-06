"""Verify the exact fifth/sixth reports and acquire the next bounded disjoint batches."""
import argparse
from collections import Counter
import io
import json
from pathlib import Path
import zipfile
from combine_commons_pilots import merge_rows, HEX
from commons_original_pilot import original_url, report_url, plan, run
from derivative_review_ledger import index_queue, load, sha
from retain_original_pilot import QUEUE_SHA
from cumulative_commons_pilots import bounded
from multi_commons_pilot import batches, write

DIGEST="bf5d8877accc3d4f0081ba133c09ad5daf61889fba1e5cc6c26c5ab928571da0"
MEMBERS={"multi/batch-05-report.json","multi/batch-06-report.json","multi/cumulative.json","multi/next-plans.json","prior-combined.json","fourth-plan.json"}

def verify_batch(raw,report,pins):
    tasks=index_queue(raw);pages={p["pageId"]:p for p in plan(raw,pins)}
    if (report["purpose"]!="offline-image-comparison-evidence-only" or report["queueSha256"]!=QUEUE_SHA or report["publicReleaseApproved"] is not False or report["totalTasks"]!=len(tasks) or report["pilotPages"]!=len(pages) or report["originalsSupplied"]!=len(pages) or report["providerStop"] is not None):
        raise ValueError("Batch identity mismatch")
    received=report["downloadedOriginals"]
    if len(received)!=len(pages) or {x["pageId"] for x in received}!=set(pages):
        raise ValueError("Original coverage mismatch")
    hashes={}
    for x in received:
        if x["bytes"]!=pages[x["pageId"]]["bytes"] or not HEX.fullmatch(x["sha256"]) or original_url(x["url"])!=report_url(x["url"]):
            raise ValueError("Original pin mismatch")
        hashes[x["pageId"]]=x["sha256"]
    observed=merge_rows(tasks,[report])
    expected={k for k,t in tasks.items() if t["sourcePageId"] in pages}
    if set(observed)!=expected or report["statusCounts"]!={"different-decoded-pixels":len(expected),"original-not-supplied":len(tasks)-len(expected)}:
        raise ValueError("Batch task coverage mismatch")
    if any(row["originalSha256"]!=hashes[row["sourcePageId"]] for row in observed.values()):
        raise ValueError("Original digest mismatch")
    return observed

def extend(raw,prior,reports,plans):
    if sha(raw)!=QUEUE_SHA or prior["queueSha256"]!=QUEUE_SHA or prior["publicReleaseApproved"] is not False:
        raise ValueError("Queue or prior identity mismatch")
    rows={r["taskId"]:r for r in prior["rows"]}
    pages={r["sourcePageId"] for r in rows.values()}
    if len(rows)!=86 or len(pages)!=80 or len(reports)!=2 or plans!=batches(raw,pages):
        raise ValueError("Unexpected prior coverage or batch selection")
    for report,pins in zip(reports,plans,strict=True):
        new_pages={p["pageId"] for p in pins}
        if pages&new_pages:raise ValueError("Overlapping source pages")
        observed=verify_batch(raw,report,pins)
        if rows.keys()&observed.keys():raise ValueError("Overlapping tasks")
        rows.update(observed);pages.update(new_pages)
    if (len(rows),len(pages),sum(r["localReferences"] for r in rows.values()))!=(136,128,179):
        raise ValueError("Unexpected cumulative coverage")
    return {"purpose":"comparison-evidence-only","queueSha256":QUEUE_SHA,"artifactId":15642852886,"artifactSha256":DIGEST,"totalTasks":591,"comparedTasks":136,"uncomparedTasks":455,"sourcePagesCompared":128,"localReferencesCompared":179,"statusCounts":dict(Counter(r["status"] for r in rows.values())),"publicReleaseApproved":False,"rows":[rows[k] for k in sorted(rows)]}

def verify_archive(raw,archive,prior,earlier,fourth_plan,expected_plans):
    if len(archive)>1024*1024 or sha(archive)!=DIGEST:raise ValueError("Exact archive digest mismatch")
    with zipfile.ZipFile(io.BytesIO(archive)) as z:
        if len(z.namelist())!=len(MEMBERS) or set(z.namelist())!=MEMBERS or any(x.file_size>2*1024*1024 for x in z.infolist()):
            raise ValueError("Unexpected archive members")
        if load(z.read("multi/cumulative.json"))!=prior or load(z.read("prior-combined.json"))!=earlier or load(z.read("fourth-plan.json"))!=fourth_plan or load(z.read("multi/next-plans.json"))!=expected_plans:
            raise ValueError("Prior evidence or plan mismatch")
        reports=[load(z.read(f"multi/batch-{i:02}-report.json")) for i in (5,6)]
    return extend(raw,prior,reports,expected_plans)

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("queue",type=Path);p.add_argument("prior_dir",type=Path);p.add_argument("earlier",type=Path);p.add_argument("fourth_plan",type=Path);p.add_argument("archive",type=Path)
    p.add_argument("--out",type=Path,required=True);p.add_argument("--retrieve",action="store_true")
    a=p.parse_args();raw=a.queue.read_bytes()
    result=verify_archive(raw,bounded(a.archive),load((a.prior_dir/"cumulative.json").read_bytes()),load(a.earlier.read_bytes()),load(a.fourth_plan.read_bytes()),load((a.prior_dir/"next-plans.json").read_bytes()))
    a.out.mkdir(parents=True,exist_ok=True)
    write(a.out/"cumulative.json",result)
    selected=batches(raw,{r["sourcePageId"] for r in result["rows"]})
    tasks=index_queue(raw);chosen={p["pageId"] for b in selected for p in b}
    metrics=(len(selected),len(chosen),sum(p["bytes"] for b in selected for p in b),sum(t["sourcePageId"] in chosen for t in tasks.values()))
    if metrics!=(2,31,4173820,34):raise ValueError("Unexpected next selection")
    write(a.out/"next-plans.json",selected)
    print(json.dumps({"comparedTasks":136,"uncomparedTasks":455,"nextBatches":metrics[0],"nextPages":metrics[1],"nextBytes":metrics[2],"nextTasks":metrics[3]},indent=2))
    if a.retrieve:
        for i,batch in enumerate(selected,7):
            run(raw,batch,Path("data/images"),a.out/f"batch-{i:02}-report.json")

if __name__=="__main__":main()
