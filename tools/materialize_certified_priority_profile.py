"""Materialize previously certified priority-image review packages, offline only.

Never edit the original corpus. These packages are not approved for distribution.
"""
import argparse
import json
import shutil
import stat
import tempfile
import zipfile
from pathlib import Path
from build_priority_review_profiles import build
from replace_final_nine_images import read_prior
from verify_priority_review_profiles import digest, inventory, verify_profile
from pack_media import check_unlinked

OUTER_PIN = "3dd7ff66b458e4f06ed668962eec593995417f10a49dab96f3a69fe7f7191d78"
PROFILES = {
    "research-22": (False, 22, "104ba6fa6fac9da7ea75e1a519461a9934a2da18c889e6381fcbfe030562e513"),
    "museum-14": (True, 14, "b6d4da918f8fd535ace3b408ccb1f6dded1bdab54e3d9e002850982006730cee"),
}

def require(condition, message):
    if not condition:
        raise ValueError(message)

def extract_certified(artifact, name, destination, pin=OUTER_PIN, profiles=PROFILES):
    check_unlinked(artifact)
    require(artifact.is_file() and artifact.stat().st_size <= 64*1024*1024, "Artifact bounds")
    require(digest(artifact) == pin, "Outer archive SHA256 mismatch")
    with zipfile.ZipFile(artifact) as z:
        infos = z.infolist()
        names = [i.filename for i in infos]
        expected = {p+".zip" for p in profiles} | {"audit.json"}
        require(len(names) == len(set(names)) and set(names) == expected, "Unexpected outer ZIP membership")
        require(all(not i.is_dir() and not stat.S_ISLNK(i.external_attr >> 16) for i in infos), "Unexpected ZIP entry type")
        require(sum(i.file_size for i in infos) <= 64*1024*1024, "Expanded archive exceeds bound")
        require(z.getinfo("audit.json").file_size <= 1024*1024, "Oversized audit")
        audit = json.loads(z.read("audit.json"))
        require(audit.get("purpose") == "independent-offline-byte-audit"
                and audit.get("publicReleaseApproved") is False
                and audit.get("originalCorpusChanged") is False, "Audit is not review-only")
        rows = audit.get("profiles", [])
        require(len(rows) == len(profiles) and {row["profile"] for row in rows} == set(profiles), "Audit profile mismatch")
        for row in rows:
            _, count, expected_hash = profiles[row["profile"]]
            require(row["replaced"] == count and row["excluded"] == 31-count
                    and row["archiveSha256"] == expected_hash
                    and row["publicReleaseApproved"] is False
                    and row["archiveBytes"] == z.getinfo(row["profile"]+".zip").file_size,
                    "Audit pin mismatch")
        member = name+".zip"
        with z.open(member) as src, destination.open("xb") as dst:
            shutil.copyfileobj(src,dst)
    require(digest(destination) == profiles[name][2], "Inner ZIP SHA256 mismatch")

def apply(repo, prior, artifact, name, out):
    repo = repo.resolve(strict=True)
    source = repo/"data"
    check_unlinked(source)
    require(source.is_dir(), "Original data folder missing")
    require(not out.exists() and not out.is_symlink(), "Output must not exist")
    parent = out.parent.resolve(strict=True)
    out = parent/out.name
    require(out != repo and repo not in out.parents and out not in repo.parents,
            "Output must be outside repository")
    check_unlinked(prior)
    base = repo/"source-evidence/priority-image-replacement"
    targets = json.loads((base/"targets.json").read_bytes())["targets"]
    manifest = json.loads((base/"final-nine.json").read_bytes())
    require(manifest["publicReleaseApproved"] is False, "Unexpected approval")
    acquired = read_prior(prior,manifest["priorArtifact"],targets)
    museum,count,_ = PROFILES[name]
    baseline = inventory(source)
    # A private temporary directory on the destination volume makes failure non-destructive.
    with tempfile.TemporaryDirectory(prefix=".priority-review-",dir=parent) as tmp:
        root = Path(tmp)
        extract_certified(artifact,name,root/(name+".zip"))
        build(source,root/name/"data",targets,acquired,museum,expected_count=count)
        result = verify_profile(source,root,name,targets,acquired,baseline,museum,expected_count=count)
        require(inventory(source)==baseline, "Original data changed")
        result["purpose"]="local-review-copy-only"
        result["originalCorpusChanged"]=False
        result["outerArtifactSha256"]=OUTER_PIN
        (root/name/"audit.json").write_text(json.dumps(result,indent=2)+"\n",encoding="utf-8")
        shutil.copyfile(root/(name+".zip"),root/name/(name+".zip"))
        # Reserve a brand-new output before moving files; never overwrite a user directory.
        out.mkdir(exist_ok=False)
        try:
            for p in (root/name).iterdir():
                p.rename(out/p.name)
        except Exception:
            # Keep partial output for inspection rather than deleting an unexpected path.
            raise
    print(json.dumps(result,indent=2))
    return result

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("--repo",type=Path,default=Path("."))
    p.add_argument("--prior",type=Path,required=True)
    p.add_argument("--artifact",type=Path,required=True)
    p.add_argument("--profile",choices=sorted(PROFILES),required=True)
    p.add_argument("--out",type=Path,required=True)
    a=p.parse_args()
    apply(a.repo,a.prior,a.artifact,a.profile,a.out)

if __name__=="__main__": main()
