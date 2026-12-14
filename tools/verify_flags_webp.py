"""Check both promoted flag resources against pinned legacy PNG bytes."""
import hashlib
import io
import json
from pathlib import Path
import subprocess
import argparse
from PIL import Image
BASE="847813399c1880abd833afa799e715215af87c79"
PINS={"gr":("f30f072806796aabb7e3ca1dd061355c6c000bc883b02e507226f31baaca6a42","4c61a41eea140cfc07cdbb232ffc274835f72b43488f0422c4b6721f84755928"),"cy":("7bfb314310ee57c538b5e93d45fe3b1eadce0d2dac1311c5bf25a2b222917747","0a6375ec2f302c4350716d4203cf3c8a8d94d07466331d4527e8c04fb25c4636")}
def sha(b):return hashlib.sha256(b).hexdigest()
def verify(out):
    root=Path("src/Chronikologio.UI/Flags")
    manifest=json.loads((root/"webp-migration.json").read_bytes())
    if manifest.get("originalCommit")!=BASE or manifest.get("originalsPreservedInGitHistory") is not True:raise ValueError("Flag provenance changed")
    rows={r["region"]:r for r in manifest["flags"]}
    if len(manifest["flags"])!=2 or set(rows)!=set(PINS):raise ValueError("Flag manifest changed")
    out.mkdir(parents=True,exist_ok=False)
    for region,(oldpin,newpin) in PINS.items():
        name=region+".png";target=root/(region+".webp")
        if (root/name).exists() or target.is_symlink():raise ValueError("Unexpected legacy or linked flag")
        old=subprocess.check_output(["git","show",BASE+":"+str((root/name).as_posix())])
        new=target.read_bytes();row=rows[region]
        if sha(old)!=oldpin or sha(new)!=newpin or row["originalSha256"]!=oldpin or row["webpSha256"]!=newpin or row["originalBytes"]!=len(old) or row["webpBytes"]!=len(new) or row["decodedRgbaEqual"] is not True:raise ValueError("Flag integrity mismatch")
        with Image.open(io.BytesIO(old)) as a, Image.open(io.BytesIO(new)) as b:
            if a.format!="PNG" or b.format!="WEBP" or a.size!=b.size or a.convert("RGBA").tobytes()!=b.convert("RGBA").tobytes():raise ValueError("Flag pixels changed")
        (out/name).write_bytes(old)
    print("Both promoted flag resources verified against pinned original bytes.")
if __name__=="__main__":
    p=argparse.ArgumentParser(description=__doc__);p.add_argument("--originals",type=Path,required=True);a=p.parse_args();verify(a.originals)
