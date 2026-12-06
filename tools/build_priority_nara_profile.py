"""Build the verified NARA extension without another source request."""
import argparse
import io
import json
import zipfile
from pathlib import Path
from PIL import Image, ImageOps
from acquire_priority_nara import confirm, TARGET, ITEM_URL, MEDIA_URL, RIGHTS_URL
from replace_final_nine_images import read_prior
from replace_priority_images_review import sha, stage
from build_priority_review_profiles import build
from verify_priority_review_profiles import inventory, verify_profile

PIN = "d766099134df3d74f50d82261fe8640cb1b5e47ed316b46d0b07b5118081438c"
FILES = {"nara-rights.html": "251baf2025cd8883f68c03ed7fbbfc43ea59ad0dae6ffa18ec3e83c954601867",
         "nara-item.html": "a4019a70d15c6a5ce83a41ba04745d00f676d87db290bcb46943b560e4d19c1a",
         "nara-540127.jpg": "1fc4d77098be1ddf97596fe67b913c3c73c1dc6cef949ca0a6698490922f8250",
         "nara-540127.webp": "d2408b71dc375f5f328abae0dcd30e7e404163697c888624db68103a1d4f9cdf"}

def load_nara(path, acquired, targets):
    if sha(path.read_bytes()) != PIN:
        raise ValueError("NARA archive changed")
    with zipfile.ZipFile(path) as z:
        members = [i.filename for i in z.infolist() if not i.is_dir()]
        if len(members) != len(set(members)) or len(members) > 100 or sum(i.file_size for i in z.infolist()) > 64*1024*1024:
            raise ValueError("NARA archive bounds")
        files = {name: z.read(name) for name in FILES}
        if any(sha(body) != FILES[name] for name, body in files.items()):
            raise ValueError("NARA source hash mismatch")
        confirm(files["nara-rights.html"], files["nara-item.html"])
        jpg, webp = files["nara-540127.jpg"], files["nara-540127.webp"]
        with Image.open(io.BytesIO(jpg)) as a, Image.open(io.BytesIO(webp)) as b:
            rgb = ImageOps.exif_transpose(a).convert("RGB")
            if rgb.size != (720,590) or b.size != rgb.size or b.convert("RGB").tobytes() != rgb.tobytes():
                raise ValueError("NARA pixel mismatch")
        report = json.loads(z.read("report.json"))
        if report["publicReleaseApproved"] is not False or report["originalCorpusChanged"] is not False or report["actualReviewReplacements"] != 23 or report["remaining"] != 8:
            raise ValueError("NARA report scope")
        rows = [t for t in report["targets"] if t["path"] == TARGET]
        if len(rows) != 1 or TARGET in acquired:
            raise ValueError("NARA target scope")
        row = rows[0]
        t = next(t for t in targets if t["path"] == TARGET)
        e = row["source"]
        if row["oldSha256"] != t["oldSha256"] or row["newSha256"] != FILES["nara-540127.webp"] or row["status"] != "actual-review-replacement" or row["classification"] != "nara-declared-pd-review-only":
            raise ValueError("NARA target pin")
        if e["id"] != "540127" or e["provider"] != "nara" or e["objectUrl"] != ITEM_URL or e["imageUrl"] != MEDIA_URL or e["rightsUrl"] != RIGHTS_URL or e["publicReleaseApproved"] is not False:
            raise ValueError("NARA provenance mismatch")
        if [e[k] for k in ("rightsSha256","metadataSha256","originalSha256","webpSha256")] != list(FILES.values()):
            raise ValueError("NARA evidence pins")
        fields = row["newRow"].split("|")
        if fields[:-4] != t["oldRow"].split("|")[:-4] or fields[-1] != ITEM_URL or z.read("overlay/"+TARGET) != webp:
            raise ValueError("NARA row mismatch")
        if z.read("overlay/"+t["tsv"]).splitlines().count(row["newRow"].encode()) != 1:
            raise ValueError("NARA catalogue mismatch")
        acquired[TARGET] = ({"caption": fields[-4], "credit": fields[-3], "rights": fields[-2], "classification": row["classification"]}, webp, e)
    return acquired

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--prior", type=Path, required=True)
    parser.add_argument("--nara", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    a = parser.parse_args()
    base = Path("source-evidence/priority-image-replacement")
    targets = json.loads((base/"targets.json").read_bytes())["targets"]
    pin = json.loads((base/"final-nine.json").read_bytes())["priorArtifact"]
    acquired = load_nara(a.nara, read_prior(a.prior, pin, targets), targets)
    a.out.mkdir(parents=True, exist_ok=False)
    name = "research-23"
    source = Path("data")
    baseline = inventory(source)
    report, edited = build(source, a.out/name/"data", targets, acquired, False, expected_count=23)
    with zipfile.ZipFile(a.out/(name+".zip"),"x",zipfile.ZIP_DEFLATED) as z:
        for record in report["actions"]:
            if record["status"] == "replaced-review-only":
                z.write(a.out/name/record["path"], "overlay/"+record["path"])
        for rel, body in edited.items():
            z.writestr("overlay/data/"+rel,body)
        z.writestr("manifest.json",json.dumps(report,ensure_ascii=False,indent=2)+"\n")
    result = verify_profile(source,a.out,name,targets,acquired,baseline,False,expected_count=23)
    if inventory(source) != baseline: raise ValueError("Source changed")
    (a.out/"audit.json").write_text(json.dumps(result,indent=2)+"\n",encoding="utf-8")
    print(json.dumps(result,indent=2))
if __name__=="__main__": main()
