"""Stage a pinned 80-row historical review installer; no legacy corpus or release approval."""
import argparse, hashlib, io, json, zipfile, shutil
from pathlib import Path
from stage_limited_installer import stage
from pack_media import inventory
from release_payload import digest
from release_content_scope import write
from stage_alternative_image_review import verified_zip

CALENDAR_SHA="1ea3089e8fe3f22e9a38b5833a96acddcea56e9033a8d2c235240d436a14415d"
IDS={145192,107310,106709,135909,171075}
def load_calendar(path,repo):
    raw=path.read_bytes()
    if len(raw)!=25200 or hashlib.sha256(raw).hexdigest()!=CALENDAR_SHA:raise ValueError("Calendar artifact mismatch")
    with zipfile.ZipFile(io.BytesIO(raw)) as z:
        names={"data/i18n/en-historical-review.tsv","data/saints/saints-historical-review.tsv","provenance.json"}
        if len(z.infolist())!=3 or set(z.namelist())!=names or any(i.file_size>1024*1024 for i in z.infolist()):raise ValueError("Calendar members changed")
        doc=json.loads(z.read("provenance.json"))
        if doc["purpose"]!="isolated-historical-calendar-review-only" or doc["publicReleaseApproved"] is not False or doc["legacyContentIncluded"] is not False or doc["entries"]!=80 or doc["days"]!=80:raise ValueError("Calendar scope mismatch")
        historical=json.loads((repo/"source-evidence/alternatives-giga-07/synaxarion-editorial-candidates.json").read_bytes())
        feasts=json.loads((repo/"docs/independent-fixed-feasts.json").read_bytes())
        rows=sorted(historical["entries"]+feasts["entries"],key=lambda r:(r["date"],r["titleEl"]))
        if doc["records"]!=rows or len(rows)!=80 or len({r["date"] for r in rows})!=80:raise ValueError("Calendar records changed")
        header="# Isolated historical calendar candidate; no date or scan certification.\n"
        el=header+"".join("|".join((r["date"],r["titleEl"],r["textEl"],""))+"\n" for r in rows)
        en=header+"".join("|".join(("saint",r["date"],"",r["titleEl"],r["titleEn"],r["textEn"]))+"\n" for r in rows)
        # The pinned Windows-generated artifact has CRLF, not LF.
        # Keep archive SHA verification and byte-exact TSV comparison; only the
        # explicitly known Windows serialization is accepted, not arbitrary normalization.
        for name,expected in (("data/saints/saints-historical-review.tsv",el),("data/i18n/en-historical-review.tsv",en)):
            if z.read(name)!=expected.replace("\n","\r\n").encode("utf-8"):
                raise ValueError("Calendar TSV changed: "+name)
        return doc,{n:z.read(n) for n in names if n.startswith("data/")}

def main():
    p=argparse.ArgumentParser(description=__doc__)
    for n in ("publish","inventory","notices","calendar","media","out","report"):p.add_argument("--"+n,type=Path,required=True)
    a=p.parse_args();repo=Path(".")
    doc,tsv=load_calendar(a.calendar,repo)
    data=verified_zip(a.media)
    with zipfile.ZipFile(a.media) as z: media=json.loads(z.read("report.json"))["sources"]["cleveland-images"]["result"]
    if {r["id"] for r in media}!=IDS or len(media)!=5:raise ValueError("Media set changed")
    for r in media:
        if r["declaredLicense"]!="CC0" or hashlib.sha256(data[f'cma-{r["id"]}.webp']).hexdigest()!=r["webpSha256"]:raise ValueError("Media pin changed")
    result=stage(a.publish,json.loads(a.inventory.read_bytes()),json.loads((repo/"docs/independent-fixed-feasts.json").read_bytes()),a.notices,a.out)
    # Replace only the explicitly known synthetic nine-feast files in the newly created stage.
    for n in ("data/saints/saints-independent.tsv","data/i18n/en-independent.tsv","FEAST-PROVENANCE.json","REVIEW-ONLY.json"):(a.out/n).unlink()
    for n,raw in tsv.items():(a.out/n).write_bytes(raw)
    write(a.out/"CALENDAR-PROVENANCE.json",doc)
    images=a.out/"data/images";(images/"icons").mkdir(parents=True)
    cross=next(r for r in media if r["id"]==145192)
    (images/"icons/cma-145192.webp").write_bytes(data["cma-145192.webp"])
    (images/"saintimages-historical-review.tsv").write_text("# Contextual object; not a depiction of the historical event.\n09-14|Ύψωση του Τιμίου Σταυρού|icons/cma-145192.webp|Τμήμα βυζαντινού λιτανευτικού σταυρού, 1050 περίπου — σχετικό ιστορικό τεκμήριο.|Cleveland Museum of Art, Leonard C. Hanna Jr. Fund|CC0 1.0|https://clevelandart.org/art/1970.36\n",encoding="utf-8",newline="\n")
    gallery=a.out/"review-media";gallery.mkdir()
    for r in media:
        if r["id"]!=145192:(gallery/f'cma-{r["id"]}.webp').write_bytes(data[f'cma-{r["id"]}.webp'])
    write(a.out/"MEDIA-PROVENANCE.json",{"purpose":"historical-review-media-only","publicReleaseApproved":False,"records":[dict(r,installedPath=("data/images/icons/" if r["id"]==145192 else "review-media/")+f'cma-{r["id"]}.webp',calendarLinked=r["id"]==145192) for r in media]})
    write(a.out/"REVIEW-ONLY.json",{"purpose":"historical-internal-installer-test-only","publicReleaseApproved":False,"calendarRows":80,"legacyContentIncluded":False,"binaryRightsReviewed":False})
    expected={f["path"] for f in result["files"] if not f["path"].startswith("data/") and f["path"] not in ("FEAST-PROVENANCE.json","REVIEW-ONLY.json")}
    expected|=set(tsv)|{"CALENDAR-PROVENANCE.json","MEDIA-PROVENANCE.json","REVIEW-ONLY.json","data/images/icons/cma-145192.webp","data/images/saintimages-historical-review.tsv"}|{f"review-media/cma-{i}.webp" for i in IDS-{145192}}
    actual={p.relative_to(a.out).as_posix() for p in inventory(a.out)[0]}
    if actual!=expected:raise ValueError("Unexpected staged membership")
    write(a.report,{"purpose":"historical-internal-installer-test-only","publicReleaseApproved":False,"legacyContentIncluded":False,"calendarRows":80,"mediaFiles":5,"calendarLinkedImages":1,"calendarArtifactSha256":CALENDAR_SHA,"files":[{"path":n,"bytes":(a.out/n).stat().st_size,"sha256":digest(a.out/n)} for n in sorted(actual)]})
    print(f"Historical internal candidate: {len(actual)} files, 80 bilingual records, five CC0 WebP candidates, one contextual calendar link.")
if __name__=="__main__":main()
