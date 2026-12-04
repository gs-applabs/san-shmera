"""Project reviewed scope proposals onto the existing digest-bound ledgers; no approval."""
import argparse
import json
from pathlib import Path
from derivative_review_ledger import index_queue, new_ledger, validate as validate_queue, load
from release_content_scope import validate as validate_scope, write
from rehearse_restricted_scope import exclusion_ledger
from retain_final_rights import previous_and_queue, DEST, value
import re

def risk_rows(rows):
    groups={}
    for row in rows:
        rest=bool(value(row,"Restrictions"))
        claim=bool(re.search(r"third parties have made copyright claims|copyright claims against Wikimedia|copyright infringement",value(row,"Credit"),re.I))
        if not (rest or claim):continue
        for f in row["localByteChecks"]:
            key=f'{row["pageId"]}:{f["sha256"]}'
            g=groups.setdefault(key,{"taskId":key,"sourcePageId":row["pageId"],"sha256":f["sha256"],
                "sourceUrl":row["descriptionUrl"],"files":[],"reasons":(["declared-source-restrictions"] if rest else [])+(["third-party-claim-warning-in-credit"] if claim else []),
                "disposition":"replace-or-exclude-proposed"})
            g["files"].append(f["file"])
    for g in groups.values():g["files"].sort()
    return groups

def project(queue_raw,inv_raw,proposal,source_rows):
    if proposal.get("purpose")!="final-rights-scope-proposals-only" or proposal.get("publicReleaseApproved") is not False:
        raise ValueError("Invalid proposal purpose")
    tasks=index_queue(queue_raw)
    actual=risk_rows(source_rows)
    proposed={r["taskId"]:r for r in proposal["imageProposals"]}
    if len(proposed)!=len(proposal["imageProposals"]) or proposed!=actual:raise ValueError("Source warning coverage changed")
    inv=load(inv_raw);files={r["path"]:r for r in inv["files"]}
    ledger=exclusion_ledger(inv_raw,inv)
    scope={r["path"]:r for r in ledger["decisions"]}
    derivative=new_ledger(queue_raw)
    for key,row in sorted(proposed.items()):
        task=tasks[key]
        if task["files"]!=row["files"] or task["localSha256"]!=row["sha256"]:raise ValueError("Stale image pin")
        reason="; ".join(row["reasons"])+"; conservative exclusion proposal pending replacement or rights review."
        derivative["decisions"].append({"taskId":key,"status":"exclude-proposed","reviewer":"P0 evidence review",
            "reviewedOn":proposal["evidenceReviewedOn"],"evidenceUrls":[row["sourceUrl"]],"notes":reason})
        for path in row["files"]:
            name="data/images/"+path
            if files[name]["sha256"]!=row["sha256"]:raise ValueError("Stale scope pin")
            if name in scope:
                if scope[name]["sha256"]!=row["sha256"] or scope[name]["disposition"]!="exclude":raise ValueError("Conflicting scope")
                if row["sourceUrl"] not in scope[name]["evidenceUrls"]:scope[name]["evidenceUrls"].append(row["sourceUrl"])
            else:
                scope[name]={"path":name,"sha256":row["sha256"],"disposition":"exclude","reviewer":"P0 evidence review",
                    "reason":reason,"evidenceUrls":[row["sourceUrl"]]}
    for row in proposal["culturalProposals"]:
        if row["path"] in scope or files[row["path"]]["sha256"]!=row["sha256"]:raise ValueError("Stale cultural pin")
        scope[row["path"]]=dict(row,reviewer="P0 evidence review")
    ledger["decisions"]=[scope[k] for k in sorted(scope)]
    return derivative,ledger,validate_queue(queue_raw,derivative),validate_scope(inv_raw,ledger)

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("--queue",type=Path,required=True);p.add_argument("--inventory",type=Path,required=True)
    p.add_argument("--proposal",type=Path,required=True);p.add_argument("--out",type=Path,required=True)
    a=p.parse_args()
    prior,_=previous_and_queue();rows=prior+load((DEST/"commons-evidence.json").read_bytes())
    d,s,dp,sp=project(a.queue.read_bytes(),a.inventory.read_bytes(),load(a.proposal.read_bytes()),rows)
    a.out.mkdir(parents=True,exist_ok=True)
    for n,v in (("derivative-decisions.json",d),("content-decisions.json",s),("derivative-progress.json",dp),("content-progress.json",sp)):write(a.out/n,v)
    print(json.dumps({"derivative":dp,"scope":sp},indent=2))
if __name__=="__main__":main()
