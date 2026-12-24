"""Reproducible unified offline Android data preparation.
Requires only Python 3 stdlib. Verifies the exact uncompressed frozen JSON.
No original documents or signing credentials are read or copied.
"""
import argparse,base64,gzip,hashlib,json,re,sys,tempfile
from pathlib import Path

PNG_SIG=b'\x89PNG\r\n\x1a\n'
DATA_IMG=re.compile(r'data:image/([A-Za-z0-9.+-]+);base64,([A-Za-z0-9+/=]+)',re.I)
IMAGE_REF=re.compile(r'question-images/([a-f0-9]{64})\.png')
AI_RE=re.compile(r'^ai[-_ ]?(?:reference|generated|answer)(?:$|[｜|：:\s])|^ai参考答案',re.I)
HEX64=re.compile(r'^[0-9a-fA-F]{64}$')
def sha(data):return hashlib.sha256(data).hexdigest()
def compact(data):return json.dumps(data,ensure_ascii=False,separators=(',',':'))
def write_text(path,text):path.write_text(text,encoding='utf-8',newline='')
def safe_path(s):
    return isinstance(s,str) and bool(s) and not re.search(r'(^/|\\|:|(^|/)\.\.(/|$))',s)
def ai_ref(q):
    return bool(AI_RE.search(str(q.get('answerStatus',''))) or re.search(r'AI\s*参考答案|AI\s*生成答案|建议手动复查',' '.join(str(q.get(k,'') or '') for k in ['answerLabel','answerProvenance','answerSource']),re.I))
class Deduper:
    def __init__(self,root):
        self.root=Path(root)
        self.images={}
        self.count=0;self.expanded_bytes=0
    def replace(self,match):
        mime=match.group(1).lower()
        if mime!='png':raise ValueError('Frozen dataset must provide sanitized PNG images, not '+mime)
        data=base64.b64decode(match.group(2),validate=True)
        if not data.startswith(PNG_SIG) or len(data)>32*1024*1024:raise ValueError('Invalid or oversized PNG')
        digest=sha(data);self.count+=1;self.expanded_bytes+=len(data)
        if digest not in self.images:
            folder=self.root/'question-images';folder.mkdir(exist_ok=True)
            (folder/(digest+'.png')).write_bytes(data);self.images[digest]=len(data)
        return 'question-images/'+digest+'.png'
    def walk(self,obj):
        if isinstance(obj,str):
            v=DATA_IMG.sub(self.replace,obj)
            if 'data:image/' in v.lower():raise ValueError('Unprocessed image encoding')
            return v
        if isinstance(obj,list):
            for i,v in enumerate(obj):obj[i]=self.walk(v)
        elif isinstance(obj,dict):
            for k,v in list(obj.items()):obj[k]=self.walk(v)
        return obj
