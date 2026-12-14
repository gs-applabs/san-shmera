"""Acquire specifically matched historical alternatives and stage real WebP replacements.
All outputs are review-only. Original data is never changed.
"""
import argparse,hashlib,io,json,re,zipfile
from pathlib import Path
from PIL import Image,ImageOps
from acquire_alternative_sources import Client,HOSTS,record_json
from pack_media import check_unlinked

def sha(raw):return hashlib.sha256(raw).hexdigest()
def checked_archive(path,pin):
    raw=path.read_bytes()
    if len(raw)!=pin["bytes"] or sha(raw)!=pin["sha256"]:raise ValueError("Pinned artifact mismatch")
    with zipfile.ZipFile(io.BytesIO(raw)) as z:
        if len(z.infolist())>30 or any(i.file_size>2*1024*1024 for i in z.infolist()):raise ValueError("Artifact bounds")
        report=json.loads(z.read("report.json"))
        if report["publicReleaseApproved"] is not False:raise ValueError("Unexpected approval")
        names={r["file"] for r in report["files"]}
        if len(z.infolist())!=len(names)+1 or set(z.namelist())!=names|{"report.json"}:raise ValueError("Artifact membership")
        result={n:z.read(n) for n in names}
        if any(len(result[r["file"]])!=r["bytes"] or sha(result[r["file"]])!=r["sha256"] for r in report["files"]):raise ValueError("Artifact member pin mismatch")
        return result

def convert(jpg):
    if not jpg.startswith(b"\xff\xd8") or not jpg.endswith(b"\xff\xd9"):raise ValueError("Invalid JPEG")
    with Image.open(io.BytesIO(jpg)) as im:
        if im.format!="JPEG" or im.width*im.height>16000000:raise ValueError("Unexpected image")
        rgb=ImageOps.exif_transpose(im).convert("RGB")
        buf=io.BytesIO();rgb.save(buf,format="WEBP",lossless=True);webp=buf.getvalue()
        with Image.open(io.BytesIO(webp)) as check:
            if check.size!=rgb.size or check.convert("RGB").tobytes()!=rgb.tobytes():raise ValueError("Lossless roundtrip failed")
        return webp,list(rgb.size)

def image(c,url):
    raw,kind=c.get(url,4*1024*1024)
    if kind!="image/jpeg":raise ValueError("Unexpected image media type: "+kind)
    return raw

def met(c,s,out):
    ident=s["id"];url=f"https://collectionapi.metmuseum.org/public/collection/v1/objects/{ident}"
    raw,obj=record_json(c,url)
    if obj["objectID"]!=ident or s["expected"].casefold() not in obj["title"].casefold() or obj["isPublicDomain"] is not True:raise ValueError("Item identity or open access status changed")
    media=obj.get("primaryImageSmall") or obj.get("primaryImage")
    if not isinstance(media,str) or not re.fullmatch(r"https://(?:images|collectionapi)\.metmuseum\.org/[^?#]+",media):raise ValueError("No official image")
    (out/"catalogues"/f"met-{ident}.json").write_bytes(raw)
    return image(c,media),media,f"https://www.metmuseum.org/art/collection/search/{ident}",sha(raw)

def linked_record(c,pid):
    if not re.fullmatch(r"[0-9]{5,30}",pid):raise ValueError("Unexpected Linked Art ID")
    raw,kind=c.get("https://data.rijksmuseum.nl/"+pid+"?_profile=la-framed",2*1024*1024)
    if kind not in ("application/json","application/ld+json"):raise ValueError("Unexpected Linked Art media")
    obj=json.loads(raw)
    if obj.get("id")!="https://id.rijksmuseum.nl/"+pid:raise ValueError("Linked Art identity mismatch")
    return raw,obj

def first_id(obj,key):
    vals=obj.get(key,[])
    if not isinstance(vals,list) or len(vals)!=1:raise ValueError("Ambiguous Linked Art "+key)
    value=vals[0]["id"]
    if not re.fullmatch(r"https://id\.rijksmuseum\.nl/[0-9]{5,30}",value):raise ValueError("Invalid Linked Art link")
    return value.rsplit("/",1)[1]

