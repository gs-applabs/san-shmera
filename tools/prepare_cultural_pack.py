"""Create a private development content pack from independently validated sources.
No runtime downloads, no public distribution approval, no private input."""
import hashlib
import json
from pathlib import Path
import argparse
import tempfile

STAGE=Path("source-staging")
OUT=Path("source-staging/cultural-data")
SOURCES={
    "EXT-01":("places.csv","memberSha256",128*1024*1024,"Pleiades GIS snapshot","CC BY 3.0","https://pleiades.stoa.org/downloads","Pleiades contributors; Ancient World Mapping Center and Institute for the Study of the Ancient World. Original record provenance preserved. Full contributor review before public redistribution."),
    "EXT-02":("coastline.shp","memberSha256",16*1024*1024,"Natural Earth 1:50m coastline 4.0.0 candidate","Public domain","https://www.naturalearthdata.com/about/terms-of-use/","Made with Natural Earth. Modern coastline, not ancient borders."),
    "EXT-05":("met.json","sha256",32*1024*1024,"Met Open Access API sample","CC0 (eligible metadata only)","https://www.metmuseum.org/policies/image-resources","The Metropolitan Museum of Art. Object IDs and credit lines preserved. No image bytes included.")
}
def prepare(stage,output):
    stage=Path(stage);output=Path(output)
    if output.exists(): raise ValueError("Refusing to overwrite an existing cultural pack")
    if output.resolve()==Path("cultural-data").resolve(): raise ValueError("Retained cultural-data is immutable during review")
    report=json.loads((stage/"report.json").read_text(encoding="utf-8"))
    results=json.loads((stage/"validation.json").read_text(encoding="utf-8-sig"))
    output.parent.mkdir(parents=True,exist_ok=True)
    records=[]
    with tempfile.TemporaryDirectory(prefix="cultural-review-",dir=output.parent) as temp:
        pack=Path(temp)/"pack";pack.mkdir()
        for ident,(name,key,limit,label,license,terms,credit) in SOURCES.items():
            source=report["sources"].get(ident,{})
            if results.get(ident) is not True or source.get("status")!="staged-unreviewed":continue
            src=stage/name
            if not src.is_file() or src.stat().st_size>limit:raise ValueError("Missing or oversized validated source")
            with src.open("rb") as stream:data=stream.read(limit+1)
            if not data or len(data)>limit:raise ValueError("Invalid staged source length")
            digest=hashlib.sha256(data).hexdigest()
            if digest!=source.get(key):raise ValueError("Staged bytes changed: "+ident)
            (pack/name).write_bytes(data)
            records.append(dict(sourceId=ident,file=name,sha256=digest,bytes=len(data),sourceUrl=source["url"],label=label,license=license,termsUrl=terms,attribution=credit,archiveSha256=source.get("archiveSha256"),checkedAt=report["checkedAt"]))
        if not records:raise ValueError("No independently validated data")
        manifest={"schemaVersion":1,"purpose":"development-preview","publicReleaseApproved":False,"files":records}
        (pack/"manifest.json").write_text(json.dumps(manifest,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
        (pack/"README.md").write_text("# Cultural data — isolated development review\n\nOnly independently parsed official-source bytes are included. See manifest.json for source, hashes, terms, attribution and timestamp. No public release approval; no image bytes or private data. This pack does not overwrite the retained offline snapshot.\n",encoding="utf-8")
        pack.rename(output)
    return manifest

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--stage",type=Path,default=STAGE)
    parser.add_argument("--output",type=Path,default=OUT)
    args=parser.parse_args()
    print(json.dumps(prepare(args.stage,args.output),ensure_ascii=True,indent=2))
if __name__=="__main__":main()
