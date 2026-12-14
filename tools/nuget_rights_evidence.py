"""Offline NuGet redistribution evidence for the actual published dependency graph.
Package declarations and byte matches are evidence, not clearance.
"""
import argparse
import hashlib
import json
from pathlib import Path, PurePosixPath
import re
import xml.etree.ElementTree as ET
import zipfile
from pack_media import check_unlinked

MAX_ARCHIVE=512*1024*1024
MAX_ENTRY=128*1024*1024
MAX_TEXT=2*1024*1024
COMPONENT=re.compile(r"[A-Za-z0-9][A-Za-z0-9_.+\-]{0,255}")

def safe(name):
    if not isinstance(name,str) or not name or "\\" in name or ":" in name or any(ord(c)<32 for c in name):
        raise ValueError("Unsafe member path")
    p=PurePosixPath(name)
    if p.is_absolute() or ".." in p.parts or p.as_posix()!=name or name==".": raise ValueError("Unsafe member path")
    return name

def filehash(path,algorithm="sha256"):
    check_unlinked(path)
    with path.open("rb") as f: return hashlib.file_digest(f,algorithm).hexdigest()

def bounded(z,entry,limit):
    if entry.file_size>limit: raise ValueError("Package entry exceeds bound")
    with z.open(entry) as f:
        b=f.read(limit+1)
    if len(b)!=entry.file_size or len(b)>limit: raise ValueError("Package member length mismatch")
    return b

def sha(b): return hashlib.sha256(b).hexdigest()
def local(tag): return tag.rsplit("}",1)[-1]

def inspect_package(archive, package, version, runtime_paths, publish_index):
    check_unlinked(archive)
    if archive.stat().st_size>MAX_ARCHIVE: raise ValueError("Package exceeds bound")
    row={"id":package,"version":version,"archiveSha256":filehash(archive),"rightsStatus":"not-reviewed",
         "declaredLicense":None,"licenseEvidence":[],"noticeEvidence":[],"runtimeAssets":[]}
    with zipfile.ZipFile(archive) as z:
        members={}
        if len(z.infolist())>100000: raise ValueError("Too many package entries")
        for entry in z.infolist():
            name=safe(entry.filename.rstrip("/") if entry.is_dir() else entry.filename)
            key=name.casefold()
            if key in members: raise ValueError("Case-insensitive duplicate ZIP entry")
            members[key]=entry
        nuspec=[e for e in members.values() if not e.is_dir() and "/" not in e.filename and e.filename.lower().endswith(".nuspec")]
        if len(nuspec)!=1: raise ValueError("Expected one package manifest")
        raw=bounded(z,nuspec[0],MAX_TEXT)
        if b"<!DOCTYPE" in raw.upper() or b"<!ENTITY" in raw.upper() or b"\x00" in raw: raise ValueError("Unsupported manifest XML")
        root=ET.fromstring(raw)
        metadata=[n for n in root if local(n.tag)=="metadata"]
        if len(metadata)!=1: raise ValueError("Invalid metadata")
        fields={}
        for node in metadata[0]:
            key=local(node.tag)
            if key in ("id","version","license","licenseUrl","copyright","authors","requireLicenseAcceptance"):
                if key in fields: raise ValueError("Duplicate manifest field")
                fields[key]=node
        def value(key): return (fields[key].text or "").strip() if key in fields else ""
        if value("id").casefold()!=package.casefold() or value("version").casefold()!=version.casefold():
            raise ValueError("Package identity mismatch")
        row.update(nuspecSha256=sha(raw),authors=value("authors"),copyright=value("copyright"),
                   legacyLicenseUrl=value("licenseUrl"),requireLicenseAcceptance=value("requireLicenseAcceptance"))
        lic=fields.get("license")
        if lic is not None:
            kind=lic.get("type","")
            val=(lic.text or "").strip()
            row["declaredLicense"]={"type":kind,"value":val}
            if kind=="file" and val:
                entry=members.get(safe(val).casefold())
                if entry is None or entry.is_dir(): row["licenseStatus"]="declared-file-missing"
                else:
                    b=bounded(z,entry,MAX_TEXT)
                    row["licenseEvidence"].append({"path":entry.filename,"sha256":sha(b),"bytes":len(b),"text":b.decode("utf-8-sig",errors="replace")})
                    row["licenseStatus"]="file-declaration"
            elif kind=="expression" and val: row["licenseStatus"]="expression-declaration"
            else: row["licenseStatus"]="unsupported-declaration"
        else: row["licenseStatus"]="legacy-url-only" if row["legacyLicenseUrl"] else "missing-declaration"
        for e in members.values():
            if e.is_dir(): continue
            stem=PurePosixPath(e.filename).name.lower()
            if not re.match(r"^(licen[cs]e|copying|notice|third[-_ ]?party|copyright)([._ -]|$)",stem): continue
            if len(row["noticeEvidence"])>=128: raise ValueError("Too many notice candidates")
            if e.file_size>MAX_TEXT:
                row["noticeEvidence"].append({"path":e.filename,"status":"too-large-for-text-review"}); continue
            b=bounded(z,e,MAX_TEXT)
            row["noticeEvidence"].append({"path":e.filename,"bytes":len(b),"sha256":sha(b),"text":b.decode("utf-8-sig",errors="replace")})
        for name in sorted(set(runtime_paths)):
            safe(name)
            if PurePosixPath(name).name=="_._": continue
            entry=members.get(name.casefold())
            if entry is None or entry.is_dir():
                row["runtimeAssets"].append({"packagePath":name,"status":"missing-package-member","publishedCandidates":[]}); continue
            b=bounded(z,entry,MAX_ENTRY); h=sha(b)
            matches=publish_index.get((PurePosixPath(name).name.casefold(),len(b),h),[])
            row["runtimeAssets"].append({"packagePath":name,"sha256":h,"bytes":len(b),
                 "status":"exact-published-byte-candidate" if matches else "not-exactly-matched",
                 "publishedCandidates":matches})
    return row

