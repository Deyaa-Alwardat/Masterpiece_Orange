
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
  if(page==='owner-inventory')document.body.classList.add('owner-motion-cards');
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
    const concise=[
      ['[data-step-panel="1"] .oi-section-head p','Set prices, opening hours and booking preferences.'],
      ['[data-step-panel="2"] .oi-section-head p','Set the total number of desks and rooms in this workspace.'],
      ['#spaceImages>.oi-help','Choose a clear cover and add photos that show your workspace.'],
      ['.os-cover-section .os-media-title p','Shown at the top of your public workspace page.']
    ];
    concise.forEach(([selector,copy])=>{const node=workspace.querySelector(selector);if(node)node.textContent=t(copy);});

    workspace.querySelectorAll('.os-steps a').forEach((tab,i)=>{const icon=document.createElement('span');icon.className='owner-step-icon';icon.innerHTML=NX.ic(['edit','building','file','check'][i]);tab.prepend(icon);});
    workspace.querySelectorAll('.os-summary dt').forEach(dt=>{const label=dt.textContent.toLowerCase();const icon=/price/.test(label)?'wallet':/hours/.test(label)?'clock':/approval/.test(label)?'check':/photo|layout/.test(label)?'file':'building';dt.insertAdjacentHTML('afterbegin',NX.ic(icon));});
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
  if (page === 'owner-inventory' && !document.querySelector('.os-workspace')) {
    const button = document.querySelector('.oi-toolbar>a');
    if(button && actions){actions.append(button); document.querySelector('#pg>.oi-toolbar')?.remove();}
  }
  if (page === 'owner-inventory' && !document.querySelector('.os-workspace')) {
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
