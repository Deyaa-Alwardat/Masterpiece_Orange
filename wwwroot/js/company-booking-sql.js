/* Server-rendered company reservations. Selection drafts stay in memory only. */
document.addEventListener('DOMContentLoaded',()=>{
 const NX=window.NX,t=text=>NX.i18n.t(text),content=document.getElementById('companyBookingContent');
 const isReceipt=!!content?.querySelector('.cb-receipt-page');
 const page=NX.Portal.init({role:'company',page:'company-booking',title:isReceipt?'Reservation details':'Book for the team',sub:isReceipt?'Review your reservation and its next step.':'Choose a workspace, review the price and request your reservation.'});if(!page||!content)return;
 page.replaceChildren(...Array.from(content.childNodes));content.remove();
 // Same guided visual steps, with three company-specific stages.
 const icons=['<path d="M3 21h18M5 21V4h14v17M9 8h2m2 0h2M9 12h2m2 0h2M10 21v-5h4v5"/>','<rect x="3" y="5" width="18" height="16" rx="3"/><path d="M7 3v4m10-4v4M3 10h18m-13 5h3m3 0h3"/>','<rect x="5" y="4" width="14" height="17" rx="2"/><path d="M9 4V2h6v2M9 11l2 2 4-4M9 17h6"/>'];
 page.querySelectorAll('.cb-booking-progress li').forEach((li,i)=>{const badge=li.querySelector(':scope>b');if(badge)badge.innerHTML='<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">'+(li.dataset.state==='complete'?'<path d="m5 12 4 4 10-10"/>':icons[i]||'')+'</svg>';});
 // Add-on icons are decorative; real option values and prices are unchanged.
 page.querySelectorAll('.cb-addons label').forEach(label=>{
  const name=label.querySelector(':scope>span');if(!name)return;
  const value=name.textContent.trim().toLowerCase(),coffee=/coffee|tea|\u0642\u0647\u0648\u0629|\u0634\u0627\u064a/.test(value),projector=/projector|screen|\u0639\u0627\u0631\u0636/.test(value);
  const path=coffee?'<path d="M3 8h14v6a5 5 0 0 1-5 5H8a5 5 0 0 1-5-5V8Zm14 2h2a3 3 0 0 1 0 6h-2M5 22h13M8 2v3m5-3v3"/>':projector?'<rect x="3" y="5" width="18" height="13" rx="2"/><circle cx="15" cy="11.5" r="3"/><path d="M6 9h3m-3 4h3M6 18v2m12-2v2"/>':'<rect x="4" y="4" width="16" height="16" rx="3"/><path d="M12 8v8m-4-4h8"/>';
  const icon=document.createElement('span');icon.className='cb-addon-icon';icon.setAttribute('aria-hidden','true');icon.innerHTML='<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round">'+path+'</svg>';name.before(icon);name.classList.add('cb-addon-name');
 });
 const selection=page.querySelector('#cbSelection'),schedule=page.querySelector('#cbSchedule'),dialog=document.getElementById('companyBookingDialog'),body=document.getElementById('cbDialogBody');
 let loading=false,confirming=false,lastFocus,map,visual;
 const scheduleState=()=>JSON.stringify(Array.from(new FormData(schedule||document.createElement('form'))));
 const applied=scheduleState();
 const peopleField=selection?.querySelector('#cbPeople');
 const summary=selection?.querySelector('.cb-selection-footer');
 if(summary){
  const people=summary.querySelector('#cbPeople'),offer=summary.querySelector('#companyOffer');
  if(people){
   const field=people.parentElement,wrap=document.createElement('div');wrap.className='cb-people-control';
   const make=(delta)=>{const button=document.createElement('button');button.type='button';button.className='cb-people-step';button.textContent=delta>0?'+':'\u2212';button.setAttribute('aria-label',t(delta>0?'Increase number of people':'Decrease number of people'));button.addEventListener('click',()=>{const min=Number(people.min)||1,max=Number(people.max)||100;const current=Number(people.value)||min;people.value=String(Math.max(min,Math.min(max,current+delta)));people.dispatchEvent(new Event('input',{bubbles:true}));});return button;};
   // Keep the real input as a direct child for existing capacity status lookup.
   field.classList.add('cb-people-enhanced');people.before(make(-1));people.after(make(1));
  }
  if(offer){const field=offer.closest('.cb-field');if(field){const disclosure=document.createElement('details');disclosure.className='cb-promo-collapse';disclosure.open=!!offer.value;const title=document.createElement('summary');title.textContent=t('Have a promotion code?');field.before(disclosure);disclosure.append(title,field);}}
  const hint=summary.querySelector('#cbSelectionHint'),picked=summary.querySelector('#cbPickedUnits');if(hint&&picked){const group=hint.parentElement;group.classList.add('cb-selection-status');group.append(picked);}
 }
 const capacityNote=peopleField?.parentElement.querySelector('.cb-note');
 if(capacityNote){
  capacityNote.id='cbCapacityNote';
  capacityNote.setAttribute('role','status');
  capacityNote.setAttribute('data-no-i18n','');
  peopleField.setAttribute('aria-describedby','cbCapacityNote');
 }
 function selectedCapacity(units,people){
  if(!units.length)return '';
  const rtl=NX.i18n?.rtl;
  const total=units.reduce((sum,unit)=>sum+Number(unit.dataset.capacity),0);
  const list=units.map(unit=>unit.dataset.label+': '+unit.dataset.capacity).join(rtl?'، ':', ');
  const full=Number.isInteger(people)&&people>total;
  const split=units.length>1&&people>Math.max(...units.map(unit=>Number(unit.dataset.capacity)))&&!full;
  const detail=rtl?'السعة الإجمالية: '+total+' ('+list+').':'Total capacity: '+total+' ('+list+').';
  if(full)return detail+(rtl?' العدد أكبر من سعة الوحدات المختارة.':' Your group is larger than the selected capacity.');
  return detail+(split?(rtl?' الفريق رح يتوزّع بين الوحدات، مش كلّه بنفس الغرفة.':' Your group will be split across the selected units, not seated together in one room.'):'');
 }
 function update(){
  if(!selection)return;
  const units=Array.from(selection.querySelectorAll('[data-capacity]:checked')),people=Number(selection.querySelector('#cbPeople').value),capacity=units.reduce((sum,item)=>sum+Number(item.dataset.capacity),0),dirty=scheduleState()!==applied;
  selection.querySelector('#cbSelectedCount').textContent=units.length;
  if(capacityNote){
   capacityNote.textContent=selectedCapacity(units,people)||t('Choose up to 20 units with enough capacity for your group.');
   if(units.length&&Number.isInteger(people)&&people>capacity)peopleField.setAttribute('aria-invalid','true');
   else peopleField.removeAttribute('aria-invalid');
  }
  selection.querySelector('#cbReviewButton').disabled=loading||dirty||selection.dataset.valid!=='true'||!units.length||units.length>20||!Number.isInteger(people)||people<1||people>100||people>capacity;
  selection.querySelector('#cbSelectionHint').textContent=t(dirty?'Apply your schedule changes before reviewing the reservation.':selection.dataset.valid!=='true'?'Choose a valid date and check availability.':!units.length?'Select units to review the exact price.':units.length>20?'Choose up to 20 units.':!Number.isInteger(people)||people<1||people>100?'Enter a group size from 1 to 100.':people>capacity?'Select more capacity for your group.':'Your selection is ready to review.');
  selection.querySelector('#cbSelectionHint').dataset.ready=String(!selection.querySelector('#cbReviewButton').disabled);
  const rules=selection.querySelector('.cb-booking-body'),money=value=>value.toFixed(2)+' JOD';
  const round=value=>Math.round((value+Number.EPSILON)*100)/100;
  const base=round(units.reduce((sum,input)=>sum+Number(input.dataset.price),0)*Number(rules.dataset.hours||1));
  const addons=round([...selection.querySelectorAll('[name="Selection.ServiceIds"]:checked')].reduce((sum,input)=>sum+Number(input.dataset.price),0));
  const fee=round((base+addons)*Number(rules.dataset.fee)/100);
  [['cbBaseEstimate',base],['cbAddonEstimate',addons],['cbFeeEstimate',fee],['cbTotalEstimate',base+addons+fee]].forEach(([id,amount])=>selection.querySelector('#'+id).textContent=money(amount));
  selection.querySelector('#cbPickedUnits').replaceChildren(...units.map(input=>{const chip=document.createElement('span');chip.textContent=input.dataset.label;return chip}));
  if(map)map.set(visual.space.desks,visual.space.rooms,units.map(input=>[...visual.space.desks,...visual.space.rooms].find(u=>String(u.sqlId)===input.value)?.id).filter(Boolean),!dirty&&selection.dataset.valid==="true"&&!loading);
  page.querySelector('#cbScheduleWarning').hidden=!dirty;
 }
 selection?.addEventListener('input',event=>{ const input=event.target; if(map&&input.matches('[name="Selection.UnitIds"]')) {const unit=[...visual.space.desks,...visual.space.rooms].find(u=>String(u.sqlId)===input.value); if(unit)map.inspect(unit.id);} update(); });
 function scheduleFields(){const hourly=page.querySelector('#cbDuration')?.value==='hourly';['#cbStart','#cbEnd'].forEach(id=>{const input=page.querySelector(id);if(!input)return;input.disabled=!hourly;input.required=hourly;input.closest('[data-hourly-field]').hidden=!hourly});}
 schedule?.addEventListener('input',()=>{scheduleFields();update()});scheduleFields();
 const visualData=page.querySelector('#companyWorkspaceVisual'),host=page.querySelector('#companyUnitMap');
 if(visualData&&host&&NX.Room3D&&NX.BookingExplorer){
  visual=JSON.parse(visualData.textContent);
  map=NX.BookingExplorer.mount(host,{...visual.space,removeSelectedMarker:true,verified:selection.dataset.valid==="true",durationType:selection.querySelector('[name="Selection.DurationType"]').value,label:t('Choose desks & rooms'),onPick:id=>{
   if(scheduleState()!==applied||selection.dataset.valid!=='true'||loading)return;
   const unit=[...visual.space.desks,...visual.space.rooms].find(u=>u.id===id);
   const input=[...selection.querySelectorAll('[name="Selection.UnitIds"]')].find(input=>input.value===String(unit?.sqlId));
   if(!input||input.disabled)return;
   if(!input.checked&&selection.querySelectorAll('[data-capacity]:checked').length>=20){NX.toast(t('Choose up to 20 units.'),true);return;}
   input.checked=!input.checked;input.dispatchEvent(new Event('input',{bubbles:true}));
  }});
  if(map.rendered)page.querySelector('.cb-unit-list').open=false;
  window.addEventListener('pagehide',()=>map.destroy());
 }
 function close(){if(loading||confirming)return;dialog.close();lastFocus?.focus()}
 dialog?.querySelector('[data-cb-close]').addEventListener('click',close);
 dialog?.addEventListener('cancel',event=>{if(loading||confirming)event.preventDefault()});
 document.addEventListener('click',event=>{if(event.target.closest('[data-cb-back]')&&dialog?.open){event.preventDefault();close()}});
 selection?.addEventListener('submit',async event=>{
  if(!window.fetch||!dialog?.showModal)return;
  event.preventDefault();if(loading||!selection.reportValidity())return;
  update();if(selection.querySelector('#cbReviewButton').disabled)return;
  const data=new FormData(selection),controls=Array.from(selection.elements).map(input=>[input,input.disabled]);
  loading=true;lastFocus=document.activeElement;selection.setAttribute('aria-busy','true');controls.forEach(([input])=>input.disabled=true);
  body.textContent=t('Checking availability and price…');dialog.showModal();
  const abort=new AbortController(),timer=setTimeout(()=>abort.abort(),30000);
  try{
   const response=await fetch(selection.action,{method:'POST',body:data,credentials:'same-origin',headers:{'X-Nexus-Partial':'company-booking'},signal:abort.signal});
   if(response.redirected||![200,422,503].includes(response.status))throw new Error(response.status===429?'Please wait before trying again.':'Unable to review the reservation. Please try again.');
   const html=await response.text(),parsed=new DOMParser().parseFromString(html,'text/html'),review=parsed.querySelector('[data-cb-review-content]');
   if(!review)throw new Error('Unable to review the reservation. Please try again.');
   body.replaceChildren(document.importNode(review,true));
   const facts=body.querySelector('.cb-facts');
   const detail=selectedCapacity([...selection.querySelectorAll('[data-capacity]:checked')],Number(peopleField.value));
   if(facts&&detail){
    const note=document.createElement('p');
    note.className='cb-note';
    note.setAttribute('data-no-i18n','');
    note.textContent=detail;
    facts.after(note);
   }
   const reviewContent=body.querySelector('[data-cb-review-content]');
   if(facts&&reviewContent){
    reviewContent.classList.add('cb-review-compact');
    const extras=[...facts.children].filter(row=>{const label=row.querySelector('dt')?.textContent.trim(),value=row.querySelector('dd')?.textContent.trim();return label==='Company'||label==='Bottled water'||(label==='Add-on services'&&value==='No add-on services');});
    if(extras.length){
     const disclosure=document.createElement('details'),summary=document.createElement('summary'),list=document.createElement('dl');
     disclosure.className='cb-review-extra';summary.textContent=t('Additional booking details');list.className='cb-review-extra-list';list.append(...extras);disclosure.append(summary,list);
     const capacity=facts.nextElementSibling;if(capacity?.matches('p.cb-note[data-no-i18n]'))capacity.after(disclosure);else facts.after(disclosure);
    }
    const budget=reviewContent.querySelector(':scope>.cb-budget');
    if(budget&&!budget.querySelector('dl')&&!budget.classList.contains('cb-budget-over')){
     const disclosure=document.createElement('details'),summary=document.createElement('summary');disclosure.className='cb-review-budget-toggle';summary.textContent=t('Company budget impact (optional)');budget.before(disclosure);disclosure.append(summary,budget);
    }
   }
   NX.i18n.walk?.(body);
  }catch(error){body.textContent=t(error.name==='AbortError'?'The request timed out. Please try again.':error.message)}
  finally{clearTimeout(timer);loading=false;selection.removeAttribute('aria-busy');controls.forEach(([input,disabled])=>input.disabled=disabled);update()}
 });
 document.addEventListener('submit',event=>{const form=event.target;if(!form.matches('[data-cb-confirm]'))return;if(confirming){event.preventDefault();return;}confirming=true;form.setAttribute('aria-busy','true');form.querySelector('button[type=submit]').disabled=true});
 window.addEventListener('pageshow',event=>{if(event.persisted)location.reload()});update();NX.i18n.walk?.(page);
 if(location.hash==='#availability')page.querySelector('#availability')?.scrollIntoView({block:'start'});
});


