"""Check the exact retained UCLA manifest; do not make a new provider request."""
import argparse
import hashlib
import json
import zipfile
from pathlib import Path

def sha(b): return hashlib.sha256(b).hexdigest()

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("--artifact",type=Path,required=True)
    a=p.parse_args()
    evidence=json.loads(Path("source-evidence/priority-image-replacement/latest-results.json").read_bytes())["ucla"]
    if sha(a.artifact.read_bytes())!=evidence["sha256"]: raise ValueError("Artifact digest")
    with zipfile.ZipFile(a.artifact) as z:
        if len(z.namelist())!=len(set(z.namelist())): raise ValueError("Duplicate members")
        raw=z.read("ucla-manifest.json")
        if len(raw)!=evidence["manifestBytes"] or sha(raw)!=evidence["manifestSha256"]: raise ValueError("Manifest digest")
        m=json.loads(raw)
        c=m["sequences"][0]["canvases"][0]
        resource=c["images"][0]["resource"]
        if m["@id"]!=evidence["manifestId"] or m["label"]!=evidence["label"] or [c["width"],c["height"]]!=evidence["canvas"]: raise ValueError("Identity mismatch")
        if any(x.get(k) for x in (m,c,resource) for k in ("rights","license")): raise ValueError("Unexpected rights claim")
        report=json.loads(z.read("report.json"))
        if report["actualReviewReplacements"]!=23 or report["remaining"]!=8 or report["publicReleaseApproved"] is not False: raise ValueError("Report scope")
    print(json.dumps({"verifiedRetainedManifest":True,"itemLicensePresent":False,"newAcquisitionRequests":0,"actualReviewReplacements":23,"publicReleaseApproved":False},indent=2))
if __name__=="__main__": main()
