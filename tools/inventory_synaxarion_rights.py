"""Inventory the existing restricted Synaxarion corpus without exporting its text."""
import argparse
from collections import Counter
import hashlib
import json
from pathlib import Path
import re
from datetime import date

def inspect(root):
    root=Path(root)
    files=[];months=Counter();counts=Counter();ids=Counter()
    for path in sorted(root.glob("saints-syn-*.tsv")):
        if path.is_symlink() or not path.is_file():raise ValueError("Invalid source file")
        raw=path.read_bytes();rows=0;summary=Counter()
        for line in raw.decode("utf-8-sig").splitlines():
            if not line.strip() or line.startswith("#"):continue
            fields=line.split("|")
            if len(fields) not in (4,5):raise ValueError("Invalid saint schema: "+path.name)
            month,day=map(int,fields[0].strip().split("-"));date(2000,month,day)
            if not fields[1].strip():raise ValueError("Empty saint title")
            rows+=1;months[f"{month:02}"]+=1
            text=fields[2].strip()
            key="empty-summary" if not text else "explicit-unwritten-life" if "Ο βίος δεν έχει ακόμη γραφτεί" in text else "other-summary-review"
            summary[key]+=1;counts[key]+=1
            sid=fields[4].strip() if len(fields)==5 else ""
            if sid:
                if not re.fullmatch(r"[0-9]+",sid):raise ValueError("Invalid source identifier")
                ids[sid]+=1;counts["with-source-id"]+=1
            else:counts["without-source-id"]+=1
        files.append({"file":path.name,"sha256":hashlib.sha256(raw).hexdigest(),"rows":rows,"summaryTypes":dict(summary)})
    return {"purpose":"dataset-rights-scope-only","publicReleaseApproved":False,"source":"https://www.synaxarion.gr/","permissionStatus":"not-established","rows":sum(f["rows"] for f in files),"distinctSourceIds":len(ids),"repeatedSourceIds":sum(v>1 for v in ids.values()),"months":dict(sorted(months.items())),"counts":dict(counts),"files":files,"note":"No text or names copied. Even date/name selection may require database-rights review; no automatic deletion or approval."}

if __name__=="__main__":
    p=argparse.ArgumentParser(description=__doc__);p.add_argument("--root",type=Path,default=Path("data/saints"));p.add_argument("--out",type=Path,required=True);a=p.parse_args()
    report=inspect(a.root)
    if not report["rows"] and report["files"]:raise ValueError("Empty corpus files")
    a.out.parent.mkdir(parents=True,exist_ok=True)
    with a.out.open("x",encoding="utf-8") as f:json.dump(report,f,ensure_ascii=False,indent=2)
    print(json.dumps({k:v for k,v in report.items() if k!="files"},ensure_ascii=True,indent=2))