/* Theme-aware date chooser. The real date input retains its value, validation and form submission. */
document.addEventListener('DOMContentLoaded',()=>{
 const input=document.getElementById('cbDate');
 if(!input||!HTMLElement.prototype.showPopover)return;
 const ar=document.documentElement.lang==='ar',locale=ar?'ar-JO-u-nu-latn':'en-GB',tr=(en,arabic)=>ar?arabic:en;
 const parts=new Intl.DateTimeFormat('en-CA',{timeZone:'Asia/Amman',year:'numeric',month:'2-digit',day:'2-digit'}).formatToParts(new Date());
 const p=Object.fromEntries(parts.filter(x=>x.type!=='literal').map(x=>[x.type,x.value]));
 const today=p.year+'-'+p.month+'-'+p.day, min=input.min||today,max=input.max||'9999-12-31';
 const date=s=>new Date(s+'T12:00:00Z'),iso=d=>d.toISOString().slice(0,10),first=d=>new Date(Date.UTC(d.getUTCFullYear(),d.getUTCMonth(),1,12)),shift=(d,n)=>new Date(Date.UTC(d.getUTCFullYear(),d.getUTCMonth(),d.getUTCDate()+n,12));
 const monthShift=(d,n)=>new Date(Date.UTC(d.getUTCFullYear(),d.getUTCMonth()+n,1,12));
 const field=input.closest('.cb-field'),wrap=document.createElement('div'),button=document.createElement('button'),popup=document.createElement('div');
 wrap.className='cb-date-wrap';button.type='button';button.className='cb-calendar-trigger';button.setAttribute('aria-label',tr('Choose date','اختر التاريخ'));button.setAttribute('aria-haspopup','dialog');button.setAttribute('aria-expanded','false');button.setAttribute('aria-controls','cbDateMenu');
 button.innerHTML='<svg viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="3.5" y="5.5" width="17" height="15" rx="3"/><path d="M7.5 3.5v4M16.5 3.5v4M3.5 10h17M8 14h2m4 0h2m-8 3h2"/></svg>';
 popup.id='cbDateMenu';popup.className='cb-date-menu';popup.setAttribute('popover','auto');popup.setAttribute('role','dialog');popup.setAttribute('aria-label',tr('Choose booking date','اختر تاريخ الحجز'));popup.setAttribute('data-no-i18n','');
 field.insertBefore(wrap,input);wrap.append(input,button,popup);field.classList.add('cb-enhanced-date');
 let current=first(date(input.value||today)),active=input.value||today;
 const monthFormat=new Intl.DateTimeFormat(locale,{month:'long',year:'numeric',timeZone:'UTC'}),weekdayFormat=new Intl.DateTimeFormat(locale,{weekday:'short',timeZone:'UTC'}),fullFormat=new Intl.DateTimeFormat(locale,{dateStyle:'full',timeZone:'UTC'});
 const make=(tag,cls,txt)=>{const e=document.createElement(tag);e.className=cls;if(txt)e.textContent=txt;return e};
 const allowed=d=>iso(d)>=min&&iso(d)<=max;
 function position(){
  const r=wrap.getBoundingClientRect(),w=Math.min(326,window.innerWidth-20),h=popup.offsetHeight;
  popup.style.width=w+'px';popup.style.left=Math.max(10,Math.min(window.innerWidth-w-10,ar?r.right-w:r.left))+'px';
  popup.style.top=Math.max(10,Math.min(window.innerHeight-h-10,r.bottom+h+8<=window.innerHeight?r.bottom+6:r.top-h-6))+'px';
 }
 function render(focus=false){
  popup.replaceChildren();const head=make('div','cb-date-head'),prev=make('button','cb-date-nav',ar?'›':'‹'),next=make('button','cb-date-nav',ar?'‹':'›'),title=make('strong','cb-date-month',monthFormat.format(current));
  for(const [b,label,delta] of [[prev,tr('Previous month','الشهر السابق'),-1],[next,tr('Next month','الشهر التالي'),1]]){b.type='button';b.setAttribute('aria-label',label);const target=monthShift(current,delta),end=shift(monthShift(target,1),-1);b.disabled=iso(end)<min||iso(target)>max;b.addEventListener('click',()=>{current=target;active=iso(target);render();popup.querySelector(delta<0?'[data-prev]':'[data-next]')?.focus()});b.setAttribute(delta<0?'data-prev':'data-next','')}
  head.append(prev,title,next);popup.append(head);
  const grid=make('div','cb-date-grid'),start=ar?6:0;
  for(let i=0;i<7;i++){const day=new Date(Date.UTC(2024,0,7+(start+i)%7,12));grid.append(make('span','cb-date-weekday',weekdayFormat.format(day)))}
  const offset=(current.getUTCDay()-start+7)%7, days=shift(monthShift(current,1),-1).getUTCDate(),total=Math.ceil((offset+days)/7)*7;let tabs=[];
  for(let i=0;i<total;i++){const d=shift(current,i-offset),v=iso(d),inMonth=d.getUTCMonth()===current.getUTCMonth(),b=make('button','cb-date-day',String(d.getUTCDate()));b.type='button';b.dataset.date=v;b.disabled=!inMonth||!allowed(d);b.setAttribute('aria-label',fullFormat.format(d));b.setAttribute('aria-pressed',String(v===input.value));b.tabIndex=-1;if(v===today)b.dataset.today='true';if(!inMonth)b.dataset.other='true';
   if(!b.disabled){tabs.push(b);b.addEventListener('click',()=>{input.value=v;input.dispatchEvent(new Event('input',{bubbles:true}));input.dispatchEvent(new Event('change',{bubbles:true}));popup.hidePopover();button.focus()})}grid.append(b)}
  popup.append(grid);const selected=tabs.find(b=>b.dataset.date===active)||tabs.find(b=>b.dataset.date===input.value)||tabs[0];if(selected){selected.tabIndex=0;if(focus)selected.focus()}
  if(popup.matches(':popover-open'))position();
 }
 button.addEventListener('click',()=>{if(popup.matches(':popover-open')){popup.hidePopover();return}active=input.value||today;current=first(date(active));render();popup.showPopover();position();render(true)});
 popup.addEventListener('toggle',()=>{button.setAttribute('aria-expanded',String(popup.matches(':popover-open')))});
 popup.addEventListener('keydown',e=>{if(e.key==='Escape'){e.preventDefault();popup.hidePopover();button.focus();return}const b=e.target.closest('[data-date]');if(!b)return;const deltas={ArrowLeft:ar?1:-1,ArrowRight:ar?-1:1,ArrowUp:-7,ArrowDown:7};if(!(e.key in deltas))return;e.preventDefault();const d=shift(date(b.dataset.date),deltas[e.key]);if(!allowed(d))return;current=first(d);active=iso(d);render(true)});
 window.addEventListener('resize',()=>{if(popup.matches(':popover-open'))position()});document.addEventListener('scroll',()=>{if(popup.matches(':popover-open'))position()},{passive:true,capture:true});
});

/* Keep the booking flow focused: history has its own existing Team bookings page. */
document.addEventListener('DOMContentLoaded',()=>{
 const grid=document.querySelector('body[data-server-page="company-booking"] .cb-workflow-grid');
 const recent=grid?.querySelector('.cb-latest-requests'),link=recent?.querySelector('.cb-latest-heading a'),header=grid?.querySelector('.cb-workspace-picker>header, #availability>header');
 if(!recent||!link||!header)return;
 const title=document.createElement('div');title.className='cb-picker-heading-copy';title.append(...Array.from(header.childNodes));
 link.classList.add('btn','btn-ghost','cb-view-requests');link.textContent=window.NX.i18n.t('View all requests');
 header.classList.add('cb-picker-heading-actions');header.append(title,link);recent.remove();
});