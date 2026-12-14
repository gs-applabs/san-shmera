"""Acquire three pending image paths from official archives, review only."""
import argparse
import io
import json
import re
import urllib.parse
from pathlib import Path
from PIL import Image, ImageOps
from acquire_alternative_sources import Client, HOSTS
from acquire_priority_nara import Page
from build_priority_nara_profile import load_nara
from replace_final_nine_images import read_prior
from replace_priority_images_review import sha, stage
from build_priority_review_profiles import build
from verify_priority_review_profiles import inventory, verify_profile
import zipfile

NIXON_ITEM = "https://www.nixonlibrary.gov/research/almanac/october-28-1971"
NIXON_RIGHTS = "https://www.nixonlibrary.gov/finding-aids/white-house-photo-office-collection"
NIXON_MEDIA = "https://www.nixonlibrary.gov/sites/default/files/forresearchers/find/av/whpo_cs/37-whpo-7658-cs.jpg"
NAVY_ITEM = "https://www.history.navy.mil/our-collections/photography/numerical-list-of-images/nhhc-series/nh-series/SC-252000/SC-252952.html"
NAVY_RIGHTS = "https://www.history.navy.mil/privacy-policy.html"
TITO = ["data/images/photos/people/05-04-d-1980-5b76f4.webp",
        "data/images/photos/people/05-07-b-1892-86c024.webp"]
DOENITZ = ["data/images/photos/people/09-16-b-1891-57b5e8.webp"]

def get_html(c, url, out, name):
    body, kind = c.get(url, 4*1024*1024)
    if kind != "text/html":
        raise ValueError("Expected HTML")
    (out/name).write_bytes(body)
    return body

def lossless(rgb):
    stream = io.BytesIO()
    rgb.save(stream, format="WEBP", lossless=True)
    data = stream.getvalue()
    with Image.open(io.BytesIO(data)) as check:
        if check.size != rgb.size or check.convert("RGB").tobytes() != rgb.tobytes():
            raise ValueError("Lossless roundtrip failed")
    return data

def confirm_nixon(rights, item):
    a, b = Page(rights), Page(item)
    if "work product of government employees and therefore not subject to copyright restrictions" not in a.words():
        raise ValueError("Nixon collection policy absent")
    words = b.words()
    if not re.search(r"roll whpo-7658.*?moore, robert.*?whpo-7658-28, president nixon and president of the socialist federal republic of yugoslavia josip broz tito smiling toward one another", words):
        raise ValueError("Exact WHPO roll/frame caption absent")
    if not any(urllib.parse.urljoin(NIXON_ITEM, link) == NIXON_MEDIA for link in b.links):
        raise ValueError("Exact contact sheet not linked")

def crop_tito(raw):
    with Image.open(io.BytesIO(raw)) as im:
        if im.format != "JPEG" or im.width * im.height > 80_000_000:
            raise ValueError(f"Unexpected contact sheet format={im.format} dimensions={im.size}")
        rgb = ImageOps.exif_transpose(im).convert("RGB")
        w, h = rgb.size
        # The official displayed sheet was visually inspected at 725x1000.
        # Frame 28 is the first frame in row six. Keep inside the image area.
        if w < 725 or h < 1000 or abs(w/h - .725) > .003:
            raise ValueError(f"Unexpected contact sheet geometry {w}x{h}; reinspection required")
        box = tuple(round(v*s) for v,s in zip((40,675,166,761),(w/725,h/1000,w/725,h/1000)))
        return rgb.crop(box), list(box), [w,h]

