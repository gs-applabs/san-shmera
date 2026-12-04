"""Targeted NARA acquisition, independent of the blocked Commons routes."""
import argparse
import html
import json
import re
from pathlib import Path
from html.parser import HTMLParser
from acquire_alternative_sources import Client, HOSTS
from replace_final_nine_images import read_prior
from replace_priority_images_review import stage, sha, convert

RIGHTS_URL = "https://www.archives.gov/research/military/ww2/photos"
ITEM_URL = "https://www.archives.gov/publications/prologue/2010/winter/nuremberg.html"
MEDIA_URL = "https://www.archives.gov/files/publications/prologue/2010/winter/images/nuremberg-court-l.jpg"
TARGET = "data/images/photos/people/10-16-d-1946-a21988.webp"

class Page(HTMLParser):
    def __init__(self, raw):
        super().__init__(convert_charrefs=True)
        self.text = []
        self.links = set()
        self.feed(raw.decode("utf-8", errors="strict"))
    def handle_data(self, data):
        self.text.append(data)
    def handle_starttag(self, tag, attrs):
        self.links.update(v for k, v in attrs if k in ("href", "src") and v)
    def words(self):
        return " ".join(" ".join(self.text).split()).casefold()

def confirm(rights, item):
    a, b = Page(rights), Page(item)
    if "the selected photographs are in the public domain and have no use restrictions" not in a.words():
        raise ValueError("Explicit NARA rights declaration missing")
    if not re.search(r"nuremberg trials: looking down on the defendants. dock.*?238-nt-592.*?540127", a.words()):
        raise ValueError("Exact NARA item absent from rights-scoped list")
    if not re.search(r"joachim von ribbentrop, and other defendants sit in the courtroom.*?1945.*?238-nt-592", b.words()):
        raise ValueError("Exact caption and subject absent")
    if not any(x in b.links for x in (MEDIA_URL, MEDIA_URL.removeprefix("https://www.archives.gov"))):
        raise ValueError("Exact image not linked by official item")

def run(prior, out):
    base = Path("source-evidence/priority-image-replacement")
    targets = json.loads((base / "targets.json").read_bytes())["targets"]
    pin = json.loads((base / "final-nine.json").read_bytes())["priorArtifact"]
    acquired = read_prior(prior, pin, targets)
    if TARGET in acquired or TARGET not in {t["path"] for t in targets}:
        raise ValueError("Unexpected pending target")
    out.mkdir(parents=True, exist_ok=False)
    HOSTS.add("www.archives.gov")
    c = Client()
    attempt = {"id": "540127", "path": TARGET}
    try:
        rights, kind = c.get(RIGHTS_URL, 2 * 1024 * 1024)
        if kind != "text/html": raise ValueError("Rights response not HTML")
        (out / "nara-rights.html").write_bytes(rights)
        item, kind = c.get(ITEM_URL, 2 * 1024 * 1024)
        if kind != "text/html": raise ValueError("Item response not HTML")
        (out / "nara-item.html").write_bytes(item)
        confirm(rights, item)
        jpg, kind = c.get(MEDIA_URL, 4 * 1024 * 1024)
        if kind != "image/jpeg": raise ValueError("Not a JPEG response")
        webp, dimensions = convert(jpg)
        (out / "nara-540127.jpg").write_bytes(jpg)
        (out / "nara-540127.webp").write_bytes(webp)
        source = {"caption": "Ο Γιοάχιμ φον Ρίμπεντροπ και άλλοι κατηγορούμενοι στη δίκη της Νυρεμβέργης, 1945· ομαδική φωτογραφία.",
                  "credit": "National Archives and Records Administration, 238-NT-592, NAID 540127",
                  "rights": "NARA selected photographs: public domain, no use restrictions; territorial review pending",
                  "classification": "nara-declared-pd-review-only"}
        evidence = {"provider": "nara", "id": "540127", "objectUrl": ITEM_URL,
                    "imageUrl": MEDIA_URL, "rightsUrl": RIGHTS_URL,
                    "rightsSha256": sha(rights), "metadataSha256": sha(item),
                    "originalSha256": sha(jpg), "webpSha256": sha(webp),
                    "dimensions": dimensions, "declaredRights": source["rights"],
                    "publicReleaseApproved": False}
        acquired[TARGET] = (source, webp, evidence)
        attempt.update(status="retrieved-review-only", **evidence)
    except (OSError, ValueError, TypeError, KeyError) as e:
        attempt.update(status="blocked-or-unavailable", reason=str(e)[:300])
    records = stage(out, targets, acquired)
    report = {"purpose": "independent-nara-review-only", "publicReleaseApproved": False,
              "originalCorpusChanged": False, "actualReviewReplacements": len(acquired),
              "remaining": 31-len(acquired), "requests": c.requests,
              "attempt": attempt, "targets": records}
    (out / "report.json").write_text(json.dumps(report, ensure_ascii=False, indent=2)+"\n", encoding="utf-8")
    print(json.dumps({k:v for k,v in report.items() if k != "targets"}, ensure_ascii=True, indent=2))
    if len(acquired) != 23:
        raise SystemExit("NARA replacement not acquired; original data retained")

if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--prior", type=Path, required=True)
    p.add_argument("--out", type=Path, required=True)
    a = p.parse_args()
    run(a.prior, a.out)
