"""Review a bounded Wikidata authority sample, preserving raw evidence.
No automatic identity assignment, no runtime access, no release authorization."""
import json
from pathlib import Path
from datetime import datetime, timezone
from stage_public_sources import download, sha

IDS=("Q868","Q859","Q913","Q41683","Q26825")
URL="https://www.wikidata.org/w/api.php?action=wbgetentities&ids="+"%7C".join(IDS)+"&props=info%7Clabels%7Cclaims&languages=el%7Cen&format=json"
MAX_BYTES=16*1024*1024

def unique_pairs(pairs):
    result={}
    for key,value in pairs:
        if key in result: raise ValueError("Duplicate JSON field")
        result[key]=value
    return result

def project(raw,ids=IDS):
    if not raw or len(raw)>MAX_BYTES: raise ValueError("Invalid upstream length")
    root=json.loads(raw,object_pairs_hook=unique_pairs)
    entities=root["entities"]
    if not isinstance(entities,dict) or set(entities)!=set(ids): raise ValueError("Unexpected Wikidata entity set")
    rows=[]
    for qid in ids:
        entity=entities[qid]
        if entity.get("id")!=qid or entity.get("type")!="item" or "missing" in entity: raise ValueError("Invalid Wikidata identity")
        revision=entity.get("lastrevid")
        if type(revision)!=int or revision<=0: raise ValueError("Missing Wikidata revision")
        labels={lang:entity["labels"][lang]["value"] for lang in ("el","en") if lang in entity["labels"]}
        if not labels or any(not isinstance(value,str) or not value.strip() or len(value)>300 for value in labels.values()): raise ValueError("Invalid Wikidata labels")
        claims=entity["claims"]
        if not isinstance(claims,dict): raise ValueError("Invalid claims")
        selected={key:claims[key] for key in ("P31","P569","P570","P106","P19","P20") if key in claims}
        for prop,values in selected.items():
            if not isinstance(values,list) or len(values)>500: raise ValueError("Invalid or oversized statement list")
            for claim in values:
                if not isinstance(claim,dict) or claim.get("mainsnak",{}).get("property")!=prop or claim.get("rank") not in ("preferred","normal","deprecated"):
                    raise ValueError("Invalid statement")
        if not any(x.get("mainsnak",{}).get("datavalue",{}).get("value",{}).get("id")=="Q5"
                   and x.get("rank")!="deprecated" for x in selected.get("P31",[])): raise ValueError("Not a human authority candidate")
        rows.append({"id":qid,"revision":revision,"labels":labels,"claims":selected})
    return rows

def main():
    out=Path("source-staging/wikidata-review");out.mkdir(parents=True,exist_ok=False)
    report={"sourceId":"EXT-03","url":URL,"checkedAt":datetime.now(timezone.utc).isoformat(),"publicReleaseApproved":False,"identityAssignmentApproved":False}
    try:
        raw=download(URL,MAX_BYTES)
        rows=project(raw)
        payload=json.dumps(rows,ensure_ascii=False,indent=2).encode("utf-8")
        if len(payload)>8*1024*1024: raise ValueError("Authority sample exceeds bound")
        (out/"upstream.json").write_bytes(raw)
        (out/"candidates.json").write_bytes(payload)
        report.update(status="staged-unreviewed",count=len(rows),upstreamSha256=sha(raw),sha256=sha(payload),license="CC0",termsUrl="https://www.wikidata.org/wiki/Wikidata:Licensing",scope="Selected structured statements; ranks, precision, calendar model, qualifiers and references retained")
    except (OSError,ValueError,TypeError,KeyError,AttributeError) as ex:
        report.update(status="blocked",reason=str(ex)[:500])
    (out/"report.json").write_text(json.dumps(report,indent=2)+"\n",encoding="utf-8")
    print(json.dumps(report,indent=2))
    if report["status"]!="staged-unreviewed":raise SystemExit(1)

if __name__=="__main__":main()