def nixon(c, out):
    rights = get_html(c,NIXON_RIGHTS,out,"nixon-rights.html")
    item = get_html(c,NIXON_ITEM,out,"nixon-item.html")
    confirm_nixon(rights,item)
    raw, kind = c.get(NIXON_MEDIA,8*1024*1024)
    if kind != "image/jpeg":
        raise ValueError("Contact sheet not JPEG")
    # Retain exact received bytes before attempting the bounded decode or crop.
    (out/"nixon-contact-sheet.jpg").write_bytes(raw)
    with Image.open(io.BytesIO(raw)) as im:
        print(json.dumps({"contactSheetSha256":sha(raw),"format":im.format,"dimensions":list(im.size)}))
    rgb, box, dims = crop_tito(raw)
    webp = lossless(rgb)
    (out/"nixon-frame-28.webp").write_bytes(webp)
    source = {"caption":"Ο Γιόσιπ Μπροζ Τίτο και ο Ρίτσαρντ Νίξον στην τελετή υποδοχής, 28 Οκτωβρίου 1971· απόσπασμα του αρχειακού φύλλου επαφών, καρέ 28.",
              "credit":"Robert Moore, White House Photo Office, WHPO-7658-28; Richard Nixon Presidential Library",
              "rights":"Official US government photograph; collection policy and exact photographer documented; territorial review pending",
              "classification":"nixon-federal-contact-sheet-review-only"}
    evidence = {"provider":"nixon","id":"WHPO-7658-28","objectUrl":NIXON_ITEM,
                "imageUrl":NIXON_MEDIA,"rightsUrl":NIXON_RIGHTS,"metadataSha256":sha(item),
                "rightsSha256":sha(rights),"originalSha256":sha(raw),"webpSha256":sha(webp),
                "originalDimensions":dims,"cropBox":box,"dimensions":list(rgb.size),
                "derivative":"crop of contact sheet, not original negative; no upscaling",
                "declaredRights":source["rights"],"publicReleaseApproved":False}
    return source,webp,evidence

class Downloads(Page):
    def __init__(self, raw):
        self.href = None
        self.label = []
        self.downloads = []
        super().__init__(raw)
    def handle_starttag(self, tag, attrs):
        super().handle_starttag(tag,attrs)
        if tag == "a":
            self.href = dict(attrs).get("href")
            self.label = []
    def handle_data(self, data):
        super().handle_data(data)
        if self.href:
            self.label.append(data)
    def handle_endtag(self, tag):
        if tag == "a":
            if self.href:
                self.downloads.append((self.href," ".join(" ".join(self.label).split()).casefold()))
            self.href = None
            self.label = []

def navy_media(rights, item):
    a,b = Page(rights),Downloads(item)
    if "all information on this site is in the public domain and may be distributed or copied unless otherwise specified" not in a.words():
        raise ValueError("Navy site policy absent")
    words = b.words()
    if "admiral karl doenitz is sworn in as a witness" not in words or "sc 252952" not in words or not re.search(r"copyright owner:\s*national archives",words):
        raise ValueError("Exact Navy subject or archive credit absent")
    choices = set()
    for href,label in b.downloads:
        if re.search(r"\bmed\b",label) and "jpeg" in label:
            url = urllib.parse.urljoin(NAVY_ITEM,href)
            p = urllib.parse.urlsplit(url)
            if p.scheme == "https" and p.hostname == "www.history.navy.mil" and p.path.startswith("/content/dam/") and not p.query and not p.fragment:
                choices.add(url)
    if len(choices) != 1:
        raise ValueError("Ambiguous Navy medium download")
    return choices.pop()

def navy(c,out):
    rights = get_html(c,NAVY_RIGHTS,out,"navy-rights.html")
    item = get_html(c,NAVY_ITEM,out,"navy-item.html")
    url = navy_media(rights,item)
    raw,kind = c.get(url,4*1024*1024)
    if kind != "image/jpeg":
        raise ValueError("Unexpected Navy image type")
    with Image.open(io.BytesIO(raw)) as im:
        if im.format != "JPEG" or im.width*im.height > 16_000_000:
            raise ValueError("Unexpected Navy image")
        rgb = ImageOps.exif_transpose(im).convert("RGB")
        webp = lossless(rgb)
        dims = list(rgb.size)
    (out/"navy-SC252952.jpg").write_bytes(raw)
    (out/"navy-SC252952.webp").write_bytes(webp)
    source = {"caption":"Ο Καρλ Ντένιτς ως μάρτυρας στη δίκη της Νυρεμβέργης, 29 Αυγούστου 1946.",
              "credit":"Naval History and Heritage Command; National Archives, SC 252952",
              "rights":"NHHC public-domain default, exact item credits National Archives; item-level and territorial review pending",
              "classification":"navy-archive-advisory-review-only"}
    evidence = {"provider":"navy","id":"SC252952","objectUrl":NAVY_ITEM,"imageUrl":url,
                "rightsUrl":NAVY_RIGHTS,"metadataSha256":sha(item),"rightsSha256":sha(rights),
                "originalSha256":sha(raw),"webpSha256":sha(webp),"dimensions":dims,
                "declaredRights":source["rights"],"publicReleaseApproved":False}
    return source,webp,evidence

