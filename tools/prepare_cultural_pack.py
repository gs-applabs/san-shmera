"""Create a private development content pack from independently validated sources.
No runtime downloads, no public distribution approval, no private input."""
import hashlib
import json
from pathlib import Path
import shutil
import sys

STAGE=Path("source-staging")
OUT=Path("cultural-data")
SOURCES={
    "EXT-01":("places.csv","memberSha256",128*1024*1024,"Pleiades GIS snapshot","CC BY 3.0","https://pleiades.stoa.org/downloads","Pleiades contributors; Ancient World Mapping Center and Institute for the Study of the Ancient World. Original record provenance preserved. Full contributor review before public redistribution."),
    "EXT-02":("coastline.shp","memberSha256",16*1024*1024,"Natural Earth 1:50m coastline 4.0.0 candidate","Public domain","https://www.naturalearthdata.com/about/terms-of-use/","Made with Natural Earth. Modern coastline, not ancient borders."),
    "EXT-05":("met.json","sha256",32*1024*1024,"Met Open Access API sample","CC0 (eligible metadata only)","https://www.metmuseum.org/policies/image-resources","The Metropolitan Museum of Art. Object IDs and credit lines preserved. No image bytes included.")
}
def main():
    report=json.loads((STAGE/"report.json").read_text(encoding="utf-8"))
    results=json.loads((STAGE/"validation.json").read_text(encoding="utf-8-sig"))
    OUT.mkdir(exist_ok=True)
    records=[]
    for ident,(name,key,limit,label,license,terms,credit) in SOURCES.items():
        s=report["sources"].get(ident,{})
        if results.get(ident)!=True or s.get("status")!="staged-unreviewed":continue
        src=STAGE/name
        if not src.is_file() or src.stat().st_size>limit:raise ValueError("Missing or oversized validated source")
        data=src.read_bytes();digest=hashlib.sha256(data).hexdigest()
        if digest!=s.get(key):raise ValueError("Staged bytes changed: "+ident)
        # GitHub blob size limit; omit oversized CSV from repository commit while still producing pack.
        (OUT/name).write_bytes(data)
        records.append(dict(sourceId=ident,file=name,sha256=digest,bytes=len(data),sourceUrl=s["url"],label=label,license=license,termsUrl=terms,attribution=credit,archiveSha256=s.get("archiveSha256"),checkedAt=report["checkedAt"]))
    if not records:raise ValueError("No independently validated data")
    manifest={"schemaVersion":1,"purpose":"development-preview","publicReleaseApproved":False,"files":records}
    (OUT/"manifest.json").write_text(json.dumps(manifest,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
    (OUT/"README.md").write_text("# Cultural data — development preview\n\nOnly independently parsed official-source bytes are included. See manifest.json for source, hashes, terms, attribution and timestamp. No public release approval; Pleiades contributor and snapshot review remains required. No image bytes or private data. This pack is outside the legacy installer data tree.\n",encoding="utf-8")
    print(json.dumps(manifest,ensure_ascii=True,indent=2))
if __name__=="__main__":main()