def rijks(c,s,out):
    ident=s["id"];a,obj=linked_record(c,ident)
    if not any(x.get("content")==s["expected"] for x in obj.get("identified_by",[])):raise ValueError("Object number mismatch")
    b,vis=linked_record(c,first_id(obj,"shows"))
    d,dig=linked_record(c,first_id(vis,"digitally_shown_by"))
    combined=b"\n".join((a,b,d))
    # Do not infer open image rights from an unrelated metadata CC0 declaration.
    # Require explicit public-domain designation in the visual/digital record.
    if not re.search(rb"https?://creativecommons\.org/publicdomain/(?:mark|zero)/1\.0/?",b+d):raise ValueError("No explicit image PD/CC0 statement")
    links=[x["id"] for x in dig.get("access_point",[]) if re.fullmatch(r"https://iiif\.micr\.io/[A-Za-z0-9_-]+/full/(?:max|full)/0/default\.jpg",x.get("id",""))]
    if len(links)!=1:raise ValueError("Ambiguous IIIF media")
    media=re.sub(r"/full/(?:max|full)/0/","/full/1024,/0/",links[0])
    for key,raw in (("object",a),("visual",b),("digital",d)):(out/"catalogues"/f"rijks-{ident}-{key}.json").write_bytes(raw)
    return image(c,media),media,"https://id.rijksmuseum.nl/"+ident,sha(combined)

def truman(c,s,out):
    ident=s["id"];url=s["objectUrl"];media=s["media"]
    raw,kind=c.get(url,2*1024*1024)
    if kind!="text/html":raise ValueError("Unexpected catalogue format")
    page=raw.decode("utf-8",errors="strict")
    if ident not in page or s["expected"].casefold() not in page.casefold() or "public domain" not in page.casefold() or media not in page:
        raise ValueError("Exact subject, rights and image link not confirmed")
    (out/"catalogues"/f"truman-{ident}.html").write_bytes(raw)
    return image(c,media),media,url,sha(raw)

def loc(c,s,out,retained):
    ident=s["id"];items=retained[s["artifact"]]
    raw=items[f"loc-{ident}.json"];obj=json.loads(raw);item=obj["item"]
    if not str(item.get("rights_advisory","")).startswith("No known restrictions on publication."):raise ValueError("LOC advisory not sufficient for this review scope")
    media=s["media"]
    links=[f["url"] for r in obj.get("resources",[]) for g in r.get("files",[]) for f in g if f.get("mimetype")=="image/jpeg"]
    if media not in links:raise ValueError("Media not linked by retained exact item")
    (out/"catalogues"/f"loc-{ident}.json").write_bytes(raw)
    if ident=="2014715268":
        jpg=items["loc-2014715268.jpg"]
        if sha(jpg)!="f3023cee24530a8848ae885b713aa175ecd6f87b3c87e3eed5e8db58577a6c60":raise ValueError("Retained photo changed")
    else:jpg=image(c,media)
    return jpg,media,f"https://www.loc.gov/item/{ident}/",sha(raw)

def stage(out,targets,acquired):
    result=[];tsvs={};overlay=out/"overlay"
    for t in targets:
        p=t["path"];source=Path(p);check_unlinked(source)
        if sha(source.read_bytes())!=t["oldSha256"]:raise ValueError("Baseline image changed: "+p)
        name=t["tsv"]
        if name not in tsvs:
            check_unlinked(Path(name));tsvs[name]=Path(name).read_bytes()
        old=t["oldRow"].encode("utf-8")
        if tsvs[name].splitlines().count(old)!=1:raise ValueError("Baseline row mismatch: "+p)
        if p not in acquired:
            result.append({"path":p,"status":"hold-no-replacement","oldSha256":t["oldSha256"]});continue
        s,webp,e=acquired[p]
        fields=t["oldRow"].split("|")
        k=t["pathIndex"]
        if fields[k]!=p.removeprefix("data/images/") or len(fields)!=k+5:raise ValueError("Invalid target schema")
        fields[k+1:]=[s["caption"],s["credit"],s["rights"],e["objectUrl"]]
        if any("|" in f or "\r" in f or "\n" in f for f in fields):raise ValueError("Invalid replacement row")
        new="|".join(fields)
        tsvs[name]=tsvs[name].replace(old,new.encode("utf-8"),1)
        dst=overlay/p;dst.parent.mkdir(parents=True,exist_ok=True);dst.write_bytes(webp)
        result.append({"path":p,"tsv":name,"oldSha256":t["oldSha256"],"newSha256":sha(webp),"oldRow":t["oldRow"],"newRow":new,"status":"actual-review-replacement","classification":s["classification"],"source":e})
    for name,raw in tsvs.items():
        if any(r.get("tsv")==name for r in result):
            dst=overlay/name;dst.parent.mkdir(parents=True,exist_ok=True);dst.write_bytes(raw)
    return result