def main():
    p=argparse.ArgumentParser(description=__doc__)
    for name in ("prior","nara","out"):
        p.add_argument("--"+name,type=Path,required=True)
    a=p.parse_args()
    base=Path("source-evidence/priority-image-replacement")
    targets=json.loads((base/"targets.json").read_bytes())["targets"]
    pin=json.loads((base/"final-nine.json").read_bytes())["priorArtifact"]
    acquired=load_nara(a.nara,read_prior(a.prior,pin,targets),targets)
    if len(acquired)!=23 or set(TITO+DOENITZ)&set(acquired):
        raise ValueError("Unexpected baseline")
    a.out.mkdir(parents=True,exist_ok=False)
    HOSTS.update({"www.nixonlibrary.gov","www.history.navy.mil"})
    attempts=[]
    # The Navy route failed certificate validation. Do not retry it or disable TLS verification.
    attempts.append({"id":"doenitz","paths":DOENITZ,"status":"held-prior-tls-failure","requests":0,"reason":"Run 47336768664 certificate verification failed"})
    for name,paths,fn in (("tito",TITO,nixon),):
        c=Client()
        try:
            s,w,e=fn(c,a.out)
            for path in paths: acquired[path]=(s,w,e)
            attempts.append({"id":name,"paths":paths,"status":"retrieved-review-only","requests":c.requests,**e})
        except (OSError,ValueError,TypeError,KeyError,AttributeError) as e:
            attempts.append({"id":name,"paths":paths,"status":"blocked-or-unavailable","requests":c.requests,"reason":str(e)[:300]})
    records=stage(a.out,targets,acquired)
    n=len(acquired)
    report={"purpose":"official-archives-review-only","publicReleaseApproved":False,
            "originalCorpusChanged":False,"actualReviewReplacements":n,"remaining":31-n,
            "attempts":attempts,"targets":records}
    (a.out/"report.json").write_text(json.dumps(report,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
    print(json.dumps({k:v for k,v in report.items() if k!="targets"},ensure_ascii=True,indent=2))
    if n==23: raise SystemExit("No newly acquired replacement")
    name="research-"+str(n)
    source=Path("data")
    baseline=inventory(source)
    profile,edited=build(source,a.out/name/"data",targets,acquired,False,expected_count=n)
    with zipfile.ZipFile(a.out/(name+".zip"),"x",zipfile.ZIP_DEFLATED) as z:
        for record in profile["actions"]:
            if record["status"]=="replaced-review-only":
                z.write(a.out/name/record["path"],"overlay/"+record["path"])
        for rel,body in edited.items(): z.writestr("overlay/data/"+rel,body)
        z.writestr("manifest.json",json.dumps(profile,ensure_ascii=False,indent=2)+"\n")
    audit=verify_profile(source,a.out,name,targets,acquired,baseline,False,expected_count=n)
    if inventory(source)!=baseline: raise ValueError("Source changed")
    (a.out/"audit.json").write_text(json.dumps(audit,indent=2)+"\n",encoding="utf-8")
    print(json.dumps(audit,indent=2))
    if n!=25: raise SystemExit("Tito paths remain unresolved; partial artifacts retained")

if __name__=="__main__": main()
