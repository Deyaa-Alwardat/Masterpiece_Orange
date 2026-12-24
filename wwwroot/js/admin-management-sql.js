// The browser arranges MVC markup. SQL and protected native forms make every decision.
document.addEventListener('DOMContentLoaded', () => {
    const NX = window.NX;
    const page = NX.Portal.init({role:'admin', page:'admin-management', title:'Users & bookings', sub:'Review accounts and reservations before confirming a change.'});
    const content = document.getElementById('adminManagementContent');
    if (!page || !content) return;
    page.replaceChildren(...Array.from(content.childNodes)); content.remove();

    const t=v=>NX.i18n.t(v), make=(tag,cls,value)=>{const el=document.createElement(tag);if(cls)el.className=cls;if(value!==undefined)el.textContent=value;return el;};
    const standalone=page.querySelector('.am-standalone>[data-am-record]');
    if(standalone){
     const back=standalone.querySelector(':scope>.am-back');if(back){back.classList.add('am-record-back');standalone.prepend(back);}
     const facts=standalone.querySelector(':scope>.am-facts');
     facts?.querySelectorAll('div').forEach(el=>{const dt=el.querySelector('dt'),dd=el.querySelector('dd');if(!dt||!dd)return;const label=dt.textContent.trim(),value=dd.textContent.trim();
      if(['Status','Payment status',t('Status'),t('Payment status')].includes(label)){
       if(['Confirmed','Completed','Paid','Active',t('Confirmed'),t('Completed'),t('Paid'),t('Active')].includes(value))dd.classList.add('am-record-good');
       else if(['Cancelled','Rejected','Declined','Suspended',t('Cancelled'),t('Rejected'),t('Declined'),t('Suspended')].includes(value))dd.classList.add('am-record-bad');
       else if(['Pending','Approved','Requested',t('Pending'),t('Approved'),t('Requested')].includes(value))dd.classList.add('am-record-pending');
      }
      if(['Total',t('Total')].includes(label))el.classList.add('am-record-amount');
     });
    }
    const filters=page.querySelector('.am-filters');
    if(filters){
        document.body.dataset.themedControls='';
        filters.querySelectorAll('select').forEach(el=>el.dataset.nxSelect='');
        const search=filters.querySelector('#managementSearch');if(search){const wrap=make('span','am-search-wrap');wrap.innerHTML='<svg class="i" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" aria-hidden="true"><circle cx="10.5" cy="10.5" r="6.5"/><path d="m16 16 4 4"/></svg>';search.before(wrap);wrap.append(search);search.placeholder=t('Search records');}
        if(!document.getElementById('nx-am-controls-style')){const css=document.createElement('link');css.id='nx-am-controls-style';css.rel='stylesheet';css.href='/shared/components/form-controls.css?v=20261224-admin-management';document.head.append(css);}
        if(NX.FormControls)NX.FormControls.enhance(page);else if(!document.getElementById('nx-am-controls-script')){const script=document.createElement('script');script.id='nx-am-controls-script';script.src='/js/workspace-controls.js?v=20261224-admin-management';document.head.append(script);}
    }
    page.querySelectorAll('.am-tabs a').forEach((link,i)=>{const el=make('span','');el.innerHTML='<svg class="i" aria-hidden="true"><use href="#'+['i-users','i-building','i-video'][i]+'"></use></svg>';link.prepend(el);});
    const records=page.querySelector('.am-records'),heading=page.querySelector('.am-heading'),tab=filters?.querySelector('input[name="Tab"]')?.value;
    if(records&&heading&&tab){
        const rows=[...records.querySelectorAll(':scope>.am-card')], accounts=tab==='accounts',statusMap=new Map();
        for(const row of rows){
            const header=row.querySelector('header'),reference=header?.querySelector('.am-reference'),status=header?.querySelector('.am-badge'),name=row.querySelector('h3'),email=row.querySelector('.am-email'),footer=row.querySelector('footer');
            if(!reference||!status||!name||!email||!footer)continue;
            const state=status.dataset.state||'unknown',old=statusMap.get(state)||{label:status.textContent,count:0};old.count++;statusMap.set(state,old);
            const identity=make('div','am-row-identity'),context=make('div','am-row-context'),stateBox=make('div','am-row-state');
            const desc=[...row.querySelectorAll(':scope>p:not(.am-email)')],total=row.querySelector('.am-summary'),company=row.querySelector(':scope>.am-badge');
            const initials=make('span','am-row-initials',(name.textContent.trim().split(/\s+/).slice(0,2).map(x=>Array.from(x)[0]||'').join('')||'•').toUpperCase());initials.setAttribute('aria-hidden','true');identity.append(initials,name,email);if(accounts&&desc[0]){const role=desc[0].querySelector('b');if(role)context.append(role);else context.append(desc[0]);}else desc.forEach(el=>context.append(el));
            stateBox.append(status);if(company)stateBox.append(company);
            const nodes=[reference,identity,context];if(!accounts){const value=make('div','am-row-total');if(total)value.append(total);nodes.push(value);}nodes.push(stateBox,footer);row.replaceChildren(...nodes);
        }
        records.classList.add('am-row-list');if(!accounts)records.classList.add('am-booking-list');
        if(rows.length){
            const header=make('div','am-list-header');header.setAttribute('aria-hidden','true');
            (accounts?['Reference','Account','Role','Status','Action']:['Reference','Customer','Provider / date','Payment','Status','Action']).forEach(x=>header.append(make('span','',t(x))));
            records.prepend(header);

            const total=Number(heading.querySelector('b')?.textContent.trim());
            const note=make('p','am-summary-note',t('Status overview')+' · '+rows.length+(Number.isFinite(total)&&total>rows.length?' / '+total:'')+' '+t('records'));
            const summary=make('div','am-summary-grid');summary.dataset.kind=tab;
            const countOf=(...states)=>states.reduce((n,state)=>n+(statusMap.get(state)?.count||0),0);
            const groups=accounts?[
                ['Accounts in view',rows.length,'All loaded accounts','i-users','neutral'],
                ['Active',countOf('active'),'Can sign in','i-check-c','good'],
                ['Pending',countOf('pending'),'Awaiting activation','i-clock','pending'],
                ['Suspended',countOf('suspended'),'Access suspended','i-lock','bad']
            ]:[
                ['Reservations in view',rows.length,'Matching loaded records','i-calendar','neutral'],
                ['Needs review',countOf('pending','requested'),'Pending / requested','i-clock','pending'],
                ['Approved',countOf('approved'),'Not yet confirmed','i-check-c','pending'],
                ['Confirmed / completed',countOf('confirmed','completed'),'Confirmed or finished','i-check-c','good'],
                ['Cancelled / declined',countOf('cancelled','declined','rejected'),'Closed reservations','i-x','bad']
            ];
            for(const [label,value,detail,ico,tone] of groups){const tile=make('article','am-summary-chip');tile.dataset.tone=tone;const sign=make('span','am-summary-icon');sign.setAttribute('aria-hidden','true');sign.innerHTML='<svg class="i"><use href="#'+ico+'"></use></svg>';tile.append(make('span','',t(label)),make('strong','',String(value)),sign,make('small','',t(detail)));summary.append(tile);}
            heading.before(note,summary);window.NXRecordPaging?.scan();
        }
    }
    window.addEventListener('pageshow', event => { if (event.persisted) location.reload(); });
    const dialog = document.getElementById('adminManagementDialog'), body = document.getElementById('amDialogBody');
    let request = null, opener = null;
    const enhance = () => NX.i18n.walk?.(page);
    enhance();
    if (dialog?.showModal) {
        dialog.querySelector('[data-am-close]').addEventListener('click', () => dialog.close());
        dialog.addEventListener('close', () => {
            request?.abort(); request = null; body.replaceChildren(); body.removeAttribute('aria-busy');
            document.body.classList.remove('am-modal-open'); opener?.focus({preventScroll:true});
        });
        document.addEventListener('click', event => {
            const link = event.target.closest('[data-am-detail]');
            if (!link || event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
            const url = new URL(link.href);
            if (url.origin !== location.origin || !/^\/Admin\/Management\/Details(?:\/[1-9]\d*)?$/.test(url.pathname)) return;
            event.preventDefault();
            if (!dialog.open) { opener = link; dialog.showModal(); document.body.classList.add('am-modal-open'); }
            load(url);
        });
    }
    async function load(url, form) {
        request?.abort(); request = new AbortController();
        const active = request, timer = setTimeout(() => active.abort(), 15000);
        url.searchParams.set('partial','true');
        body.textContent = NX.i18n.t('Loading record…'); body.setAttribute('aria-busy','true');
        try {
            const response = await fetch(url, {method:form?'POST':'GET', body:form, credentials:'same-origin', cache:'no-store', signal:active.signal});
            const html = new DOMParser().parseFromString(await response.text(), 'text/html');
            const record = html.querySelector('[data-am-record]');
            if (!record) throw new Error('Record unavailable');
            if (dialog.open && request === active) { body.replaceChildren(record); record.querySelectorAll('select').forEach(el=>el.dataset.nxSelect='');NX.FormControls?.enhance(record); NX.i18n.walk?.(body); body.querySelector('h3,button,a')?.focus?.({preventScroll:true}); }
        } catch {
            if (dialog.open && request === active) body.textContent = NX.i18n.t('This record could not be loaded. Close the window and refresh before trying again.');
        } finally {
            clearTimeout(timer); if (request === active) body.removeAttribute('aria-busy');
        }
    }
    document.addEventListener('submit', event => {
        const form = event.target;
        if (form.method.toLowerCase() !== 'post') return;
        if (form.dataset.busy) { event.preventDefault(); return; }
        if (form.matches('[data-am-account-review]') && dialog?.open) {
            event.preventDefault(); const data = new FormData(form);
            load(new URL(form.action), data); return;
        }
        form.dataset.busy = 'true';
        form.querySelectorAll('button[type=submit]').forEach(button => { button.disabled = true; });
    });
});
