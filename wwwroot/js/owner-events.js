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

 root.querySelectorAll('.vq-owner-facts>div').forEach((fact,i)=>fact.querySelector('dt')?.insertAdjacentHTML('afterbegin',NX.ic(['calendar','clock','users','pin'][i])));
 root.querySelectorAll('.vq-list-entry,.vq-owner-sent').forEach((card,i)=>card.style.setProperty('--event-order',Math.min(i,5)));
 root.querySelector('.vq-owner-offer button[type=submit]')?.insertAdjacentHTML('afterbegin',NX.ic('send'));
 root.querySelectorAll('.vq-owner-sent').forEach(card=>card.insertAdjacentHTML('afterbegin','<span class="oe-offer-icon" aria-hidden="true">'+NX.ic('file')+'</span>'));
}));
