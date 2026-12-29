/* Owner bookings use native MVC forms and HTML details, with no browser business-data store. */
document.addEventListener('DOMContentLoaded',()=>{
 const NX=window.NX;
 const page=NX.Portal.init({role:'owner',page:'owner-bookings',title:'Bookings & service requests',sub:'Your reservations and guest requests, connected.'});
 if(!page)return;const content=document.getElementById('ownerBookingsContent');page.replaceChildren(...Array.from(content.childNodes));content.remove();
 const dialog=document.getElementById('ownerBookingDialog'),body=document.getElementById('ownerBookingDialogBody');
 const t=s=>NX.i18n.t(s);let pending,opener,submitting=false;
 document.querySelector('[data-ob-close]').addEventListener('click',()=>dialog.close());
 dialog.addEventListener('close',()=>{pending?.abort();opener?.focus({preventScroll:true});});
 async function show(link){
  pending?.abort();pending=new AbortController();const abort=pending;const fallback=new URL(link.href,location.origin);
  if(!dialog.open){opener=link;dialog.showModal();}
  body.setAttribute('aria-busy','true');const loading=document.createElement('p');loading.textContent=t('Loading reservation details…');body.replaceChildren(loading);
  const url=new URL(fallback);url.searchParams.set('partial','true');
  try{
   const response=await fetch(url,{credentials:'same-origin',headers:{Accept:'text/html'},cache:'no-store',signal:abort.signal});
   if(response.redirected){location.assign(fallback.href);return;}
   const html=await response.text();if(abort!==pending||!dialog.open)return;
   if(!response.ok||!html.includes('data-owner-booking-detail'))throw Error('Details unavailable');
   body.innerHTML=html;body.querySelector('[data-owner-booking-detail]').setAttribute('tabindex','-1');body.querySelector('[data-owner-booking-detail]').focus({preventScroll:true});
  }catch(error){
   if(error.name==='AbortError')return;body.replaceChildren();const box=document.createElement('div');box.setAttribute('role','alert');box.className='ob-notice error';
   const message=document.createElement('p');message.textContent=t('We could not load these details. Open the full page to review the latest information.');
   const retry=document.createElement('a');retry.href=fallback.href;retry.className='btn btn-secondary';retry.textContent=t('Open full details');box.append(message,retry);body.append(box);
  }finally{if(abort===pending)body.removeAttribute('aria-busy');}
 }
 document.addEventListener('click',event=>{
  const link=event.target.closest('a[data-owner-details]');if(!link||event.ctrlKey||event.metaKey||event.shiftKey||event.altKey||event.button!==0||!dialog.showModal)return;
  event.preventDefault();show(link);
 });
 document.addEventListener('submit',event=>{
  if(!event.target.matches('[data-owner-confirm]'))return;
  if(submitting){event.preventDefault();return;}
  submitting=true;const button=event.target.querySelector('button[type=submit]');button.dataset.ownerOriginalLabel=button.textContent;button.disabled=true;button.textContent=t('Confirming…');
 });
 window.addEventListener('pageshow',()=>{submitting=false;document.querySelectorAll('[data-owner-confirm] button[type=submit]').forEach(button=>{button.disabled=false;if(button.dataset.ownerOriginalLabel){button.textContent=button.dataset.ownerOriginalLabel;delete button.dataset.ownerOriginalLabel;}});});
 document.querySelector('.ob-notice[tabindex]')?.focus({preventScroll:true});
});

