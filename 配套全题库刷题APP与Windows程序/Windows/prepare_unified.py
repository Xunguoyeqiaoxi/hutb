import argparse, pathlib, json, hashlib, gzip, zipfile, re, base64, collections
ap=argparse.ArgumentParser()
ap.add_argument('manifest',type=pathlib.Path)
ap.add_argument('payload',type=pathlib.Path)
ap.add_argument('--expected-sha',required=True)
ap.add_argument('--fork-commit',default='',help='Optional source snapshot commit; never included as a link.')
ap.add_argument('--image-map',type=pathlib.Path,help='Internal image-map validation: only safe/cleaned output hashes accepted.')
ap.add_argument('--image-allowlist',type=pathlib.Path,help='Public reproducible build safe hash list, without private paths.')
ap.add_argument('--expected-questions',type=int,default=6295)
ap.add_argument('--expected-papers',type=int,default=129)
a=ap.parse_args()
assert not a.fork_commit or re.fullmatch('[0-9a-f]{40}',a.fork_commit), 'If supplied, fork commit must be full lowercase SHA'
raw=a.manifest.read_bytes()
if raw[:2]==b'\x1f\x8b': raw=gzip.decompress(raw)
dig=hashlib.sha256(raw).hexdigest()
assert dig.lower()==a.expected_sha.lower(),'Frozen manifest SHA mismatch'
d=json.loads(raw)
banks,papers=d['banks'],d['papers']
qs=[q for b in banks for q in b['questions']]
assert len(qs)==a.expected_questions and len(papers)==a.expected_papers
assert len({q['id'] for q in qs})==len(qs) and len({p['paperId'] for p in papers})==len(papers)
assert all(q['paperId'] in {p['paperId'] for p in papers} for q in qs)
assert bool(a.image_map) ^ bool(a.image_allowlist),'Provide exactly one approved image hash source'
if a.image_map:
    m=json.loads(a.image_map.read_bytes())
    allowed={v['sha256']:bool(v.get('requiresReview')) for v in m.values() if v['status'] in ('safe','cleaned') and v.get('sha256')}
else:
    allowed=json.loads(a.image_allowlist.read_bytes())['approvedPngHashes']
assert all(re.fullmatch('[a-f0-9]{64}',key) for key in allowed)
def rel(s):
    if s is None or s=='':return False
    return not re.search(r'^(?:[A-Za-z]:|[/\\])',s) and not any(x in ('','..','.') for x in s.replace('\\','/').split('/')) and ':' not in s
# Offline-only build: reject external source-opening fields and absolute paths.
for p in papers:
    assert p.get('paperId') and p.get('title') and p.get('course')
    assert not p.get('publicUrl') and not p.get('source') and not p.get('availableOffline'),('external or local original-access field found',p['paperId'])
    if p.get('path'):assert rel(p['path'])
    for key in ('localSourcePath','sourcePath'):
        assert not p.get(key),('local source path present',p['paperId'])
# Embed only study provenance, not original documents or document-opening locations.
papers=[{k:p[k] for k in ('paperId','course','title')} for p in papers]
source_titles={p['paperId']:p['title'] for p in papers}
for q in qs:
    assert not q.get('sourceRef'),('external question source reference found',q['id'])
    if q.get('sourcePath'):assert rel(q['sourcePath'])
    assert not re.search(r'https?://|^[A-Za-z]:[\\/]',q.get('source') or '',re.I),('question source must be a human-readable title',q['id'])
    if 'AI参考' in (q.get('answerLabel') or '') or q.get('answerStatus') in ('ai-reference','ai_reference','reference'):assert q.get('autoGradeAllowed') is not True
    if q.get('requiresReview'):assert q.get('autoGradeAllowed') is not True
# Replace duplicate base64 images with content-addressed tokens and store each exact verified PNG once.
pat=re.compile(r'data:image/(?:png|jpe?g|webp|gif|bmp);base64,([A-Za-z0-9+/=]+)',re.I)
images={}
def walk(obj):
    if isinstance(obj,str):
        def replace(m):
            png=base64.b64decode(m.group(1),validate=True)
            sha=hashlib.sha256(png).hexdigest()
            assert sha in allowed,'Unapproved embedded image'
            assert png.startswith(b'\x89PNG\r\n\x1a\n'),'Expected sanitized PNG'
            if sha not in images:images[sha]=png
            return 'hutbimg:'+sha
        # Old tokens cannot arrive unverified; they are generated only from the frozen input.
        assert 'hutbimg:' not in obj,'Unexpected prepacked reference'
        out=pat.sub(replace,obj)
        assert 'data:image/' not in out.lower(),'Unparsed image in frozen input'
        return out
    if isinstance(obj,list):return [walk(x) for x in obj]
    if isinstance(obj,dict):return {k:walk(v) for k,v in obj.items()}
    return obj
