"""Render the actual offline Android frontend in an isolated headless browser.
This is a frontend render, not a device screenshot. No user browser profile.
"""
from pathlib import Path
import argparse, hashlib, json, os, re
from playwright.sync_api import sync_playwright

def sha(path):return hashlib.sha256(path.read_bytes()).hexdigest()
def main():
    ap=argparse.ArgumentParser()
    ap.add_argument('--assets',required=True);ap.add_argument('--output',required=True)
    ap.add_argument('--chromium',required=True);ap.add_argument('--home-only',action='store_true')
    args=ap.parse_args()
    assets=Path(args.assets).resolve();out=Path(args.output).resolve();out.mkdir(parents=True,exist_ok=True)
    chrome=Path(args.chromium).resolve()
    if not chrome.is_file() or 'headless' not in chrome.name.lower():raise SystemExit('Use a cached standalone headless shell, not the user browser')
    results=[]
    with sync_playwright() as p:
        browser=p.chromium.launch(executable_path=str(chrome),headless=True,args=['--disable-gpu','--disable-background-networking','--no-first-run','--no-default-browser-check','--hide-scrollbars'])
        ctx=browser.new_context(viewport={'width':412,'height':915},screen={'width':412,'height':915},device_scale_factor=1,is_mobile=True,has_touch=True,locale='zh-CN')
        ctx.route('http://**/*',lambda r:r.abort());ctx.route('https://**/*',lambda r:r.abort())
        page=ctx.new_page();errors=[]
        page.on('pageerror',lambda err:errors.append(str(err)))
        page.goto((assets/'index.html').as_uri(),wait_until='load',timeout=60000)
        page.wait_for_function("window.__mobileQA && window.__mobileQA.all.length>0",timeout=60000)
        assert page.locator('h1').inner_text()=='HUTB期末复习'
        def screenshot(name):
            page.wait_for_timeout(200)
            target=out/name
            page.screenshot(path=str(target),full_page=False,animations='disabled')
            results.append({'name':name,'sha256':sha(target),'bytes':target.stat().st_size})
        screenshot('Android-首页.png')
        if args.home_only:
            assert not errors,errors
            browser.close();print(json.dumps({'render':'actual offline frontend mobile viewport','screenshots':results},ensure_ascii=False));return
        selector=r"""(wanted)=>{
         const qa=window.__mobileQA;
         const safe=x=>{const q=x.q;const question=String(q.question||''),label=String(q.source||q.sourcePath||q.category||'');
         const txt=[question,label,...(q.options||[]).map(o=>o.text),...(Array.isArray(q.answerText)?q.answerText:[q.answerText||'']),String(q.analysis||'')].join(' ');
         return question.length>=8&&question.length<130&&!/data:image|question-images\/|[A-Za-z]:\\|https?:\/\/|\b1[3-9][0-9]{9}\b|QQ号|微信号|身份证|姓名[:：]|学号[:：]/i.test(txt)&&String(q.analysis||'').length<260&&label.length<160&&(q.options||[]).every(o=>String(o.text||'').length<70)};
         const pool=qa.all.filter(x=>safe(x)&&qa.status(x.q,x.b)===wanted&&x.q.type==='single'&&x.q.answer?.length===1&&x.q.options?.some(o=>o.key===x.q.answer[0])&&(wanted!=='source'||x.q.autoGradeAllowed!==false));
         const best=pool.find(x=>/计算机网络|操作系统|编译原理|软件工程/.test(x.b.course||x.b.name))||pool[0];
         if(!best)throw Error('No safe compact '+wanted+' objective example');
         qa.begin([best],'practice','刷题练习');return {id:best.q.id,key:best.q.answer[0],status:wanted};
        }"""
        page.on('dialog',lambda d:d.accept())
        for kind,name in [('source','Android-原资料答案.png'),('ai','Android-AI参考答案.png')]:
            item=page.evaluate(selector,kind)
            page.locator('button[data-option="'+item['key']+'"]').click()
            page.locator('button[data-action="submit"]').click()
            expected='原资料答案' if kind=='source' else 'AI参考答案｜建议手动复查'
            assert page.locator('body').inner_text().find(expected)>=0
            verdict=page.evaluate("(id)=>window.__mobileQA.round.results[id].correct",item['id'])
            assert verdict is True if kind=='source' else verdict is None
            screenshot(name);results[-1].update({'questionId':item['id'],'answerStatus':kind,'autoVerdict':verdict})
            page.evaluate('window.mobileBack()')
        assert not errors,errors
        browser.close()
    print(json.dumps({'render':'actual packaged HTML/JS in isolated Chromium headless shell, not Android device','screenshots':results},ensure_ascii=False))
if __name__=='__main__':main()
