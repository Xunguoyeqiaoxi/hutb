'use strict';
const fs=require('fs'),path=require('path'),vm=require('vm'),assert=require('assert');
const imgRef='question-images/'+'a'.repeat(64)+'.png';
const png='data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aK6sAAAAASUVORK5CYII=';
const p='p1', bank={id:'b1',name:'测试课程',chapters:[{id:p,title:'第一题集'}],questions:[
 {id:'s',paperId:p,chapterId:p,type:'single',question:'标准来源题',options:[{key:'A',text:'甲'},{key:'B',text:'乙'}],answer:['A'],answerStatus:'source-provided',autoGradeAllowed:true,source:'原资料第1题'},
 {id:'ai',paperId:p,chapterId:p,type:'short',question:'AI来源题 ![]('+imgRef+')',images:[{dataUrl:imgRef}],answer:['参考'],answerStatus:'reference',answerProvenance:'AI参考答案｜建议手动复查',autoGradeAllowed:false,source:'原资料第2题'},
 {id:'blank',paperId:p,chapterId:p,type:'short',question:'',images:[],requiresImage:true,answer:[],answerStatus:'unverified'}
]};
const bank0={id:'b0',name:'无题课程',chapters:[],questions:[]};
const raw=fs.readFileSync(path.join(__dirname,'..','app','mobile.js'),'utf8'),store=new Map(),refs=[];
function boot(){const app={className:'',innerHTML:''},nav={classList:{toggle(){},remove(){}},querySelectorAll:()=>[]},evt={};
const c={window:null,BANKS:[bank,bank0],PAPERS:[{paperId:p,course:bank.name,title:'真实卷'},{paperId:'p0',course:bank0.name,title:'无题资料'}],localStorage:{getItem:k=>store.get(k)||null,setItem:(k,v)=>store.set(k,v)},scrollTo(){},confirm:()=>true,alert(){},console,HutbFiles:{imageData(hash){refs.push(hash);return png}},document:{getElementById:id=>id==='app'?app:id==='limit'?{value:''}:nav,querySelector:()=>null,addEventListener:(name,f)=>evt[name]=f}};
c.window=c;vm.createContext(c);vm.runInContext(raw,c);return {app,qa:c.__mobileQA,click:d=>evt.click({target:{tagName:'BUTTON',closest:()=>({dataset:d,disabled:false})}}),c}}
const results=[];const t=(name,f)=>{try{f();results.push({name,pass:true})}catch(e){results.push({name,pass:false,error:String(e)})}};
const {app,qa,click,c}=boot();
t('HUTB app home only includes real course and no extras',()=>{assert(app.innerHTML.includes('HUTB期末复习'));assert(app.innerHTML.includes('测试课程'));assert(!app.innerHTML.includes('无题课程'));assert(!/整卷资料库|关联资料文件夹|原卷来源|data-action="openSource"/.test(app.innerHTML));assert.equal(refs.length,0)});
click({course:bank.name});t('course immediately opens type filters, chapters and practice',()=>{assert(app.innerHTML.includes('客观题')&&app.innerHTML.includes('主观题'));assert(app.innerHTML.includes('顺序刷题'));assert(app.innerHTML.includes('章节 / 题集'));assert(!app.innerHTML.includes('原卷与资料'))});
click({mode:'objective'});click({action:'ordered'});t('objective group only source question',()=>assert.equal(qa.round.ids.join(','),'s'));
click({option:'A'});click({action:'submit'});t('source-backed answer is graded and source shown',()=>{assert(qa.round.results.s.correct===true);assert(app.innerHTML.includes('原资料答案'));assert(app.innerHTML.includes('原资料第1题'))});
c.mobileBack();click({mode:'subjective'});click({action:'ordered'});
t('subjective group includes image and blank questions, lazy image loaded once',()=>{assert.equal(qa.round.ids.join(','),'ai,blank');assert.equal(refs.length,1);assert(app.innerHTML.includes(png));assert((app.innerHTML.match(/<img alt=/g)||[]).length===1)});
click({action:'submit'});t('AI reference explicit label and not autograded',()=>{assert(app.innerHTML.includes('AI参考答案｜建议手动复查'));assert.equal(qa.round.results.ai.correct,null)});
click({action:'next'});t('blank/missing-image question remains in practice',()=>{assert(app.innerHTML.includes('题干暂缺'));assert(app.innerHTML.includes('原图待补'))});
click({action:'submit'});t('pending question not graded',()=>assert.equal(qa.round.results.blank.correct,null));
const saved=JSON.parse(store.get('hutb.papers.v1'));saved.round={ids:['ai','blank'],index:0,title:'旧原卷练习',kind:'practice',results:{},drafts:{},from:'paper',paperId:p,bankId:''};store.set('hutb.papers.v1',JSON.stringify(saved));
const fresh=boot();fresh.click({action:'resume'});t('old original practice resume preserves progress and returns to question bank',()=>{assert(fresh.qa.state.answers.s.last);assert.equal(fresh.qa.round.ids[0],'ai');fresh.c.mobileBack();assert(fresh.app.innerHTML.includes('顺序刷题')&&!fresh.app.innerHTML.includes('原卷与资料'))});
t('Android bridge exposes only lazy image loading, no original browsing actions',()=>{const java=fs.readFileSync(path.join(__dirname,'..','android','src','MainActivity.java'),'utf8');assert.equal((java.match(/@JavascriptInterface/g)||[]).length,1);assert(!/ACTION_VIEW|ACTION_OPEN_DOCUMENT_TREE/.test(java))});
const out=JSON.stringify(results);fs.writeFileSync(path.join(__dirname,'direct-ui-fixture-result.json'),out);console.log(out);if(results.some(x=>!x.pass))process.exitCode=1;
