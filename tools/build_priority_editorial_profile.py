"""Original non-photographic calendar graphics for the eight unresolved priority paths.
Use only geometric artwork and factual calendar labels. No public release approval.
"""
import argparse, io, json, zipfile
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
from build_priority_nara_profile import load_nara
from replace_final_nine_images import read_prior
from replace_priority_images_review import sha
from build_priority_review_profiles import build
from verify_priority_review_profiles import inventory, verify_profile

SOURCE_URL='https://github.com/gs-applabs/san-shmera/blob/feat/wpf-heritage-shell/docs/PRIORITY-EDITORIAL-REPLACEMENTS-EL.md'
PEOPLE='data/images/photos/people/'
CARDS={
 PEOPLE+'09-16-b-1891-57b5e8.webp': ('Καρλ Ντένιτς','Karl Dönitz','16.09.1891','ΓΕΝΝΗΣΗ / BIRTH','archive','#6587a7'),
 PEOPLE+'01-16-d-2014-e4955e.webp': ('Χίρου Ονόντα','Hiroo Onoda','16.01.2014','ΘΑΝΑΤΟΣ / DEATH','compass','#67978e'),
 PEOPLE+'05-19-b-1890-980326.webp': ('Χο Τσι Μιν','Ho Chi Minh','19.05.1890','ΓΕΝΝΗΣΗ / BIRTH','archive','#b79a68'),
 PEOPLE+'05-04-d-1980-5b76f4.webp': ('Γιόσιπ Μπροζ Τίτο','Josip Broz Tito','04.05.1980','ΘΑΝΑΤΟΣ / DEATH','columns','#8ca3a9'),
 PEOPLE+'05-07-b-1892-86c024.webp': ('Γιόσιπ Μπροζ Τίτο','Josip Broz Tito','07.05.1892','ΓΕΝΝΗΣΗ / BIRTH','columns','#a99d78'),
 PEOPLE+'04-21-d-1946-d474ec.webp': ('Τζων Μέυναρντ Κέυνς','John Maynard Keynes','21.04.1946','ΘΑΝΑΤΟΣ / DEATH','book','#8a9b79'),
 PEOPLE+'06-05-b-1883-6ce3f5.webp': ('Τζων Μέυναρντ Κέυνς','John Maynard Keynes','05.06.1883','ΓΕΝΝΗΣΗ / BIRTH','book','#b29b6f'),
 'data/images/photos/events/w-03-23-1919-26cb3.webp': ('Μιλάνο, 1919','Milan, 1919','23.03.1919','ΙΣΤΟΡΙΚΟ ΓΕΓΟΝΟΣ / EVENT','calendar','#a38d80'),
}

def require(ok,msg):
    if not ok: raise ValueError(msg)

def font(size,bold=False):
    return ImageFont.truetype('DejaVuSans-Bold.ttf' if bold else 'DejaVuSans.ttf',size)

