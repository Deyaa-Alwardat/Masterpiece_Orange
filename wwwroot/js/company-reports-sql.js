/* SQL-backed MVC reports; only navigation preferences are held by the shared shell. */
document.addEventListener('DOMContentLoaded', () => {
 const NX=window.NX,content=document.getElementById('companyReportsContent'),t=text=>NX.i18n.t(text);
 const page=NX.Portal.init({role:'company',page:'company-reports',title:'Reports',sub:'Understand your team activity, paid reservations and pending commitments.'});
 if(!page||!content)return;page.replaceChildren(...Array.from(content.childNodes));content.remove();
 const dialog=document.getElementById('companyReportsDialog'),body=document.getElementById('crDialogBody');let loading=false,posting=false,lastFocus;
 function close(){if(loading||posting)return;dialog.close();lastFocus?.focus()}
 dialog.querySelector('[data-cr-close]').addEventListener('click',close);
 dialog.addEventListener('cancel',event=>{if(loading||posting)event.preventDefault()});
 page.addEventListener('click',async event=>{
  const link=event.target.closest('[data-cr-details]');if(!link||event.ctrlKey||event.metaKey||event.shiftKey||event.altKey||!dialog.showModal)return;
  event.preventDefault();if(loading)return;loading=true;lastFocus=link;body.textContent=t('Loading reservation details…');dialog.showModal();
  const abort=new AbortController(),timer=setTimeout(()=>abort.abort(),20000);
  try{
   const url=new URL(link.href);url.searchParams.set('partial','true');const response=await fetch(url,{credentials:'same-origin',signal:abort.signal});
   if(response.redirected||![200,503].includes(response.status))throw Error();
   const parsed=new DOMParser().parseFromString(await response.text(),'text/html'),detail=parsed.querySelector('[data-ct-detail-content]');if(!detail)throw Error();
   body.replaceChildren(document.importNode(detail,true));NX.i18n.walk?.(body);
  }catch{body.textContent=t('Details are unavailable. Close this window and refresh the report.')}
  finally{clearTimeout(timer);loading=false}
 });
 dialog.addEventListener('click',event=>{if(event.target.closest('[data-ct-back]')){event.preventDefault();close()}});
 dialog.addEventListener('submit',event=>{
  const form=event.target;if(!form.matches('[data-ct-cancel]'))return;
  if(posting){event.preventDefault();return}posting=true;form.setAttribute('aria-busy','true');form.querySelector('button[type=submit]').disabled=true;
 });
 page.querySelector('.cr-filter-panel form')?.addEventListener('submit',event=>{const form=event.target;form.setAttribute('aria-busy','true');form.querySelector('button[type=submit]').disabled=true});
 NX.i18n.walk?.(page);window.addEventListener('pageshow',event=>{if(event.persisted)location.reload()});
});

