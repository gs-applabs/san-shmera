"""Stage a minimal, internal-only installer payload; never copy the legacy data tree."""
import argparse
import hashlib
import json
from pathlib import Path
import shutil
from derivative_review_ledger import load
from release_payload import safe_name, digest
from release_content_scope import write
from rehearse_final_content import generate_feasts
from pack_media import inventory, check_unlinked

# Only these known, already-published license files may accompany the binaries.
LICENSE_FILES={
    "AstronomyEngine-LICENSE.txt":"src/Chronikologio.Core/AstronomyEngine-LICENSE.txt",
    "Ical.Net-LICENSE.txt":"src/Chronikologio.Ics/Ical.Net-LICENSE.txt",
    "NodaTime-LICENSE.txt":"src/Chronikologio.Ics/NodaTime-LICENSE.txt",
}

def stage(publish, report, facts, notices, out, repo=Path(".")):
    if report.get("purpose")!="embedded-and-loose-preview-inventory-only" or report.get("publicReleaseApproved") is not False:
        raise ValueError("Unexpected publish inventory")
    if out.exists() or out.is_symlink():raise ValueError("New staging directory required")
    files={safe_name(r["path"]):r for r in report["files"]}
    if len(files)!=report["fileCount"]:raise ValueError("Inventory collision")
    actual={p.relative_to(publish).as_posix() for p in inventory(publish)[0]}
    if actual!=set(files):raise ValueError("Published membership mismatch")
    selected={n:r for n,r in files.items() if not n.startswith(("data/","Assets/intro/","cultural-data/","source-evidence/"))}
    if not selected or "Chronikologio.exe" not in selected:raise ValueError("Missing executable")
    for n,r in selected.items():
        p=publish/n
        if n in LICENSE_FILES:
            source=repo/LICENSE_FILES[n]
            check_unlinked(source)
            if digest(source)!=r["sha256"]:raise ValueError("Published license differs from retained source: "+n)
        elif p.suffix.lower() not in (".dll",".exe",".json"):
            raise ValueError("Unreviewed non-data file: "+n)
        if p.stat().st_size!=r["bytes"] or digest(p)!=r["sha256"]:raise ValueError("Publish pin mismatch")
    alternative=generate_feasts(facts)
    out.mkdir(parents=True)
    for n,r in selected.items():
        dst=out/n;dst.parent.mkdir(parents=True,exist_ok=True)
        shutil.copyfile(publish/n,dst)
        if digest(dst)!=r["sha256"]:raise ValueError("Binary copy mismatch")
    data=out/"data";(data/"saints").mkdir(parents=True);(data/"i18n").mkdir()
    (data/"saints/saints-independent.tsv").write_bytes(alternative)
    en=["# Independent fixed-feast translations; review only."]
    for r in sorted(facts["entries"],key=lambda r:r["date"]):
        en.append("|".join(("saint",r["date"],"",r["titleEl"],r["titleEn"],r["textEn"])))
    (data/"i18n/en-independent.tsv").write_text("\n".join(en)+"\n",encoding="utf-8",newline="\n")
    write(out/"REVIEW-ONLY.json",{"purpose":"limited-internal-installer-test-only","publicReleaseApproved":False,
        "fixedFeasts":9,"legacyContentIncluded":False,"binaryRightsReviewed":False})
    write(out/"FEAST-PROVENANCE.json",facts)
    check_unlinked(notices)
    shutil.copyfile(notices,out/"THIRD-PARTY-NOTICES-REVIEW.txt")
    exact={p.relative_to(out).as_posix() for p in inventory(out)[0]}
    expected=set(selected)|{"data/saints/saints-independent.tsv","data/i18n/en-independent.tsv","REVIEW-ONLY.json","FEAST-PROVENANCE.json","THIRD-PARTY-NOTICES-REVIEW.txt"}
    if exact!=expected:raise ValueError("Unexpected candidate content")
    return {"purpose":"limited-internal-installer-test-only","publicReleaseApproved":False,"sourceBinaryCount":len(selected),
        "legacyContentIncluded":False,"feastRows":9,"files":[{"path":n,"bytes":(out/n).stat().st_size,"sha256":digest(out/n)} for n in sorted(exact)]}

def main():
    p=argparse.ArgumentParser(description=__doc__)
    for n in ("publish","inventory","facts","notices","out","report"):p.add_argument("--"+n,type=Path,required=True)
    a=p.parse_args()
    result=stage(a.publish,load(a.inventory.read_bytes()),load(a.facts.read_bytes()),a.notices,a.out)
    write(a.report,result)
    print("Limited candidate staged:",len(result["files"]),"files, 9 fixed feasts, no legacy data")
if __name__=="__main__":main()
