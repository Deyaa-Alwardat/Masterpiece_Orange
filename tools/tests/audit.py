import os, re, json, collections
from urllib.parse import urlparse, urljoin
from playwright.sync_api import sync_playwright
BASE="http://localhost:8765/"
pages=["index.html"]+["pages/"+f for f in sorted(os.listdir("pages"))]
exists=lambda path: os.path.exists(path)
res=collections.defaultdict(set)
with sync_playwright() as p:
    b=p.chromium.launch()
    for theme in ["dark","light"]:
      for w,h in [(1440,900),(820,1000),(390,800)]:
        ctx=b.new_context(viewport={"width":w,"height":h}); ctx.add_init_script(f"try{{localStorage.setItem('nx-theme','{theme}')}}catch(e){{}}"); pg=ctx.new_page()
        tag=f"{theme}/{w}"
        cur=[None]
        pg.on("pageerror",lambda e:res[cur[0]].add(f"[{tag}] JS: {str(e)[:150]}"))
        pg.on("console",lambda m:res[cur[0]].add(f"[{tag}] console.{m.type}: {m.text[:150]}") if m.type in("error","warning") and "ERR_" not in m.text and "Failed to load resource" not in m.text else None)
        def rf(r):
            u=r.url
            if "localhost" in u: res[cur[0]].add(f"[{tag}] 404/failed: {u.replace(BASE,'')}")
        pg.on("requestfailed",rf)
        pg.on("response",lambda r:res[cur[0]].add(f"[{tag}] HTTP {r.status}: {r.url.replace(BASE,'')}") if "localhost" in r.url and r.status>=400 else None)
        for pth in pages:
            cur[0]=pth
            pg.goto(BASE+pth,wait_until="domcontentloaded")
            pg.wait_for_timeout(900)
            try: pg.wait_for_load_state("load",timeout=5000)
            except Exception: pass
            pg.evaluate("window.scrollTo(0,document.body.scrollHeight)"); pg.wait_for_timeout(250)
            info=pg.evaluate("""()=>{
              const out={};
              out.overflow=document.documentElement.scrollWidth>innerWidth+1;
              if(out.overflow){out.wide=[...document.querySelectorAll('body *')].filter(e=>e.getBoundingClientRect().right>innerWidth+1&&getComputedStyle(e).position!=='fixed').slice(0,3).map(e=>e.tagName+'.'+String(e.className).slice(0,40))}
              const ids={};document.querySelectorAll('[id]').forEach(e=>ids[e.id]=(ids[e.id]||0)+1);
              out.dupIds=Object.keys(ids).filter(k=>ids[k]>1);
              out.noAlt=[...document.querySelectorAll('img:not([alt])')].length;
              out.btnNoName=[...document.querySelectorAll('button,a[href]')].filter(e=>!(e.textContent.trim()||e.getAttribute('aria-label')||e.getAttribute('title')||e.querySelector('img[alt]'))).map(e=>e.outerHTML.slice(0,90)).slice(0,3);
              out.inputNoLabel=[...document.querySelectorAll('input:not([type=hidden]):not([type=checkbox]):not([type=radio]),select,textarea')].filter(e=>!(e.labels&&e.labels.length)&&!e.getAttribute('aria-label')&&!e.getAttribute('aria-labelledby')&&!e.placeholder&&!e.title).map(e=>e.outerHTML.slice(0,80)).slice(0,3);
              out.hrefs=[...new Set([...document.querySelectorAll('a[href]')].map(a=>a.getAttribute('href')))];
              out.h1=document.querySelectorAll('h1').length;
              out.empty=document.querySelector('#pg')?document.querySelector('#pg').children.length===0||!!document.querySelector('#pg .skel'):false;
              out.title=document.title;
              return out}""")
            if info["overflow"]: res[pth].add(f"[{tag}] overflow-x: {info.get('wide')}")
            if info["dupIds"]: res[pth].add(f"dup ids: {info['dupIds']}")
            if info["noAlt"]: res[pth].add(f"img without alt: {info['noAlt']}")
            if info["btnNoName"] and tag=="dark/1440": res[pth].add(f"unnamed controls: {info['btnNoName']}")
            if info["inputNoLabel"] and tag=="dark/1440": res[pth].add(f"inputs without label: {info['inputNoLabel']}")
            if info["h1"]!=1 and tag=="dark/1440": res[pth].add(f"h1 count={info['h1']}")
            if info["empty"]: res[pth].add(f"[{tag}] content still skeleton/empty")
            if tag=="dark/1440":
                base=BASE+pth
                for h in info["hrefs"]:
                    if not h or h.startswith(("#","mailto:","tel:","javascript:","http")) : continue
                    path=urlparse(urljoin(base,h)).path.lstrip("/")
                    if path and not exists(path): res[pth].add(f"broken link: {h}")
        ctx.close()
    b.close()
n=0
for k in sorted(res, key=str):
    if res[k]:
        print("##",k)
        for m in sorted(res[k]): print("  ",m); n+=1
print("TOTAL",n)
