"""Replay the 22 verified actual replacements and retrieve only the remaining nine.
All output is isolated review material. No public release approval.
"""
import argparse,hashlib,io,json,re,zipfile,urllib.parse,html
from pathlib import Path
from PIL import Image,ImageOps
from acquire_alternative_sources import Client,HOSTS,record_json
from replace_priority_images_review import stage,sha

def read_prior(path,pin,targets):
    raw=path.read_bytes()
    if len(raw)!=pin["bytes"] or sha(raw)!=pin["sha256"]:raise ValueError("Prior artifact changed")
    result={}
    with zipfile.ZipFile(io.BytesIO(raw)) as z:
        if len(z.infolist())>100 or len(z.namelist())!=len(set(z.namelist())) or sum(i.file_size for i in z.infolist())>64*1024*1024:raise ValueError("Prior artifact bounds")
        r=json.loads(z.read("report.json"))
        if r["publicReleaseApproved"] is not False or r["originalCorpusChanged"] is not False or r["actualReviewReplacements"]!=22 or len(r["targets"])!=31:raise ValueError("Prior report scope")
        bypath={t["path"]:t for t in targets}
        if len(bypath)!=31 or set(bypath)!={t["path"] for t in r["targets"]}:raise ValueError("Prior targets changed")
        for t in r["targets"]:
            if t["oldSha256"]!=bypath[t["path"]]["oldSha256"]:raise ValueError("Old pin mismatch")
            if t["status"]!="actual-review-replacement":continue
            e=t["source"];webp=z.read("overlay/"+t["path"])
            original=z.read("originals/"+e["provider"]+"-"+str(e["id"])+".jpg")
            if sha(webp)!=t["newSha256"] or sha(webp)!=e["webpSha256"] or sha(original)!=e["originalSha256"]:raise ValueError("Media changed")
            with Image.open(io.BytesIO(original)) as a, Image.open(io.BytesIO(webp)) as b:
                aa=ImageOps.exif_transpose(a).convert("RGB");bb=b.convert("RGB")
                if aa.size!=bb.size or aa.tobytes()!=bb.tobytes():raise ValueError("Prior decoded bytes changed")
            fields=t["newRow"].split("|")
            if z.read("overlay/"+t["tsv"]).splitlines().count(t["newRow"].encode())!=1:raise ValueError("Prior row changed")
            result[t["path"]]=({"caption":fields[-4],"credit":fields[-3],"rights":fields[-2],"classification":t["classification"]},webp,e)
    if len(result)!=22:raise ValueError("Prior replacement count")
    return result

def plain(value):return html.unescape(re.sub(r"<[^>]*>"," ",str(value or ""))).strip()

