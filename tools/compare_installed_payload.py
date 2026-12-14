"""Verify installed files against the exact published preview. Upgrade extras are reported, not approved."""
import argparse
import json
from pathlib import Path
from pack_media import inventory
from release_payload import digest
from release_content_scope import write

def collect(root):
    rows={}
    for p in inventory(root)[0]:
        name=p.relative_to(root).as_posix()
        key=name.casefold()
        if key in rows: raise ValueError("Case collision")
        rows[key]={"path":name,"bytes":p.stat().st_size,"sha256":digest(p)}
    return rows

def compare(publish,installed):
    expected=collect(publish);actual=collect(installed)
    if not expected:raise ValueError("Empty published payload")
    missing=sorted(set(expected)-set(actual))
    changed=[expected[k]["path"] for k in sorted(set(expected)&set(actual)) if expected[k]!=actual[k]]
    extras=[actual[k] for k in sorted(set(actual)-set(expected))]
    return {"purpose":"installed-preview-integrity-only","publicReleaseApproved":False,
      "expectedFiles":len(expected),"matchedFiles":len(expected)-len(missing)-len(changed),
      "missing":missing,"changed":changed,"extraFiles":extras,"expectedPins":list(expected.values()),
      "note":"Upgrade extras (including uninstaller and unmanaged user files) are recorded, not cleared."}
def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("--publish",type=Path,required=True);p.add_argument("--installed",type=Path,required=True);p.add_argument("--out",type=Path,required=True)
    a=p.parse_args();result=compare(a.publish,a.installed)
    a.out.parent.mkdir(parents=True,exist_ok=True);write(a.out,result)
    if result["missing"] or result["changed"]:raise SystemExit("Installed payload mismatch")
    print(f"Installed exact payload: {result['matchedFiles']}/{result['expectedFiles']}, {len(result['extraFiles'])} extras recorded")
if __name__=="__main__":main()
