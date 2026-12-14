"""Generate a private, local-only HTML image review workbench from the exact queue."""
import argparse
import json
import os
from pathlib import Path, PurePosixPath
from urllib.parse import quote
from derivative_review_ledger import index_queue, new_ledger, validate, load, evidence_url, sha, STATUSES

TEMPLATE = Path(__file__).with_name("derivative_review_workbench.html")
MAX_IMAGE = 32 * 1024 * 1024

def local_reference(root, name, output, digest):
    if not isinstance(name, str) or "\\" in name or ":" in name or any(ord(c)<32 for c in name):
        raise ValueError("Invalid local image path")
    path = PurePosixPath(name)
    if path.is_absolute() or any(p in {"", ".", ".."} for p in name.split("/")) or path.suffix.lower() != ".webp":
        raise ValueError("Invalid local image path")
    target = root.joinpath(*path.parts)
    if any(p.is_symlink() for p in [target, *target.parents] if p == root or root in p.parents):
        raise ValueError("Linked local image")
    if not target.is_file() or not target.resolve().is_relative_to(root):
        raise ValueError("Missing or out-of-root image")
    with target.open("rb") as stream:
        raw = stream.read(MAX_IMAGE + 1)
    if not raw or len(raw)>MAX_IMAGE or sha(raw)!=digest:
        raise ValueError("Local image bytes changed: "+name)
    return quote(os.path.relpath(target, output.parent).replace(os.sep, "/"), safe="/")

def model(raw, root, output, ledger=None):
    if root.is_symlink():
        raise ValueError("Linked image root")
    root=root.resolve(strict=True)
    if not root.is_dir():
        raise ValueError("Image root is not a directory")
    ledger = new_ledger(raw) if ledger is None else ledger
    validate(raw, ledger)
    tasks=[]
    for key, task in index_queue(raw).items():
        tasks.append({"id":key,"priority":task["priority"],"title":task.get("sourceTitle") or str(task["sourcePageId"]),
            "source":evidence_url(task["sourceUrl"]),"license":task["declaredLicense"],
            "reasons":task["reasons"],"files":[{"name":n,"preview":local_reference(root,n,output,task["localSha256"])} for n in task["files"]]})
    return {"tasks":tasks,"ledger":ledger,"statuses":list(STATUSES)}

def render(raw, root, output, ledger=None):
    output=output.resolve()
    data=model(raw,root,output,ledger)
    # The JSON is data, never executable code or arbitrary HTML.
    payload=json.dumps(data,ensure_ascii=True,separators=(",",":")).replace("<","\\u003c").replace(">","\\u003e").replace("&","\\u0026")
    template=TEMPLATE.read_text(encoding="utf-8")
    if template.count("__REVIEW_DATA__")!=1:
        raise ValueError("Template marker mismatch")
    with output.open("x",encoding="utf-8",newline="\n") as f:
        f.write(template.replace("__REVIEW_DATA__",payload))
    return len(data["tasks"])

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("queue",type=Path)
    p.add_argument("--images",type=Path,default=Path("data/images"))
    p.add_argument("--out",type=Path,required=True)
    p.add_argument("--ledger",type=Path,help="Resume a validated private decision ledger")
    a=p.parse_args()
    count=render(a.queue.read_bytes(),a.images,a.out,load(a.ledger.read_bytes()) if a.ledger else None)
    print(f"Generated offline workbench: {count} tasks; no rights approval or image copies.")
if __name__=="__main__":
    main()
