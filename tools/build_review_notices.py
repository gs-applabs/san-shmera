"""Produce a review copy of exact available package notice text and source credits."""
import argparse
import hashlib
import json
from pathlib import Path
from derivative_review_ledger import load
from release_content_scope import write

RETAINED_LICENSES={
    "CosineKitty.AstronomyEngine": "src/Chronikologio.Core/AstronomyEngine-LICENSE.txt",
    "Ical.Net": "src/Chronikologio.Ics/Ical.Net-LICENSE.txt",
    "NodaTime": "src/Chronikologio.Ics/NodaTime-LICENSE.txt",
}
def render(report,manifest,repo=Path(".")):
    if report.get("purpose")!="nuget-redistribution-evidence-only" or report.get("publicReleaseApproved") is not False:raise ValueError("Invalid NuGet evidence")
    if manifest.get("publicReleaseApproved") is not False:raise ValueError("Invalid cultural evidence")
    upstream_path=repo/"source-evidence/alternatives-giga-08/license-pins.json"
    upstream=load(upstream_path.read_bytes()) if upstream_path.is_file() else {"packages":[]}
    if upstream.get("publicReleaseApproved",False) is not False:raise ValueError("Unexpected approval")
    verified=[]
    lines=["THIRD-PARTY NOTICES — REVIEW COPY","Not a complete redistribution notice or release approval.",""]
    missing=[]; retained=[]
    for p in report["packages"]:
        lines += [p["id"]+" "+p["version"],"Declared license: "+json.dumps(p.get("declaredLicense"),ensure_ascii=False),"Status: "+p["licenseStatus"]]
        lines.append("Package copyright declaration: "+str(p.get("copyright","")))
        seen=set()
        for u in upstream["packages"]:
            if (u["id"],u["version"])!=(p["id"],p["version"]):continue
            if p.get("declaredLicense")!={"type":"expression","value":u["expression"]}:raise ValueError("Upstream license expression mismatch")
            raw=(repo/u["path"]).read_bytes()
            git_sha=hashlib.sha1(f"blob {len(raw)}\0".encode()+raw).hexdigest()
            if len(raw)!=u["bytes"] or git_sha!=u["gitBlobSha1"]:raise ValueError("Upstream notice bytes changed")
            verified.append(dict(u,sha256=hashlib.sha256(raw).hexdigest()))
            lines += ["--- Exact tagged upstream notice candidate: "+u["repository"]+"@"+u["commit"]+"/"+u["upstreamPath"]+" ---",raw.decode("utf-8-sig"),""]
        for e in p.get("licenseEvidence",[])+p.get("noticeEvidence",[]):
            if "text" not in e:continue
            if e["sha256"] in seen:continue
            seen.add(e["sha256"]);lines += ["--- "+e["path"]+" ---",e["text"],""]
        if not seen:
            missing.append(p["id"]+" "+p["version"])
            name=RETAINED_LICENSES.get(p["id"])
            if name:
                raw=(repo/name).read_bytes()
                pin=hashlib.sha256(raw).hexdigest()
                retained.append({"package":p["id"],"version":p["version"],"path":name,"sha256":pin})
                lines += ["--- Retained project license candidate (version/obligations still require review): "+name+" ---",raw.decode("utf-8-sig"),""]
        lines.append("")
    lines += ["CULTURAL SOURCES — proposed scope only"]
    for row in manifest["files"]:
        lines += [row["label"],row["license"],row["termsUrl"],row["attribution"],""]
    lines += ["Package texts requiring further collection/review: "+", ".join(missing),
              "Separate obligations: vendored code, compiled resources, content and any installer components."]
    vendor=repo/"vendor/Opsis.UI/LICENSE"
    if vendor.is_file():
        raw=vendor.read_bytes()
        lines += ["", "VENDORED OPSIS.UI — retained license candidate",raw.decode("utf-8-sig")]
        retained.append({"package":"Opsis.UI vendored source","path":"vendor/Opsis.UI/LICENSE","sha256":hashlib.sha256(raw).hexdigest()})
    return "\n".join(lines)+"\n",missing,retained,verified

def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument("--nuget",type=Path,required=True);p.add_argument("--out",type=Path,required=True);a=p.parse_args()
    raw=a.nuget.read_bytes();manifest=Path("cultural-data/manifest.json").read_bytes()
    text,missing,retained,verified=render(load(raw),load(manifest))
    a.out.mkdir(parents=True,exist_ok=True)
    with (a.out/"THIRD-PARTY-NOTICES-REVIEW.txt").open("x",encoding="utf-8") as f:f.write(text)
    write(a.out/"notice-progress.json",{"purpose":"notice-review-only","publicReleaseApproved":False,"nugetEvidenceSha256":hashlib.sha256(raw).hexdigest(),"culturalManifestSha256":hashlib.sha256(manifest).hexdigest(),"packagesMissingPackageArchiveNoticeText":missing,"retainedProjectLicenseCandidates":retained,"verifiedTaggedUpstreamNotices":verified})
    print("Notice review copy written; missing package-archive text count:",len(missing))
if __name__=="__main__":main()
