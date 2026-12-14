"""Merge two pinned CI overlays and verify an isolated application data directory."""
import argparse, hashlib, io, json, zipfile
from pathlib import Path
from PIL import Image, ImageOps

PINS = {
 'research25': ('921f71e5271fd08e4a75e57fdb4bad0c8a74c58d037ffed92180c54b33ac96bb','research-25.zip','da3e43dd7f92ef9a5785b16704c6bf1d141cd73fad6721b6237fdc8054ed2542'),
 'editorial31': ('2cbead829efb66e207e29c48b498713d60fabf50c8252282571ba2c25eada2ad','editorial-31.zip','ea5fe5873f23c1218d2f7161125da7e66499b9b317d252fc6254fd69955bb803'),
}
TITO = {'data/images/photos/people/05-04-d-1980-5b76f4.webp','data/images/photos/people/05-07-b-1892-86c024.webp'}
CAT = 'overlay/data/images/personimages-wiki.tsv'

def sha(b): return hashlib.sha256(b).hexdigest()
def require(ok,msg):
    if not ok: raise ValueError(msg)
def read_zip(raw):
    with zipfile.ZipFile(io.BytesIO(raw)) as z:
        names=z.namelist()
        require(len(names)==len(set(names)) and len(names)<=100,'ZIP membership bounds')
        require(sum(i.file_size for i in z.infolist())<=96*1024*1024,'ZIP expanded bounds')
        require(all(not i.is_dir() and not i.filename.startswith('/') and '\\' not in i.filename and '..' not in i.filename.split('/') and (i.external_attr>>16)&0o170000!=0o120000 for i in z.infolist()),'Unsafe ZIP member')
        return {n:z.read(n) for n in names}

def load(path,key):
    outer,inner,pin=PINS[key]; raw=path.read_bytes()
    require(sha(raw)==outer,'Outer SHA256 mismatch')
    files=read_zip(raw); require(sha(files[inner])==pin,'Inner SHA256 mismatch')
    overlay=read_zip(files[inner]); m=json.loads(overlay['manifest.json']); audit=json.loads(files['audit.json'])
    count=25 if key=='research25' else 31
    require(m['publicReleaseApproved'] is False and m['originalCorpusChanged'] is False and m['replaced']==count and m['excluded']==31-count and m['otherOldByteMatches']==[] and len(m['actions'])==31,'Manifest scope')
    require(audit['archiveSha256']==pin and audit['replaced']==count and audit['publicReleaseApproved'] is False,'Audit scope')
    actions={a['path']:a for a in m['actions']}; require(len(actions)==31,'Duplicate action')
    images={p for p,a in actions.items() if a['status']=='replaced-review-only'}
    require(len(images)==count and all(sha(overlay['overlay/'+p])==actions[p]['newSha256']==actions[p]['source']['webpSha256'] for p in images),'Image digest')
    catalogues={p for p in overlay if p.endswith('.tsv')}
    require(len(catalogues)==5 and set(overlay)=={'manifest.json'}|catalogues|{'overlay/'+p for p in images},'Inner member scope')
    return files,overlay,m,actions,images

def row_for(raw,path):
    field=path.removeprefix('data/images/').encode()
    hits=[l for l in raw.splitlines() if field in l.split(b'|')]
    require(len(hits)==1,'Expected one catalogue row: '+path)
    return hits[0]

