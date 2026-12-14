"""Build two isolated review copies using exact previously acquired WebP bytes.
No network acquisition, no release authorization, no changes to source data.
"""
import argparse, hashlib, json, shutil, zipfile
from pathlib import Path
from replace_final_nine_images import read_prior
from replace_priority_images_review import sha
from pack_media import check_unlinked

def build(source, dest, targets, acquired, museum_only, expected_count=None):
    if dest.exists() or dest.is_symlink():raise ValueError("New output directory required")
    if source.resolve() in dest.resolve().parents or dest.resolve() in source.resolve().parents:raise ValueError("Output must be separate from source")
    selected={p:v for p,v in acquired.items() if not museum_only or v[0]["classification"].startswith("museum-")}
    if len(selected)!=(expected_count if expected_count is not None else (14 if museum_only else 22)):raise ValueError("Unexpected selection")
    known={t["path"].removeprefix("data/"):t for t in targets}
    old_hashes={t["oldSha256"] for t in targets}
    bytsv={}
    for rel,t in known.items():
        p=source/rel;check_unlinked(p)
        if sha(p.read_bytes())!=t["oldSha256"]:raise ValueError("Old bytes changed: "+rel)
        bytsv.setdefault(t["tsv"].removeprefix("data/"),[]).append(t)
    # Reject links and inventory other old byte matches before copying.
    duplicates=[]
    for p in source.rglob("*"):
        check_unlinked(p)
        if p.is_file() and p.suffix.lower()==".webp":
            rel=p.relative_to(source).as_posix()
            if rel not in known and sha(p.read_bytes()) in old_hashes:duplicates.append(rel)
    shutil.copytree(source,dest)
    actions=[];edited={}
    for rel,items in bytsv.items():
        raw=(source/rel).read_bytes();lines=raw.splitlines(keepends=True)
        for t in items:
            old=t["oldRow"].encode();path=t["path"];short=path.removeprefix("data/")
            hits=[i for i,l in enumerate(lines) if l.rstrip(b"\r\n")==old]
            if len(hits)!=1:raise ValueError("Source row changed: "+path)
            i=hits[0];ending=lines[i][len(old):]
            if path in selected:
                s,w,e=selected[path];f=t["oldRow"].split("|")
                f[t["pathIndex"]+1:]=[s["caption"],s["credit"],s["rights"],e["objectUrl"]]
                new="|".join(f).encode();lines[i]=new+ending
                (dest/short).write_bytes(w)
                if sha((dest/short).read_bytes())!=e["webpSha256"]:raise ValueError("Replacement mismatch")
                actions.append({"path":path,"status":"replaced-review-only","newSha256":e["webpSha256"],"source":e})
            else:
                del lines[i];(dest/short).unlink()
                actions.append({"path":path,"status":"excluded-image-only","oldSha256":t["oldSha256"]})
        changed=b"".join(lines);(dest/rel).write_bytes(changed);edited[rel]=changed
    # Search all image catalogues, not just changed ones, for dangling excluded path references.
    excluded={a["path"].removeprefix("data/images/") for a in actions if a["status"]=="excluded-image-only"}
    remaining_refs=[]
    for f in (dest/"images").rglob("*.tsv"):
        for l in f.read_bytes().splitlines():
            for value in l.split(b"|"):
                if value.decode("utf-8",errors="strict") in excluded:remaining_refs.append(f.relative_to(dest).as_posix())
    if remaining_refs:raise ValueError("Excluded image references remain: "+str(remaining_refs))
    # Do not silently delete extra duplicate paths; classify separately for a future decision.
    report={"purpose":"isolated-priority-image-review-only","publicReleaseApproved":False,"originalCorpusChanged":False,"replaced":len(selected),"excluded":len(excluded),"actions":actions,"otherOldByteMatches":duplicates,"all31OriginalPathsAddressed":len(actions)==31}
    if not report["all31OriginalPathsAddressed"]:raise ValueError("Missing target")
    return report,edited

def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument("--prior",type=Path,required=True);p.add_argument("--out",type=Path,required=True);a=p.parse_args()
    base=json.loads(Path("source-evidence/priority-image-replacement/targets.json").read_bytes())
    m=json.loads(Path("source-evidence/priority-image-replacement/final-nine.json").read_bytes())
    targets=base["targets"];acquired=read_prior(a.prior,m["priorArtifact"],targets)
    a.out.mkdir(parents=True,exist_ok=False)
    for name,museum in (("research-22",False),("museum-14",True)):
        report,edited=build(Path("data"),a.out/name/"data",targets,acquired,museum)
        # Keep only review overlay and report as artifact; not the full legacy corpus.
        with zipfile.ZipFile(a.out/(name+".zip"),"x",zipfile.ZIP_DEFLATED) as z:
            for r in report["actions"]:
                if r["status"]=="replaced-review-only":z.write(a.out/name/r["path"],"overlay/"+r["path"])
            for rel,body in edited.items():z.writestr("overlay/data/"+rel,body)
            z.writestr("manifest.json",json.dumps(report,ensure_ascii=False,indent=2)+"\n")
        print(name,report["replaced"],"replaced,",report["excluded"],"excluded; additional old byte matches",len(report["otherOldByteMatches"]))
if __name__=="__main__":main()