/* Present SQL-derived numbers in a role-specific, compact report. */
document.addEventListener('DOMContentLoaded',()=>{
 if(document.body.dataset.serverPage!=='company-reports')return;
 const report=document.querySelector('.afr-report'),hero=report?.querySelector('.afr-hero'),ar=window.NX.i18n.rtl;
 const tr=(en,a)=>ar?a:en,make=(tag,value,cls)=>{const el=document.createElement(tag);if(value!=null)el.textContent=value;if(cls)el.className=cls;el.setAttribute('data-no-i18n','');return el;};
 function icon(name){const s=document.createElementNS('http://www.w3.org/2000/svg','svg'),u=document.createElementNS('http://www.w3.org/2000/svg','use');s.setAttribute('class','i');s.setAttribute('aria-hidden','true');u.setAttribute('href','#i-'+name);s.append(u);return s}
 if(!hero)return;
 const filter=hero.querySelector('.br-filter'),period=filter.querySelector('nav'),range=filter.querySelector(':scope>span'),form=filter.querySelector('form');
 const periodGroup=make('div',null,'cr-period-group');periodGroup.append(make('span',tr('Service date range','\u0641\u062a\u0631\u0629 \u062a\u0627\u0631\u064a\u062e \u0627\u0644\u062e\u062f\u0645\u0629')),period,range);filter.prepend(periodGroup);
 for(const select of form.querySelectorAll('select')){
   const field=make('div',null,'cr-field'),label=form.querySelector('label[for="'+select.id+'"]');
   if(label){label.classList.remove('sr');field.append(label);}
   select.before(field);field.append(select);
 }
 form.querySelector('button[type=submit]')?.prepend(icon('filter'));
 for(const link of hero.querySelectorAll('.afr-export')){
   const csv=link.classList.contains('br-secondary');if(csv){link.remove();continue;}link.textContent=tr('Report','\u062a\u0642\u0631\u064a\u0631');link.setAttribute('data-no-i18n','');link.setAttribute('aria-label',csv?tr('Download CSV','\u062a\u0646\u0632\u064a\u0644 CSV'):tr('Download Excel','\u062a\u0646\u0632\u064a\u0644 Excel'));link.prepend(icon('download'));
 }
 const money=hero.querySelector('.afr-money'),split=money.querySelector('.afr-split'),values=split.querySelectorAll('.afr-split-values dd'),count=money.querySelector('.afr-count b')?.textContent.trim()||'0';
 const unpaid=values[0]?.textContent.trim(),paid=values[1]?.textContent.trim();
 const metrics=make('div',null,'cr-metrics');
 function metric(label,value,kind,symbol){
  const card=make('article',null,'cr-metric');card.dataset.kind=kind;
  const amount=make('strong',null);amount.dir='ltr';
  if(kind==='count')amount.textContent=value;
  else{const parts=value.match(/^(.*)\s+JOD$/);if(parts){amount.append(document.createTextNode(parts[1]+' '),make('small','JOD'));}else amount.textContent=value;}
  const ico=make('span',null,'cr-metric-icon');ico.append(icon(symbol));card.append(make('span',label,'cr-metric-label'),amount,ico);metrics.append(card);
 }
 metric(tr('Paid value','\u0627\u0644\u0645\u0628\u0644\u063a \u0627\u0644\u0645\u062f\u0641\u0648\u0639'),paid,'paid','check');
 metric(tr('Not paid','\u063a\u064a\u0631 \u0645\u062f\u0641\u0648\u0639'),unpaid,'unpaid','clock');
 metric(tr('Matching reservations','\u0627\u0644\u062d\u062c\u0648\u0632\u0627\u062a \u0627\u0644\u0645\u0637\u0627\u0628\u0642\u0629'),count,'count','calendar');
 const chart=make('section',null,'cr-payment-chart');chart.append(make('h3',tr('Payment breakdown','\u062a\u0648\u0632\u064a\u0639 \u0627\u0644\u0645\u062f\u0641\u0648\u0639\u0627\u062a')));
 const bar=split.querySelector('.afr-bar'),width=Number.parseFloat(bar?.querySelector('span')?.style.width);
 if(bar&&Number.isFinite(width)){
   const labels=make('div',null,'cr-chart-labels'),fmt=new Intl.NumberFormat(ar?'ar-JO-u-nu-latn':'en-GB',{maximumFractionDigits:1});
   for(const [label,value] of [[tr('Paid','\u0645\u062f\u0641\u0648\u0639'),100-width],[tr('Not paid','\u063a\u064a\u0631 \u0645\u062f\u0641\u0648\u0639'),width]]){const s=make('span',label+' '+fmt.format(value)+'%');s.prepend(make('i',''));labels.append(s);}
   chart.append(bar,labels);
 }else chart.append(make('p',tr('No payment values in the selected period and filters.','\u0644\u0627 \u062a\u0648\u062c\u062f \u0645\u062f\u0641\u0648\u0639\u0627\u062a \u0636\u0645\u0646 \u0627\u0644\u0641\u062a\u0631\u0629 \u0648\u0627\u0644\u0641\u0644\u0627\u062a\u0631 \u0627\u0644\u0645\u062d\u062f\u062f\u0629.'),'cr-chart-empty'));
 money.replaceWith(metrics,chart);
 const empty=report.querySelector('.br-empty');if(empty){empty.prepend(icon('calendar'));}
 for(const row of report.querySelectorAll('tr:has([data-cr-details])')){
   const status=row.querySelector('td:nth-child(4)>span');if(status){const state=status.textContent.trim().toLowerCase(),paidText=window.NX.i18n.t('Paid').toLowerCase(),notText=window.NX.i18n.t('Not paid').toLowerCase();status.classList.add('cr-payment-status');status.dataset.state=state==='paid'||state===paidText?'paid':state==='not paid'||state===notText||/unpaid|invoiced|pending/.test(state)?'unpaid':'other';}
 }
 const close=document.querySelector('#companyReportsDialog [data-cr-close]');if(close)close.textContent='\u00d7';
 report.dataset.companyReportRefined='true';
});
document.addEventListener('DOMContentLoaded',()=>{
 if(document.body.dataset.serverPage!=='company-reports'||!window.NX.i18n.rtl)return;
 const r=document.querySelector('.afr-report');if(!r)return;
 const pairs=[['#crTitle','\u062d\u062c\u0648\u0632\u0627\u062a \u0627\u0644\u0641\u0631\u064a\u0642 \u0648\u0627\u0644\u0625\u0646\u0641\u0627\u0642'],['label[for="crKind"]','\u0646\u0648\u0639 \u0627\u0644\u062d\u062c\u0632'],['label[for="crPayment"]','\u062d\u0627\u0644\u0629 \u0627\u0644\u062f\u0641\u0639'],['#crBreakdown','\u062d\u0633\u0628 \u0646\u0648\u0639 \u0627\u0644\u062d\u062c\u0632']];
 for(const [selector,value] of pairs){const e=r.querySelector(selector);if(e){e.textContent=value;e.setAttribute('data-no-i18n','');}}
 for(const a of r.querySelectorAll('.cr-period-group nav a')){const days=new URL(a.href).searchParams.get('days');if(days){a.textContent=days+' \u064a\u0648\u0645';a.setAttribute('data-no-i18n','');}}
 const range=r.querySelector('.cr-period-group>span:last-child');
 if(range){
  const dates=range.textContent.split(/\s+[-\u2013]\s+/).map(s=>new Date(s.trim()));
  if(dates.length===2&&dates.every(d=>!Number.isNaN(+d))){
   const fmt=new Intl.DateTimeFormat('ar-JO-u-nu-latn',{year:'numeric',month:'short',day:'numeric'});
   range.textContent=dates.map(d=>fmt.format(d)).join(' \u2013 ');range.dir='rtl';
  }
 }
});
document.addEventListener('DOMContentLoaded',()=>{
 if(document.body.dataset.serverPage!=='company-reports')return;
 const r=document.querySelector('.afr-report'),hero=r?.querySelector('.afr-hero'),chart=hero?.querySelector('.cr-payment-chart'),type=r?.querySelector(':scope>.afr-summary'),ar=window.NX.i18n.rtl;
 if(!r||!chart||!type)return;
 const tr=(en,a)=>ar?a:en,make=(tag,value,cls)=>{const e=document.createElement(tag);if(value!=null)e.textContent=value;if(cls)e.className=cls;e.setAttribute('data-no-i18n','');return e;};
 const brand=hero.querySelector('.br-hero-meta');if(brand)brand.classList.add('cr-report-brand');
 const row=make('div',null,'cr-insight-grid');type.before(row);row.append(chart,type);
 const foot=type.querySelector('.afr-footnote');
 if(foot){const method=make('details',null,'cr-methodology');method.append(make('summary',tr('How these figures are calculated','\u0643\u064a\u0641 \u062a\u064f\u062d\u0633\u0628 \u0647\u0630\u0647 \u0627\u0644\u0623\u0631\u0642\u0627\u0645')));method.append(foot);row.after(method);}
 const noValues=chart.querySelector('.cr-chart-empty');if(noValues){
   const track=make('div',null,'cr-empty-track');track.setAttribute('aria-hidden','true');
   const legend=make('div',null,'cr-chart-labels');for(const label of [tr('Paid','\u0645\u062f\u0641\u0648\u0639'),tr('Not paid','\u063a\u064a\u0631 \u0645\u062f\u0641\u0648\u0639')]){const part=make('span',label);part.prepend(make('i',''));legend.append(part);}
   noValues.before(track,legend);
 }
 const empty=type.querySelector('.br-empty');if(empty){
   const icon=empty.querySelector('svg');const message=make('span',tr('No reservations in this period. Try another date range or open Team bookings.','\u0644\u0627 \u062a\u0648\u062c\u062f \u062d\u062c\u0648\u0632\u0627\u062a \u0636\u0645\u0646 \u0647\u0630\u0647 \u0627\u0644\u0641\u062a\u0631\u0629. \u062c\u0631\u0651\u0628 \u0641\u062a\u0631\u0629 \u0623\u062e\u0631\u0649 \u0623\u0648 \u0627\u0641\u062a\u062d \u062d\u062c\u0648\u0632\u0627\u062a \u0627\u0644\u0641\u0631\u064a\u0642.'));
   empty.replaceChildren(...[icon,message].filter(Boolean));
 }
});
