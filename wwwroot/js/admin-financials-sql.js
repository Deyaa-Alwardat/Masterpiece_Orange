// The browser arranges MVC markup. SQL and protected native forms make every decision.
document.addEventListener('DOMContentLoaded', () => {
    const NX = window.NX;
    const isReport = document.body.dataset.page === 'admin-reports';
    const page = NX.Portal.init({role:'admin', page:isReport ? 'admin-reports' : 'admin-financials', title:isReport ? 'Reports' : 'Financials & payouts', sub:isReport ? '' : 'Review the money trail. Every decision stays accountable.'});
    const content = document.getElementById('adminFinancialsContent');
    if (!page || !content) return;
    page.replaceChildren(...Array.from(content.childNodes)); content.remove();

    // Visualize the selected period's SQL-rendered rows, never infer missing transactions.
    if(isReport){
        const report=page.querySelector('.afr-report'), split=report?.querySelector('.afr-split'), money=report?.querySelector('.afr-money');
        const exportLink=report?.querySelector('.afr-export');
        if(exportLink){const label=exportLink.querySelector('span');if(label)label.textContent=NX.i18n.t('Report');exportLink.title=NX.i18n.t('Download Excel');exportLink.setAttribute('aria-label',NX.i18n.t('Download Excel'));}

        const t=v=>NX.i18n.t(v), numeric=el=>Number(el?.textContent.replace(/JOD|,/g,'').trim());
        const make=(tag,cls,value)=>{const el=document.createElement(tag);if(cls)el.className=cls;if(value!==undefined)el.textContent=value;return el;};
        const icon=(name,cls='afr-chart-icon')=>{const el=document.createElement('span');el.className=cls;el.setAttribute('aria-hidden','true');el.innerHTML='<svg class="i" viewBox="0 0 24 24"><use href="#'+name+'"></use></svg>';return el;};

        const activePeriod=report?.querySelector('.afr-period a[aria-current="page"]');
        if(money&&activePeriod){
            const context=make('div','afr-visual-context'),title=make('h3','',t('Revenue analysis')),badge=make('span','afr-context-badge',t('Selected period')+': '+activePeriod.textContent.trim());
            context.append(title,badge);money.before(context);
        }
        const followSummary=report?.querySelector('.afr-followup summary');
        if(followSummary){const badge=make('span','afr-now-badge',t('Live now'));const arrow=followSummary.querySelector('svg');if(arrow)arrow.before(badge);}
        if(split&&money){
            const values=split.querySelector('.afr-split-values'), amounts=[...values.querySelectorAll('dd')].map(numeric), gross=amounts[0]+amounts[1];
            if(amounts.length===2&&amounts.every(Number.isFinite)){
                const ratio=gross>0&&amounts.every(n=>n>=0)?100*amounts[1]/gross:null;
                const heading=split.querySelector('h3');heading.prepend(icon('i-wallet'));
                heading.after(make('p','afr-chart-copy',t('NEXUS share of recognized customer payments.')));
                const body=make('div','afr-split-body'),ring=make('div','afr-ring'+(ratio===null?' is-empty':''));
                if(ratio!==null)ring.style.setProperty('--afr-cut',ratio+'%');
                ring.setAttribute('role','img');ring.setAttribute('aria-label',t('NEXUS share')+' '+(ratio!==null?ratio.toFixed(1)+'%':'—'));
                ring.append(make('strong','',ratio!==null?ratio.toFixed(1)+'%':gross===0?'0%':'—'));body.append(ring,values);split.append(body);
            }
            const rows=[...report.querySelectorAll('.afr-table tbody tr')].map(tr=>({label:tr.querySelector('th')?.textContent.trim(),value:numeric(tr.querySelector('td:last-child'))})).filter(row=>row.label&&Number.isFinite(row.value));
            if(rows.length){
                const panel=make('section','afr-type-chart'),heading=make('h3','',''+t('NEXUS revenue by booking type'));heading.prepend(icon('i-chart'));panel.append(heading,make('p','afr-chart-copy',t('Share of NEXUS revenue by type, before expenses.')));
                const list=make('ul','afr-type-bars'),max=rows.reduce((a,x)=>a+Math.max(0,x.value),0);
                for(const row of rows){const li=make('li'),amount=make('strong','',row.value.toFixed(2)+' JOD');if(max>0&&rows.every(x=>x.value>=0))amount.append(make('small','',(100*row.value/max).toFixed(1)+'%'));li.append(make('span','',row.label),amount);
                    if(row.value>=0){const track=make('div','afr-type-track'),bar=make('span','afr-type-bar');track.setAttribute('aria-hidden','true');bar.style.setProperty('--afr-width',(max>0?100*row.value/max:0)+'%');track.append(bar);li.append(track);}list.append(li);}
                panel.append(list);money.append(panel);
            }
        }
        report?.querySelectorAll('.afr-actions>*').forEach((el,i)=>{el.dataset.alert=String(numeric(el.querySelector('strong'))>0);el.prepend(icon(['i-file','i-wallet','i-clock'][i]||'i-bell','afr-followup-icon'));});
    }

    if(!isReport){
        const t=v=>NX.i18n.t(v),make=(tag,cls,value)=>{const el=document.createElement(tag);if(cls)el.className=cls;if(value!==undefined)el.textContent=value;return el;};
        const numeric=el=>Number(el?.textContent.replace(/JOD|,/g,'').trim()),money=n=>n.toFixed(2)+' JOD',metrics=page.querySelector('.af-metrics'),intro=page.querySelector('.am-intro'),tabs=page.querySelector('.am-tabs'),filters=page.querySelector('.am-filters');
        const metricIcons=['i-wallet','i-chart','i-clock','i-check-c'];
        metrics?.querySelectorAll('section').forEach((el,i)=>{const icon=make('span','af-metric-icon');icon.innerHTML='<svg class="i" aria-hidden="true"><use href="#'+metricIcons[i]+'"></use></svg>';el.append(icon);});
        const queueLinks=[...tabs?.querySelectorAll('a')||[]],queueIcons=['i-wallet','i-chart','i-send','i-file'];
        queueLinks.slice(0,4).forEach((el,i)=>{const icon=make('span');icon.innerHTML='<svg class="i" aria-hidden="true"><use href="#'+queueIcons[i]+'"></use></svg>';el.prepend(icon);});
        if(metrics&&intro){metrics.before(intro);const reportLink=queueLinks[4];if(reportLink)intro.append(reportLink);}
        const numbers=[...metrics?.querySelectorAll('strong')||[]].map(numeric);
        if(metrics&&numbers.length===4&&numbers.slice(0,2).every(Number.isFinite)){
            const gross=numbers[0],share=numbers[1],provider=gross-share,mix=make('section','af-mix'),left=make('div'),right=make('div');
            left.append(make('h3','',''+t('All-time revenue breakdown')));
            if(gross>0&&share>=0&&provider>=0){const track=make('div','af-mix-bar');track.setAttribute('aria-hidden','true');for(const value of [provider,share]){const bar=make('i');bar.style.setProperty('--af-percent',(100*value/gross)+'%');track.append(bar);}left.append(track);}
            const legend=make('dl');for(const [label,value] of [['Provider share',provider],['NEXUS share',share]]){const item=make('div');item.append(make('dt','',t(label)),make('dd','',money(value)));legend.append(item);}left.append(legend,make('p','af-mix-note',t('Platform revenue before operating expenses.')));
            right.append(make('h3','',t('Needs review')));const queue=make('div','af-inbox-summary');
            for(const link of [queueLinks[0],queueLinks[2],queueLinks[3]]){if(!link)continue;const label=link.querySelector('span:not(:has(svg))')?.textContent.trim(),count=link.querySelector('b')?.textContent.trim();if(!label||count===undefined)continue;const item=make('a','',label);const url=new URL(link.href);url.searchParams.set('state','pending');item.href=url.pathname+url.search;item.dataset.urgent=String(Number(count)>0);item.append(make('b','',count));queue.append(item);}
            const ratio=gross>0&&share>=0&&provider>=0?100*share/gross:null;
            const mixBody=make('div','af-recon-body'),ring=make('div','af-recon-ring'+(ratio===null?' is-empty':''));
            ring.setAttribute('role','img');ring.setAttribute('aria-label',t('NEXUS share')+' '+(ratio===null?'—':ratio.toFixed(1)+'%'));if(ratio!==null)ring.style.setProperty('--af-cut',ratio+'%');ring.append(make('strong','',ratio===null?'—':ratio.toFixed(1)+'%'));
            if(ratio!==null){[100-ratio,ratio].forEach((v,i)=>legend.querySelectorAll('dd')[i].append(make('small','',v.toFixed(1)+'%')));}
            legend.before(mixBody);mixBody.append(ring,legend);left.querySelector('h3').textContent=t('How customer payments are distributed');
            const pendingItems=[...queue.querySelectorAll('a')],pending=pendingItems.reduce((a,x)=>a+(Number(x.querySelector('b')?.textContent)||0),0);
            pendingItems.filter(x=>x.dataset.urgent!=='true').forEach(x=>x.remove());
            const h=right.querySelector('h3');h.textContent=t('Items waiting for review');h.prepend(make('b','af-review-count',String(pending)+' '));
            if(pending===0)queue.append(make('p','af-mix-note',t('No outstanding financial decisions.')));
            right.append(queue,make('p','af-mix-note',t('Select a queue to review the pending records.')));
            mix.append(left,right);metrics.after(mix);

        }
        if(filters){document.body.dataset.themedControls='';filters.querySelectorAll('select').forEach(el=>el.dataset.nxSelect='');const search=filters.querySelector('#financeSearch');if(search){const wrap=make('span','af-searchwrap');wrap.innerHTML='<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" aria-hidden="true"><circle cx="10.5" cy="10.5" r="6.5"/><path d="m16 16 4 4"/></svg>';search.before(wrap);wrap.append(search);if(!search.placeholder)search.placeholder=t('Search financial records');}if(!document.getElementById('nx-af-controls-style')){const css=document.createElement('link');css.id='nx-af-controls-style';css.rel='stylesheet';css.href='/shared/components/form-controls.css?v=20261224-admin-finance';document.head.append(css);}if(NX.FormControls)NX.FormControls.enhance(page);else if(!document.getElementById('nx-af-controls-script')){const script=document.createElement('script');script.id='nx-af-controls-script';script.src='/js/workspace-controls.js?v=20261224-admin-finance';document.head.append(script);}}

        const invoiceDocs=page.querySelector('.af-invoice-docs'),invoiceList=invoiceDocs?.querySelector('.af-invoice-list');
        if(invoiceDocs){const h=invoiceDocs.querySelector('header');const description=make('p','af-invoice-description',t('Issued invoice documents. Download the PDF to view the invoice; payment references are reviewed separately below.'));h?.after(description);}
        if(invoiceList){const head=make('div','af-invoice-head');['Invoice / company','Status','Amount','PDF'].forEach(x=>head.append(make('span','',t(x))));invoiceList.prepend(head);}
        if(filters?.querySelector('input[name=Tab]')?.value==='invoices'){const head=page.querySelector('.am-heading');if(head){head.querySelector('h2').textContent=t('Payment references');head.after(make('p','af-queue-description',t('References submitted by companies for admin review. An issued invoice is not proof of payment.')));}}
        page.querySelectorAll('.am-records>.am-card').forEach(row=>{if(row.querySelector('.af-revenue-summary')){
 const header=row.querySelector('header'),reference=header?.querySelector('.am-reference'),status=header?.querySelector('.am-badge'),name=row.querySelector('h3'),kind=row.querySelector(':scope>p'),date=row.querySelector(':scope>time'),summary=row.querySelector('.af-revenue-summary'),footer=row.querySelector('footer'),detail=row.querySelector('.af-revenue-detail'),note=row.querySelector(':scope>.af-revenue-note');
 row.classList.add('af-revenue-row');if(!reference||!status||!name||!kind||!date||!footer)return;
 const identity=make('div','af-ledger-id'),meta=make('div','af-ledger-meta'),head=make('div','af-ledger-top'),icon=make('span','af-ledger-icon');
 icon.innerHTML='<svg class="i" aria-hidden="true"><use href="#'+(reference.textContent.trim().startsWith('BK-')?'i-building':'i-video')+'"></use></svg>';
 meta.append(reference,kind,date);identity.append(name,meta);head.append(icon,identity,status);
 const amounts=[...summary.querySelectorAll('dd')].map(numeric),[gross,provider,cut]=amounts;
 const bar=make('div','af-ledger-bar');
 if(amounts.length===3&&amounts.every(Number.isFinite)&&gross>0&&provider>=0&&cut>=0&&Math.abs(gross-provider-cut)<.02){bar.setAttribute('aria-hidden','true');for(const [val,cls] of [[provider,'af-provider-segment'],[cut,'af-platform-segment']]){const seg=make('span',cls);seg.style.width=(100*val/gross)+'%';bar.append(seg);}}
 const bottom=make('div','af-ledger-bottom');if(detail)bottom.append(detail);else if(note)bottom.append(note);bottom.append(footer);
 const statusText=status.textContent.trim().toLowerCase();if(['confirmed','completed',t('Confirmed').toLowerCase(),t('Completed').toLowerCase()].includes(statusText))status.dataset.state='confirmed';else if(['cancelled','canceled',t('Cancelled').toLowerCase()].includes(statusText))status.dataset.state='cancelled';
 row.replaceChildren(head,summary,bottom);return;
 }const head=row.querySelector('header'),reference=head?.querySelector('.am-reference'),status=head?.querySelector('.am-badge'),name=row.querySelector('h3'),amount=row.querySelector('.af-amount'),time=row.querySelector('time'),footer=row.querySelector('footer'),role=row.querySelector(':scope>p:not(.am-topic)'),topic=row.querySelector('.am-topic');if(!reference||!status||!name||!amount||!footer)return;const identity=make('div','af-identity'),context=make('div','af-context');identity.append(name);if(role)identity.append(role);if(topic)context.append(topic);if(time)context.append(time);row.classList.add('af-row');const link=footer.querySelector('a');if(link){link.setAttribute('aria-label',t('Review financial record'));link.textContent=t('Review');}row.replaceChildren(reference,identity,amount,context,status,footer);});
    }
    window.addEventListener('pageshow', event => { if (event.persisted) location.reload(); });
    const dialog = document.getElementById('adminFinancialsDialog'), body = document.getElementById('afDialogBody');
    let request = null, opener = null;
    const enhance = () => {
        document.querySelectorAll('.af-time').forEach(element => {
            const date = new Date(element.dateTime);
            if (!Number.isNaN(date.getTime())) element.textContent = new Intl.DateTimeFormat(NX.i18n.rtl?'ar-JO-u-nu-latn':'en-GB',{timeZone:'Asia/Amman',dateStyle:'medium',timeStyle:'short'}).format(date);
        });
        NX.i18n.walk?.(page);
    };
    enhance();
    if (dialog?.showModal) {
        dialog.querySelector('[data-af-close]').addEventListener('click', () => dialog.close());
        dialog.addEventListener('close', () => {
            request?.abort(); request = null; body.replaceChildren(); body.removeAttribute('aria-busy');
            document.body.classList.remove('am-modal-open'); opener?.focus({preventScroll:true});
        });
        document.addEventListener('click', event => {
            const link = event.target.closest('[data-af-detail]');
            if (!link || event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
            const url = new URL(link.href);
            if (url.origin !== location.origin || !/^\/Admin\/Financials\/Details(?:\/[1-9]\d*)?$/.test(url.pathname)) return;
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
            const record = html.querySelector('[data-af-record]');
            if (!record) throw new Error('Record unavailable');
            if (dialog.open && request === active) { body.replaceChildren(record); record.querySelectorAll('select').forEach(el=>el.dataset.nxSelect='');NX.FormControls?.enhance(record); enhance(); NX.i18n.walk?.(body); const confirmation=body.querySelector('.am-confirm');
                if(confirmation){confirmation.querySelector('button[type=submit]')?.focus({preventScroll:true});confirmation.scrollIntoView({block:'nearest',behavior:'auto'});}
                else{const heading=body.querySelector('h3,h2');heading?.setAttribute('tabindex','-1');heading?.focus({preventScroll:true});} }
        } catch {
            if (dialog.open && request === active) body.textContent = NX.i18n.t('This record could not be loaded. Close the window and refresh before trying again.');
        } finally {
            clearTimeout(timer); if (request === active) body.removeAttribute('aria-busy');
        }
    }
    document.addEventListener('change',event=>{
        if(event.target.id!=='financeDecision')return;
        const note=document.getElementById('financeNote');
        if(note){note.required=event.target.value==='rejected';note.minLength=note.required?5:0;}
    });
    document.addEventListener('submit', event => {
        const form = event.target;
        if (form.method.toLowerCase() !== 'post') return;
        if (form.dataset.busy) { event.preventDefault(); return; }
        if (form.matches('[data-af-review]') && dialog?.open) {
            event.preventDefault(); const data = new FormData(form);
            load(new URL(form.action), data); return;
        }
        form.dataset.busy = 'true';
        form.querySelectorAll('button[type=submit]').forEach(button => { button.disabled = true; });
    });
});
