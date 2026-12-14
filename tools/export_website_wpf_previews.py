"""Export selected, previously inspected WPF UI previews from one exact CI artifact.
No data export, installation, or release publication. Crops omit historical/feed results.
"""
from pathlib import Path
from PIL import Image
import hashlib, json, os

src=Path(os.environ["CAPTURE_INPUT"])
dest=Path("docs/website-previews/wpf-80eae07")
dest.mkdir(parents=True,exist_ok=True)
plan=[
("wpf-calendar-0.png","calendar-dark.webp","cfa22ffa9bf2ab93c50158e12d93e14560324b40dc527533d04f5954001c9f64",None),
("wpf-calendar-1.png","calendar-light.webp","b71b062a463649660672543c4cb47331840105978d5fc0c7731de3ac940f5742",None),
("wpf-astronomy.png","astronomy.webp","f5b6ad756c238de145d91c71d407c6694e89d36a79d43c21bcca4a1f3eda329d",None),
("wpf-personal.png","personal.webp","4b690aab771d1081d6cb80ca92e6c7c4a086e49f7fd1d835554f706b82a523de",None),
("wpf-history.png","history-controls.webp","c9f2f8c1c10d3c2397b2c0e8542733fc07216a544d92153fa005fe70de791fdd",(0,0,988,495)),
("wpf-feed.png","feed-controls.webp","be69a2eb6b93d1f0eae86fbfcb0ca4a0638032c4cb53d2831882ba20b8ef07b6",(0,0,988,285))]
report=[]
for name,output,digest,crop in plan:
    path=src/name
    assert hashlib.sha256(path.read_bytes()).hexdigest()==digest,name
    with Image.open(path) as original:
        assert original.format=="PNG" and original.size==(988,709)
        image=original.convert("RGB")
    if crop:image=image.crop(crop)
    target=dest/output
    image.save(target,format="WEBP",lossless=True,method=6,exact=True)
    with Image.open(target) as converted:
        assert converted.size==image.size and converted.convert("RGB").tobytes()==image.tobytes()
    report.append({"input":name,"input_sha256":digest,"output":output,"crop":crop,"output_sha256":hashlib.sha256(target.read_bytes()).hexdigest(),"size":target.stat().st_size})
(dest/"manifest.json").write_text(json.dumps({"source_commit":"80eae07d94f4f33f2089eaf0b5e56397c547439d","source_run":49366888946,"source_artifact":16798942161,"scope":"Development WPF CI renderings; no live recording or stable release parity; astronomy empty state, personal calendar empty fixture; history/feed controls only","captures":report},indent=2)+"\n",encoding="utf-8")
assert len(list(dest.glob("*.webp")))==6
print("PASS: 6 exact-source lossless WebP preview assets")
