"""One bounded review run, separate from runtime and releases. No redirects,
no authentication bypass, no automatic retries. Report failures as blockers."""
import hashlib
import csv
import json
import pathlib
import time
import urllib.request
import urllib.error
import zipfile
import io
from datetime import datetime, timezone

OUT=pathlib.Path("source-staging")
PLEIADES="https://atlantides.org/downloads/pleiades/gis/pleiades_gis_data.zip"
COAST="https://naciscdn.org/naturalearth/50m/physical/ne_50m_coastline.zip"
MET="https://collectionapi.metmuseum.org/public/collection"
class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self,*args,**kwargs):
        return None
opener=urllib.request.build_opener(NoRedirect())
def download(url,limit):
    req=urllib.request.Request(url,headers={"User-Agent":"Chronikologio-SourceReview/2.0 (GS App Labs)","Accept-Encoding":"identity"})
    try:
        with opener.open(req,timeout=40) as response:
            if response.status!=200: raise ValueError(f"HTTP {response.status}")
            size=response.headers.get("Content-Length")
            if size is not None and int(size)>limit: raise ValueError("Content-Length exceeds bound")
            data=response.read(limit+1)
            if len(data)>limit: raise ValueError("Response exceeds bound")
            return data
    except urllib.error.HTTPError as e:
        raise ValueError(f"HTTP {e.code}; automation stopped; Retry-After={e.headers.get('Retry-After','none')}") from e
def sha(data): return hashlib.sha256(data).hexdigest()
def member(archive,name,limit):
    with zipfile.ZipFile(io.BytesIO(archive)) as z:
        matches=[i for i in z.infolist() if pathlib.PurePosixPath(i.filename).name==name and not i.is_dir()]
        if len(matches)!=1 or matches[0].file_size>limit: raise ValueError(f"Missing, duplicate or oversized member: {name}")
        with z.open(matches[0]) as stream:
            data=stream.read(limit+1)
            if len(data)>limit: raise ValueError("Member exceeds bound")
            return data
def pleiades():
    archive=download(PLEIADES,128*1024*1024)
    places=member(archive,"places.csv",128*1024*1024)
    (OUT/"places.csv").write_bytes(places)
    with io.TextIOWrapper(io.BytesIO(places),encoding="utf-8-sig",newline="") as stream:
        header=next(csv.reader(stream))
    if len(header)>256 or any(len(x)>128 for x in header): raise ValueError("Invalid CSV header")
    (OUT/"pleiades-schema.json").write_text(json.dumps({"header":header,"archiveSha256":sha(archive),"memberSha256":sha(places)},indent=2),encoding="utf-8")
    print("Pleiades actual header: "+json.dumps(header,ensure_ascii=True))
    return {"url":PLEIADES,"archiveSha256":sha(archive),"memberSha256":sha(places),"bytes":len(places),"version":"GIS rolling snapshot; not archival v4.1","status":"staged-unreviewed"}
def coast():
    archive=download(COAST,4*1024*1024)
    shp=member(archive,"ne_50m_coastline.shp",16*1024*1024)
    prj=member(archive,"ne_50m_coastline.prj",65536)
    if "WGS_1984" not in prj.decode("ascii") and "WGS 84" not in prj.decode("ascii"): raise ValueError("Expected WGS84 projection")
    (OUT/"coastline.shp").write_bytes(shp)
    return {"url":COAST,"archiveSha256":sha(archive),"memberSha256":sha(shp),"status":"staged-unreviewed"}
def met():
    url=MET+"/v1.1/search?departmentId=13&q=Greek&hasImages=true&offset=0&limit=8"
    result=json.loads(download(url,1024*1024))
    ids=result.get("objectIDs") or []
    if not isinstance(ids,list) or len(ids)>8 or any(type(i)!=int or i<=0 for i in ids): raise ValueError("Invalid Met search response")
    rows=[]; excluded=0
    for i in ids:
        time.sleep(1)
        obj=json.loads(download(MET+"/v1/objects/"+str(i),1024*1024))
        if obj.get("objectID")!=i: raise ValueError("Met object ID mismatch")
        if obj.get("isPublicDomain") is not True: excluded+=1; continue
        keys=("objectID","isPublicDomain","title","department","culture","objectDate","medium","creditLine","objectURL","primaryImageSmall")
        rows.append({k:obj.get(k) for k in keys})
    if not rows: raise ValueError("No explicitly public-domain objects in bounded sample")
    payload=json.dumps(rows,ensure_ascii=False,indent=2).encode("utf-8")
    (OUT/"met.json").write_bytes(payload)
    return {"url":url,"sha256":sha(payload),"count":len(rows),"excluded":excluded,"status":"staged-unreviewed"}
def main():
    OUT.mkdir(exist_ok=False)
    report={"checkedAt":datetime.now(timezone.utc).isoformat(),"releaseApproval":False,"sources":{}}
    for name,run in (("EXT-01",pleiades),("EXT-02",coast),("EXT-05",met)):
        try:report["sources"][name]=run()
        except (OSError,ValueError,TypeError,KeyError,AttributeError,StopIteration,csv.Error,zipfile.BadZipFile) as e:
            report["sources"][name]={"status":"blocked","reason":str(e)[:500]}
        (OUT/"report.json").write_text(json.dumps(report,indent=2),encoding="utf-8")
    print(json.dumps(report,indent=2))
    # Each source is validated independently by the downstream review workflow.
    if not any(v["status"]=="staged-unreviewed" for v in report["sources"].values()): raise SystemExit(1)
if __name__=="__main__": main()
