/* Owner report presentation. Financial values and links come from the server. */
document.addEventListener('DOMContentLoaded', () => {
  const NX=window.NX, t=value=>NX.i18n?.t(value)||value;
  const page=NX.Portal.init({role:'owner',page:'owner-reports',title:'Reports',sub:'Review bookings and earnings for your workspaces.'});
  const content=document.querySelector('#ownerReportContent');
  if(!page || !content)return;
  page.replaceChildren(content);
  const hero=content.querySelector('.afr-hero');
  const period=content.querySelector('.afr-period');
  const exportLink=content.querySelector('.afr-export');
  if(exportLink){document.getElementById('pgActions').append(exportLink);[...exportLink.childNodes].filter(n=>n.nodeType===3).forEach(n=>n.remove());const label=document.createElement('span');label.textContent=t('Report');exportLink.append(label);exportLink.title=t('Download Excel');exportLink.setAttribute('aria-label',t('Download Excel'));}
  const select=content.querySelector('#orSpace');
  if(select){document.body.dataset.themedControls='';select.dataset.nxSelect='';const css=document.createElement('link');css.rel='stylesheet';css.href='/shared/components/form-controls.css?v=20261224-owner-reports';document.head.append(css);if(NX.FormControls)NX.FormControls.enhance(content);else{const script=document.createElement('script');script.src='/js/workspace-controls.js?v=20261224-owner-reports';document.head.append(script);}}
  if(period){
    const label=document.createElement('span');
    label.className='or-period-label';
    label.innerHTML=NX.ic('calendar')+'<span>'+NX.esc(t('Reporting period'))+'</span>';
    const date=period.querySelector('time');
    if(date){date.classList.add('or-date-range');date.insertAdjacentHTML('afterbegin',NX.ic('calendar'));}
    period.prepend(label);
    hero.before(period);
  }
  const net=content.querySelector('.afr-collected > strong');
  const count=content.querySelector('.afr-count b');
  const customerPaid=content.querySelectorAll('.afr-count b')[1];
  const completed=content.querySelector('.afr-split-values > div:first-child dd');
  const upcoming=content.querySelector('.afr-split-values > div:last-child dd');
  if(net && count && completed && upcoming){
    const metrics=document.createElement('dl');
    metrics.className='or-metrics';
    [
      ['Your net share',net,'After platform fees','wallet'],
      ['Completed share',completed,'From completed bookings','check'],
      ['Upcoming share',upcoming,'From upcoming bookings','calendar'],
      ['Paid bookings',count,null,'building']
    ].forEach(([label,value,description,icon])=>{
      const tile=document.createElement('div');
      const dt=document.createElement('dt');
      dt.innerHTML='<span class="or-metric-icon" aria-hidden="true">'+NX.ic(icon)+'</span><span>'+NX.esc(t(label))+'</span>';
      const dd=document.createElement('dd');
      dd.dataset.noI18n='';
      dd.dir='ltr';
      dd.textContent=value.textContent.trim();
      const hint=document.createElement('p');
      hint.className='or-metric-note';
      if(description)hint.textContent=t(description);
      else if(customerPaid)hint.textContent=t('Customers paid')+' '+customerPaid.textContent.trim();
      tile.append(dt,dd,hint);
      metrics.append(tile);
    });
    content.querySelector('.afr-money').replaceWith(metrics);
    const amount=el=>Number(el.textContent.replace(/JOD|,/g,'').trim()),c=amount(completed),u=amount(upcoming),total=c+u;
    if([c,u].every(n=>Number.isFinite(n)&&n>=0)){
      const section=document.createElement('section');section.className='or-earnings-visual';
      const h=document.createElement('h3');h.textContent=t('Completed vs upcoming earnings');
      const ring=document.createElement('div');ring.className='or-earnings-ring'+(total===0?' is-empty':'');const completedPct=total>0?100*c/total:0;ring.style.setProperty('--or-complete',completedPct+'%');const label=document.createElement('strong');label.textContent=total>0?Math.round(completedPct)+'%':'-';const center=document.createElement('div');center.className='or-ring-center';const caption=document.createElement('small');caption.textContent=t('Completed');center.append(label,caption);ring.append(center);ring.setAttribute('aria-label',t('Completed share')+' '+(total?Math.round(completedPct)+'%':'-'));ring.setAttribute('role','img');
      const group=document.createElement('div');group.className='or-earnings-copy';group.append(h);
      const legend=document.createElement('div');legend.className='or-earnings-legend';
      for(const [text,value,kind] of [['Completed share',c,'completed'],['Upcoming share',u,'upcoming']]){const item=document.createElement('div');item.dataset.kind=kind;const span=document.createElement('span');span.textContent=t(text);const b=document.createElement('strong');b.textContent=value.toFixed(2)+' JOD';b.dir='ltr';item.append(span,b);legend.append(item);}
      group.append(legend);const note=document.createElement('small');note.textContent=t('Upcoming share becomes earned after completion.');group.append(note);section.append(ring,group);metrics.after(section);
    }
    const visual=content.querySelector('.or-earnings-visual'),follow=content.querySelector('.afr-followup');if(visual&&follow){const grid=document.createElement('div');grid.className='or-review-grid';hero.after(grid);grid.append(visual,follow);}
    content.querySelectorAll('.afr-actions a').forEach((link,i)=>{const icon=document.createElement('span');icon.className='or-follow-icon';icon.innerHTML=NX.ic(['inbox','wallet','coffee'][i]||'clock');link.prepend(icon);link.dataset.count=link.querySelector('strong')?.textContent.trim()||'0';});

  }
  const empty=content.querySelector('.or-empty');
  if(empty){
    const icon=document.createElement('span');icon.className='or-empty-icon';icon.innerHTML=NX.ic('calendar');icon.setAttribute('aria-hidden','true');
    const message=document.createElement('p');message.textContent=empty.textContent;
    const wrapper=document.createElement('div');wrapper.className='or-empty';
    wrapper.append(icon,message);
    const longest=period?.querySelector('a[href*="days=90"]');
    if(longest && !longest.hasAttribute('aria-current')){
      const extend=document.createElement('a');extend.href=longest.href;extend.className='btn btn-secondary';extend.textContent=t('View last 90 days');wrapper.append(extend);
    }
    empty.replaceWith(wrapper);
  }
  const footnote=content.querySelector('.afr-footnote');
  if(footnote){
    const details=document.createElement('details');details.className='or-method';
    const summary=document.createElement('summary');summary.textContent=t('How this report is calculated');
    footnote.before(details);details.append(summary,footnote);
  }
  const ledger=content.querySelector('.afr-ledger');
  if(ledger){const arrow=ledger.querySelector('span');if(arrow){arrow.innerHTML=NX.ic('arrow-go');arrow.removeAttribute('aria-hidden');}}
});