def render(spec):
    name,en,date,kind,motif,accent=spec
    im=Image.new('RGB',(768,960),'#17242e'); d=ImageDraw.Draw(im)
    cream='#f3eee1'; muted='#c7d0d5'; ink='#273c4c'
    d.rounded_rectangle((24,24,744,936),radius=26,outline=accent,width=3)
    d.rectangle((48,48,720,122),fill=ink)
    d.text((72,69),'ΧΡΟΝΙΚΟΛΟΓΙΟ  /  CHRONIKOLOGIO',font=font(23,True),fill=cream)
    d.text((384,165),kind,font=font(22),fill=muted,anchor='mm')
    d.ellipse((230,206,538,514),fill=ink,outline=accent,width=4)
    d.ellipse((251,227,517,493),outline='#435563',width=2)
    if motif=='archive':
        d.rounded_rectangle((294,282,474,436),radius=10,outline=cream,width=5)
        d.rectangle((315,307,453,335),fill=accent)
        for y in (352,377,402): d.line((317,y,451,y),fill=cream,width=4)
    elif motif=='compass':
        d.ellipse((296,272,472,448),outline=cream,width=5)
        d.line((384,286,384,434),fill=muted,width=2); d.line((310,360,458,360),fill=muted,width=2)
        d.polygon([(384,286),(413,387),(384,369),(355,387)],fill=accent)
        d.polygon([(384,434),(355,333),(384,351),(413,333)],fill=cream)
    elif motif=='columns':
        d.polygon([(286,309),(384,264),(482,309)],outline=cream,width=5)
        d.line((290,323,478,323),fill=accent,width=7)
        for x in (318,361,404,447): d.rectangle((x,337,x+12,421),fill=cream)
        d.line((288,435,480,435),fill=accent,width=7)
    elif motif=='book':
        d.polygon([(282,300),(370,316),(384,332),(398,316),(486,300),(486,418),(398,431),(384,443),(370,431),(282,418)],outline=cream,width=5)
        d.line((384,332,384,443),fill=accent,width=4)
        for x in (298,410):
            for y in (344,365,386): d.line((x,y,x+56,y+8),fill=muted,width=3)
    else:
        d.rounded_rectangle((292,285,476,435),radius=10,outline=cream,width=5)
        d.rectangle((292,311,476,339),fill=accent)
        for x in (328,371,414):
            for y in (358,394): d.rectangle((x,y,x+21,y+18),outline=cream,width=2)
    size=45
    while d.textlength(name,font=font(size,True))>665: size-=1
    d.text((384,572),name,font=font(size,True),fill=cream,anchor='mm')
    d.text((384,622),en,font=font(28),fill=muted,anchor='mm')
    d.line((100,670,668,670),fill=accent,width=2)
    d.text((384,716),date,font=font(47,True),fill=cream,anchor='mm')
    d.rounded_rectangle((56,796,712,902),radius=14,fill='#304552')
    d.text((384,829),'ΠΡΩΤΟΤΥΠΗ ΕΙΚΟΝΟΓΡΑΦΗΣΗ',font=font(23,True),fill=cream,anchor='mm')
    d.text((384,866),'ΟΧΙ ΙΣΤΟΡΙΚΗ ΦΩΤΟΓΡΑΦΙΑ / NOT A PHOTO',font=font(18,True),fill=cream,anchor='mm')
    out=io.BytesIO(); im.save(out,'WEBP',lossless=True,method=6); raw=out.getvalue()
    with Image.open(io.BytesIO(raw)) as check:
        require(check.format=='WEBP' and check.size==im.size and check.convert('RGB').tobytes()==im.tobytes(),'Graphic roundtrip')
    return raw

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    for n in ('prior','nara','out'): parser.add_argument('--'+n,type=Path,required=True)
    a=parser.parse_args()
    base=Path('source-evidence/priority-image-replacement')
    targets=json.loads((base/'targets.json').read_bytes())['targets']
    pin=json.loads((base/'final-nine.json').read_bytes())['priorArtifact']
    acquired=load_nara(a.nara,read_prior(a.prior,pin,targets),targets)
    require(len(acquired)==23 and {t['path'] for t in targets}-set(acquired)==set(CARDS),'Pending scope')
    hashes=set()
    for path,spec in CARDS.items():
        caption=f'{spec[0]} — {spec[2]}. Πρωτότυπη ημερολογιακή εικονογράφηση, όχι ιστορική φωτογραφία.'
        credit='Chronikologio / GS App Labs — original programmatic editorial graphic'
        rights='Original graphic, no third-party image used; review only'
        webp=render(spec)
        hashes.add(sha(webp))
        e={'provider':'chronikologio-editorial','id':Path(path).stem,'objectUrl':SOURCE_URL,'webpSha256':sha(webp),'dimensions':[768,960],'declaredRights':rights,'imageKind':'original-calendar-illustration-not-historical-photograph','publicReleaseApproved':False}
        acquired[path]=({'caption':caption,'credit':credit,'rights':rights,'classification':'original-editorial-review-only'},webp,e)
    require(len(acquired)==31 and len(hashes)==8,'Replacement scope')
    require(all(sha(acquired[t['path']][1])!=t['oldSha256'] for t in targets),'Old image retained')
    a.out.mkdir(parents=True,exist_ok=False)
    name='editorial-31'; source=Path('data'); baseline=inventory(source)
    profile,edited=build(source,a.out/name/'data',targets,acquired,False,expected_count=31)
    profile.update(archivalReplacements=23,editorialGraphics=8,note='Eight original calendar graphics are not historical photographs; no final rights approval.')
    require(profile['replaced']==31 and profile['excluded']==0,'Missing replacement')
    with zipfile.ZipFile(a.out/(name+'.zip'),'x',zipfile.ZIP_DEFLATED) as z:
        for record in profile['actions']:
            z.write(a.out/name/record['path'],'overlay/'+record['path'])
        for rel,body in edited.items(): z.writestr('overlay/data/'+rel,body)
        z.writestr('manifest.json',json.dumps(profile,ensure_ascii=False,indent=2)+'\n')
    audit=verify_profile(source,a.out,name,targets,acquired,baseline,False,expected_count=31)
    require(inventory(source)==baseline,'Source changed')
    audit.update(archivalReplacements=23,editorialGraphics=8,originalCorpusChanged=False)
    (a.out/'audit.json').write_text(json.dumps(audit,indent=2)+'\n',encoding='utf-8')
    print(json.dumps(audit,indent=2))

if __name__=='__main__': main()
