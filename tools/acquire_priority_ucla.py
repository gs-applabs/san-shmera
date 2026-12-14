"""One documented UCLA IIIF item, explicit CC BY 4.0, review only."""
import argparse
import io
import json
import re
import urllib.parse
from pathlib import Path
from PIL import Image, ImageOps
from acquire_alternative_sources import Client, HOSTS
from build_priority_nara_profile import load_nara
from replace_final_nine_images import read_prior
from replace_priority_images_review import sha, stage
from acquire_priority_official_archives import lossless

ARK = "ark:/21198/zz0002pwnh"
MANIFEST = "https://iiif.library.ucla.edu/ark%3A%2F21198%2Fzz0002pwnh/manifest"
ITEM = "https://digital.library.ucla.edu/catalog/" + ARK
LICENSE = "https://creativecommons.org/licenses/by/4.0/"
TARGET = "data/images/photos/people/01-16-d-2014-e4955e.webp"

def strings(value):
    if isinstance(value,str):
        return [value]
    if isinstance(value,list):
        return [s for x in value for s in strings(x)]
    if isinstance(value,dict):
        return [s for x in value.values() for s in strings(x)]
    return []

def require(condition,reason):
    if not condition: raise ValueError(reason)

def normalized(value):
    return " ".join(" ".join(strings(value)).casefold().split())

def license_uri(value):
    return any(s.rstrip("/") in ("https://creativecommons.org/licenses/by/4.0",
                                   "http://creativecommons.org/licenses/by/4.0")
               for s in strings(value))

def confirm(m):
    require(isinstance(m,dict),"Manifest not object")
    ident = m.get("id",m.get("@id",""))
    require(isinstance(ident,str) and urllib.parse.unquote(ident)==urllib.parse.unquote(MANIFEST),
            "Wrong manifest identity")
    # Require explicit license on the actual item, not on unrelated collection metadata.
    require(license_uri(m.get("rights")) or license_uri(m.get("license")),"Explicit item CC BY 4.0 absent")
    desc = normalized([m.get("label"),m.get("metadata"),m.get("description"),m.get("summary"),m.get("attribution"),m.get("requiredStatement")])
    require("onoda" in desc and "lindsay" in desc and "christine maple" in desc
            and "1975" in desc and ("los angeles times" in desc or "los angeles city" in desc),
            "Exact subject, photographer and date not confirmed")
    if "sequences" in m:
        seq=m["sequences"]
        require(len(seq)==1 and len(seq[0]["canvases"])==1,"Unexpected canvas count")
        c=seq[0]["canvases"][0]
        require(len(c["images"])==1,"Unexpected image count")
        resource=c["images"][0]["resource"]
    else:
        require(len(m["items"])==1 and len(m["items"][0]["items"])==1,"Unexpected canvas/page count")
        ann=m["items"][0]["items"][0]["items"]
        require(len(ann)==1 and ann[0].get("motivation")=="painting","Unexpected annotation")
        resource=ann[0]["body"]
    require(isinstance(resource,dict),"Unexpected image body")
    # A specific contradictory resource license must not be overridden by manifest-level rights.
    for field in ("rights","license"):
        if resource.get(field):
            require(license_uri(resource[field]),"Contradictory image rights")
    services=resource.get("service",[])
    if isinstance(services,dict): services=[services]
    require(len(services)==1,"Ambiguous image service")
    service=services[0].get("id",services[0].get("@id","")).rstrip("/")
    p=urllib.parse.urlsplit(service)
    require(p.scheme=="https" and p.netloc=="iiif.library.ucla.edu"
            and not p.query and not p.fragment
            and re.fullmatch(r"/iiif/[23]/ark:/21198/[A-Za-z0-9]+",urllib.parse.unquote(p.path)),
            "Unexpected IIIF image endpoint")
    # The manifest's service may use the child image ARK; do not guess an image identifier.
    return service+"/full/1200,/0/default.jpg"

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    for n in ("prior","nara","out"):
        parser.add_argument("--"+n,type=Path,required=True)
    a=parser.parse_args()
    base=Path("source-evidence/priority-image-replacement")
    targets=json.loads((base/"targets.json").read_bytes())["targets"]
    pin=json.loads((base/"final-nine.json").read_bytes())["priorArtifact"]
    acquired=load_nara(a.nara,read_prior(a.prior,pin,targets),targets)
    require(len(acquired)==23 and TARGET not in acquired,"Unexpected baseline")
    a.out.mkdir(parents=True,exist_ok=False)
    HOSTS.add("iiif.library.ucla.edu")
    c=Client()
    attempt={"id":ARK,"path":TARGET,"manifestUrl":MANIFEST}
    try:
        raw,kind=c.get(MANIFEST,2*1024*1024)
        require(kind in ("application/json","application/ld+json"),"Manifest not JSON")
        (a.out/"ucla-manifest.json").write_bytes(raw)
        url=confirm(json.loads(raw))
        jpg,kind=c.get(url,4*1024*1024)
        require(kind=="image/jpeg","Unexpected image type")
        with Image.open(io.BytesIO(jpg)) as im:
            require(im.format=="JPEG" and im.width*im.height<=16_000_000,"Unexpected image")
            rgb=ImageOps.exif_transpose(im).convert("RGB")
            dims=list(rgb.size)
            webp=lossless(rgb)
        (a.out/"ucla-onoda.jpg").write_bytes(jpg)
        (a.out/"ucla-onoda.webp").write_bytes(webp)
        source={"caption":"Ο Χίρου Ονόντα με τον δημοτικό σύμβουλο Γκίλμπερτ Λίντσεϊ, Λος Άντζελες, 25 Ιανουαρίου 1975.",
                "credit":"Christine Maple / Los Angeles Times Photographic Collection / UCLA Library; Regents of the University of California",
                "rights":"CC BY 4.0 https://creativecommons.org/licenses/by/4.0/; IIIF scaled JPEG converted to lossless WebP; review only",
                "classification":"ucla-item-cc-by-review-only"}
        e={"provider":"ucla","id":ARK,"objectUrl":ITEM,"manifestUrl":MANIFEST,"imageUrl":url,
           "licenseUrl":LICENSE,"metadataSha256":sha(raw),"originalSha256":sha(jpg),"webpSha256":sha(webp),
           "dimensions":dims,"declaredRights":source["rights"],"publicReleaseApproved":False}
        acquired[TARGET]=(source,webp,e)
        attempt.update(status="retrieved-review-only",**e)
    except (OSError,ValueError,TypeError,KeyError,AttributeError,IndexError) as e:
        attempt.update(status="blocked-or-unavailable",reason=str(e)[:300])
    records=stage(a.out,targets,acquired)
    n=len(acquired)
    report={"purpose":"ucla-item-review-only","actualReviewReplacements":n,"remaining":31-n,
            "originalCorpusChanged":False,"publicReleaseApproved":False,"requests":c.requests,
            "attempt":attempt,"targets":records}
    (a.out/"report.json").write_text(json.dumps(report,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
    print(json.dumps({k:v for k,v in report.items() if k!="targets"},ensure_ascii=True,indent=2))
    if n!=24: raise SystemExit("UCLA acquisition not verified; retained partial report")
if __name__=="__main__": main()
