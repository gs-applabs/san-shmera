"""Convert only the two pinned national flag thumbnails; preserve raw decoded samples.
The unspecified PNG transfer curve is not guessed to be legally/visually authoritative.
Promotion requires actual old/new WinForms rendering equality on Windows."""
import argparse
import hashlib
import io
import json
from pathlib import Path
from PIL import Image

EXPECTED={
    "gr": "f30f072806796aabb7e3ca1dd061355c6c000bc883b02e507226f31baaca6a42",
    "cy": "7bfb314310ee57c538b5e93d45fe3b1eadce0d2dac1311c5bf25a2b222917747"}
BASE="847813399c1880abd833afa799e715215af87c79"
def sha(raw):return hashlib.sha256(raw).hexdigest()
def convert(root,originals):
    folder=root/"src/Chronikologio.UI/Flags"
    originals.mkdir(parents=True,exist_ok=False)
    rows=[]
    for region,expected in EXPECTED.items():
        path=folder/(region+".png");dest=folder/(region+".webp")
        raw=path.read_bytes()
        if sha(raw)!=expected or dest.exists():raise ValueError("Flag original mismatch or destination exists")
        with Image.open(io.BytesIO(raw)) as im:
            if im.format!="PNG" or im.size!=(1280,854) or getattr(im,"n_frames",1)!=1 or im.mode not in ("P","RGBA"):raise ValueError("Unexpected original")
            chroma=im.info.get("chromaticity")
            if chroma is None or any(abs(a-b)>0.00001 for a,b in zip(chroma,(0.3127,0.329,0.64,0.33,0.3,0.6,0.15,0.06),strict=True)) or any(k in im.info for k in ("gamma","srgb","icc_profile")):
                raise ValueError("Unexpected original color declaration")
            rgba=im.convert("RGBA")
            stream=io.BytesIO();rgba.save(stream,format="WEBP",lossless=True,exact=True,method=6)
            converted=stream.getvalue()
            with Image.open(io.BytesIO(converted)) as result:
                if result.format!="WEBP" or result.size!=im.size or result.convert("RGBA").tobytes()!=rgba.tobytes():raise ValueError("Decoded samples changed")
            metadata={k:v for k,v in im.info.items() if isinstance(v,(str,int,float,tuple)) and k!="transparency"}
            rows.append({"region":region,"originalSha256":expected,"originalBytes":len(raw),"webpSha256":sha(converted),"webpBytes":len(converted),"width":im.width,"height":im.height,"originalMetadata":metadata,"decodedRgbaEqual":True})
        (originals/path.name).write_bytes(raw)
        dest.write_bytes(converted)
    for region in EXPECTED:(folder/(region+".png")).unlink()
    record={"originalCommit":BASE,"originalsPreservedInGitHistory":True,"publicReleaseApproved":False,"colorPolicy":"Original declares sRGB primaries without a transfer curve. Preserve exact RGBA; compare actual legacy GDI rendering against existing WebP decoder before promotion.","flags":rows}
    (folder/"webp-migration.json").write_text(json.dumps(record,indent=2,ensure_ascii=False)+"\n",encoding="utf-8")
    credits=folder/"CREDITS.md"
    content=credits.read_text(encoding="utf-8")
    credits.write_text(content.replace("PNG renderings","lossless WebP derivatives of PNG renderings").replace("`gr.png`","`gr.webp`").replace("`cy.png`","`cy.webp`")+"\nOriginal PNG bytes and source credit remain in Git commit "+BASE+". Exact decoded RGBA preserved. See webp-migration.json; no new public release approval.\n",encoding="utf-8")
    print(json.dumps(record,indent=2,ensure_ascii=True))
if __name__=="__main__":
    p=argparse.ArgumentParser(description=__doc__);p.add_argument("--originals",type=Path,required=True);a=p.parse_args();convert(Path("."),a.originals)
