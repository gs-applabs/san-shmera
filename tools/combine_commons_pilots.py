"""Combine two certified Commons pilot reports, without contacting Commons."""
import argparse
from collections import Counter
import json
from pathlib import Path
import re
import zipfile
from derivative_review_ledger import index_queue, load, sha
from commons_original_pilot import plan, original_url, report_url
from retain_original_pilot import validate as validate_first, QUEUE_SHA, PLAN, ARCHIVE_SHA

RUN = 46910414107
ARTIFACT = 15622295550
DIGEST = "b1e0b30958488a8f6aff13b3353c7b5a833f6aa39b59767aad78872ecba0b0f4"
SECOND_PLAN = Path("source-evidence/commons-pilot-46910414107/plan.json")
MEMBERS = {"report.json", "first-evidence/report.json", "first-evidence/manifest.json"}
HEX = re.compile(r"[0-9a-f]{64}")

def merge_rows(tasks, reports):
    observed = {}
    for report in reports:
        rows = report["rows"]
        if len(rows) != len(tasks) or {row["taskId"] for row in rows} != set(tasks):
            raise ValueError("Incomplete report coverage")
        if report["publicReleaseApproved"] is not False:
            raise ValueError("Unexpected approval")
        for row in rows:
            key = row["taskId"]
            t = tasks[key]
            if (row["sourcePageId"], row["localSha256"], row["sourceUrl"], row["localReferences"], row["priority"]) != (t["sourcePageId"], t["localSha256"], t["sourceUrl"], len(t["files"]), t["priority"]) or row["publicReleaseApproved"] is not False:
                raise ValueError("Task evidence mismatch")
            if row["status"] == "original-not-supplied":
                if row["originalSha256"] is not None:
                    raise ValueError("Unexpected original digest")
                continue
            if key in observed:
                raise ValueError("Overlapping pilot task")
            if row["status"] != "different-decoded-pixels" or not HEX.fullmatch(row["originalSha256"] or ""):
                raise ValueError("Unexpected comparison status")
            if any(not HEX.fullmatch(row.get(k, "")) for k in ("originalRgbaSha256", "localRgbaSha256")):
                raise ValueError("Missing raster evidence")
            for k in ("originalDimensions", "localDimensions"):
                d = row[k]
                if not isinstance(d, list) or len(d) != 2 or any(type(v) is not int or v <= 0 for v in d) or d[0]*d[1] > 20_000_000:
                    raise ValueError("Invalid raster dimensions")
            if (row["originalDimensions"],row["originalRgbaSha256"]) == (row["localDimensions"],row["localRgbaSha256"]):
                raise ValueError("Contradictory comparison")
            observed[key] = row
    return observed

def validate_second(report, raw, pins):
    tasks = index_queue(raw)
    pages = {p["pageId"]:p for p in plan(raw,pins)}
    if (len(pages)!=24 or report["queueSha256"]!=QUEUE_SHA or report["purpose"]!="offline-image-comparison-evidence-only" or report["publicReleaseApproved"] is not False or report["totalTasks"]!=591 or report["pilotPages"]!=24 or report["originalsSupplied"]!=24 or report["providerStop"] is not None):
        raise ValueError("Second pilot identity mismatch")
    received = report["downloadedOriginals"]
    if len(received)!=24 or {x["pageId"] for x in received}!=set(pages):
        raise ValueError("Second original coverage mismatch")
    hashes={}
    for x in received:
        if x["bytes"]!=pages[x["pageId"]]["bytes"] or not HEX.fullmatch(x["sha256"]) or original_url(x["url"])!=report_url(x["url"]):
            raise ValueError("Original pin mismatch")
        hashes[x["pageId"]]=x["sha256"]
    observed=merge_rows(tasks,[report])
    expected={k for k,t in tasks.items() if t["sourcePageId"] in pages}
    if set(observed)!=expected or len(expected)!=24 or report["statusCounts"]!={"different-decoded-pixels":24,"original-not-supplied":567}:
        raise ValueError("Second task coverage mismatch")
    if any(row["originalSha256"]!=hashes[row["sourcePageId"]] for row in observed.values()):
        raise ValueError("Original digest mismatch")

def combine(archive, raw, first_pins, second_pins):
    if sha(raw)!=QUEUE_SHA or len(archive)>1024*1024 or sha(archive)!=DIGEST:
        raise ValueError("Exact archive or queue mismatch")
    import io
    with zipfile.ZipFile(io.BytesIO(archive)) as z:
        if len(z.namelist())!=len(MEMBERS) or set(z.namelist())!=MEMBERS or any(x.file_size>2*1024*1024 for x in z.infolist()):
            raise ValueError("Unexpected archive members")
        first_raw=z.read("first-evidence/report.json")
        second_raw=z.read("report.json")
        manifest=load(z.read("first-evidence/manifest.json"))
    first,second=load(first_raw),load(second_raw)
    if manifest != {"purpose":"comparison-evidence-only","runId":46909243486,"artifactId":15617174815,"artifactSha256":ARCHIVE_SHA,"queueSha256":QUEUE_SHA,"reportSha256":sha(first_raw),"statusCounts":{"different-decoded-pixels":8,"original-not-supplied":583},"publicReleaseApproved":False}:
        raise ValueError("First report manifest mismatch")
    validate_first(first,raw,first_pins)
    validate_second(second,raw,second_pins)
    if {p["pageId"] for p in first_pins}&{p["pageId"] for p in second_pins}:
        raise ValueError("Overlapping source pages")
    tasks=index_queue(raw)
    observed=merge_rows(tasks,[first,second])
    if len(observed)!=32:
        raise ValueError("Combined coverage mismatch")
    return {"purpose":"comparison-evidence-only","queueSha256":QUEUE_SHA,"artifactId":ARTIFACT,"runId":RUN,"artifactSha256":DIGEST,"reportSha256":[sha(first_raw),sha(second_raw)],"totalTasks":len(tasks),"sourcePagesCompared":32,"comparedTasks":32,"uncomparedTasks":len(tasks)-32,"localReferencesCompared":sum(r["localReferences"] for r in observed.values()),"statusCounts":dict(Counter(r["status"] for r in observed.values())),"publicReleaseApproved":False,"rows":[observed[k] for k in sorted(observed)]}

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("archive",type=Path);p.add_argument("queue",type=Path);p.add_argument("--out",type=Path,required=True)
    a=p.parse_args()
    with a.archive.open("rb") as f: archive=f.read(1024*1024+1)
    result=combine(archive,a.queue.read_bytes(),load(PLAN.read_bytes()),load(SECOND_PLAN.read_bytes()))
    with a.out.open("x",encoding="utf-8") as f:json.dump(result,f,ensure_ascii=False,indent=2);f.write("\n")
    print(json.dumps({k:v for k,v in result.items() if k!="rows"},indent=2))

if __name__=="__main__":main()
