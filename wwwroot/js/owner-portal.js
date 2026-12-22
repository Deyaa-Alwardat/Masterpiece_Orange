
/* Presentation only: server-provided counts and protected MVC forms own all data. */
document.addEventListener('DOMContentLoaded', () => queueMicrotask(() => {
  if (document.body.dataset.portal !== 'owner') return;
  const NX = window.NX, t = value => NX?.i18n?.t(value) || value;
  const esc = value => String(value).replace(/[&<>"']/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
  document.addEventListener('close', event => {
    if(event.target.id !== 'spaceDialog') return;
    const url=new URL(location.href);url.searchParams.delete('edit');url.searchParams.delete('new');history.replaceState(null,'',url);
  }, true);
  const page = document.body.dataset.page;
  const titles = {'owner-dashboard':['Overview','Your spaces, guests and earnings at a glance.'],'owner-inventory':['My spaces','Create, publish and manage your workspaces.'],'owner-bookings':['Bookings','Review requests and follow each booking through payment.'],'owner-financials':['Earnings & payouts','Track completed earnings and your payout history.'],'owner-feedback':['Guest reviews','Feedback from verified workspace bookings.'],'owner-messages':['Messages','Keep every guest conversation in one place.'],'owner-profile':['My profile','Your personal details and profile photo.'],'owner-settings':['Settings','Manage preferences, security and support.']};
  const title = titles[page];
  if (title) {
    document.title = t(title[0]) + " | NEXUS";
    const heading = document.querySelector('.pg-title h1'), sub = document.querySelector('.pg-title p');
    if (heading) heading.textContent = t(title[0]);
    if (sub) sub.textContent = t(title[1]);
  }
  const workspace = document.querySelector('.os-workspace');
  if(workspace){
    const name=workspace.querySelector('.os-heading h2'), location=workspace.querySelector('.os-heading p');
    const heading=document.querySelector('.pg-title h1'), sub=document.querySelector('.pg-title p');
    if(name&&heading){heading.textContent=name.textContent;heading.setAttribute('data-no-i18n','');}
    if(location&&sub){sub.textContent=location.textContent;sub.setAttribute('data-no-i18n','');}
  }
  if(document.querySelector('.settings-save-bar,.profile-form-footer,.os-navigation'))document.body.classList.add('owner-has-savebar');
  const actions = document.getElementById('pgActions');
  function action(label, href, primary = false) {
    const a = document.createElement('a'); a.className = 'btn ' + (primary ? 'btn-primary' : 'btn-secondary');
    a.textContent = t(label); a.href = href; actions?.append(a);
  }
  if (page === 'owner-dashboard') {
    const intro=document.getElementById('ownerOverview'), badge=intro?.querySelector('.od-badge');
    if(badge){badge.className='owner-asof';document.querySelector('.pg-title>div')?.append(badge);intro.hidden=true;}
    const chart=document.getElementById('odEarnings')?.closest('section');
    if(chart && Number(document.querySelectorAll('.g4 .stat>strong')[1]?.textContent.trim())===0)chart.parentElement.prepend(chart);
    action('View reports','/Owners/Reports');
    action('View bookings','/Owners/Bookings');
    action('Add a space','/Owners/Inventory?new=true',true);
  }
  if (page === 'owner-inventory' && !document.querySelector('.os-workspace')) {
    const button = document.querySelector('.oi-toolbar>a');
    if(button && actions){actions.append(button); document.querySelector('#pg>.oi-toolbar')?.remove();}
  }
  if (page === 'owner-bookings') action('My spaces','/Owners/Inventory');
  const earnings = document.getElementById('odEarnings'), source = document.getElementById('od-chart-data');
  if (earnings && source) {
    try {
      const points = JSON.parse(source.textContent).map(p => ({label:String(p.label),value:Number(p.value)})).filter(p=>Number.isFinite(p.value));
      const panel = earnings.closest('section'), header = panel.querySelector('.panel-h');
      header.classList.add('owner-chart-header');
      header.querySelector('.sub')?.remove();
      const periods = document.createElement('div');periods.className='owner-period';periods.setAttribute('aria-label',t('Earnings period'));
      [3,6].forEach(months=>{
        const b=document.createElement('button');b.type='button';b.textContent=months+'M';b.setAttribute('aria-label',t('Last')+' '+months+' '+t('months'));
        b.setAttribute('aria-pressed',String(months===6));b.addEventListener('click',()=>{
          periods.querySelectorAll('button').forEach(button=>button.setAttribute('aria-pressed',String(button===b)));draw(months);
        });periods.append(b);
      });header.append(periods);
      earnings.classList.add('owner-chart');
      function draw(months) {
        const data=points.slice(-months), width=640,height=238,left=46,right=20,top=18,bottom=37;
        if(!data.length){earnings.textContent=t('Earnings will appear after your first completed booking.');return;}
        const maximum=Math.max(1,...data.map(p=>p.value)),minimum=Math.min(0,...data.map(p=>p.value));
        const y=v=>top+(maximum-v)/(maximum-minimum)*(height-top-bottom);
        const x=i=>left+i*(width-left-right)/Math.max(1,data.length-1);
        const coordinates=data.map((p,i)=>x(i)+','+y(p.value)).join(' ');
        const ticks=Array.from({length:5},(_,i)=>minimum+(maximum-minimum)*i/4);
        const money=n=>new Intl.NumberFormat('en-JO',{maximumFractionDigits:2}).format(n);
        let svg='<svg viewBox="0 0 '+width+' '+height+'" role="img" aria-label="'+esc(t('Net earnings in JOD'))+'"><defs><linearGradient id="ownerEarningsFill" x1="0" y1="0" x2="0" y2="1"><stop stop-color="#7751ee" stop-opacity=".18"/><stop offset="1" stop-color="#7751ee" stop-opacity="0"/></linearGradient></defs>';
        ticks.forEach(v=>svg+='<line class="owner-grid" x1="'+left+'" x2="'+(width-right)+'" y1="'+y(v)+'" y2="'+y(v)+'"/><text x="'+(left-10)+'" y="'+(y(v)+4)+'" text-anchor="end">'+money(v)+'</text>');
        svg+='<polygon points="'+left+','+y(minimum)+' '+coordinates+' '+x(data.length-1)+','+y(minimum)+'" fill="url(#ownerEarningsFill)"/><polyline class="owner-line" points="'+coordinates+'"/>';
        data.forEach((p,i)=>{svg+='<circle class="owner-point" cx="'+x(i)+'" cy="'+y(p.value)+'" r="4" tabindex="0"><title>'+esc(p.label+': '+money(p.value)+' JOD')+'</title></circle><text x="'+x(i)+'" y="'+(height-10)+'" text-anchor="middle">'+esc(p.label)+'</text>';});
        svg+='</svg>';
        const total=data.reduce((sum,p)=>sum+p.value,0);
        earnings.innerHTML=svg+'<p class="owner-chart-note" role="status">'+esc(data.every(p=>p.value===0)?t('No completed earnings in this period. Your first paid, completed booking will appear here.'):t('Net earnings')+': '+money(total)+' JOD')+'</p><details><summary>'+esc(t('View chart data'))+'</summary><table><caption class="sr">'+esc(t('Net earnings in JOD'))+'</caption><thead><tr><th scope="col">'+esc(t('Month'))+'</th><th scope="col">JOD</th></tr></thead><tbody>'+data.map(p=>'<tr><th scope="row">'+esc(p.label)+'</th><td>'+money(p.value)+'</td></tr>').join('')+'</tbody></table></details>';
      }
      draw(6);
    } catch { /* Keep the server-rendered fallback if chart data is unavailable. */ }
  }
  const occupancy = document.querySelector('.od-occupancy'), progress = occupancy?.parentElement.querySelector('progress');
  if(occupancy && progress) {
    const occupied=Number(progress.value),total=Number(progress.getAttribute('data-total')||progress.max);
    const wrap=document.createElement('div');wrap.className='owner-occupancy';
    const percentage=total?Math.min(100,Math.max(0,occupied/total*100)):0;
    wrap.innerHTML='<svg class="owner-donut" viewBox="0 0 120 120" role="img" aria-label="'+esc(t('Occupied units')+': '+occupied+' / '+total)+'" style="--occupied:'+percentage+'"><circle cx="60" cy="60" r="45" pathLength="100"/><circle cx="60" cy="60" r="45" pathLength="100"/></svg><div><strong data-no-i18n>'+occupied+' <small>/ '+total+'</small></strong><small>'+esc(t('units occupied'))+'</small></div>';
    occupancy.replaceWith(wrap);progress.hidden=true;
  }
  const reviewSummary=document.querySelector('.ef-stats');
  if(reviewSummary && Number(reviewSummary.querySelectorAll('strong')[1]?.textContent.trim())===0 && !location.search) {
    reviewSummary.hidden=true;
    document.querySelector('.ef-summary .ef-panel')?.setAttribute('hidden','');
    document.querySelector('.ef-filters')?.setAttribute('hidden','');
  }
  const settings=document.querySelector('.settings-shortcuts');
  if(settings) {
    const groups=[
      {id:'preferences',label:'Preferences',ids:['preferences','time-zone'],forms:['preferencesForm']},
      {id:'account-security',label:'Security',ids:['account-security'],forms:[]},
      {id:'account-updates',label:'Updates',ids:['account-updates','account-update'],forms:[]},
      {id:'contact-support',label:'Support',ids:['contact-support','your-requests'],forms:[]}
    ];
    settings.replaceChildren();
    groups.forEach(group=>{
      const link=document.createElement('a');link.href='#'+group.id;link.textContent=t(group.label);settings.append(link);group.link=link;
    });
    const groupFor=id=>groups.find(g=>g.ids.includes(id)||g.ids.some(i=>document.getElementById(i)?.contains(document.getElementById(id))))||groups[0];
    function select(group){
      groups.forEach(g=>{
        g.link.toggleAttribute('aria-current',g===group);
        if(g===group)g.link.setAttribute('aria-current','page');
        [...g.ids,...g.forms].forEach(id=>{const node=document.getElementById(id);if(node)node.hidden=g!==group;});
      });
      document.querySelector('.settings-account-help')?.setAttribute('hidden','');
    }
    select(groupFor(location.hash.slice(1)));
    window.addEventListener('hashchange',()=>select(groupFor(location.hash.slice(1))));
    const error=document.querySelector('.settings-field-error:not(:empty),.input-validation-error');
    if(error){const group=groups.find(g=>g.ids.some(id=>document.getElementById(id)?.contains(error)));if(group)select(group);}
  }
  const emptyButtons=document.querySelectorAll('.mm-empty [data-mm-new],.mm-empty [data-new-conversation]');
  if(document.querySelector('.mm-toolbar button'))emptyButtons.forEach(button=>button.hidden=true);
  if(!matchMedia('(prefers-reduced-motion: reduce)').matches){
    const cards=[...document.querySelectorAll('.stat,.ob-stats>a,.ef-stat,.ew-stats>section,.os-space-card')];
    cards.forEach((card,index)=>{card.style.setProperty('--enter-delay',Math.min(index,5)*45+'ms');card.classList.add('owner-reveal');});
  }
}));