def merge(research,editorial,out):
    r,ro,rm,ra,ri=load(research,'research25'); _,eo,em,ea,ei=load(editorial,'editorial31')
    require(set(ra)==set(ea) and ei-ri=={p for p in ei if ea[p]['source']['provider']=='chronikologio-editorial'}-TITO,'Profile scope')
    require({p for p in ri if ra[p]!=ea[p]}==TITO,'Unexpected differing archival action')
    require(all(ro['overlay/'+p]==eo['overlay/'+p] for p in ri-TITO),'Previously certified bytes differ')
    report=json.loads(r['report.json']); require(report['actualReviewReplacements']==25 and report['publicReleaseApproved'] is False,'Source report')
    rows={a['path']:a for a in report['targets'] if a['path'] in TITO}; require(set(rows)==TITO,'Nixon target scope')
    jpg=r['nixon-contact-sheet.jpg']; webp=r['nixon-frame-28.webp']
    for p in TITO:
        a=ra[p]; e=a['source']; require(e['provider']=='nixon' and e['id']=='WHPO-7658-28' and e['publicReleaseApproved'] is False and e['cropBox']==[347,5850,1439,6595] and e['originalDimensions']==[6284,8666] and e['dimensions']==[1092,745],'Nixon evidence')
        require(sha(jpg)==e['originalSha256'] and sha(webp)==e['webpSha256'] and sha(r['nixon-item.html'])==e['metadataSha256'] and sha(r['nixon-rights.html'])==e['rightsSha256'] and webp==ro['overlay/'+p],'Nixon byte evidence')
        require(row_for(ro[CAT],p)==rows[p]['newRow'].encode() and rows[p]['source']==e,'Nixon row evidence')
    with Image.open(io.BytesIO(jpg)) as original, Image.open(io.BytesIO(webp)) as derived:
        rgb=ImageOps.exif_transpose(original).convert('RGB'); require(list(rgb.size)==[6284,8666] and derived.size==(1092,745) and derived.convert('RGB').tobytes()==rgb.crop((347,5850,1439,6595)).tobytes(),'Nixon crop pixels')
    for p in sorted(TITO):
        old=row_for(eo[CAT],p); new=row_for(ro[CAT],p)
        require(old.split(b'|')[:-4]==new.split(b'|')[:-4],'Calendar identity changed')
        require(eo[CAT].count(old)==1,'Ambiguous replacement row')
        eo[CAT]=eo[CAT].replace(old,new,1); eo['overlay/'+p]=ro['overlay/'+p]; ea[p]=ra[p]
    em.update(actions=[ea[a['path']] for a in em['actions']],archivalReplacements=25,editorialGraphics=6,note='25 archival positions and six explicitly labeled non-photographic calendar graphics; review only.')
    eo['manifest.json']=(json.dumps(em,ensure_ascii=False,indent=2)+'\n').encode()
    require(len(eo)==37 and sum(a['source']['provider']=='chronikologio-editorial' for a in ea.values())==6,'Final scope')
    with zipfile.ZipFile(out,'x',zipfile.ZIP_DEFLATED) as z:
        for p,b in sorted(eo.items()):
            info=zipfile.ZipInfo(p,(2026,12,5,0,0,0)); info.compress_type=zipfile.ZIP_DEFLATED; z.writestr(info,b)
    require(read_zip(out.read_bytes())==eo,'Merged archive roundtrip')
    return {'replaced':31,'excluded':0,'archivalReplacements':25,'editorialGraphics':6,'archiveSha256':sha(out.read_bytes()),'archiveBytes':out.stat().st_size,'publicReleaseApproved':False,'originalCorpusChanged':False,'fullSourceCopyVerified':False}

def stage(out):
    from build_priority_review_profiles import build
    from verify_priority_review_profiles import inventory, verify_profile
    files=read_zip(out.read_bytes()); report=json.loads(files['manifest.json'])
    actions={r['path']:r for r in report['actions']}
    targets=json.loads(Path('source-evidence/priority-image-replacement/targets.json').read_bytes())['targets']
    acquired={}
    require(set(actions)=={t['path'] for t in targets},'Source target scope')
    for t in targets:
        p=t['path']; a=actions[p]; evidence=a['source']
        fields=row_for(files['overlay/'+t['tsv']],p).decode().split('|')
        require(fields[:-4]==t['oldRow'].split('|')[:-4] and fields[-1]==evidence['objectUrl'],'Target row identity')
        webp=files['overlay/'+p]
        require(sha(webp)==a['newSha256']==evidence['webpSha256'] and sha(webp)!=t['oldSha256'],'Target image digest')
        s={'caption':fields[-4],'credit':fields[-3],'rights':fields[-2],'classification':'hybrid-review-only'}
        acquired[p]=(s,webp,evidence)
    source=Path('data'); baseline=inventory(source)
    build(source,out.parent/out.stem/'data',targets,acquired,False,expected_count=31)
    result=verify_profile(source,out.parent,out.stem,targets,acquired,baseline,False,expected_count=31)
    require(inventory(source)==baseline,'Original data changed')
    return result

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('--research',type=Path,required=True);p.add_argument('--editorial',type=Path,required=True);p.add_argument('--out',type=Path,required=True)
    p.add_argument('--stage',action='store_true',help='Build and audit an isolated full copy for application smoke')
    a=p.parse_args()
    result=merge(a.research,a.editorial,a.out)
    if a.stage:
        result.update(stage(a.out)); result['fullSourceCopyVerified']=True
    a.out.with_suffix('.audit.json').write_text(json.dumps(result,indent=2)+'\n',encoding='utf-8')
    print(json.dumps(result,indent=2))
if __name__=='__main__':main()