# Track partially redacted image use: explicitly tell users and disable automatic grading on the associated question.
packed=[]
for b in banks:
    ans=dict(b)
    qq=[]
    for q in b['questions']:
        r=walk(q)
        r.pop('sourceRef',None);r.pop('sourcePath',None)
        r['source']=r.get('source') or source_titles[r['paperId']]
        # Historical banks used one-element arrays; cross-platform importer may emit a string.
        if isinstance(r.get('answerText'),str):r['answerText']=[r['answerText']] if r['answerText'] else []
        if r.get('answerText') is None:r['answerText']=[]
        if r.get('type')=='fill':r['type']='blank'
        tokens=re.findall(r'hutbimg:([a-f0-9]{64})',json.dumps(r,ensure_ascii=False))
        if any(allowed[t] for t in tokens):
            r['requiresReview']=True;r['autoGradeAllowed']=False
            r['imageReviewStatus']='requiresReview';r['imageReviewNote']='原图局部隐私遮挡，部分字迹或连线缺失，请手动复查。'
        qq.append(r)
    ans['questions']=qq;packed.append(ans)
assert len(packed)==len(banks)
# Compute exact runtime-gradeable count using the application's explicit source status and safeguards.
def grade(q):
    return bool(q.get('answer')) and q.get('answerStatus') in ('source','source-provided') and q.get('autoGradeAllowed') is True and q.get('requiresReview') is not True and q.get('type') in ('single','multiple','judge') and q.get('reviewStatus')!='needs_review' and not re.search('ai-reference|推导|冲突|待核',(q.get('answerStatus') or '')+' '+(q.get('answerProvenance') or ''),re.I)
gradecount=sum(grade(q) for b in packed for q in b['questions'])
a.payload.mkdir(parents=True,exist_ok=True)
for name,arr in [('banks.json.gz',packed),('papers.json.gz',papers)]:
    with (a.payload/name).open('wb') as of:
        with gzip.GzipFile(fileobj=of,mode='wb',mtime=0,compresslevel=6) as f:f.write(json.dumps(arr,ensure_ascii=False,separators=(',',':')).encode())
with zipfile.ZipFile(a.payload/'images.zip','w',compression=zipfile.ZIP_STORED) as z:
    for sha,png in sorted(images.items()):
        info=zipfile.ZipInfo(sha+'.png',(1980,1,1,0,0,0));z.writestr(info,png)
source=pathlib.Path(__file__).parent
# The allowlist contains only approved output hashes; no original private hashes, paths, or raw values.
(source/'approved_image_hashes.json').write_text(json.dumps({'approvedPngHashes':{k:allowed[k] for k in sorted(images)}},indent=2),encoding='utf-8')
(source/'PublicSourcePolicy.g.cs').write_text('internal static class PublicSourcePolicy { public const string ForkCommit="'+a.fork_commit+'"; public const int ExpectedBanks='+str(len(banks))+', ExpectedQuestions='+str(len(qs))+', ExpectedPapers='+str(len(papers))+', ExpectedAutoGrade='+str(gradecount)+', ExpectedImages='+str(len(images))+'; }\n',encoding='utf-8')
summary={'inputSha256':dig,'forkCommit':a.fork_commit,'banks':len(banks),'questions':len(qs),'papers':len(papers),'autoGrade':gradecount,'uniqueApprovedPng':len(images),'partialPng':sum(allowed[h] for h in images),'linkedPapers':0,'offlinePapers':0,'studyProvenanceOnly':True,'assetSha256':{k:hashlib.sha256((a.payload/k).read_bytes()).hexdigest() for k in ('banks.json.gz','papers.json.gz','images.zip')},'assetBytes':{k:(a.payload/k).stat().st_size for k in ('banks.json.gz','papers.json.gz','images.zip')}}
(a.payload/'build-data.json').write_text(json.dumps(summary,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(summary,ensure_ascii=False))