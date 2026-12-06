"""Verify the exact source pin and excerpts; export bilingual review data only."""
import argparse
import hashlib
import json
from pathlib import Path
import zipfile
from datetime import date

def sha(raw):return hashlib.sha256(raw).hexdigest()

def validate(doc, raw):
    if doc["purpose"]!="independent-historical-synaxarion-editorial-candidates" or doc["publicReleaseApproved"] is not False:
        raise ValueError("Invalid editorial scope")
    if sha(raw)!=doc["source"]["ocrSha256"]:raise ValueError("OCR digest mismatch")
    lines=raw.decode("utf-8-sig").splitlines()
    seen=set()
    for r in doc["entries"]:
        d=date.fromisoformat("2024-"+r["date"])
        key=(d,r["titleEl"])
        if key in seen:raise ValueError("Duplicate candidate")
        seen.add(key)
        if r["dateStatus"]!="candidate" or r["scanCollation"]!="pending":raise ValueError("Unsupported approval")
        p=r["sourceLines"];first,last=p["first"],p["last"]
        if not (1<=first<=last<=len(lines)) or last-first!=9:raise ValueError("Invalid OCR locator")
        if sha("\n".join(lines[first-1:last]).encode("utf-8"))!=p["sha256"]:raise ValueError("Excerpt pin mismatch")
        for field in ("titleEl","titleEn","textEl","textEn"):
            v=r[field]
            if not isinstance(v,str) or not v.strip() or any(c in v for c in "|\r\n"):raise ValueError("Invalid field")
    return len(seen)

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("--prior",type=Path,required=True);p.add_argument("--out",type=Path,required=True);a=p.parse_args()
    root=Path("source-evidence/alternatives-giga-03")
    pin=json.loads((root/"artifact-pin.json").read_bytes())
    raw=a.prior.read_bytes()
    if len(raw)!=pin["bytes"] or sha(raw)!=pin["sha256"]:raise ValueError("Archive pin mismatch")
    with zipfile.ZipFile(a.prior) as z:
        info=z.getinfo("delehaye-1902-ocr.txt")
        if info.file_size!=pin["ocr"]["bytes"]:raise ValueError("Unexpected OCR size")
        ocr=z.read(info)
    doc=json.loads(Path("source-evidence/alternatives-giga-06/synaxarion-editorial-candidates.json").read_bytes())
    count=validate(doc,ocr)
    a.out.mkdir(parents=True,exist_ok=False)
    ordered=sorted(doc["entries"],key=lambda r:(r["date"],r["titleEl"]))
    el=["# Review only: not a certified current calendar; dates and scans pending."]
    en=["# Review only: not a certified current calendar; dates and scans pending."]
    for r in ordered:
        el.append("|".join((r["date"],r["titleEl"],r["textEl"],"")))
        en.append("|".join(("saint",r["date"],"",r["titleEl"],r["titleEn"],r["textEn"])))
    (a.out/"saints-delehaye-review.tsv").write_text("\n".join(el)+"\n",encoding="utf-8")
    (a.out/"en-delehaye-review.tsv").write_text("\n".join(en)+"\n",encoding="utf-8")
    (a.out/"provenance.json").write_text(json.dumps(doc,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
    print(f"Verified {count} bilingual editorial candidates against exact OCR excerpts; no date/scan or release approval")
if __name__=="__main__":main()
