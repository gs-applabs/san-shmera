"""Build a concrete offline review queue from complete retained evidence.
Grouping is by source page AND local hash, never a legal approval or perceptual match."""
import argparse
from collections import Counter, defaultdict
import json
from pathlib import Path
import re
from retain_final_rights import verify_final, previous_and_queue, DEST, value
from retain_giga2_evidence import local_identity, json_bytes

def build_queue(rows, root):
    groups={}
    seen=set()
    for row in rows:
        if row.get("publicReleaseApproved") is not False or row.get("localAssetMatchVerified") is not False:
            raise ValueError("Unexpected approval in source evidence")
        page=row["pageId"]
        if type(page) is not int or page in seen:raise ValueError("Duplicate or invalid source page")
        seen.add(page)
        license_=value(row,"LicenseShortName")
        artist=value(row,"Artist")
        restricted=bool(value(row,"Restrictions"))
        attribution=value(row,"AttributionRequired").casefold()
        reasons=["derivative-identity-unverified"]
        if restricted:reasons.append("source-restrictions")
        if attribution!="false" or license_.casefold().startswith("cc by"):reasons.append("attribution-review")
        if not artist or artist.casefold().startswith(("unknown","anonymous","άγνωστ")):reasons.append("creator-missing-or-unknown")
        if not re.fullmatch(r"Public domain|CC0|CC BY (?:2\.0|2\.5|3\.0|4\.0)",license_,re.I):reasons.append("license-review")
        priority=0 if restricted else 1 if "attribution-review" in reasons or "license-review" in reasons else 2 if "creator-missing-or-unknown" in reasons else 3
        for stored in row["localByteChecks"]:
            actual=local_identity(root,stored["file"],row["originalSha1"],row["originalBytes"])
            if actual!=stored:raise ValueError("Local asset changed: "+stored["file"])
            sha=actual.get("sha256")
            if not sha or not re.fullmatch(r"[a-f0-9]{64}",sha):raise ValueError("Missing local digest")
            key=(page,sha)
            group=groups.setdefault(key,{"sourcePageId":page,"sourceTitle":row.get("canonicalTitle",row.get("title")),"sourceUrl":row["descriptionUrl"],"declaredLicense":license_,"licenseUrl":value(row,"LicenseUrl"),"originalSha1":row["originalSha1"],"originalBytes":row["originalBytes"],"localSha256":sha,"localBytes":actual["bytes"],"priority":priority,"reasons":reasons,"files":[],"reviewStatus":"pending","publicReleaseApproved":False})
            if stored["file"] in group["files"]:raise ValueError("Duplicate local reference")
            group["files"].append(stored["file"])
    ordered=sorted(groups.values(),key=lambda g:(g["priority"],g["sourcePageId"],g["localSha256"]))
    by_path=defaultdict(set)
    by_hash=defaultdict(set)
    for group in ordered:
        group["files"].sort()
        for path in group["files"]:by_path[path].add(group["sourcePageId"])
        by_hash[group["localSha256"]].add(group["sourcePageId"])
    return {"purpose":"manual-derivative-review-only","publicReleaseApproved":False,"sourceGroups":len(seen),"localReferences":sum(len(g["files"]) for g in ordered),"reviewTasks":len(ordered),"duplicateReferenceSavings":sum(len(g["files"])-1 for g in ordered),"priorityCounts":dict(Counter(str(g["priority"]) for g in ordered)),"crossSourceHashConflicts":{h:sorted(pages) for h,pages in by_hash.items() if len(pages)>1},"pathConflicts":{p:sorted(pages) for p,pages in by_path.items() if len(pages)>1},"tasks":ordered}

def main(out):
    verify_final()
    previous,_=previous_and_queue()
    rows=previous+json.loads((DEST/"commons-evidence.json").read_bytes())
    report=build_queue(rows,Path("data/images"))
    if report["sourceGroups"]!=546 or report["localReferences"]!=736:raise ValueError("Incomplete queue")
    out.parent.mkdir(parents=True,exist_ok=True)
    with out.open("xb") as f:f.write(json_bytes(report))
    print(json.dumps({k:v for k,v in report.items() if k not in ("tasks","crossSourceHashConflicts","pathConflicts")}|{"crossSourceHashConflictCount":len(report["crossSourceHashConflicts"]),"pathConflictCount":len(report["pathConflicts"])},indent=2))
if __name__=="__main__":
    p=argparse.ArgumentParser(description=__doc__);p.add_argument("--out",type=Path,required=True);a=p.parse_args();main(a.out)
