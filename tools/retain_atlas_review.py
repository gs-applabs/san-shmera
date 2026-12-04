"""Retain the certified compact atlas review, verify against the original and field pins."""
import argparse
from collections import Counter
import csv
import json
from pathlib import Path
import zipfile
from retain_giga2_evidence import digest, json_bytes
from retain_giga2_expanded import place_rows
from review_atlas_delta import OLD, NEW, EVIDENCE, point, distance
from derivative_review_ledger import safe_cell

RUN=46846462659
ARTIFACT=15586172871
ZIP_SHA="ff8f1c1c99ba00ba1ad2fa8517b5155d8827888e9bbee456411d18d9e253ae67"
DEST=Path("source-evidence/atlas-46846462659")
GEOMETRY={"bounding_box_wkt","representative_latitude","representative_longitude"}

def category(fields):
    fields=set(fields)
    if fields & GEOMETRY:return "geometry"
    if fields == {"created"}:return "metadata-only"
    return "content"

def check_records(report, old, expected):
    if digest(old)!=OLD:raise ValueError("Original atlas changed")
    rows=place_rows(old)
    if len(rows)!=42439 or len(expected)!=31:raise ValueError("Unexpected baseline")
    pins={e["id"]:e["fields"] for e in expected}
    if len(pins)!=31:raise ValueError("Duplicate pinned ID")
    records=report["records"]
    if [r["id"] for r in records]!=[e["id"] for e in expected]:raise ValueError("Record IDs/order changed")
    counts=Counter()
    for r in records:
        key=r["id"]
        before=rows[key]
        after=dict(before)
        fields=pins[key]
        if len(r["changes"])!=len(fields):raise ValueError("Field count mismatch")
        for change,pin in zip(r["changes"],fields):
            f=pin["field"]
            if change["field"]!=f or change["before"]!=before[f] or digest(change["before"].encode())!=pin["oldSha256"] or digest(change["after"].encode())!=pin["newSha256"]:
                raise ValueError("Field evidence mismatch: "+key+"/"+f)
            after[f]=change["after"]
        names=[f["field"] for f in fields]
        op,np=point(before),point(after)
        wanted={"id":key,"uri":before["uri"],"oldTitle":before["title"],"newTitle":after["title"],"oldPoint":op,"newPoint":np,"distanceKm":distance(op,np),
                "changedFields":names,"attributionUnchanged":before["provenance"]==after["provenance"],"oldProvenance":before["provenance"],"newProvenance":after["provenance"],
                "changes":r["changes"],"decision":"manual-review-required","replacementApproved":False}
        if r!=wanted or r["replacementApproved"] is not False:raise ValueError("Record projection mismatch: "+key)
        counts[category(names)]+=1
    distances=[r["distanceKm"] for r in records if r["distanceKm"] is not None]
    summary={"purpose":"atlas-review-only","license":"CC BY 3.0","attribution":"Pleiades contributors; record-level provenance retained","source":"https://pleiades.stoa.org/downloads","citation":"https://pleiades.stoa.org/help/how-to-cite-pleiades",
        "oldSha256":OLD,"newSha256":NEW,"publicReleaseApproved":False,"replacementApproved":False,"changedRecords":31,"unchangedRecords":42408,
        "coordinateChangedRecords":sum(r["oldPoint"]!=r["newPoint"] for r in records),"maxComparableMovementKm":max(distances,default=None),
        "attributionChangedRecords":sum(not r["attributionUnchanged"] for r in records),"records":records}
    if report!=summary or report["publicReleaseApproved"] is not False or report["replacementApproved"] is not False:raise ValueError("Review summary mismatch")
    if dict(counts)!={"geometry":7,"content":19,"metadata-only":5} or summary["coordinateChangedRecords"]!=7 or summary["maxComparableMovementKm"]!=211.717 or summary["attributionChangedRecords"]!=0:raise ValueError("Certified counts changed")
    return dict(counts)

def manifest(raw):
    return json_bytes({"schemaVersion":1,"purpose":"review-only","runId":RUN,"artifactId":ARTIFACT,"artifactSha256":ZIP_SHA,"recordsSha256":digest(raw),"recordsBytes":len(raw),"publicReleaseApproved":False,"replacementApproved":False})

def retain(archive,dest):
    archive=Path(archive)
    if archive.stat().st_size>1024*1024 or digest(archive.read_bytes())!=ZIP_SHA:raise ValueError("Review archive digest mismatch")
    with zipfile.ZipFile(archive) as z:
        entries=[i for i in z.infolist() if not i.is_dir()]
        if len(entries)!=1 or entries[0].filename!="records.json" or entries[0].file_size>1024*1024:raise ValueError("Unexpected review archive contents")
        raw=z.read(entries[0])
    verify(raw)
    dest.mkdir(parents=True,exist_ok=False)
    (dest/"records.json").write_bytes(raw)
    (dest/"manifest.json").write_bytes(manifest(raw))

def verify(raw):
    return check_records(json.loads(raw),Path("cultural-data/places.csv").read_bytes(),json.loads((EVIDENCE/"pleiades-field-delta.json").read_bytes()))

def verify_directory(dest):
    if dest.is_symlink() or not dest.is_dir() or {p.name for p in dest.iterdir()}!={"records.json","manifest.json"}:raise ValueError("Unexpected retained files")
    if any(p.is_symlink() or not p.is_file() or p.stat().st_size>1024*1024 for p in dest.iterdir()):raise ValueError("Invalid retained file")
    raw=(dest/"records.json").read_bytes()
    if (dest/"manifest.json").read_bytes()!=manifest(raw):raise ValueError("Retained manifest mismatch")
    # Field-level independent verification against the immutable original and delta.
    verify(raw)
    return raw

def export(raw,out):
    report=json.loads(raw)
    counts=verify(raw)
    records=sorted(report["records"],key=lambda r:({"geometry":0,"content":1,"metadata-only":2}[category(r["changedFields"])],-(r["distanceKm"] or 0),r["id"]))
    out.mkdir(parents=True,exist_ok=True)
    with (out/"review.csv").open("x",encoding="utf-8-sig",newline="") as stream:
        writer=csv.writer(stream)
        writer.writerow(["id","category","source","old_title","new_title","old_point","new_point","distance_km","changed_fields","decision"])
        for r in records:
            writer.writerow([safe_cell(v) for v in (r["id"],category(r["changedFields"]),r["uri"],r["oldTitle"],r["newTitle"],r["oldPoint"],r["newPoint"],r["distanceKm"],"; ".join(r["changedFields"]),"pending")])
    summary={"purpose":"atlas-review-queue-only","recordsSha256":digest(raw),"categories":counts,"tasks":len(records),"publicReleaseApproved":False,"replacementApproved":False}
    with (out/"summary.json").open("xb") as f:f.write(json_bytes(summary))
    print(json.dumps(summary,indent=2))

if __name__=="__main__":
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("--archive",type=Path)
    p.add_argument("--dest",type=Path,default=DEST)
    p.add_argument("--out",type=Path,required=True)
    a=p.parse_args()
    if a.archive:retain(a.archive,a.dest)
    export(verify_directory(a.dest),a.out)