def audit(deps,assets,publish):
    target=deps["runtimeTarget"]["name"]
    graph=deps["targets"][target]
    package_roots=[Path(p) for p in assets["packageFolders"]]
    publish_index={}
    for path in sorted(publish.rglob("*")):
        check_unlinked(path)
        if not path.is_file() or path.relative_to(publish).parts[0].lower()=="data": continue
        key=(path.name.casefold(),path.stat().st_size,filehash(path))
        publish_index.setdefault(key,[]).append(path.relative_to(publish).as_posix())
    rows=[]
    for key,entry in sorted(graph.items()):
        meta=deps["libraries"][key]
        if meta["type"]!="package": continue
        package,version=key.rsplit("/",1)
        if not COMPONENT.fullmatch(package) or not COMPONENT.fullmatch(version): raise ValueError("Unsafe package identity")
        expected=assets["libraries"].get(key)
        cache_path=Path(package.lower())/version.lower()/(package.lower()+"."+version.lower()+".nupkg")
        archives=[]
        for root in package_roots:
            path=root/cache_path
            if path.is_file():
                for p in (root,root/cache_path.parent.parent,root/cache_path.parent,path): check_unlinked(p)
                archives.append(path)
        base={"id":package,"version":version,"rightsStatus":"not-reviewed"}
        if not archives:
            rows.append(dict(base,licenseStatus="package-archive-unavailable",runtimeAssets=[])); continue
        if len({filehash(p) for p in archives})!=1: raise ValueError("Conflicting package archives")
        archive=archives[0]
        paths=[]
        for group in ("runtime","native","resources","runtimeTargets"):
            paths.extend(entry.get(group,{}))
        row=inspect_package(archive,package,version,paths,publish_index)
        # NuGet content hash from restore is distinct from a measured archive SHA-256.
        row["restoreContentHash"]=(expected or {}).get("sha512")
        row["depsContentHash"]=meta.get("sha512")
        def norm(v): return v.removeprefix("sha512-") if isinstance(v,str) else None
        sidecar=archive.with_name(archive.name+".sha512")
        side=None
        if sidecar.exists():
            check_unlinked(sidecar)
            if sidecar.stat().st_size>4096: raise ValueError("Oversized hash sidecar")
            side=sidecar.read_text(encoding="utf-8-sig").strip()
        row["cacheContentHash"]=side
        hashes=[norm(v) for v in (row["restoreContentHash"],row["depsContentHash"],side) if v]
        row["restoreHashStatus"]="consistent-declarations" if len(hashes)>=2 and len(set(hashes))==1 else "incomplete-or-conflicting"
        rows.append(row)
    if not rows: raise ValueError("No NuGet dependencies in published graph")
    return {"purpose":"nuget-redistribution-evidence-only","publicReleaseApproved":False,"runtimeTarget":target,
       "packageCount":len(rows),"packagesWithLicenseDeclaration":sum(r["licenseStatus"] in ("file-declaration","expression-declaration") for r in rows),
       "matchedRuntimeAssetCount":sum(a["status"]=="exact-published-byte-candidate" for r in rows for a in r["runtimeAssets"]),
       "packages":rows,"limitations":["Package metadata is not proof of licence scope for every bundled component.",
       "Package archive SHA-256 and restore content-hash declarations are separate; no signature verification.",
       "Only the published deps target is inventoried; build tools, framework/runtime installation and vendored source are separate.",
       "Matching package bytes does not settle copyright, notices or distribution permissions."]}

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("--deps",type=Path,required=True);p.add_argument("--assets",type=Path,required=True)
    p.add_argument("--publish",type=Path,required=True);p.add_argument("--out",type=Path,required=True)
    a=p.parse_args()
    for path in (a.deps,a.assets):
        check_unlinked(path)
        if path.stat().st_size>MAX_ENTRY: raise ValueError("Oversized dependency graph")
    result=audit(json.loads(a.deps.read_bytes()),json.loads(a.assets.read_bytes()),a.publish)
    result["depsSha256"]=filehash(a.deps);result["assetsSha256"]=filehash(a.assets)
    a.out.parent.mkdir(parents=True,exist_ok=True)
    with a.out.open("x",encoding="utf-8") as f:json.dump(result,f,indent=2,ensure_ascii=False)
    print("NuGet evidence: %d packages, %d license declarations, %d exact runtime matches; no rights approval"%(result["packageCount"],result["packagesWithLicenseDeclaration"],result["matchedRuntimeAssetCount"]))

if __name__=="__main__":main()
