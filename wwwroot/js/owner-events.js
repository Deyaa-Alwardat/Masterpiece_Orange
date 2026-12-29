/* Owner events use the same navigation and UI system as the rest of the owner portal. */
document.addEventListener('DOMContentLoaded',()=>queueMicrotask(()=>{
 if(document.body.dataset.page!=='owner-venue-quotes')return;
 const NX=window.NX,root=document.querySelector('.vq-owner');if(!root)return;
 document.body.classList.add('owner-events-studio');document.body.dataset.themedControls='';
 const t=value=>NX.i18n.t(value);

 // The workspace chooser uses the same themed select, opening in-flow below its field.
 root.querySelectorAll('.vq-choose select').forEach((select,i)=>{
   if(!select.id)select.id='vqWorkspaceSelect'+(i+1);
   const label=select.closest('label');if(label)label.htmlFor=select.id;
   select.dataset.nxOpenDown='';
 });
 root.querySelectorAll('select').forEach(select=>select.dataset.nxSelect='');
 if(!NX.FormControls&&typeof initWorkspaceControls==='function')initWorkspaceControls();
 NX.FormControls?.enhance(root);
 const chooser=root.querySelector('.vq-choose');
 if(chooser)chooser.addEventListener('submit',()=>{
   const form=new FormData(chooser);
   try{sessionStorage.setItem('nx-venue-availability-check',JSON.stringify({id:String(form.get('id')),space:String(form.get('spaceId')),at:Date.now()}));}catch{}
 });
 // The GET action already checked the database. Present the rendered result without another submission.
 const action=root.querySelector('.vq-owner-action'),selected=action?.querySelector('.vq-owner-space'),offer=action?.querySelector('[data-vq-offer]'),unavailable=action?.querySelector('.vq-cannot');
 if(selected&&(offer||unavailable)){
   const dlg=document.createElement('dialog');dlg.className='vq-availability-dialog';dlg.setAttribute('aria-labelledby','vqAvailabilityTitle');
   const head=document.createElement('header'),heading=document.createElement('h2'),cross=document.createElement('button');
   heading.id='vqAvailabilityTitle';heading.textContent=t('Availability result');cross.type='button';cross.className='icon-btn';cross.setAttribute('aria-label',t('Close'));cross.textContent='x';head.append(heading,cross);
   const body=document.createElement('div');body.className='vq-availability-body';
   const state=document.createElement('div');state.className='vq-availability-state '+(offer?'is-available':'is-unavailable');
   const mark=document.createElement('span');mark.className='vq-availability-mark';mark.setAttribute('aria-hidden','true');mark.innerHTML=offer?'<svg viewBox="0 0 24 24"><path d="M5 12l5 5 9-10"/></svg>':'<svg viewBox="0 0 24 24"><path d="M12 7v6m0 4h.01"/></svg>';
   const copy=document.createElement('div'),workspace=document.createElement('strong'),outcome=document.createElement('h3');
   workspace.textContent=selected.querySelector('h2')?.textContent.trim()||'';workspace.dataset.noI18n='';outcome.textContent=t(offer?'Available for this request':'Cannot send an offer');copy.append(workspace,outcome);state.append(mark,copy);body.append(state);
   if(offer){
     const needed=Number(offer.dataset.needed),rooms=[...offer.querySelectorAll('[data-room-capacity]')];
     const summary=document.createElement('p');summary.className='vq-muted';summary.textContent=t('Only rooms free on every requested day are shown.');
     const metrics=document.createElement('div');metrics.className='vq-availability-metrics';
     [[needed,t('Required capacity')],[rooms.length,t('Available rooms')]].forEach(([value,label])=>{const tile=document.createElement('div'),num=document.createElement('b'),name=document.createElement('span');num.textContent=String(value);name.textContent=label;tile.append(num,name);metrics.append(tile)});body.append(summary,metrics);
     const list=document.createElement('ul');list.className='vq-availability-rooms';rooms.forEach(room=>{const li=document.createElement('li'),label=room.closest('label')?.querySelector('strong'),cap=room.closest('label')?.querySelector('small');const left=document.createElement('strong'),right=document.createElement('span');left.textContent=label?.textContent||'';left.dataset.noI18n='';right.textContent=cap?.textContent||'';li.append(left,right);list.append(li)});body.append(list);
   }else{
     const why=unavailable;why.classList.add('vq-result-reason');why.removeAttribute('role');body.append(why);
     const details=action.querySelector('.vq-secondary');if(details)body.append(details);
   }
   const footer=document.createElement('footer'),next=document.createElement('button');next.type='button';next.className='btn btn-primary';next.textContent=t(offer?'Continue to offer':'Close');footer.append(next);
   dlg.append(head,body,footer);document.body.append(dlg);cross.onclick=()=>dlg.close();next.onclick=()=>{dlg.close();if(offer)offer.scrollIntoView({block:'start',behavior:matchMedia('(prefers-reduced-motion: reduce)').matches?'auto':'smooth'});};
   const reopen=document.createElement('button');reopen.type='button';reopen.className='btn btn-ghost vq-availability-reopen';reopen.textContent=t('View availability result');const line=document.createElement('div');line.className='vq-availability-result-line';const label=document.createElement('span');label.className='vq-availability-result-label'+(offer?' is-available':'');label.textContent=t(offer?'Available for this request':'Cannot send an offer');line.append(label,reopen);selected.after(line);reopen.onclick=()=>dlg.showModal();dlg.addEventListener('close',()=>reopen.focus({preventScroll:true}));
   let checked=false;
   try{const record=JSON.parse(sessionStorage.getItem('nx-venue-availability-check')||'null');sessionStorage.removeItem('nx-venue-availability-check');const url=new URL(location.href);checked=!!record&&Date.now()-record.at<120000&&record.id===url.searchParams.get('id')&&record.space===url.searchParams.get('spaceId');}catch{}
   if(checked)dlg.showModal();
 }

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


