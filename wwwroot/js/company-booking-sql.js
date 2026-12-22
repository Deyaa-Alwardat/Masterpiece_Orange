/* Server-rendered company reservations. Selection drafts stay in memory only. */
document.addEventListener('DOMContentLoaded',()=>{
 const NX=window.NX,t=text=>NX.i18n.t(text),content=document.getElementById('companyBookingContent');
 const page=NX.Portal.init({role:'company',page:'company-booking',title:'Book for the team',sub:'Choose a workspace, review the price and request your reservation.'});if(!page||!content)return;
 page.replaceChildren(...Array.from(content.childNodes));content.remove();
 const selection=page.querySelector('#cbSelection'),schedule=page.querySelector('#cbSchedule'),dialog=document.getElementById('companyBookingDialog'),body=document.getElementById('cbDialogBody');
 let loading=false,confirming=false,lastFocus,map,visual;
 const scheduleState=()=>JSON.stringify(Array.from(new FormData(schedule||document.createElement('form'))));
 const applied=scheduleState();
 const peopleField=selection?.querySelector('#cbPeople');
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
  const rules=selection.querySelector('.cb-booking-body'),money=value=>value.toFixed(2)+' JOD';
  const round=value=>Math.round((value+Number.EPSILON)*100)/100;
  const base=round(units.reduce((sum,input)=>sum+Number(input.dataset.price),0)*Number(rules.dataset.hours||1));
  const addons=round([...selection.querySelectorAll('[name="Selection.ServiceIds"]:checked')].reduce((sum,input)=>sum+Number(input.dataset.price),0));
  const fee=round((base+addons)*Number(rules.dataset.fee)/100);
  [['cbBaseEstimate',base],['cbAddonEstimate',addons],['cbFeeEstimate',fee],['cbTotalEstimate',base+addons+fee]].forEach(([id,amount])=>selection.querySelector('#'+id).textContent=money(amount));
  selection.querySelector('#cbPickedUnits').replaceChildren(...units.map(input=>{const chip=document.createElement('span');chip.textContent=input.dataset.label;return chip}));
  if(map)map.set(visual.space.desks,visual.space.rooms,units.map(input=>[...visual.space.desks,...visual.space.rooms].find(u=>String(u.sqlId)===input.value)?.id).filter(Boolean));
  page.querySelector('#cbScheduleWarning').hidden=!dirty;
 }
 selection?.addEventListener('input',update);
 function scheduleFields(){const hourly=page.querySelector('#cbDuration')?.value==='hourly';['#cbStart','#cbEnd'].forEach(id=>{const input=page.querySelector(id);if(!input)return;input.disabled=!hourly;input.required=hourly;input.closest('[data-hourly-field]').hidden=!hourly});}
 schedule?.addEventListener('input',()=>{scheduleFields();update()});scheduleFields();
 const visualData=page.querySelector('#companyWorkspaceVisual'),host=page.querySelector('#companyUnitMap');
 if(visualData&&host&&NX.Room3D){
  visual=JSON.parse(visualData.textContent);
  map=NX.Room3D.mount(host,{...visual.space,label:t('Choose desks & rooms'),onPick:id=>{
   if(scheduleState()!==applied||selection.dataset.valid!=='true'||loading)return;
   const unit=[...visual.space.desks,...visual.space.rooms].find(u=>u.id===id);
   const input=[...selection.querySelectorAll('[name="Selection.UnitIds"]')].find(input=>input.value===String(unit?.sqlId));
   if(!input||input.disabled)return;
   if(!input.checked&&selection.querySelectorAll('[data-capacity]:checked').length>=20){NX.toast(t('Choose up to 20 units.'),true);return;}
   input.checked=!input.checked;input.dispatchEvent(new Event('input',{bubbles:true}));
  }});
  page.querySelector('.cb-unit-list').open=false;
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
   NX.i18n.walk?.(body);
  }catch(error){body.textContent=t(error.name==='AbortError'?'The request timed out. Please try again.':error.message)}
  finally{clearTimeout(timer);loading=false;selection.removeAttribute('aria-busy');controls.forEach(([input,disabled])=>input.disabled=disabled);update()}
 });
 document.addEventListener('submit',event=>{const form=event.target;if(!form.matches('[data-cb-confirm]'))return;if(confirming){event.preventDefault();return;}confirming=true;form.setAttribute('aria-busy','true');form.querySelector('button[type=submit]').disabled=true});
 window.addEventListener('pageshow',event=>{if(event.persisted)location.reload()});update();NX.i18n.walk?.(page);
 if(location.hash==='#availability')page.querySelector('#availability')?.scrollIntoView({block:'start'});
});
