'use strict';
const fs=require('fs'), path=require('path'), vm=require('vm'), assert=require('assert'), crypto=require('crypto'), zlib=require('zlib');
const [assets,manifest,expectedHash]=process.argv.slice(2);
if(!assets||!manifest||!expectedHash)throw new Error('Usage: node verify-offline.cjs ASSETS FROZEN_JSON_OR_GZIP SHA256');
const sha=b=>crypto.createHash('sha256').update(b).digest('hex');
let raw=fs.readFileSync(manifest);if(raw[0]===31&&raw[1]===139)raw=zlib.gunzipSync(raw);
assert.equal(sha(raw),expectedHash.toLowerCase());
const frozen=JSON.parse(raw.toString('utf8'));raw=null;
const expectedIds=new Set(frozen.banks.flatMap(b=>b.questions.map(q=>q.id)));
const source=Object.fromEntries(['papers.js','banks.js','mobile.js'].map(n=>[n,fs.readFileSync(path.join(assets,n),'utf8')]));
const store=new Map(),calls=[],results=[];
const test=(name,fn)=>{try{fn();results.push({name,pass:true})}catch(e){results.push({name,pass:false,error:String(e)})}};
function boot(){const app={className:'',innerHTML:''},nav={classList:{toggle(){},remove(){}},querySelectorAll:()=>[]},events={};
 const c={window:null,console,localStorage:{getItem:k=>store.get(k)||null,setItem:(k,v)=>store.set(k,v)},scrollTo(){},confirm:()=>true,alert(){},
 HutbFiles:{imageData:hash=>{calls.push(hash);const p=path.join(assets,'question-images',hash+'.png');return fs.existsSync(p)?'data:image/png;base64,'+fs.readFileSync(p).toString('base64'):''}},
 document:{getElementById:id=>id==='app'?app:id==='limit'?{value:''}:nav,querySelector:()=>null,addEventListener:(e,f)=>events[e]=f}};
 c.window=c;vm.createContext(c);for(const [n,s] of Object.entries(source))vm.runInContext(s,c,{filename:n});
 return {c,qa:c.__mobileQA,app,click:d=>events.click({target:{tagName:'BUTTON',closest:()=>({dataset:d,disabled:false})}})};
}
const {c,qa,app,click}=boot(), status={};
const all=qa.all, paperIds=new Set(c.PAPERS.map(p=>p.paperId)),bankIds=new Set(qa.B.map(b=>b.id));
test('all frozen IDs exactly preserved and paper provenance valid',()=>{
 assert.equal(all.length,expectedIds.size);assert.equal(new Set(all.map(x=>x.q.id)).size,expectedIds.size);
 assert(all.every(x=>expectedIds.has(x.q.id)&&paperIds.has(x.q.paperId)));
 assert.equal(c.PAPERS.length,frozen.papers.length);assert.equal(bankIds.size,qa.B.length);
});
test('no extraneous source links, original views or network open actions',()=>{
 assert(!fs.existsSync(path.join(assets,'source-prefixes.json')));
 assert(c.PAPERS.every(p=>!('publicUrl'in p)&&!('source'in p)&&!('offlinePath'in p)));
 assert(all.every(x=>!('sourceRef'in x.q)));
 assert(!/整卷资料库|关联资料文件夹|使用原件来源|查看原卷|data-action="openSource"/.test(app.innerHTML));
 const java=fs.readFileSync(path.join(__dirname,'..','android','src','MainActivity.java'),'utf8');
 assert.equal((java.match(/@JavascriptInterface/g)||[]).length,1);assert(!/ACTION_VIEW|ACTION_OPEN_DOCUMENT_TREE/.test(java));
});
test('all lazy PNG references hash-match and no in-bank base64',()=>{
 const refs=new Set(source['banks.js'].match(/question-images\/[a-f0-9]{64}\.png/g)||[]);
 assert(!/data:image\//i.test(source['banks.js']));
 const folder=path.join(assets,'question-images');
 if(refs.size){assert.equal(fs.readdirSync(folder).length,refs.size);for(const ref of refs)assert.equal(sha(fs.readFileSync(path.join(assets,ref))),path.basename(ref,'.png'))}
 assert.equal(calls.length,0);
});
test('home courses exactly nonempty, design name and question count',()=>{
 assert(app.innerHTML.includes('HUTB期末复习'));assert(app.innerHTML.includes('/ '+all.length));
 const names=new Set(qa.B.filter(b=>b.questions.length).map(b=>b.course||b.name.replace(/ · (上游资料|本地资料|校内资料|投稿资料)$/,'')));
 assert.equal((app.innerHTML.match(/data-course="/g)||[]).length,names.size);
});
test('every question has exactly one objective or subjective classification',()=>{
 for(const x of all){const q=x.q;assert(qa.typeMatch(q,'all'));assert.notEqual(qa.typeMatch(q,'objective'),qa.typeMatch(q,'subjective'));if(q.type==='fill')assert(qa.typeMatch(q,'blank'));if(q.type==='calculation')assert(qa.typeMatch(q,'calculate'));status[q.answerStatus]=(status[q.answerStatus]||0)+1;}
});
const sourceQ=all.find(x=>x.q.answerStatus==='source-provided'&&x.q.type==='single'&&x.q.autoGradeAllowed!==false&&x.q.answer?.length===1&&x.q.options?.some(o=>o.key===x.q.answer[0]));
const aiQ=all.find(x=>qa.status(x.q,x.b)==='ai'&&x.q.answer?.length&&x.q.type==='short'&&typeof x.q.question==='string'&&x.q.question.length>10);
const pending=all.find(x=>qa.status(x.q,x.b)==='missing');
const img=all.find(x=>/question-images\/[a-f0-9]{64}\.png/.test(JSON.stringify([x.q.question,x.q.images])));
test('source answer selection grades and displays provenance',()=>{
 assert(sourceQ);click({qid:sourceQ.q.id});click({option:sourceQ.q.answer[0]});click({action:'submit'});
 assert.equal(qa.round.results[sourceQ.q.id].correct,true);assert(app.innerHTML.includes('原资料答案'));c.mobileBack();
});
test('AI reference shown but never automatically graded',()=>{
 assert(aiQ);click({qid:aiQ.q.id});click({action:'submit'});assert.equal(qa.round.results[aiQ.q.id].correct,null);
 assert(app.innerHTML.includes('AI参考答案｜建议手动复查'));c.mobileBack();
});
test('unverified answer remains accessible without automatic judgment',()=>{
 if(!pending)return;click({qid:pending.q.id});click({action:'submit'});assert.equal(qa.round.results[pending.q.id].correct,null);assert(app.innerHTML.includes('待核答案'));c.mobileBack();
});
test('question images load lazily only as selected',()=>{
 if(!img)return;const before=calls.length;click({qid:img.q.id});assert(calls.length>before);assert(app.innerHTML.includes('data:image/png;base64,'));c.mobileBack();
});
test('existing question progress and saved round persist',()=>{
 const fresh=boot();assert(fresh.qa.state.answers[sourceQ.q.id].last);const s=JSON.parse(store.get('hutb.papers.v1'));assert(s.answers[sourceQ.q.id]);
});
const report={questions:all.length,papers:c.PAPERS.length,courses:new Set(qa.B.filter(b=>b.questions.length).map(b=>b.course||b.name.replace(/ · (上游资料|本地资料|校内资料|投稿资料)$/,''))).size,answerStates:status,tests:results};
console.log(JSON.stringify(report));if(results.some(t=>!t.pass))process.exitCode=1;