def retrieve(c,s,out):
    query=urllib.parse.urlencode({"action":"query","titles":s["title"],"prop":"imageinfo","iiprop":"url|sha1|size|mime|extmetadata","format":"json","formatversion":"2"})
    raw,obj=record_json(c,"https://commons.wikimedia.org/w/api.php?"+query)
    pages=obj["query"]["pages"]
    if len(pages)!=1 or pages[0].get("missing") or pages[0]["title"]!=s["title"]:raise ValueError("File title changed")
    p=pages[0];info=p["imageinfo"][0];meta=info["extmetadata"]
    def val(k):return plain(meta.get(k,{}).get("value",""))
    if val("Restrictions") or re.search(r"copyright claims against Wikimedia|third parties have made copyright claims|copyright infringement",val("Credit"),re.I):raise ValueError("Source restrictions or claims")
    if val("LicenseShortName").casefold() not in ("public domain","pd","public domain mark 1.0","pdm") or val("Copyrighted").casefold()!="false":
        raise ValueError("Expected public-domain declaration absent: "+val("LicenseShortName"))
    media=info["url"];mime=info["mime"]
    if mime not in ("image/jpeg","image/png") or not re.fullmatch(r"https://upload\.wikimedia\.org/wikipedia/commons/[a-f0-9]/[a-f0-9]{2}/[^?#]+",media):raise ValueError("Unexpected original media")
    if not (0<info["size"]<=8*1024*1024 and 0<info["width"]*info["height"]<=40_000_000):raise ValueError("Image outside bounded acquisition")
    (out/"catalogues"/(s["id"]+".json")).write_bytes(raw)
    original,kind=c.get(media,8*1024*1024)
    if kind!=mime or len(original)!=info["size"]:raise ValueError("Original length/type mismatch")
    expected=info["sha1"];actual=hashlib.sha1(original).hexdigest()
    if not (expected==actual or (re.fullmatch(r"[a-z0-9]{1,31}",expected) and int(expected,36)==int(actual,16))):raise ValueError("Original SHA1 mismatch")
    with Image.open(io.BytesIO(original)) as im:
        if im.format not in ("JPEG","PNG") or im.size!=(info["width"],info["height"]):raise ValueError("Decoded dimensions mismatch")
        rgb=ImageOps.exif_transpose(im).convert("RGB")
        before=list(rgb.size);rgb.thumbnail((1600,1600),Image.Resampling.LANCZOS)
        buf=io.BytesIO();rgb.save(buf,format="WEBP",lossless=True);webp=buf.getvalue()
        with Image.open(io.BytesIO(webp)) as check:
            if check.size!=rgb.size or check.convert("RGB").tobytes()!=rgb.tobytes():raise ValueError("Lossless WebP roundtrip")
        dims=list(rgb.size)
    (out/"originals"/(s["id"]+(".png" if mime=="image/png" else ".jpg"))).write_bytes(original)
    return webp,{"provider":"commons","id":s["id"],"objectUrl":s["pageUrl"],"imageUrl":media,"pageId":p["pageid"],"metadataSha256":sha(raw),"originalSha1":actual,"originalSha256":sha(original),"webpSha256":sha(webp),"originalDimensions":before,"dimensions":dims,"resized":before!=dims,"declaredRights":s["rights"],"licenseDeclaration":val("LicenseShortName"),"publicReleaseApproved":False}

def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument("--prior",type=Path,required=True);p.add_argument("--out",type=Path,required=True);a=p.parse_args()
    base=json.loads(Path("source-evidence/priority-image-replacement/targets.json").read_bytes())
    m=json.loads(Path("source-evidence/priority-image-replacement/final-nine.json").read_bytes())
    if base["publicReleaseApproved"] is not False or m["publicReleaseApproved"] is not False:raise ValueError("Review only")
    targets=base["targets"]
    acquired=read_prior(a.prior,m["priorArtifact"],targets)
    remaining={t["path"] for t in targets}-set(acquired)
    if remaining!={x for s in m["sources"] for x in s["paths"]} or len(remaining)!=9:raise ValueError("Wrong missing scope")
    a.out.mkdir(parents=True,exist_ok=False);(a.out/"originals").mkdir();(a.out/"catalogues").mkdir()
    HOSTS.update({"commons.wikimedia.org","upload.wikimedia.org"});c=Client();attempts=[]
    for s in m["sources"]:
        try:
            w,e=retrieve(c,s,a.out)
            for path in s["paths"]:acquired[path]=(s,w,e)
            attempts.append({"id":s["id"],"status":"retrieved","paths":s["paths"],**e})
        except (OSError,ValueError,TypeError,KeyError,AttributeError) as e:
            attempts.append({"id":s["id"],"status":"blocked-or-unavailable","paths":s["paths"],"reason":str(e)[:300]})
    records=stage(a.out,targets,acquired)
    n=len(acquired)
    report={"purpose":"priority-image-followup-review-only","publicReleaseApproved":False,"originalCorpusChanged":False,"targetCount":31,"priorReplacements":22,"actualReviewReplacements":n,"remaining":31-n,"publicRightsApproved":0,"requests":c.requests,"attempts":attempts,"targets":records}
    (a.out/"report.json").write_text(json.dumps(report,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
    print(json.dumps({k:v for k,v in report.items() if k!="targets"},ensure_ascii=True,indent=2))
    if n!=31:raise SystemExit("Some priority images still have no replacement; review artifact retained")
if __name__=="__main__":main()
