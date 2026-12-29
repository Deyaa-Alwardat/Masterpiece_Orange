/* NEXUS shared record pagination: enhance actual authorized records, never fabricate rows. */
(function(){
  'use strict';
  if(window.NXRecordPaging)return;
  const ar=()=>document.documentElement.dir==='rtl'||document.documentElement.lang==='ar';
  const T=(en,a)=>ar()?a:en;
  const navSelector='nav.am-pagination,nav.ax-pagination,nav.cb-pagination,nav.br-pages,nav.mb-pagination,nav.em-pagination,nav.ob-pagination,nav.oi-pagination,nav.wx-pagination,nav.mm-pagination,nav.ms-history-pages,nav.ef-pagination';
  const specs=[
    {record:'.ob-cards > .ob-card',size:6},
    {record:'.am-records > .am-card',size:6},
    {record:'.mn-list > .mn-row',size:5,date:true},
    {record:'.mds-panel > .mds-ticket',size:5,date:true,mixed:true},
    {record:'.dp-history > div > a',size:5,date:true},
    {record:'.mt-history > a',size:5,date:true,mixed:true},
    {record:'.vq-list-entry',size:6,mixed:true},
    {record:'.vq-offers > .vq-offer',size:6},
    {record:'.vq-panel > .vq-owner-sent',size:6,mixed:true},
    {record:'#npGrid > .np-card',size:3},
    {record:'.mp-ledger > article',size:5,date:true},
    {record:'.mp-cards > .mp-card',size:6},
    {record:'.er-recent > li',size:5},
    {record:'.or-recent .afr-deadlines > li',size:5},
    {record:'.afr-table-wrap[aria-label="Recent reservations"] table tbody > tr',size:5,table:true},
  ];
  const state=new WeakMap();
  function label(kind){return kind==='prev'?T('Previous','\u0627\u0644\u0633\u0627\u0628\u0642'):T('Next','\u0627\u0644\u062a\u0627\u0644\u064a');}
  function button(kind,disabled=false){const b=document.createElement('button');b.type='button';b.className='nx-page-button';b.textContent=label(kind);b.disabled=disabled;b.dataset.nxPageAction=kind;return b;}
  function calc(total,size,index){const pages=Math.max(1,Math.ceil(total/size));const page=Math.max(0,Math.min(Number(index)||0,pages-1));return{pages,page,start:page*size,end:Math.min((page+1)*size,total)};}
  function dateOf(record){const t=record.querySelector('time[datetime]');return t?Date.parse(t.getAttribute('datetime')):NaN;}
  function normalizeServer(){
    document.querySelectorAll(navSelector).forEach(nav=>{
      if(nav.dataset.nxPagerReady||nav.closest('.mw-ledger')||nav.hidden)return;
      const links=[...nav.querySelectorAll(':scope > a[href]')];
      if(!links.length)return;
      const which=a=>{const value=(a.getAttribute('rel')||'')+' '+(a.textContent||'').trim()+' '+(a.getAttribute('aria-label')||'');return /\bprev(?:ious)?\b|\u0627\u0644\u0633\u0627\u0628\u0642/i.test(value)?'prev':/\bnext\b|\u0627\u0644\u062a\u0627\u0644\u064a/i.test(value)?'next':null;};
      if(!links.some(a=>which(a)))return;
      const controls=[...nav.querySelectorAll(':scope > a[href], :scope > button[disabled]')];
      nav.dataset.nxPagerReady='true';nav.classList.add('nx-record-pages','nx-server-pages');
      for(const a of controls){const k=which(a);if(k){a.classList.add('nx-page-button');a.dataset.nxPageAction=k;}}
      if(!controls.some(a=>which(a)==='prev'))nav.prepend(button('prev',true));
      if(!controls.some(a=>which(a)==='next'))nav.append(button('next',true));
      if(!nav.getAttribute('aria-label'))nav.setAttribute('aria-label',T('Result pages','\u0635\u0641\u062d\u0627\u062a \u0627\u0644\u0646\u062a\u0627\u0626\u062c'));
    });
  }
  function existingServer(parent,anchor){
    // Existing MVC navigation already owns the full query and its page number.
    if(parent.matches('.mn-list')&&parent.nextElementSibling?.matches(navSelector))return true;
    if(anchor.nextElementSibling?.matches(navSelector))return true;
    if(parent.matches('.mp-cards,.mp-ledger')&&parent.parentElement?.querySelector('nav[aria-label="Pass pages"]'))return true;
    return false;
  }
  function updateGroup(parent,spec,records){
    const anchor=spec.table?parent.closest('.afr-table-wrap'):parent;
    if(!anchor||existingServer(parent,anchor))return;
    let g=state.get(parent);
    if(!g){
      const nav=document.createElement('nav');nav.className='nx-record-pages nx-local-pages';nav.setAttribute('aria-label',T('Result pages','\u0635\u0641\u062d\u0627\u062a \u0627\u0644\u0646\u062a\u0627\u0626\u062c'));
      const previous=button('prev'),next=button('next'),status=document.createElement('span');status.className='nx-page-position';status.setAttribute('role','status');
      nav.append(previous,status,next);g={nav,previous,next,status,page:0,rows:[],visible:[],initialized:false};
      state.set(parent,g);previous.addEventListener('click',()=>{g.page--;render(g,spec)});next.addEventListener('click',()=>{g.page++;render(g,spec)});
      if(spec.mixed)records[records.length-1].after(nav);else anchor.after(nav);
    }
    const rows=records.filter(r=>!r.hidden&&r.style.display!=='none'&&!r.classList.contains('is-filtered-out'));
    if(spec.date&&rows.length>1&&rows.every(r=>Number.isFinite(dateOf(r)))){
      const sorted=rows.map((r,i)=>({r,i,time:dateOf(r)})).sort((a,b)=>b.time-a.time||a.i-b.i).map(x=>x.r);
      // All records must be visible to reorder DOM safely; do not interfere with filters or forms.
      if(rows.length===records.length&&sorted.some((r,i)=>r!==rows[i])){
        const sentinel=spec.mixed?g.nav:null;for(const r of sorted)parent.insertBefore(r,sentinel);
        records=sorted;rows.splice(0,rows.length,...sorted);
      }
    }
    const changed=g.visible.length!==rows.length||g.visible.some((r,i)=>r!==rows[i]);
    if(changed&&g.initialized)g.page=0;
    if(!g.initialized){const selected=rows.findIndex(r=>r.matches('[aria-current="page"],.active'));if(selected>=0)g.page=Math.floor(selected/spec.size);g.initialized=true;}
    g.rows=records;g.visible=rows;render(g,spec);
  }
  function render(g,spec){
    const p=calc(g.visible.length,spec.size,g.page);g.page=p.page;
    const shown=new Set(g.visible.slice(p.start,p.end));const visible=new Set(g.visible);
    // A separate attribute means pager never overwrites a filter's own hidden/style state.
    for(const r of g.rows)r.toggleAttribute('data-nx-page-hidden',visible.has(r)&&!shown.has(r));
    const overflow=p.pages>1;if(g.nav.hidden===overflow)g.nav.hidden=!overflow;g.previous.disabled=p.page===0;g.next.disabled=p.page>=p.pages-1;
    const text=T('Page ','\u0635\u0641\u062d\u0629 ')+(p.page+1)+T(' of ',' \u0645\u0646 ')+p.pages;
    if(g.status.textContent!==text)g.status.textContent=text;
  }
  function scan(){
    if(!document.body)return;normalizeServer();
    for(const spec of specs){
      const groups=new Map();
      document.querySelectorAll(spec.record).forEach(r=>{const parent=r.parentElement;if(parent&&!r.closest('[data-nx-no-pagination]')){if(!groups.has(parent))groups.set(parent,[]);groups.get(parent).push(r);}});
      groups.forEach((records,parent)=>{if(records.length>spec.size||state.has(parent))updateGroup(parent,spec,records);});
    }
  }
  let queued=false;
  function queue(){if(queued)return;queued=true;requestAnimationFrame(()=>{queued=false;scan()});}
  function boot(){scan();const root=document.body;
    new MutationObserver(entries=>{if(entries.some(e=>e.type==='attributes'||[...e.addedNodes,...e.removedNodes].some(n=>n.nodeType===1&&!n.matches?.('.nx-record-pages,.nx-page-button,.nx-page-position'))))queue();})
      .observe(root,{subtree:true,childList:true,attributes:true,attributeFilter:['hidden','style']});
    document.addEventListener('change',queue);document.addEventListener('input',queue);window.addEventListener('pageshow',queue);
  }
  window.NXRecordPaging={calc,scan};
  if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',boot,{once:true});else boot();
})();
