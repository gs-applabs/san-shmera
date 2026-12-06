"""Classify actual published byte evidence; not a legal approval or BAML decode."""
import argparse, json, hashlib, subprocess
from pathlib import Path
import zipfile
from collections import Counter

PIN="e24aafaab0db414f22cd6958d32172ab654cc42fccadc2f790bf05bdedabbd9b"
def sha(raw):return hashlib.sha256(raw).hexdigest()
def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument("--prior",type=Path,required=True);p.add_argument("--out",type=Path,required=True);a=p.parse_args()
    raw=a.prior.read_bytes()
    if len(raw)!=69628 or sha(raw)!=PIN:raise ValueError("Audit archive mismatch")
    with zipfile.ZipFile(a.prior) as z:
        if len(z.infolist())!=10 or any(i.file_size>4*1024*1024 for i in z.infolist()):raise ValueError("Audit bounds")
        invraw=z.read("embedded-resources.json")
        origin=json.loads(z.read("origin-candidates.json"));nuget=json.loads(z.read("nuget-rights.json"))
        if sha(invraw)!=origin["inventorySha256"]:raise ValueError("Inventory pin mismatch")
    if origin["publicReleaseApproved"] is not False or len(origin["rows"])!=73:raise ValueError("Unexpected scope")
    packages={}
    for pkg in nuget["packages"]:
        for asset in pkg["runtimeAssets"]:
            for name in asset["publishedCandidates"]:
                if name in packages:raise ValueError("Duplicate package candidate")
                packages[name]=(pkg["id"],pkg["version"],asset["sha256"])
    whole={r["path"]:r["sha256"] for r in origin["rows"] if r["kind"]=="file"}
    result=[]
    for r in origin["rows"]:
        row={**r,"classification":"unresolved","evidence":[]}
        name,path=r["name"],r["path"]
        if r["candidatePaths"]:
            row["classification"]="exact-source-byte-candidate"
            row["evidence"]=r["candidatePaths"]
        elif path in packages and whole[path]==packages[path][2]:
            row["classification"]="exact-nuget-parent-bytes"
            row["evidence"]=list(packages[path])
        elif r["kind"]=="managed-resource-entry" and name.endswith(".baml"):
            suffix=name.split("/")[-1][:-5]+".xaml"
            if path=="Chronikologio.Wpf.Preview.dll":
                choices=list(Path("src/Chronikologio.Wpf").glob("*.xaml"))
            elif path=="Opsis.UI.Wpf.dll":
                choices=list(Path("vendor/Opsis.UI").rglob("*.xaml"))
            else:choices=[]
            matches=[x.as_posix() for x in choices if x.name.casefold()==suffix.casefold()]
            if len(matches)==1:
                row["classification"]="compiled-xaml-source-name-candidate"
                row["evidence"]=matches
        elif path.startswith("data/"):
            row["classification"]="packed-corpus-separate-rights-review"
        elif path in ("Chronikologio.Core.dll","Chronikologio.Ics.dll","Chronikologio.Wpf.Preview.dll","Chronikologio.Wpf.Preview.exe","Chronikologio.Wpf.Preview.deps.json","Chronikologio.Wpf.Preview.runtimeconfig.json","Opsis.UI.Wpf.dll"):
            row["classification"]="build-output-source-review-required"
            if r["kind"]=="native-resource" and name.startswith(("/id:3/","/id:14/")):
                row["classification"]="application-icon-source-candidate"
                row["evidence"]=["src/Chronikologio.Windows/chronikologio.ico"]
        result.append(row)
    report={"purpose":"resource-provenance-classification-only","publicReleaseApproved":False,"auditSha256":PIN,"sourceCommit":origin["sourceCommit"],"classificationCommit":subprocess.check_output(["git","rev-parse","HEAD"],text=True).strip(),"counts":dict(Counter(r["classification"] for r in result)),"rows":result,"limitations":"Parent package equality establishes container provenance, not each component's rights. BAML and icon mappings are source candidates only. No rights approvals."}
    a.out.parent.mkdir(parents=True,exist_ok=True)
    with a.out.open("x",encoding="utf-8") as f:json.dump(report,f,indent=2,ensure_ascii=False)
    print(json.dumps(report["counts"]))
if __name__=="__main__":main()
