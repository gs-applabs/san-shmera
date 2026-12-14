"""Review real changed atlas fields from two pinned snapshots without replacing either."""
import argparse
import json
import math
from pathlib import Path
from retain_giga2_evidence import SHA, digest, member, json_bytes
from retain_giga2_expanded import checked_zip, place_rows, field_delta, verify_expanded

OLD="6fff6c7643fa3e0fd5ec24ae6d9755150f154bea9610d343a04ad21bdf7e5474"
NEW="3baeb602f9376d933722e563f154bdf5f3e8b078ec350e4e49cb99bec2d13ccd"
EVIDENCE=Path("source-evidence/giga2-46571820545")
def point(row):
    lat,lon=row["representative_latitude"],row["representative_longitude"]
    if not lat and not lon:return None
    if not lat or not lon:raise ValueError("Incomplete coordinates")
    a,b=float(lat),float(lon)
    if not math.isfinite(a) or not math.isfinite(b) or not -90<=a<=90 or not -180<=b<=180:raise ValueError("Invalid coordinates")
    return [a,b]
def distance(a,b):
    if a is None or b is None:return None
    p,q=math.radians(a[0]),math.radians(b[0])
    x=math.sin((q-p)/2)**2+math.cos(p)*math.cos(q)*math.sin(math.radians(b[1]-a[1])/2)**2
    return round(6371.0088*2*math.asin(math.sqrt(max(0,min(1,x)))),3)
def review(old,new,expected):
    delta=field_delta(old,new)
    if delta!=expected or len(delta)!=31:raise ValueError("Pinned atlas delta changed")
    a,b=place_rows(old),place_rows(new)
    records=[]
    for entry in delta:
        key=entry["id"];before,after=a[key],b[key]
        oldpoint,newpoint=point(before),point(after)
        fields=[f["field"] for f in entry["fields"]]
        records.append({"id":key,"uri":before["uri"],"oldTitle":before["title"],"newTitle":after["title"],"oldPoint":oldpoint,"newPoint":newpoint,"distanceKm":distance(oldpoint,newpoint),
                        "changedFields":fields,"attributionUnchanged":before["provenance"]==after["provenance"],"oldProvenance":before["provenance"],"newProvenance":after["provenance"],
                        "changes":[{"field":k,"before":before[k],"after":after[k]} for k in fields],
                        "decision":"manual-review-required","replacementApproved":False})
    distances=[r["distanceKm"] for r in records if r["distanceKm"] is not None]
    return {"purpose":"atlas-review-only","license":"CC BY 3.0","attribution":"Pleiades contributors; record-level provenance retained","source":"https://pleiades.stoa.org/downloads","citation":"https://pleiades.stoa.org/help/how-to-cite-pleiades","oldSha256":digest(old),"newSha256":digest(new),"publicReleaseApproved":False,"replacementApproved":False,
            "changedRecords":len(records),"unchangedRecords":len(a)-len(records),"coordinateChangedRecords":sum(r["oldPoint"]!=r["newPoint"] for r in records),"maxComparableMovementKm":max(distances,default=None),"attributionChangedRecords":sum(not r["attributionUnchanged"] for r in records),"records":records}
def main(archive,out):
    verify_expanded(EVIDENCE)
    old=Path("cultural-data/places.csv").read_bytes()
    with checked_zip(archive,SHA) as z:new=member(z,"cultural-data/places.csv")
    if digest(old)!=OLD or digest(new)!=NEW:raise ValueError("Atlas snapshot hash mismatch")
    expected=json.loads((EVIDENCE/"pleiades-field-delta.json").read_bytes())
    data=review(old,new,expected)
    out.parent.mkdir(parents=True,exist_ok=True)
    with out.open("xb") as f:f.write(json_bytes(data))
    print(json.dumps({k:v for k,v in data.items() if k!="records"},indent=2))
if __name__=="__main__":
    p=argparse.ArgumentParser(description=__doc__);p.add_argument("archive");p.add_argument("--out",type=Path,required=True);a=p.parse_args();main(a.archive,a.out)
