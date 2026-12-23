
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
  const floorEditor = document.body.dataset.serverPage === 'owner-floor-plan';
  document.querySelectorAll('#side .side-link').forEach(link=>{const label=link.querySelector('span')?.textContent.trim()||link.dataset.tip;if(label){link.setAttribute('aria-label',t(label));link.title=t(label);}});
  const titles = {'owner-dashboard':['Overview','Your spaces, guests and earnings at a glance.'],'owner-inventory':['My spaces','Create, publish and manage your workspaces.'],'owner-venue-quotes':['Event requests','Review company events and prepare offers for your spaces.'],'owner-bookings':['Bookings','Review requests and follow each booking through payment.'],'owner-financials':['Earnings & payouts','Track completed earnings and your payout history.'],'owner-feedback':['Guest reviews','Feedback from verified workspace bookings.'],'owner-messages':['Messages','Keep every guest conversation in one place.'],'owner-profile':['My profile','Your personal details and profile photo.'],'owner-settings':['Settings','Manage preferences, security and support.']};
  const title = floorEditor ? ['Floor layout','Arrange your desks and rooms before saving.'] : titles[page];
  if(floorEditor){
    document.body.classList.add('owner-floor-studio');
    document.querySelectorAll('#pg a[href*="/Owners/Inventory"]').forEach(link=>{
      const target=new URL(link.href,location.origin);
      if(target.hash==='#spaceImages')target.searchParams.set('step','3');
      if(link.textContent.trim()==='Manage units')target.searchParams.set('step','2');
      link.href=target.href;
    });
  }
  if (title) {
    document.title = t(title[0]) + " | NEXUS";
    const heading = document.querySelector('.pg-title h1'), sub = document.querySelector('.pg-title p');
    if (heading) heading.textContent = t(title[0]);
    if (sub) sub.textContent = t(title[1]);
  }
  if(page==='owner-inventory'&&!floorEditor)document.body.classList.add('owner-motion-cards');
  const workspace = document.querySelector('.os-workspace');
  if(workspace){
    document.body.classList.add('owner-workspace-editor');
    workspace.querySelectorAll('.os-current-counts span').forEach((span,i)=>span.textContent=t(['Desks','Private rooms','Meeting rooms'][i]));
    const detailsPanel=workspace.querySelector('[data-step-panel="1"]');
    const detailsSummary=detailsPanel?.querySelector('.os-summary');
    if(detailsSummary){[...detailsSummary.children].forEach((tile,i)=>tile.classList.add(i<2?'owner-price-tile':'owner-setting-row'));}
    if(detailsPanel){
      const address=detailsPanel.querySelector(':scope>p[data-no-i18n]:not(.oi-help)'),description=detailsPanel.querySelector(':scope>p.oi-help[data-no-i18n]');
      if(address||description){const about=document.createElement('section');about.className='owner-listing-about';const heading=document.createElement('h4');heading.textContent=t('About this space');about.append(heading);if(address){address.classList.add('owner-address');address.insertAdjacentHTML('afterbegin',NX.ic('pin'));about.append(address);}if(description)about.append(description);detailsSummary.after(about);}
    }
    if(detailsPanel&&detailsSummary){
      detailsPanel.classList.add('owner-details-studio');
      const grid=document.createElement('div');grid.className='owner-details-grid';
      const facts=document.createElement('div');facts.className='owner-facts-column';
      const context=document.createElement('aside');context.className='owner-context-column';
      detailsSummary.before(grid);grid.append(facts,context);facts.append(detailsSummary);
      const about=detailsPanel.querySelector('.owner-listing-about');if(about)context.append(about);
      const services=detailsPanel.querySelector('.os-service-chips');
      if(services&&services.children.length){
        const section=document.createElement('section');section.className='owner-services-panel';
        const title=document.createElement('h4');title.textContent=t('Desk services');section.append(title,services);context.append(section);
        [...services.children].forEach(chip=>{const text=chip.textContent.trim();const parts=text.split(' · ');chip.replaceChildren();const icon=document.createElement('span');icon.className='owner-service-symbol';const serviceName=parts[0].toLowerCase();const kind=/coffee|قهو/.test(serviceName)?'coffee':/project|عرض/.test(serviceName)?'projector':/snack|وجبة|وجبات/.test(serviceName)?'snacks':/tea|شاي/.test(serviceName)?'tea':'other';chip.dataset.serviceKind=kind;icon.innerHTML=kind==='other'?NX.ic('zap'):'<svg class="i" aria-hidden="true"><use href="/assets/icons/bootstrap-services.svg#'+kind+'"/></svg>';icon.setAttribute('aria-hidden','true');const name=document.createElement('strong');name.dataset.noI18n='';name.textContent=parts.shift();const price=document.createElement('small');price.dataset.noI18n='';price.textContent=parts.join(' · ');chip.append(icon,name,price);});
      }
    }
    workspace.querySelectorAll('.os-step>.oi-section-head>div').forEach((head,i)=>{head.classList.add('owner-studio-heading');const icon=document.createElement('span');icon.className='owner-panel-symbol';icon.innerHTML=NX.ic(i?'building':'edit');icon.setAttribute('aria-hidden','true');head.prepend(icon);});
    workspace.querySelectorAll('.os-current-counts>div').forEach((tile,i)=>{const icon=document.createElement('span');icon.className='owner-inventory-symbol';icon.innerHTML=NX.ic(i===2?'users':'building');icon.setAttribute('aria-hidden','true');tile.prepend(icon);});
    const batch=workspace.querySelector('.os-batch');
    if(batch){const heading=document.createElement('header');heading.className='owner-batch-heading';heading.innerHTML='<span class="owner-panel-symbol">'+NX.ic('edit')+'</span><div><h4>'+esc(t('Update your inventory'))+'</h4><p>'+esc(t('Adjust the totals, then save your changes.'))+'</p></div>';batch.prepend(heading);}
    const overview=workspace.querySelector('[data-step-panel="4"]');
    if(overview){
      overview.classList.add('owner-overview-studio');overview.dataset.listingState=workspace.querySelector('.os-heading .oi-status')?.dataset.state||'';
      const heading=overview.querySelector('h3'),intro=overview.querySelector(':scope>p.oi-help'),kicker=overview.querySelector(':scope>.oi-eyebrow');
      if(heading){const header=document.createElement('header');header.className='owner-overview-head';heading.before(header);const symbol=document.createElement('span');symbol.className='owner-panel-symbol';symbol.innerHTML=NX.ic('shield');symbol.setAttribute('aria-hidden','true');const copy=document.createElement('div');if(kicker)copy.append(kicker);copy.append(heading);if(intro)copy.append(intro);header.append(symbol,copy);}
      const duplicate=overview.querySelector(':scope>a');if(duplicate)duplicate.hidden=true;
      const facts=overview.querySelector('.os-summary');
      if(facts){
        facts.classList.add('owner-overview-facts');const cards=[...facts.children];
        cards.forEach((card,i)=>{card.classList.add(i===0?'owner-overview-identity':'owner-overview-row');if(i){const label=card.querySelector('dt');label?.insertAdjacentHTML('afterbegin','<span class="owner-overview-icon">'+NX.ic(['','desk','file','layers'][i])+'</span>');}});
        const identity=cards[0]?.querySelector('dd');
        if(identity){
          const name=identity.textContent.trim(),cover=workspace.querySelector('.os-cover-gallery img'),place=workspace.querySelector('.os-heading p'),status=workspace.querySelector('.os-heading .oi-status');
          identity.removeAttribute('data-no-i18n');identity.replaceChildren();
          if(cover){const photo=cover.cloneNode();photo.className='owner-overview-cover';photo.alt='';identity.append(photo);}
          else{const placeholder=document.createElement('span');placeholder.className='owner-overview-placeholder';placeholder.innerHTML=NX.ic('building');placeholder.setAttribute('aria-hidden','true');identity.append(placeholder);}
          const copy=document.createElement('div');copy.className='owner-overview-identity-copy';
          const title=document.createElement('h4');title.dataset.noI18n='';title.textContent=name;copy.append(title);
          if(place){const location=document.createElement('p');location.dataset.noI18n='';location.innerHTML=NX.ic('pin');location.append(document.createTextNode(place.textContent));copy.append(location);}
          if(status)copy.append(status.cloneNode(true));identity.append(copy);
        }
      }
      const notice=overview.querySelector(':scope>.oi-notice.success');
      if(notice){notice.classList.add('owner-overview-status');notice.insertAdjacentHTML('afterbegin',NX.ic('check-c'));}
      const actions=overview.querySelector(':scope>.oi-toolbar');if(actions){actions.classList.add('owner-overview-actions');actions.querySelector('a')?.insertAdjacentHTML('beforeend',NX.ic('external'));actions.querySelector('button')?.insertAdjacentHTML('afterbegin',NX.ic(overview.dataset.listingState==='paused'?'eye':'eye-off'));}
    }
    const concise=[
      ['[data-step-panel="1"] .oi-section-head p','Set prices, opening hours and booking preferences.'],
      ['[data-step-panel="2"] .oi-section-head p','Set the total number of desks and rooms in this workspace.'],
      ['#spaceImages>.oi-help','Choose a clear cover and add photos that show your workspace.'],
      ['.os-cover-section .os-media-title p','Shown at the top of your public workspace page.']
    ];
    concise.forEach(([selector,copy])=>{const node=workspace.querySelector(selector);if(node)node.textContent=t(copy);});

    workspace.querySelectorAll('.os-steps a').forEach((tab,i)=>{const icon=document.createElement('span');icon.className='owner-step-icon';icon.innerHTML=NX.ic(['edit','building','file','check'][i]);tab.prepend(icon);});
    workspace.querySelectorAll('.os-summary:not(.owner-overview-facts) dt').forEach(dt=>{const label=dt.textContent.toLowerCase();const icon=/price/.test(label)?'wallet':/hours/.test(label)?'clock':/approval/.test(label)?'check':/photo|layout/.test(label)?'file':'building';dt.insertAdjacentHTML('afterbegin',NX.ic(icon));});
    document.body.dataset.themedControls='';
    document.querySelectorAll('#selectedWorkspace select,.oi-dialog select').forEach(select=>select.dataset.nxSelect='');
    if(NX.FormControls)NX.FormControls.enhance();
    else {const css=document.createElement('link');css.rel='stylesheet';css.href='/shared/components/form-controls.css';document.head.append(css);const js=document.createElement('script');js.src='/js/workspace-controls.js';document.body.append(js);}
    const backLink=workspace.querySelector(':scope>a');if(backLink){const text=backLink.querySelector('span');if(text)backLink.replaceChildren();if(text){backLink.innerHTML=NX.ic('arrow-l');backLink.append(text);}}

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

  }
  if (page === 'owner-inventory' && !floorEditor && !document.querySelector('.os-workspace')) {
    const button = document.querySelector('.oi-toolbar>a');
    if(button && actions){actions.append(button); document.querySelector('#pg>.oi-toolbar')?.remove();}
  }
  if (page === 'owner-inventory' && !floorEditor && !document.querySelector('.os-workspace')) {
    document.body.classList.add('owner-spaces-library');
    const filters=document.querySelector('.oi-filters');
    if(filters){
      const search=filters.querySelector('input[name="q"]'),select=filters.querySelector('select'),submit=filters.querySelector('button[type="submit"]');
      if(search){const wrap=document.createElement('div');wrap.className='owner-search-field';search.before(wrap);wrap.innerHTML=NX.ic('search');wrap.append(search);}
      if(submit){submit.innerHTML=NX.ic('search')+'<span>'+esc(t('Search'))+'</span>';submit.classList.add('btn-primary');submit.classList.remove('btn-secondary');}
      if(select){
        document.body.dataset.themedControls='';select.dataset.nxSelect='';
        if(NX.FormControls)NX.FormControls.enhance(filters);
        else {
          const style=document.createElement('link');style.rel='stylesheet';style.href='/shared/components/form-controls.css';document.head.append(style);
          const script=document.createElement('script');script.src='/js/workspace-controls.js';document.body.append(script);
        }
      }
    }
    document.querySelectorAll('.os-space-card').forEach((card,index)=>{
      card.style.setProperty('--card-order',Math.min(index,5));
      const image=card.querySelector('.sp-plan'),status=card.querySelector('.oi-status');
      if(image&&status)image.append(status);
      const loc=card.querySelector('.loc');if(loc)loc.insertAdjacentHTML('afterbegin',NX.ic('pin'));
      const breakdown=card.querySelector('.owner-unit-breakdown');
      if(breakdown){
        const counts=[...breakdown.querySelectorAll('b')];
        if(counts.length===3){
          const labels=['Desks','Private rooms','Meeting rooms & halls'];
          breakdown.replaceChildren();counts.forEach((count,index)=>{const item=document.createElement('span');item.innerHTML=NX.ic(['building','building','users'][index]);item.append(count,document.createTextNode(' '+t(labels[index])));breakdown.append(item);});
        }
      }
      const manage=card.querySelector('.sp-cta');if(manage)manage.setAttribute('aria-label',t('Manage workspace')+' '+card.querySelector('h3').textContent);
    });
    const q=new URLSearchParams(location.search);
    const empty=document.querySelector('.oi-list .oi-empty');
    if(empty&&(q.get('q')||q.get('status'))){
      const copy=empty.querySelector('p'),link=empty.querySelector('a');
      if(copy)copy.textContent=t('Try another name or clear the filters to see your spaces.');
      if(link){link.href='/Owners/Inventory';link.textContent=t('Clear filters');link.className='btn btn-secondary';}
    }
  }
  if(page==='owner-messages'){
    document.body.classList.add('owner-messages-studio');
    const inbox=document.querySelector('#mmInbox'), empty=inbox?.querySelector('.mm-empty-pane'), listEmpty=inbox?.querySelector('.mm-list-empty');
    const toolbar=inbox?.querySelector('.mm-toolbar');
    if(toolbar){const status=toolbar.querySelector('p');if(status){status.classList.add('owner-inbox-status');const copy=status.querySelector('span:not(.mm-sql-dot)');if(copy)copy.textContent=t('Your workspace inbox');}}
    if(empty){
      const heading=empty.querySelector('h2');if(heading)heading.textContent=t('Keep every guest in the loop');
      const copy=empty.querySelector('p');if(copy)copy.textContent=t('Open a conversation to discuss arrival times, booking details or workspace needs.');
      const link=empty.querySelector('.mm-text-link');if(link){link.classList.add('btn','btn-secondary');link.insertAdjacentHTML('afterbegin',NX.ic('calendar'));link.insertAdjacentHTML('beforeend',NX.ic('arrow-r'));}
      const note=document.createElement('span');note.className='owner-inbox-note';note.innerHTML=NX.ic('lock');note.append(document.createTextNode(t('Conversations are saved to your account.')));empty.append(note);
    }
    if(listEmpty&&!inbox.querySelector('#mmThread')){
      inbox.classList.add('owner-inbox-empty');
      const filtered=!!new URLSearchParams(location.search).get('q')||new URLSearchParams(location.search).get('unread')==='true';
      if(!filtered){const detail=listEmpty.querySelector('p');if(detail)detail.textContent=t('Your guest conversations will appear here.');}
    }
    const close=document.querySelector('#mmStartDialog [data-mm-close]');if(close)close.innerHTML=NX.ic('close');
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
        const empty = data.every(point => point.value === 0);
        if (empty) {
          svg = '<div class="owner-chart-empty"><span class="owner-empty-icon">'+NX.ic('wallet')+'</span><h3>'+esc(t('Your earnings start here'))+'</h3><p>'+esc(t('Completed, paid bookings will build your earnings history.'))+'</p><a class="btn btn-secondary" href="/Owners/Bookings">'+esc(t('View bookings'))+NX.ic('arrow-go')+'</a></div>';
        }
        earnings.innerHTML=svg+(empty?'':'<p class="owner-chart-note" role="status">'+esc(t('Net earnings')+': '+money(total)+' JOD')+'</p>')+'<details><summary>'+esc(t('View chart data'))+'</summary><table><caption class="sr">'+esc(t('Net earnings in JOD'))+'</caption><thead><tr><th scope="col">'+esc(t('Month'))+'</th><th scope="col">JOD</th></tr></thead><tbody>'+data.map(p=>'<tr><th scope="row">'+esc(p.label)+'</th><td>'+money(p.value)+'</td></tr>').join('')+'</tbody></table></details>';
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
  if(page==='owner-profile'){
    document.body.classList.add('owner-profile-studio');document.body.dataset.themedControls='';
    const form=document.getElementById('profileForm');
    if(form){
      form.querySelectorAll('select').forEach(select=>select.dataset.nxSelect='');
      if(NX.FormControls)NX.FormControls.enhance(form);else{const css=document.createElement('link');css.rel='stylesheet';css.href='/shared/components/form-controls.css';document.head.append(css);const script=document.createElement('script');script.src='/js/workspace-controls.js';document.body.append(script);}
      const emailHint=form.querySelector('.profile-email-field .field-hint');if(emailHint)emailHint.insertAdjacentHTML('afterbegin',NX.ic('lock'));
      const cancel=document.getElementById('cancelProfile');if(cancel){cancel.insertAdjacentHTML('afterbegin',NX.ic('refresh'));}
    }
    document.querySelectorAll('label[for=avatarUpload]').forEach(label=>{label.tabIndex=0;label.setAttribute('role','button');label.addEventListener('keydown',event=>{if(event.key==='Enter'||event.key===' '){event.preventDefault();document.getElementById('avatarUpload')?.click();}});});
    const completion=document.querySelector('.profile-completion');if(completion){const label=completion.querySelector('strong');if(label)label.textContent=t('Saved profile completeness');const note=completion.querySelector('p');if(note)note.textContent=t('Optional details can be added whenever you are ready.');}
    const identity=document.querySelector('.identity-body');if(identity){
      const note=identity.querySelector('.identity-note');if(note){const text=note.querySelector('span');if(text)text.textContent=t('Workspace names, prices and public details are managed separately.');const link=document.createElement('a');link.href='/Owners/Inventory';link.className='owner-profile-spaces';link.textContent=t('Manage my spaces');link.insertAdjacentHTML('beforeend',NX.ic('arrow-r'));note.after(link);}
    }
    const security=document.querySelector('#account-security');if(security){security.classList.add('owner-profile-security');security.querySelector('a')?.insertAdjacentHTML('beforeend',NX.ic('arrow-r'));}
  }
  if(page==='owner-financials'){
    document.body.classList.add('owner-finance-studio');document.body.dataset.themedControls='';
    const overview=document.querySelector('.ew-overview'),balance=overview?.querySelector('.ew-balance'),intro=overview?.querySelector(':scope>div:first-child');
    if(balance){
      const label=balance.querySelector(':scope>span'),badge=intro?.querySelector('.ew-simulation');
      if(label){const head=document.createElement('div');head.className='owner-balance-heading';head.innerHTML=NX.ic('wallet');label.before(head);head.append(label);}
      if(badge){badge.insertAdjacentHTML('afterbegin',NX.ic('shield'));balance.append(badge);}if(intro&&intro!==balance)intro.hidden=true;
    }
    document.querySelectorAll('.ew-stats>section').forEach((card,i)=>card.style.setProperty('--finance-order',i));
    const formula=document.querySelector('.ew-reconciliation');if(formula){formula.querySelectorAll(':scope>div').forEach((item,i)=>{const label=item.querySelector('span');if(label)label.insertAdjacentHTML('afterbegin',NX.ic(['receipt','wallet','check-c'][i]));});const details=document.createElement('details');details.className='owner-finance-breakdown';const summary=document.createElement('summary');summary.innerHTML=NX.ic('receipt');const label=document.createElement('span');label.textContent=t('How completed earnings are calculated');summary.append(label);summary.insertAdjacentHTML('beforeend',NX.ic('chev-d'));formula.before(details);details.append(summary,formula);}
    const ledger=document.querySelector('.ew-ledger'),tabs=ledger?.querySelectorAll('.ew-ledger-heading nav a');
    tabs?.forEach((tab,i)=>tab.insertAdjacentHTML('afterbegin',NX.ic(i?'wallet':'receipt')));
    const filters=ledger?.querySelector('.ew-filters');
    if(filters){filters.setAttribute('role','search');filters.setAttribute('aria-label',t('Filter financial records'));
      const input=filters.querySelector('input[type=search]');if(input){const wrap=document.createElement('div');wrap.className='owner-finance-search';input.before(wrap);wrap.innerHTML=NX.ic('search');wrap.append(input);}
      filters.querySelector('button[type=submit]')?.insertAdjacentHTML('afterbegin',NX.ic('filter'));
      const filtered=!!input?.value.trim()||filters.querySelector('select[name=status]')?.value!=='all';
      const empty=ledger.querySelector('.mb-empty');if(empty){
        const icon=empty.querySelector(':scope>.i');if(icon){const badge=document.createElement('span');badge.className='owner-finance-empty-icon';badge.setAttribute('aria-hidden','true');icon.before(badge);badge.append(icon);}
        const copy=document.createElement('div');copy.className='owner-finance-empty-copy';const heading=empty.querySelector('h3'),description=empty.querySelector('p');if(heading)copy.append(heading);if(description)copy.append(description);empty.querySelector('.owner-finance-empty-icon')?.after(copy);
        const action=empty.querySelector('a'),payouts=filters.querySelector('[name=tab]')?.value==='payouts';
        if(filtered){if(description)description.textContent=t('Try another reference or status, or clear your filters.');if(action){action.href=tabs?.[payouts?1:0]?.href||'/Owners/Financials';action.textContent=t('Clear filters');}}
        else if(payouts&&action){action.href=tabs?.[0]?.href||'/Owners/Financials';action.textContent=t('View booking earnings');}
        if(action){action.classList.remove('btn-ghost');action.classList.add('btn-secondary');action.insertAdjacentHTML('beforeend',NX.ic(filtered?'refresh':'arrow-r'));}
      }
    }
    document.querySelectorAll('.ew-filters select,.ew-draft select').forEach(select=>select.dataset.nxSelect='');
    if(NX.FormControls)NX.FormControls.enhance();else{const css=document.createElement('link');css.rel='stylesheet';css.href='/shared/components/form-controls.css';document.head.append(css);const script=document.createElement('script');script.src='/js/workspace-controls.js';document.body.append(script);}
    document.querySelectorAll('.ew-record').forEach((card,i)=>card.style.setProperty('--finance-order',Math.min(i,5)));
    const close=document.querySelector('[data-ew-close]');if(close)close.innerHTML=NX.ic('close');
  }
  if(page==='owner-feedback'){
    document.body.classList.add('owner-reviews-studio');
    const stats=document.querySelector('.ef-stats'), workspace=document.querySelector('.ef-workspace'),filters=document.querySelector('.ef-filters'),results=document.querySelector('.ef-results');
    if(stats){stats.hidden=false;stats.setAttribute('aria-label',t('Review summary for selected workspaces'));stats.querySelectorAll('.ef-stat').forEach((card,i)=>card.style.setProperty('--review-order',i));}
    document.querySelector('.ef-summary .ef-panel')?.removeAttribute('hidden');
    if(filters&&workspace){
      filters.hidden=false;filters.setAttribute('role','search');filters.setAttribute('aria-label',t('Filter guest reviews'));workspace.before(filters);
      const input=filters.querySelector('input[type=search]');if(input){const wrap=document.createElement('div');wrap.className='owner-review-search';input.before(wrap);wrap.innerHTML=NX.ic('search');wrap.append(input);}
      filters.querySelector('button[type=submit]')?.classList.add('owner-review-apply');
      document.body.dataset.themedControls='';filters.querySelectorAll('select').forEach(select=>select.dataset.nxSelect='');
      if(NX.FormControls)NX.FormControls.enhance(filters);else{const css=document.createElement('link');css.rel='stylesheet';css.href='/shared/components/form-controls.css';document.head.append(css);const script=document.createElement('script');script.src='/js/workspace-controls.js';document.body.append(script);}
      const filtered=!!input?.value.trim()||!!filters.querySelector('[name=spaceId]')?.value||!!filters.querySelector('[name=rating]')?.value||filters.querySelector('[name=sort]')?.value!=='newest';
      if(filtered&&!results?.querySelector('.ef-results-heading .ef-clear')){const clear=document.createElement('a');clear.className='ef-clear';clear.href='/Owners/Feedback';clear.textContent=t('Clear filters');results?.querySelector('.ef-results-heading')?.append(clear);}
      const empty=results?.querySelector('.ef-empty');if(empty){
        const symbol=empty.querySelector(':scope>.i');if(symbol){const badge=document.createElement('span');badge.className='owner-review-empty-icon';badge.setAttribute('aria-hidden','true');symbol.before(badge);badge.append(symbol);}
        const heading=empty.querySelector('h3'),description=empty.querySelector('p'),action=empty.querySelector('a');
        if(filtered){if(heading)heading.textContent=t('No reviews match these filters');if(description)description.textContent=t('Try another workspace, rating or search term.');if(action){action.href='/Owners/Feedback';action.textContent=t('Clear filters');}}
        else{if(heading)heading.textContent=t('Your first guest review starts here');if(description)description.textContent=t('After a completed booking, guests can share a rating and feedback. You will find it here.');}
        if(action){action.classList.remove('btn-ghost');action.classList.add('btn-secondary');action.insertAdjacentHTML('beforeend',NX.ic(filtered?'refresh':'arrow-r'));}
      }
    }
    const summary=document.querySelector('.ef-summary');if(summary&&workspace)workspace.append(summary);
    const trust=document.querySelector('.ef-trust');if(trust){const heading=trust.querySelector('h2'),copy=trust.querySelector('p');if(heading)heading.textContent=t('Verified guest feedback');if(copy)copy.textContent=t('Only guests with completed bookings can review. You can message them privately from the review details.');}
    document.querySelectorAll('.ef-review-card').forEach((card,i)=>{card.style.setProperty('--review-order',Math.min(i,5));card.querySelector('.of-space-name')?.insertAdjacentHTML('afterbegin',NX.ic('building'));});
    const close=document.querySelector('[data-ef-close]');if(close)close.innerHTML=NX.ic('close');
  }
  const settings=document.querySelector('.settings-shortcuts');
  if(settings) {
    document.body.classList.add('owner-settings-studio');
    const groups=[
      {id:'preferences',label:'Preferences',ids:['preferences','time-zone'],forms:['preferencesForm']},
      {id:'account-security',label:'Security',ids:['account-security'],forms:[]},
      {id:'account-updates',label:'Updates',ids:['account-updates','account-update'],forms:[]},
      {id:'contact-support',label:'Support',ids:['contact-support','your-requests'],forms:[]}
    ];
    settings.replaceChildren();
    groups.forEach((group,index)=>{
      const link=document.createElement('a');link.href='#'+group.id;link.setAttribute('aria-controls',group.id);
      const badge=document.createElement('span');badge.className='owner-settings-nav-icon';badge.setAttribute('aria-hidden','true');badge.innerHTML=NX.ic(['settings','shield','inbox','chat'][index]);
      const copy=document.createElement('span');copy.className='owner-settings-nav-copy';const title=document.createElement('strong');title.textContent=t(group.label);const hint=document.createElement('small');hint.textContent=t(['Notifications and display time','Password and account access','Recent account activity','Help and request history'][index]);copy.append(title,hint);link.append(badge,copy);settings.append(link);group.link=link;
    });
    const groupFor=id=>groups.find(g=>g.ids.includes(id)||g.ids.some(i=>document.getElementById(i)?.contains(document.getElementById(id))))||groups[0];
    function select(group){
      const main=document.querySelector('.settings-main');if(main)main.dataset.settingsSection=group.id;
      groups.forEach(g=>{
        g.link.toggleAttribute('aria-current',g===group);
        if(g===group)g.link.setAttribute('aria-current','page');
        [...g.ids,...g.forms].forEach(id=>{const node=document.getElementById(id);if(node)node.hidden=g!==group;});
      });
      document.querySelector('.settings-account-help')?.setAttribute('hidden','');
    }
    document.body.dataset.themedControls='';
    document.querySelector('label[for=Edit_TimeZone]')?.setAttribute('for','settingsTimeZone');
    document.querySelectorAll('.settings-main select').forEach(select=>select.dataset.nxSelect='');
    if(NX.FormControls)NX.FormControls.enhance();else{const css=document.createElement('link');css.rel='stylesheet';css.href='/shared/components/form-controls.css';document.head.append(css);const script=document.createElement('script');script.src='/js/workspace-controls.js';document.body.append(script);}
    const push=document.getElementById('browser-notifications');if(push){
      const details=document.createElement('details');details.className='owner-device-settings';const summary=document.createElement('summary');summary.innerHTML=NX.ic('bell');const label=document.createElement('span');label.textContent=t('Browser notifications');summary.append(label);const status=push.querySelector('#pushState');if(status)summary.append(status);summary.insertAdjacentHTML('beforeend',NX.ic('chev-d'));push.before(details);details.append(summary,push);
    }
    const cancel=document.getElementById('cancelSettings');cancel?.insertAdjacentHTML('afterbegin',NX.ic('refresh'));
    const supportButton=document.querySelector('#supportForm button[type=submit]');if(supportButton){supportButton.querySelector('[aria-hidden=true]')?.remove();supportButton.insertAdjacentHTML('beforeend',NX.ic('send'));}
    document.querySelectorAll('.settings-ticket .settings-chevron').forEach(chevron=>chevron.innerHTML=NX.ic('chev-d'));
    const updatesEmpty=document.querySelector('#account-updates .settings-empty');if(updatesEmpty)updatesEmpty.insertAdjacentHTML('afterbegin',NX.ic('inbox'));
    select(groupFor(location.hash.slice(1)));
    window.addEventListener('hashchange',()=>select(groupFor(location.hash.slice(1))));
    const error=document.querySelector('.settings-field-error:not(:empty),.input-validation-error');
    if(error){const group=groups.find(g=>g.ids.some(id=>document.getElementById(id)?.contains(error)));if(group)select(group);}
  }
  // Keep explanations available without competing with the daily tasks.
  if (document.body.dataset.serverPage === 'owner-dashboard') {
    document.querySelectorAll('p.od-note').forEach(note => {
      const details = document.createElement('details');
      details.className = 'owner-context';
      const summary = document.createElement('summary');
      const section = note.closest('section');
      let label = 'Calculation and timing details';
      if (section?.querySelector('#odEarnings')) label = 'How earnings are calculated';
      else if (section?.querySelector('.owner-occupancy')) label = 'How occupancy is calculated';
      else if (section?.id === 'bookingRequests') label = 'Booking and payment details';
      else if (section?.querySelector('.od-booking,.od-empty')) label = 'Booking schedule details';
      else label = 'Payment simulation details';
      summary.textContent = t(label);
      note.before(details);
      details.append(summary, note);
    });
  }

  // Match the owner workspace reference using the existing live sections.
  const overview = document.getElementById('ownerOverview');
  if (overview) {
    document.body.classList.add('owner-reference-dashboard');
    const pageHeading = document.querySelector('.pg-head');
    if (pageHeading) pageHeading.hidden = true;
    const intro = overview.querySelector('h2');
    intro.textContent = t('Welcome back,');
    const role = document.createElement('span');
    role.textContent = t('Space owner');
    intro.append(document.createElement('br'), role);
    overview.querySelector('p').textContent = t("Here’s what’s happening with your spaces today.");
    const date = overview.querySelector('.od-badge');
    const introCopy = overview.firstElementChild;
    introCopy.append(date);
    const heroActions = document.createElement('div');
    heroActions.className = 'owner-hero-actions';
    [
      ['Manage bookings','/Owners/Bookings',true,'calendar'],
      ['Add a space','/Owners/Inventory?new=true',false,'plus']
    ].forEach(([label,href,primary,icon])=>{
      const link = document.createElement('a');
      link.className = 'btn '+(primary?'btn-primary':'btn-secondary');
      link.href=href;
      link.innerHTML=esc(t(label))+NX.ic(icon);
      heroActions.append(link);
    });
    overview.append(heroActions);

    const dateText = date.querySelector('time');
    if (dateText?.dateTime) {
      const parsed = new Date(dateText.dateTime + '+03:00');
      if (!Number.isNaN(parsed.valueOf())) {
        dateText.textContent = new Intl.DateTimeFormat(NX.i18n?.rtl ? 'ar-JO' : 'en-GB', {
          weekday:'short', day:'numeric', month:'short', timeZone:'Asia/Amman'
        }).format(parsed);
      }
    }
    const metrics = [...document.querySelectorAll('#pg .g4 .stat')];
    if (Number(metrics[1]?.querySelector('strong')?.textContent.trim()) > 0) {
      metrics[1].classList.add('needs-attention');
    }
    // Move existing sections so native form handlers and live data stay attached.
    const analytics = document.querySelector('.od-analytics');
    const lower = document.querySelector('#pg > .g-main');
    if (lower && analytics) {
      const daily = lower.querySelector(':scope > .stack');
      const supplementary = lower.querySelector(':scope > aside');
      const requests = daily?.children[0], guests = daily?.children[1];
      const snapshot = supplementary?.children[0], spaces = supplementary?.children[1], services = supplementary?.children[2];
      if (requests && guests && snapshot && spaces && services) {
        const workday = document.createElement('section');
        workday.className = 'owner-workday';
        workday.setAttribute('aria-labelledby','ownerWorkdayTitle');
        const heading = document.createElement('h2');
        heading.id = 'ownerWorkdayTitle';
        heading.textContent = t('Your workday');
        const grid = document.createElement('div');
        grid.className = 'owner-workday-panels';
        grid.append(requests,guests,services);
        workday.append(heading,grid);
        analytics.before(workday);
        const breakdown = document.createElement('details');
        breakdown.className = 'owner-financial-breakdown';
        const summary = document.createElement('summary');
        summary.textContent = t('Earnings breakdown');
        breakdown.append(summary,snapshot);
        document.getElementById('odEarnings').closest('section').append(breakdown);
        spaces.classList.add('owner-space-list');
        lower.before(spaces);
        lower.remove();
        const schedule = document.createElement('a');
        schedule.className='link';
        schedule.href='/Owners/Bookings?when=today&status=confirmed';
        schedule.textContent=t('View today');
        guests.querySelector('.panel-h').append(schedule);
        const rules = document.createElement('details');
        rules.className = 'owner-workday-rules';
        const rulesTitle = document.createElement('summary');
        rulesTitle.textContent = t('Booking and timing guide');
        rules.append(rulesTitle);
        [requests,guests,services].forEach(section=>{
          const footer=document.createElement('div');
          footer.className='owner-task-actions';
          const link=section.querySelector('.panel-h > a');
          if (link) footer.append(link);
          section.append(footer);
          const context=section.querySelector('.owner-context');
          if (context) {
            const entry=document.createElement('div');
            const title=document.createElement('strong');
            title.textContent=context.querySelector('summary').textContent;
            entry.append(title,...context.querySelectorAll('p'));
            rules.append(entry);
            context.remove();
          }
        });
        if (rules.children.length > 1) workday.append(rules);
        const taskStates = [
          [requests,'inbox','No requests waiting for your approval.'],
          [guests,'calendar','No confirmed guests scheduled today.'],
          [services,'coffee','No desk service requests waiting.']
        ];
        taskStates.forEach(([section,iconName,emptyText])=>{
          const empty=section.querySelector('.od-empty');
          if (!empty) return;
          section.classList.add('owner-quiet-task');
          const icon=document.createElement('span');
          icon.className='owner-task-icon';
          icon.setAttribute('aria-hidden','true');
          icon.innerHTML=NX.ic(iconName);
          section.prepend(icon);
          empty.replaceChildren(document.createTextNode(t(emptyText)));
        });


      }
    }
    const activeCard = document.querySelector('#pg .g4 .stat');
    const counts = activeCard?.querySelector('strong')?.textContent.match(/\d+/g)?.map(Number);
    if (counts?.length === 2 && counts[1] > 0) {
      const meter = document.createElement('meter');
      meter.className = 'owner-active-meter';
      meter.min = 0; meter.max = counts[1]; meter.value = counts[0];
      meter.setAttribute('aria-label', t('Active spaces'));
      activeCard.append(meter);
    }


    analytics.querySelectorAll(':scope > section .panel-h h2').forEach(h=>{
      const icon=document.createElement('span');icon.className='owner-section-icon';
      icon.innerHTML=NX.ic(h.textContent.includes('Occupancy')?'building':'wallet');
      h.prepend(icon);
    });
    const donut = document.querySelector('.owner-occupancy');
    if (donut) {
      const occupied = Number(progress.value), total = Number(progress.dataset.total||0);
      const percent = total ? Math.round(occupied / total * 100) : 0;
      donut.querySelector('svg').insertAdjacentHTML('afterend','<span class="owner-donut-value" data-no-i18n>'+percent+'%</span>');
      const legend=donut.querySelector('div');
      legend.replaceChildren();
      [[t('Booked units'),occupied],[t('Available units'),Math.max(0,total-occupied)]].forEach(([name,value])=>{
        const line=document.createElement('div');
        line.className='owner-occupancy-key';
        const label=document.createElement('span');label.textContent=name;
        const number=document.createElement('b');number.textContent=value;number.dataset.noI18n='';
        line.append(label,number);legend.append(line);
      });
    }

  }
  const emptyButtons=document.querySelectorAll('.mm-empty [data-mm-new],.mm-empty [data-new-conversation]');
  if(document.querySelector('.mm-toolbar button'))emptyButtons.forEach(button=>button.hidden=true);
  if(!matchMedia('(prefers-reduced-motion: reduce)').matches){
    const cards=[...document.querySelectorAll('.stat,.ob-stats>a,.ef-stat,.ew-stats>section,.os-space-card')];
    cards.forEach((card,index)=>{card.style.setProperty('--enter-delay',Math.min(index,5)*45+'ms');card.classList.add('owner-reveal');});
  }
}));