/* Visual enhancements preserve server filters, counts, links and confirmation forms. */
document.addEventListener('DOMContentLoaded',()=>queueMicrotask(()=>{
 const NX=window.NX, root=document.querySelector('#pg');if(!root)return;
 const icon=(name)=>NX.ic(name), t=value=>NX.i18n.t(value);
 document.body.classList.add('owner-bookings-studio');
 const stats=[...root.querySelectorAll('.ob-stats>a')];
 const hints=['Review new requests','Follow payment status','See today’s arrivals','Keep guests updated'];
 stats.forEach((card,i)=>{
  card.dataset.metric=['approval','payment','today','services'][i];
  const symbol=card.querySelector(':scope>.i');if(symbol){const badge=document.createElement('span');badge.className='ob-metric-icon';badge.setAttribute('aria-hidden','true');symbol.before(badge);badge.append(symbol);}
  const hint=document.createElement('small');hint.textContent=t(hints[i]);card.append(hint);
  const arrow=document.createElement('span');arrow.className='ob-metric-arrow';arrow.setAttribute('aria-hidden','true');arrow.innerHTML=icon('arrow-r');card.append(arrow);
  const value=card.querySelector('strong');if(i===0&&Number(value?.textContent.trim())>0)card.classList.add('needs-attention');
  card.style.setProperty('--ob-order',i);
 });
 root.querySelectorAll('.ob-tabs a').forEach((tab,i)=>tab.insertAdjacentHTML('afterbegin',icon(i?'coffee':'calendar')));
 const filters=root.querySelector('.ob-filters');
 if(filters){
  document.body.dataset.themedControls='';filters.querySelectorAll('select').forEach(select=>select.dataset.nxSelect='');
  const search=filters.querySelector('.ob-search input');if(search){const wrap=document.createElement('div');wrap.className='ob-search-field';search.before(wrap);wrap.innerHTML=icon('search');wrap.append(search);}
  filters.querySelector('button[type=submit]')?.insertAdjacentHTML('afterbegin',icon('filter'));
  if(NX.FormControls)NX.FormControls.enhance();else{
   const css=document.createElement('link');css.rel='stylesheet';css.href='/shared/components/form-controls.css';document.head.append(css);
   const script=document.createElement('script');script.src='/js/workspace-controls.js';document.body.append(script);
  }
 }
 root.querySelector('.ob-list-heading>a')?.insertAdjacentHTML('afterbegin',icon('download'));
 const empty=root.querySelector('.ob-empty:not([role=alert])');if(empty){
  const symbol=empty.querySelector(':scope>.i');if(symbol){const badge=document.createElement('span');badge.className='ob-empty-symbol';badge.setAttribute('aria-hidden','true');symbol.before(badge);badge.append(symbol);}
  const copy=document.createElement('div');copy.className='ob-empty-copy';const heading=empty.querySelector('h3'),description=empty.querySelector('p');if(heading)copy.append(heading);if(description)copy.append(description);empty.querySelector('.ob-empty-symbol')?.after(copy);
  empty.querySelector('a')?.insertAdjacentHTML('beforeend',icon('arrow-r'));
 }
 const cards=root.querySelector('.ob-cards');const service=filters?.querySelector('[name=tab]')?.value==='services';
 const rows=[...cards?.querySelectorAll(':scope>.ob-card')||[]];
 const make=(tag,cls)=>{const el=document.createElement(tag);if(cls)el.className=cls;return el;};
 for(const [i,card] of rows.entries()){
  card.style.setProperty('--ob-order',Math.min(i,5));
  const head=card.querySelector('header'),ref=head?.querySelector('.ob-ref'),status=head?.querySelector('.ob-status'),name=card.querySelector('h3'),space=card.querySelector('.ob-space'),facts=card.querySelector('dl'),footer=card.querySelector('footer'),action=footer?.querySelector('[data-owner-details]');
  if(!ref||!status||!name||!space||!facts||!footer||!action)continue;
  const key=make('div','ob-row-key');key.append(ref,status);
  const person=make('div','ob-row-person'),identity=make('span','ob-row-icon');identity.setAttribute('aria-hidden','true');identity.innerHTML=icon(service?'coffee':'user');
  const copy=make('div','ob-row-copy');copy.append(name,space);person.append(identity,copy);
  const date=make('dl','ob-row-date'),payment=make('dl','ob-row-payment');const entries=[...facts.children];date.append(...entries.slice(0,2));payment.append(...entries.slice(2));
  const oldIcon=action.querySelector('svg');oldIcon?.remove();action.textContent=t(service?'View details':'View');if(service)action.insertAdjacentHTML('beforeend',icon('arrow-r'));action.setAttribute('aria-label',t('View details')+' '+ref.textContent);
  card.replaceChildren(key,person,date,payment,footer);
 }
 if(cards&&rows.length){cards.classList.add('ob-row-list');if(!service)cards.classList.add('ob-booking-row-list');const head=make('div','ob-row-header');head.setAttribute('aria-hidden','true');for(const label of (service?['Reference / status','Service / guest','Unit / booking','Booking date','Action']:['Reference / status','Guest / workspace','Date & time','Payment / total','Action'])){const span=make('span');span.textContent=t(label);head.append(span);}cards.prepend(head);window.NXRecordPaging?.scan();}
 const close=document.querySelector('[data-ob-close]');if(close)close.innerHTML=icon('close');
}));
