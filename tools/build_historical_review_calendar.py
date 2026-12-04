"""Isolated bilingual candidate data, using exact historical OCR pins, not production."""
import argparse
import json
from pathlib import Path
import zipfile
from verify_delehaye_editorial import validate, sha
from rehearse_final_content import generate_feasts

def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument("--prior",type=Path,required=True);p.add_argument("--out",type=Path,required=True);a=p.parse_args()
    pin=json.loads(Path("source-evidence/alternatives-giga-03/artifact-pin.json").read_bytes())
    raw=a.prior.read_bytes()
    if len(raw)!=pin["bytes"] or sha(raw)!=pin["sha256"]:raise ValueError("Archive pin mismatch")
    with zipfile.ZipFile(a.prior) as z:
        info=z.getinfo("delehaye-1902-ocr.txt")
        if info.file_size!=pin["ocr"]["bytes"]:raise ValueError("Unexpected OCR size")
        ocr=z.read(info)
    doc=json.loads(Path("source-evidence/alternatives-giga-07/synaxarion-editorial-candidates.json").read_bytes())
    prev=json.loads(Path("source-evidence/alternatives-giga-06/synaxarion-editorial-candidates.json").read_bytes())
    if doc["entries"][:len(prev["entries"])]!=prev["entries"]:raise ValueError("Prior editorial records altered")
    count=validate(doc,ocr)
    facts=json.loads(Path("docs/independent-fixed-feasts.json").read_bytes())
    generate_feasts(facts)
    entries=sorted(doc["entries"]+facts["entries"],key=lambda r:(r["date"],r["titleEl"]))
    if count!=71 or len(entries)!=80 or len({(r["date"],r["titleEl"]) for r in entries})!=len(entries):raise ValueError("Scope changed")
    a.out.mkdir(parents=True,exist_ok=False)
    data=a.out/"data";(data/"saints").mkdir(parents=True);(data/"i18n").mkdir()
    el=["# Isolated historical calendar candidate; no date or scan certification."]
    en=["# Isolated historical calendar candidate; no date or scan certification."]
    for r in entries:
        el.append("|".join((r["date"],r["titleEl"],r["textEl"],"")))
        en.append("|".join(("saint",r["date"],"",r["titleEl"],r["titleEn"],r["textEn"])))
    (data/"saints/saints-historical-review.tsv").write_text("\n".join(el)+"\n",encoding="utf-8")
    (data/"i18n/en-historical-review.tsv").write_text("\n".join(en)+"\n",encoding="utf-8")
    report={"purpose":"isolated-historical-calendar-review-only","publicReleaseApproved":False,"legacyContentIncluded":False,"entries":len(entries),"days":len({r["date"] for r in entries}),"ocrCandidates":count,"fixedFeasts":9,"records":entries}
    (a.out/"provenance.json").write_text(json.dumps(report,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
    print(f"Built {len(entries)} bilingual review rows; {count} exact OCR candidates; no release approval")
if __name__=="__main__":main()
