/* Owner events use the same navigation and UI system as the rest of the owner portal. */
document.addEventListener('DOMContentLoaded',()=>queueMicrotask(()=>{
 if(document.body.dataset.page!=='owner-venue-quotes')return;
 const NX=window.NX,root=document.querySelector('.vq-owner');if(!root)return;
 document.body.classList.add('owner-events-studio');document.body.dataset.themedControls='';
 const t=value=>NX.i18n.t(value);
 root.querySelectorAll('select').forEach(select=>select.dataset.nxSelect='');NX.FormControls?.enhance(root);
 const empty=root.querySelector('.vq-owner-empty');if(empty){
  empty.insertAdjacentHTML('afterbegin','<span class="oe-empty-icon" aria-hidden="true">'+NX.ic('briefcase')+'</span>');
  const heading=empty.querySelector('h2');if(heading)heading.textContent=t(root.querySelector('.vq-list-entry')?'Choose an event request':'Ready for your next event');
 }
 const index=root.querySelector('.vq-index');index?.querySelector('h2')?.insertAdjacentHTML('afterbegin',NX.ic('inbox'));
 if(empty&&!root.querySelector('.vq-list-entry')){
  root.classList.add('oe-no-requests');
  const queueHead=index?.querySelector('.vq-row');if(queueHead){queueHead.classList.add('oe-queue-heading');empty.prepend(queueHead);}if(index)index.hidden=true;
  const heading=empty.querySelector(':scope>h2');if(heading)heading.textContent=t('No event requests yet');
  const copy=document.createElement('div');copy.className='oe-empty-copy';
  const message=empty.querySelector(':scope>p'),action=empty.querySelector(':scope>a');
  empty.querySelector('.oe-empty-icon')?.after(copy);if(heading)copy.append(heading);if(message)copy.append(message);if(action)copy.append(action);
  const guide=document.createElement('div');guide.className='oe-event-guide';
  [['inbox','Receive a request','Companies describe their dates, group size and needs.'],['file','Prepare your offer','Choose available rooms and set your package price.'],['check-c','Company accepts','Availability is checked again before booking.']].forEach(([symbol,title,detail])=>{
   const item=document.createElement('div');const badge=document.createElement('span');badge.className='oe-guide-icon';badge.innerHTML=NX.ic(symbol);badge.setAttribute('aria-hidden','true');const content=document.createElement('div');const name=document.createElement('strong');name.textContent=t(title);const description=document.createElement('p');description.textContent=t(detail);content.append(name,description);item.append(badge,content);guide.append(item);
  });empty.append(guide);
 }


 const rows=[...root.querySelectorAll('.vq-list-entry')];
 if(rows.length){
  root.classList.add('oe-has-requests');
  const head=index.querySelector(':scope>.vq-row');head?.classList.add('oe-queue-header');
  const make=(tag,cls,content)=>{const el=document.createElement(tag);el.className=cls;if(content)el.textContent=content;return el};
  const icon=(symbol)=>{const el=make('span','oe-row-icon');el.innerHTML=NX.ic(symbol);el.setAttribute('aria-hidden','true');return el};
  rows.forEach(card=>{
   const title=card.querySelector('strong'),meta=card.querySelector('small'),date=card.querySelector('.vq-owner-list-date');
   const titleRow=make('span','oe-request-title');if(title){title.before(titleRow);titleRow.append(icon('briefcase'),title,icon('arrow-r'))}
   if(meta)meta.prepend(icon('users'));if(date)date.prepend(icon('calendar'));
  });
  if(rows.length>1){
   const search=make('div','oe-queue-search'),field=make('input','');field.type='search';field.placeholder=t('Search event requests');field.setAttribute('aria-label',t('Search event requests'));
   search.append(icon('search'),field);head?.after(search);
   const none=make('p','oe-no-results vq-muted',t('No matching requests'));none.hidden=true;index.append(none);
   field.addEventListener('input',()=>{const v=field.value.trim().toLocaleLowerCase();let count=0;for(const row of rows){row.hidden=!!v&&!row.textContent.toLocaleLowerCase().includes(v);if(!row.hidden)count++;}none.hidden=count!==0;window.NXRecordPaging?.scan();});
  }
  if(empty){
   const copy=make('div','oe-select-copy'),heading=empty.querySelector('h2'),message=empty.querySelector('p');if(heading)copy.append(heading);if(message)copy.append(message);
   empty.querySelector('.oe-empty-icon')?.after(copy);
   if(rows.length===1){const link=make('a','btn btn-primary oe-open-request',t('View request'));link.href=rows[0].href;link.append(icon('arrow-r'));copy.append(link);}
   const guide=make('div','oe-select-guide');
   [['calendar','Review the request','Dates, guests and services'],['building','Check availability','Find rooms that fit'],['send','Send an offer','Set your package price']].forEach(([symbol,title,detail],i)=>{const item=make('div','oe-guide-step'),copy=make('div','');copy.append(make('strong','',t(title)),make('small','',t(detail)));item.append(icon(symbol),copy);guide.append(item)});
   empty.append(guide);
  }
 }
 root.querySelectorAll('.vq-owner-facts>div').forEach((fact,i)=>fact.querySelector('dt')?.insertAdjacentHTML('afterbegin',NX.ic(['calendar','clock','users','pin'][i])));
 root.querySelectorAll('.vq-list-entry,.vq-owner-sent').forEach((card,i)=>card.style.setProperty('--event-order',Math.min(i,5)));
 root.querySelector('.vq-owner-offer button[type=submit]')?.insertAdjacentHTML('afterbegin',NX.ic('send'));
 root.querySelectorAll('.vq-owner-sent').forEach(card=>card.insertAdjacentHTML('afterbegin','<span class="oe-offer-icon" aria-hidden="true">'+NX.ic('file')+'</span>'));
}));
