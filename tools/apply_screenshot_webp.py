"""Apply only the fourteen documented screenshot conversions in a disposable checkout.
Requires exact decoded equality and an explicit allowlist of reference files."""
import argparse
import hashlib
import json
from pathlib import Path
import re
from stage_webp_migration import plan,convert,sha
from audit_asset_formats import git

REFERENCES={"README.md","docs/SHOWCASE.md","docs/product-snapshots/README.md"}
AUDIT_ONLY={"tools/apply_screenshot_webp.py"}
EXPECTED={
"details-dark-0325.png":"641df2c227eb88d473490515d5902d84bae2719b19a37a337311bcd98ed31e0b",
"details-dark-0709.png":"7cf53f086804115a4bb470e6020a3a658651f3f91ef456a2ca05b125d56d1e8a",
"details-dark-1206.png":"0eb80f95ac1da97a2afd4b9dd503e630ba18fda2aab457d1bc0850888f93d64e",
"details-light-0325.png":"b255b2cdcbe6e337bee18d3c80462db3dd2a0920dcb189a2a629fa7b307d4dae",
"details-light-0709.png":"028d99d06fa6a327f24e069c8680c6c1e938468232352cf7a130cb1316364158",
"details-light-1206.png":"84d5df5b19769e8ff9212756e9257396bc95aa4f0a77abbda6eea14b411a5a4e",
"panel-dark-0325.png":"2b1c89995da12d0ddcd00179070376300e160a161aca9564ecccb7ea0c1ec666",
"panel-dark-0709.png":"03df5636b128b45597e6f99796caeeb33cb8c80de3f439e114a6cefebb54975b",
"panel-dark-1206.png":"203b442410a9a1c37fc669af1bfca40c0819149639eefce373c8669521543b60",
"panel-light-0325.png":"50208da9452e60d98cbcb50a5e83eddecbe077190fb4a7cf7279c53d112ed9dc",
"panel-light-0709.png":"7d204001d3f994ef17909989c1d78bcd20e2a6251ad22128d2f3d987492030cc",
"panel-light-1206.png":"aa03c640676c87d4a35688ece414471812b94d7b4d985987a936581a9c03dc18",
"window-day-dark.png":"76fbe8ff6d72c0d7d8c272f56ed8eb98a6b9308a65c0a831f4cfc28d6e422f4e",
"window-day-light.png":"45d7d3a8e5a17b1327b9e097a366ffc30f958f548315ea23c9247eb13c457837"}

def apply(root,stage):
    root=root.resolve();stage=stage.resolve()
    rows=json.loads((stage/"manifest.json").read_text(encoding="utf-8"))["files"]
    selected={Path(r["source"]).name:r for r in rows if r["source"].startswith("docs/product-snapshots/")}
    if set(selected)!=set(EXPECTED):raise ValueError("Unexpected screenshot set")
    # Validate entire batch before making any change.
    prepared=[]
    for name,expected in EXPECTED.items():
        row=selected[name];source=root/"docs/product-snapshots"/name
        target=source.with_suffix(".webp")
        original=source.read_bytes()
        if sha(original)!=expected or target.exists() or row.get("status")!="staged-lossless" or not set(row["references"])<=REFERENCES|AUDIT_ONLY:
            raise ValueError("Unexpected original or reference: "+name)
        candidate=(stage/row["candidate"]).read_bytes()
        actual,_,_=convert(original)
        if candidate!=actual or sha(candidate)!=row["candidateSha256"]:raise ValueError("Candidate bytes changed")
        prepared.append((source,target,candidate,row))
    modified={}
    for name in REFERENCES:
        p=root/name;old=p.read_bytes()
        updated=old
        for source,target,_,_ in prepared:updated=updated.replace(source.name.encode(),target.name.encode())
        if old!=updated:modified[p]=updated
    if not {root/"docs/SHOWCASE.md",root/"docs/product-snapshots/README.md"}<=modified.keys():raise ValueError("Expected screenshot index and showcase references")
    for source,target,candidate,_ in prepared:target.write_bytes(candidate)
    for p,updated in modified.items():p.write_bytes(updated)
    for source,_,_,_ in prepared:source.unlink()
    record={"purpose":"lossless-screenshot-migration","originalCommit":"6d197ad5b88fe62fe48adb0092a1bd7f94117de1","originalsPreservedInGitHistory":True,"files":[r for _,_,_,r in prepared]}
    (root/"docs/product-snapshots/webp-migration.json").write_text(json.dumps(record,indent=2,ensure_ascii=False)+"\n",encoding="utf-8")
    print(f"Migrated 14 screenshots with exact decoded equality and updated {len(modified)} reference files.")
def verify(root):
    """Verify promoted WebP against pinned original PNGs in Git history, not against itself."""
    import io
    import subprocess
    from PIL import Image
    root=root.resolve()
    folder=root/"docs/product-snapshots"
    record=json.loads((folder/"webp-migration.json").read_text(encoding="utf-8"))
    if record.get("originalCommit")!="6d197ad5b88fe62fe48adb0092a1bd7f94117de1" or record.get("originalsPreservedInGitHistory") is not True:
        raise ValueError("Invalid migration provenance")
    rows={Path(r["source"]).name:r for r in record["files"]}
    if len(record["files"])!=14 or set(rows)!=set(EXPECTED):raise ValueError("Unexpected screenshot manifest")
    oldbytes=newbytes=0
    for name,expected in EXPECTED.items():
        row=rows[name]
        oldpath="docs/product-snapshots/"+name
        newpath=str(Path(oldpath).with_suffix(".webp").as_posix())
        if row["source"]!=oldpath or row["candidate"]!=newpath or row["rgbaVerified"] is not True:raise ValueError("Invalid migration mapping")
        if (root/oldpath).exists():raise ValueError("Duplicate legacy screenshot remains")
        target=root/newpath
        if target.is_symlink() or not target.is_file():raise ValueError("Missing or linked WebP")
        old=subprocess.check_output(["git","-C",str(root),"show",record["originalCommit"]+":"+oldpath])
        new=target.read_bytes()
        if sha(old)!=expected or sha(new)!=row["candidateSha256"] or len(new)!=row["candidateBytes"] or len(old)!=row["originalBytes"]:raise ValueError("Screenshot hash mismatch")
        with Image.open(io.BytesIO(old)) as a, Image.open(io.BytesIO(new)) as b:
            if a.format!="PNG" or b.format!="WEBP" or a.size!=b.size or a.convert("RGBA").tobytes()!=b.convert("RGBA").tobytes():
                raise ValueError("Screenshot decoded pixels changed")
        for p in REFERENCES:
            data=(root/p).read_bytes()
            if name.encode() in data:raise ValueError("Stale screenshot reference in "+p)
        for p in ("docs/SHOWCASE.md","docs/product-snapshots/README.md"):
            if Path(newpath).name.encode() not in (root/p).read_bytes():raise ValueError("Missing screenshot reference")
        oldbytes+=len(old);newbytes+=len(new)
    print(json.dumps({"verified":14,"originalBytes":oldbytes,"webpBytes":newbytes,"reductionBytes":oldbytes-newbytes},indent=2))

if __name__=="__main__":
    p=argparse.ArgumentParser(description=__doc__);p.add_argument("--root",type=Path,default=Path("."));p.add_argument("--stage",type=Path);p.add_argument("--verify-only",action="store_true");a=p.parse_args()
    if a.verify_only:verify(a.root)
    elif a.stage:apply(a.root,a.stage)
    else:p.error("--stage or --verify-only required")