def prepare(manifest,expected,output,expected_questions=None,expected_papers=None):
    manifest=Path(manifest);out=Path(output)
    if out.exists():raise FileExistsError('AssetDir already exists; use a fresh directory to avoid stale data.')
    with manifest.open('rb') as f:magic=f.read(2)
    raw=gzip.open(manifest,'rb').read() if magic==b'\x1f\x8b' else manifest.read_bytes()
    digest=sha(raw)
    if not HEX64.fullmatch(expected) or digest!=expected.lower():raise ValueError('Frozen unified JSON SHA-256 mismatch')
    d=json.loads(raw);raw_size=len(raw);del raw
    banks=d['banks'];papers=d['papers'];qs=[q for b in banks for q in b['questions']]
    if not qs or not papers:raise ValueError('Empty frozen bank or paper catalog')
    if expected_questions is not None and len(qs)!=expected_questions:raise ValueError('Unexpected frozen question count')
    if expected_papers is not None and len(papers)!=expected_papers:raise ValueError('Unexpected frozen internal paper count')
    ids={p['paperId'] for p in papers}
    if len(ids)!=len(papers) or len({q['id'] for q in qs})!=len(qs):raise ValueError('Duplicate IDs')
    if any(q.get('paperId') not in ids for q in qs):raise ValueError('Question points to unknown paper')
    # Provenance maps are internal labels only. No original-file access or links.
    rows=[]
    for p in papers:
        if not safe_path(p.get('path')):raise ValueError('Unsafe paper relative path: '+p['paperId'])
        title=p.get('title') or p.get('name') or p['path'].split('/')[-1]
        rows.append(dict(course=p['course'],paperId=p['paperId'],title=title,format=p.get('format'),pages=p.get('pages')))
    for q in qs:
        for field in ('sourceRef','publicUrl','upstreamUrl'):q.pop(field,None)
    for b in banks:
        for field in ('sourceRef','publicUrl','upstreamUrl'):b.pop(field,None)
    out.mkdir(parents=True)
    source_dir=Path(__file__).resolve().parent/'app'
    for name in ('index.html','mobile.css','mobile.js','icon.png'):
        (out/name).write_bytes((source_dir/name).read_bytes())
    icon=base64.b64encode((out/'icon.png').read_bytes()).decode('ascii')
    write_text(out/'mobile.js',(out/'mobile.js').read_text(encoding='utf-8').replace('src="icon.png"','src="data:image/png;base64,'+icon+'"'))
    ai=sum(ai_ref(q) for q in qs)
    dedup=Deduper(out);dedup.walk(banks)
    js='window.BANKS='+compact(banks)+';'
    write_text(out/'banks.js',js)
    ptxt=compact(rows)
    write_text(out/'papers.js','window.PAPERS='+ptxt+';')
    # Verify all generated image references point to exact unique bytes and no
    # embedded original documents remain in package assets.
    refs=IMAGE_REF.findall(js)
    assert set(refs)==set(dedup.images)
    for digest,size in dedup.images.items():
        f=out/'question-images'/(digest+'.png')
        assert f.stat().st_size==size and sha(f.read_bytes())==digest
    report=dict(questions=len(qs),papers=len(papers),courses=len({p['course'] for p in papers}),banks=len(banks),aiReferences=ai,offlineOnly=True,manifestSha256=expected.lower(),originalJsonBytes=raw_size,banksJsBytes=(out/'banks.js').stat().st_size,imageOccurrences=dedup.count,uniqueImages=len(dedup.images),expandedImageBytes=dedup.expanded_bytes,uniqueImageBytes=sum(dedup.images.values()))
    print(compact(report))
def selftest():
    # Synthetic 1x1 PNG, independent temporary workspace; never enters build assets.
    sample='iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aK6sAAAAASUVORK5CYII='
    durl='data:image/png;base64,'+sample
    with tempfile.TemporaryDirectory(prefix='hutb-image-unit-') as t:
        x=Deduper(t);q=[{'id':'one','question':'![]('+durl+')','images':[{'dataUrl':durl}]},{'id':'two','question':'','answerText':['![]('+durl+')']},{'id':'no-picture','question':'图待补','images':[]}]
        x.walk(q)
        assert len(x.images)==1 and x.count==3 and len(q)==3 and q[1]['question']=='' and q[2]['images']==[]
        digest=next(iter(x.images));assert (Path(t)/'question-images'/(digest+'.png')).read_bytes()==base64.b64decode(sample)
        assert all(v in compact(q) for v in ['one','two','no-picture','question-images/'])
    # Minimal frozen bank has empty URL fields and still builds.
    with tempfile.TemporaryDirectory(prefix='hutb-offline-unit-') as t:
        folder=Path(t)
        fixture={'banks':[{'id':'one','questions':[{'id':'q1','paperId':'p1','question':'One question','sourceRef':'https://example.invalid/test'}]}],
                 'papers':[{'paperId':'p1','path':'math/one.pdf','course':'math','publicUrl':'','source':''}]}
        raw=compact(fixture).encode('utf-8')
        src=folder/'bank.json';src.write_bytes(raw)
        dst=folder/'assets'
        prepare(src,sha(raw),dst,1,1)
        assert not (dst/'source-prefixes.json').exists()
        assert 'sourceRef' not in (dst/'banks.js').read_text(encoding='utf-8')
        assert 'window.PAPERS=' in (dst/'papers.js').read_text(encoding='utf-8')
        assert 'https://' not in (dst/'papers.js').read_text(encoding='utf-8')
    print('Synthetic image dedup and empty-link offline frozen-data ingestion passed.')
def main():
    parser=argparse.ArgumentParser()
    parser.add_argument('--manifest');parser.add_argument('--expected-sha256');parser.add_argument('--asset-dir')
    parser.add_argument('--expected-questions',type=int);parser.add_argument('--expected-papers',type=int)
    parser.add_argument('--self-test',action='store_true')
    args=parser.parse_args()
    if args.self_test:selftest();return
    if not all((args.manifest,args.expected_sha256,args.asset_dir)):parser.error('manifest, expected SHA256 and asset-dir required')
    prepare(args.manifest,args.expected_sha256,args.asset_dir,args.expected_questions,args.expected_papers)
if __name__=='__main__':main()
