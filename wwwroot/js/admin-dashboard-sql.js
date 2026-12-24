/* The portal only arranges MVC markup; it does not create business records. */
document.addEventListener('DOMContentLoaded', () => {
    const NX = window.NX;
    const page = NX.Portal.init({role:'admin',page:'admin-dashboard',title:'Administration overview',sub:'Platform activity and the queues that need your attention.'});
    const content = document.getElementById('adminDashboardContent');
    if (!page || !content) return;
    page.replaceChildren(...Array.from(content.childNodes)); content.remove();
    document.querySelectorAll('.ad-refreshed time,.ad-audit time').forEach(element => {
        const date = new Date(element.dateTime);
        if (!Number.isNaN(date.getTime())) element.textContent = new Intl.DateTimeFormat(NX.i18n.rtl ? 'ar-JO-u-nu-latn' : 'en-GB', {timeZone:'Asia/Amman',dateStyle:'medium',timeStyle:'short'}).format(date);
    });

    // Present SQL-backed status counts proportionally within each existing category.
    const queueIcons=['i-check-c','i-wallet','i-msg'];
    page.querySelectorAll('.ad-queues a').forEach((link,i)=>{
        const count=Number(link.querySelector('strong')?.textContent.trim());
        link.dataset.actionNeeded=String(Number.isFinite(count)&&count>0);
        const icon=document.createElement('span');icon.className='ad-queue-icon';
        icon.innerHTML='<svg class="i" aria-hidden="true"><use href="#'+(queueIcons[i]||'i-bell')+'"></use></svg>';
        link.prepend(icon);
        const arrow=link.querySelector('span[aria-hidden="true"]:last-child');
        if(arrow){arrow.className='ad-queue-arrow';arrow.textContent=NX.i18n.rtl?'←':'→';}
    });
    page.querySelectorAll('.ad-status-grid>div').forEach(group=>{
        const rows=Array.from(group.querySelectorAll('.ad-status'));
        const counts=rows.map(row=>Number(row.querySelector('strong')?.textContent.trim()));
        const sum=counts.reduce((a,b)=>a+(Number.isFinite(b)&&b>0?b:0),0);
        rows.forEach((row,i)=>{
            if(!Number.isFinite(counts[i])||counts[i]<0)return;
            const label=row.querySelector('span')?.textContent.trim().toLowerCase()||'';
            row.dataset.tone=/cancel|reject|declin|refund/.test(label)?'bad':/pend|await|request|unpaid/.test(label)?'pending':/paid|complet|approv|confirm/.test(label)?'good':'neutral';
            const track=document.createElement('span');track.className='ad-status-track';track.setAttribute('aria-hidden','true');
            const fill=document.createElement('span');fill.className='ad-status-fill';fill.style.setProperty('--ad-status-pct',(sum?counts[i]/sum*100:0)+'%');track.append(fill);row.append(track);
        });
    });

    // Translate known audit event codes into readable labels without changing the event.
    const auditLabels={company_demo_reference_submitted:'Company demo payment reference submitted',admin_approval_approved:'Approval request approved',admin_approval_rejected:'Approval request rejected',verification_submitted:'Verification documents submitted'};
    page.querySelectorAll('.ad-audit b').forEach(el=>{const original=el.textContent.trim();if(auditLabels[original]){el.title=original;el.removeAttribute('data-no-i18n');el.textContent=NX.i18n.t(auditLabels[original]);}});

    // Revenue mix is built from the exact server-rendered SQL totals.
    const stats=page.querySelector('.ad-stats');
    const totals=Array.from(stats?.querySelectorAll('strong')||[]).slice(0,2).map(el=>Number(el.textContent.replace(/JOD|,/g,'').trim()));
    if(stats&&totals.length===2&&totals.every(Number.isFinite)){
        const [gross,share]=totals, other=gross-share;
        const t=value=>NX.i18n.t(value), money=value=>new Intl.NumberFormat('en-US',{minimumFractionDigits:2,maximumFractionDigits:2}).format(value)+' JOD';
        const make=(tag,cls,value)=>{const node=document.createElement(tag);if(cls)node.className=cls;if(value!==undefined)node.textContent=value;return node;};
        const title=(icon,label)=>{const h=make('header','ad-chart-title');h.innerHTML='<svg class="i" aria-hidden="true"><use href="#'+icon+'"></use></svg>';h.append(make('h2','',t(label)));return h;};
        const analytics=make('div','ad-analytics'), mix=make('section','ad-panel'), monthly=make('section','ad-panel');
        mix.append(title('i-wallet','Revenue breakdown'),make('p','ad-chart-desc',t('Share of recognized customer payments.')));
        const mixBody=make('div','ad-share-body'),ring=make('div','ad-ring'),pct=gross>0&&share>=0&&other>=0?100*share/gross:null;
        if(pct!==null){ring.style.setProperty('--ad-share',pct+'%');ring.append(make('strong','',pct.toFixed(1)+'%'));ring.setAttribute('role','img');ring.setAttribute('aria-label',t('Platform share')+' '+pct.toFixed(1)+'%');}else{ring.append(make('strong','',gross===0?'0%':'—'));ring.setAttribute('aria-label',t('Revenue breakdown unavailable'));ring.setAttribute('role','img');}
        const legend=make('dl','ad-chart-legend');
        for(const [label,value] of [['NEXUS platform revenue',share],['Provider share',other]]){const item=make('div');item.append(make('dt','',t(label)),make('dd','',money(value)));legend.append(item);}
        mixBody.append(ring,legend);mix.append(mixBody,make('p','ad-chart-foot',t('Platform revenue is before operating expenses.')));
        monthly.append(title('i-chart','Monthly platform revenue'),make('p','ad-chart-desc',t('Recognized revenue by booking or session month (JOD).')));
        const state=make('p','ad-chart-state',t('Loading revenue chart…'));state.setAttribute('role','status');monthly.append(state);
        analytics.append(mix,monthly);stats.after(analytics);
        // The existing admin-only endpoint uses the same financial query, with up to 2,000 latest rows.
        fetch('/api/v1/admin/financials',{credentials:'same-origin',cache:'no-store',headers:{Accept:'application/json'}}).then(r=>{if(!r.ok)throw Error('Unavailable');return r.json();}).then(rows=>{
            if(!Array.isArray(rows))throw Error('Invalid data');
            const local=new Intl.DateTimeFormat('en-CA',{timeZone:'Asia/Amman',year:'numeric',month:'2-digit'}).formatToParts(new Date());
            const y=Number(local.find(x=>x.type==='year').value),m=Number(local.find(x=>x.type==='month').value);
            const months=Array.from({length:6},(_,i)=>{const date=new Date(Date.UTC(y,m-6+i,1));return {key:date.toISOString().slice(0,7),label:new Intl.DateTimeFormat(NX.i18n.rtl?'ar-JO':'en-GB',{month:'short',timeZone:'UTC'}).format(date),value:0};});
            for(const row of rows){const month=months.find(x=>x.key===String(row.date||'').slice(0,7)), value=Number(row.cut);if(month&&Number.isFinite(value))month.value+=value;}
            if(months.some(x=>x.value<0)){state.textContent=t('Open the revenue report for detailed adjustments.');return;}
            const maximum=Math.max(...months.map(x=>x.value));const max=maximum>0?Math.ceil(maximum*2)/2:1;
            const chart=make('div','ad-month-chart'),scale=make('div','ad-month-scale');scale.setAttribute('aria-hidden','true');[max,max/2,0].forEach(n=>scale.append(make('span','',Number(n.toFixed(2)).toString())));
            const bars=make('ol','ad-month-bars');bars.setAttribute('aria-label',t('Monthly platform revenue'));
            for(const month of months){const li=make('li','ad-month'),amount=make('strong','',month.value.toFixed(2)),track=make('div','ad-month-track'),bar=make('span','ad-month-bar'+(month.value===0?' is-zero':''));bar.style.setProperty('--ad-bar',(100*month.value/max)+'%');bar.setAttribute('aria-hidden','true');track.append(bar);li.append(amount,track,make('small','',month.label));li.setAttribute('aria-label',month.label+': '+money(month.value));bars.append(li);}
            chart.append(scale,bars);state.replaceWith(chart);
            if(rows.length>=2000)monthly.append(make('p','ad-chart-state',t('Based on the latest 2,000 financial records; earlier periods may be incomplete.')));
            else if(maximum===0)monthly.append(make('p','ad-chart-state',t('No recognized revenue in these six months.')));
        }).catch(()=>{state.textContent=t('Monthly data is unavailable. Open the bookings and revenue report for details.');});
    }
    NX.i18n.walk?.(page);
    window.addEventListener('pageshow', event => { if (event.persisted) location.reload(); });
});