def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument("--prior-loc",type=Path,required=True);p.add_argument("--prior-deng",type=Path,required=True);p.add_argument("--out",type=Path,required=True);a=p.parse_args()
    m=json.loads(Path("source-evidence/priority-image-replacement/targets.json").read_bytes())
    if m["publicReleaseApproved"] is not False or len(m["targets"])!=31 or len({t["path"] for t in m["targets"]})!=31:raise ValueError("Priority scope changed")
    retained={pin["id"]:checked_archive(path,pin) for pin,path in zip(m["artifacts"],(a.prior_loc,a.prior_deng))}
    a.out.mkdir(parents=True,exist_ok=False);(a.out/"catalogues").mkdir();(a.out/"originals").mkdir()
    HOSTS.update({"collectionapi.metmuseum.org","images.metmuseum.org","tile.loc.gov","data.rijksmuseum.nl","iiif.micr.io","www.trumanlibrary.gov","catalog.archives.gov"})
    clients={provider:Client() for provider in {s['provider'] for s in m['sources']}};acquired={};attempts=[]
    for s in m["sources"]:
        pending=[p for p in s["paths"] if p not in acquired]
        if not pending:continue
        try:
            c=clients[s["provider"]]
            if s["provider"]=="met":jpg,url,item,meta=met(c,s,a.out)
            elif s["provider"]=="rijks":jpg,url,item,meta=rijks(c,s,a.out)
            elif s["provider"]=="loc":jpg,url,item,meta=loc(c,s,a.out,retained)
            elif s["provider"]=="truman":jpg,url,item,meta=truman(c,s,a.out)
            else:raise ValueError("Unknown source")
            webp,dims=convert(jpg)
            if s["id"]=="2014715268":
                webp=retained[15829914198]["loc-2014715268.webp"]
                if sha(webp)!="7183434ca5cd7a3281301a4afab263d0ac6f81896a9c25c211990fec742fb84f":raise ValueError("Retained WebP changed")
                with Image.open(io.BytesIO(jpg)) as aa,Image.open(io.BytesIO(webp)) as bb:
                    if aa.size!=bb.size or aa.convert("RGB").tobytes()!=bb.convert("RGB").tobytes():raise ValueError("Retained pixel mismatch")
            evidence={"provider":s["provider"],"id":s["id"],"objectUrl":item,"imageUrl":url,"metadataSha256":meta,"originalSha256":sha(jpg),"webpSha256":sha(webp),"dimensions":dims,"declaredRights":s["rights"]}
            (a.out/"originals"/f'{s["provider"]}-{s["id"]}.jpg').write_bytes(jpg)
            for path in pending:acquired[path]=(s,webp,evidence)
            attempts.append({"id":s["id"],"status":"retrieved","paths":pending,**evidence})
        except (OSError,ValueError,KeyError,TypeError,AttributeError) as e:
            attempts.append({"id":s["id"],"status":"blocked-or-unavailable","paths":pending,"reason":str(e)[:300]})
    records=stage(a.out,m["targets"],acquired)
    n=sum(r["status"]=="actual-review-replacement" for r in records)
    report={"purpose":m["purpose"],"publicReleaseApproved":False,"originalCorpusChanged":False,"targetCount":31,"actualReviewReplacements":n,"remaining":31-n,"publicRightsApproved":0,"requests":sum(c.requests for c in clients.values()),"attempts":attempts,"targets":records}
    (a.out/"report.json").write_text(json.dumps(report,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
    print(json.dumps({k:v for k,v in report.items() if k!="targets"},ensure_ascii=True,indent=2))
    if n<2:raise SystemExit("Pinned actual review replacements missing")
if __name__=="__main__":main()
