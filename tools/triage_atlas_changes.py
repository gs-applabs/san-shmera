"""Classify actual atlas deltas without modifying or approving the catalogue."""
import argparse
from collections import Counter
import csv
import json
from pathlib import Path
from derivative_review_ledger import safe_cell
from retain_atlas_review import DEST, verify_directory, GEOMETRY
from retain_giga2_evidence import digest, json_bytes

RECORDS_SHA="8b34707fcfafa9dd94888cb9cb73491c8f9ba9c7450d5a3db8f76a3fbd02ecb2"
RECORDS_BYTES=42510
# Current AtlasCatalog.Place projection (not a promise about future consumers).
RUNTIME={"id","title","uri","provenance","location_precision","representative_latitude",
         "representative_longitude","year_after_which","year_before_which"}

def exact_format_change(change):
    field,before,after=change["field"],change["before"],change["after"]
    # Deliberately narrow comparisons; never strip arbitrary HTML.
    return (field=="details" and after=="<p>"+before+"</p>") or (field=="description" and after==before+".")

def classify(record):
    changes=record["changes"]
    fields={c["field"] for c in changes}
    significant=[c for c in changes if c["field"]!="created" and not exact_format_change(c)]
    if record["oldPoint"] is None and record["newPoint"] is not None:
        kind="new-position";priority=0;reason="A previously unlocated record now has representative coordinates; verify uncertainty and upstream evidence."
    elif fields & GEOMETRY:
        kind="geometry"
        priority=0 if record["distanceKm"] is None or record["distanceKm"]>=1 else 1
        reason="Changed geometry; representative movement does not establish historical accuracy."
    elif not significant:
        kind="format-or-metadata";priority=3
        reason="Only creation metadata or exact narrow formatting changes; no current AtlasCatalog.Place field changed."
    elif all(c["field"]=="title" and c["after"].startswith(c["before"]+" (") and c["after"].endswith(")") for c in significant):
        kind="title-disambiguation";priority=2;reason="Parenthetical title qualifier; verify place identity before adoption."
    else:
        kind="content";priority=2;reason="Substantive text or title changes; verify claims independently."
    if kind=="format-or-metadata" and fields & RUNTIME:raise ValueError("Unexpected runtime-impacting format classification")
    return {"id":record["id"],"source":record["uri"],"category":kind,"priority":priority,
            "changedFields":sorted(fields),"currentRuntimeFields":sorted(fields & RUNTIME),
            "significantFields":sorted(c["field"] for c in significant),
            "distanceKm":record["distanceKm"],"reason":reason,
            "recommendation":"keep-baseline-no-runtime-change" if kind=="format-or-metadata" else "keep-baseline-until-reviewed",
            "replacementApproved":False,"publicReleaseApproved":False}

def build(raw):
    if len(raw)!=RECORDS_BYTES or digest(raw)!=RECORDS_SHA:raise ValueError("Certified review bytes changed")
    source=json.loads(raw)
    if source["replacementApproved"] is not False or source["publicReleaseApproved"] is not False:raise ValueError("Unexpected approval")
    records=source["records"]
    if len(records)!=31 or len({r["id"] for r in records})!=31:raise ValueError("Incomplete review")
    if any(r["replacementApproved"] is not False for r in records):raise ValueError("Unexpected record approval")
    rows=sorted((classify(r) for r in records),key=lambda r:(r["priority"],-(r["distanceKm"] or 0),r["id"]))
    counts=dict(Counter(r["category"] for r in rows))
    expected={"geometry":5,"new-position":2,"content":5,"title-disambiguation":3,"format-or-metadata":16}
    if counts!=expected:raise ValueError("Unexpected classification coverage")
    return {"purpose":"technical-triage-only","recordsSha256":RECORDS_SHA,
            "counts":counts,"records":rows,"noCurrentRuntimeChange":sum(not r["currentRuntimeFields"] for r in rows),
            "noRuntimeChangeFormatOrMetadata":16,"additionalReview":15,
            "replacementApproved":False,"publicReleaseApproved":False}

def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument("--out",type=Path,required=True);a=p.parse_args()
    report=build(verify_directory(DEST))
    a.out.mkdir(parents=True,exist_ok=True)
    with (a.out/"triage.json").open("xb") as f:f.write(json_bytes(report))
    with (a.out/"triage.csv").open("x",encoding="utf-8-sig",newline="") as stream:
        writer=csv.writer(stream)
        writer.writerow(["id","priority","category","source","current_runtime_fields","significant_fields","distance_km","recommendation","reason"])
        for r in report["records"]:
            writer.writerow([safe_cell(v) for v in (r["id"],r["priority"],r["category"],r["source"],"; ".join(r["currentRuntimeFields"]),"; ".join(r["significantFields"]),r["distanceKm"],r["recommendation"],r["reason"])])
    print(json.dumps({k:v for k,v in report.items() if k!="records"},indent=2))

if __name__=="__main__":main()
