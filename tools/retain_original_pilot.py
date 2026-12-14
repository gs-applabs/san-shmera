"""Retain the first certified comparison report with exact artifact and queue pins."""
import argparse
import hashlib
import json
from pathlib import Path
import tempfile
import zipfile
from collections import Counter
from derivative_review_ledger import index_queue, load
from commons_original_pilot import report_url, original_url

RUN=46909243486
ARTIFACT=15617174815
ARCHIVE_SHA="84cb6904e1b2ed458ee3ba76825a482b69c4949423c3f0bb4a8402652f36134c"
QUEUE_SHA="f9cc4203cf467c488006b7014d115ab8bbbb8f9ed407be3f2b3b2b1b3f6d29c4"
PLAN=Path("source-evidence/commons-pilot-46909243486/plan.json")

def sha(raw):return hashlib.sha256(raw).hexdigest()

def validate(report, queue, pins):
    tasks=index_queue(queue)
    if sha(queue)!=QUEUE_SHA or report["queueSha256"]!=QUEUE_SHA or report["purpose"]!="offline-image-comparison-evidence-only" or report["publicReleaseApproved"] is not False:
        raise ValueError("Unexpected report or queue identity")
    pages={p["pageId"]:p for p in pins}
    if len(pages)!=8 or report["pilotPages"]!=8 or report["originalsSupplied"]!=8 or report["providerStop"] is not None:
        raise ValueError("Pilot coverage mismatch")
    received=report["downloadedOriginals"]
    if len(received)!=8 or {x["pageId"] for x in received}!=set(pages):
        raise ValueError("Original coverage mismatch")
    original_hashes={}
    for x in received:
        if x["bytes"]!=pages[x["pageId"]]["bytes"] or len(x["sha256"])!=64 or any(c not in "0123456789abcdef" for c in x["sha256"]) or original_url(x["url"])!=report_url(x["url"]):
            raise ValueError("Original evidence mismatch")
        original_hashes[x["pageId"]]=x["sha256"]
    rows=report["rows"]
    if len(rows)!=591 or {x["taskId"] for x in rows}!=set(tasks):raise ValueError("Task coverage mismatch")
    for row in rows:
        t=tasks[row["taskId"]]
        page=t["sourcePageId"]
        if row["sourcePageId"]!=page or row["localSha256"]!=t["localSha256"] or row["publicReleaseApproved"] is not False or row["sourceUrl"]!=t["sourceUrl"] or row["localReferences"]!=len(t["files"]):
            raise ValueError("Task evidence mismatch")
        if page in pages:
            if row["status"]!="different-decoded-pixels" or row["originalSha256"]!=original_hashes[page]:
                raise ValueError("Comparison mismatch")
        elif row["status"]!="original-not-supplied" or row["originalSha256"] is not None:
            raise ValueError("Unexpected comparison")
    counts=dict(Counter(row["status"] for row in rows))
    if counts!={"different-decoded-pixels":8,"original-not-supplied":583} or report["statusCounts"]!=counts:
        raise ValueError("Status counts mismatch")
    return counts

def retain(archive, queue, out):
    raw=archive.read_bytes()
    if len(raw)>1024*1024 or sha(raw)!=ARCHIVE_SHA:raise ValueError("Artifact digest mismatch")
    with zipfile.ZipFile(archive) as z:
        if z.namelist()!=["report.json"] or z.getinfo("report.json").file_size>2*1024*1024:raise ValueError("Unexpected artifact contents")
        payload=z.read("report.json")
    counts=validate(load(payload),queue.read_bytes(),load(PLAN.read_bytes()))
    if out.exists():raise FileExistsError(out)
    out.parent.mkdir(parents=True,exist_ok=True)
    with tempfile.TemporaryDirectory(dir=out.parent) as tmp:
        stage=Path(tmp)/"evidence";stage.mkdir()
        (stage/"report.json").write_bytes(payload)
        manifest={"purpose":"comparison-evidence-only","runId":RUN,"artifactId":ARTIFACT,"artifactSha256":ARCHIVE_SHA,"queueSha256":QUEUE_SHA,"reportSha256":sha(payload),"statusCounts":counts,"publicReleaseApproved":False}
        (stage/"manifest.json").write_text(json.dumps(manifest,indent=2)+"\n",encoding="utf-8")
        stage.rename(out)
    print(json.dumps(manifest,indent=2))

if __name__=="__main__":
    p=argparse.ArgumentParser(description=__doc__);p.add_argument("archive",type=Path);p.add_argument("queue",type=Path);p.add_argument("--out",type=Path,required=True);a=p.parse_args();retain(a.archive,a.queue,a.out)
