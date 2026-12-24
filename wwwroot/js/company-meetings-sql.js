/* Progressive MVC forms and dialogs. Meeting records stay in SQL. */
document.addEventListener('DOMContentLoaded', () => {
 const NX=window.NX, t=s=>NX.i18n.t(s), content=document.getElementById('companyMeetingsContent');
 const page=NX.Portal.init({role:'company',page:'company-meetings',title:'Video meetings',sub:'Connect with your team and join confirmed expert sessions.'});
 if(!page||!content)return;page.replaceChildren(...Array.from(content.childNodes));content.remove();
 const dialog=document.getElementById('companyMeetingsDialog'),body=document.getElementById('cmDialogBody');let busy=false,lastFocus;
 function close(){if(busy)return;dialog.close();lastFocus?.focus()}
 dialog.querySelector('[data-cm-close]').addEventListener('click',close);
 dialog.addEventListener('cancel',e=>{if(busy)e.preventDefault()});
 async function request(url,options={}){
  const abort=new AbortController(),timer=setTimeout(()=>abort.abort(),30000);
  try{return await fetch(url,{...options,headers:{'X-Nexus-Partial':'company-meetings'},credentials:'same-origin',signal:abort.signal})}finally{clearTimeout(timer)}
 }
 function render(html,target){const parsed=new DOMParser().parseFromString(html,'text/html'),node=parsed.querySelector('[data-cm-content]');if(!node)throw Error();target.replaceChildren(document.importNode(node,true));NX.i18n.walk?.(target)}
 page.addEventListener('click',async e=>{
  const link=e.target.closest('[data-cm-open]');if(!link||e.ctrlKey||e.metaKey||e.shiftKey||e.altKey||!dialog.showModal)return;
  e.preventDefault();if(busy)return;busy=true;lastFocus=link;body.textContent=t('Loading meeting…');dialog.showModal();
  try{const response=await request(link.href);if(response.redirected||![200,503].includes(response.status))throw Error();render(await response.text(),body)}catch{body.textContent=t('Meeting details are unavailable. Close this window and reload your meetings.')}finally{busy=false}
 });
 document.addEventListener('click',async e=>{
  if(e.target.closest('[data-cm-back]')&&dialog.open){e.preventDefault();close()}
  if(e.target.closest('[data-cm-copy]')){
   const box=e.target.closest('[data-cm-content]'),input=box.querySelector('#cmInvite'),status=box.querySelector('[data-cm-copy-status]');
   try{await navigator.clipboard.writeText(input.value);status.textContent=t('Invitation copied.')}catch{input.focus();input.select();status.textContent=t('Select and copy the invitation link.')}
  }
 });
 document.addEventListener('submit',async e=>{
  const form=e.target;if(!form.matches('[data-cm-create],[data-cm-cancel]'))return;
  if(busy){e.preventDefault();return}busy=true;
  if(form.matches('[data-cm-cancel]')){form.querySelector('button[type=submit]').disabled=true;return}
  e.preventDefault();const data=new FormData(form),controls=Array.from(form.elements).map(el=>[el,el.disabled]);controls.forEach(([el])=>el.disabled=true);form.setAttribute('aria-busy','true');
  const target=form.closest('[data-cm-content]').parentElement;
  try{
   const response=await request(form.action,{method:'POST',body:data});if(response.redirected)throw Error();
   if(response.ok){const result=await response.json(),url=new URL(result.redirect,location.origin);if(url.origin!==location.origin||!/^\/Companies\/Meetings\/Details(?:\/|$)/i.test(url.pathname))throw Error();location.assign(url.href);return}
   if([422,409,503].includes(response.status))render(await response.text(),target);
   else throw Error();
  }catch{const feedback=form.querySelector('[data-cm-feedback]');feedback.textContent=t('We could not confirm the result. Check your meetings before retrying this form.');feedback.setAttribute('role','alert')}
  finally{busy=false;controls.forEach(([el,disabled])=>el.disabled=disabled);form.removeAttribute('aria-busy')}
 });
 window.addEventListener('pageshow',e=>{if(e.persisted)location.reload()});NX.i18n.walk?.(page);
});

/* Company video meetings: compact meeting-type filters and scannable rows. */
document.addEventListener('DOMContentLoaded',()=>{
 const page=document.querySelector('body[data-server-page="company-meetings"] #pg'),filter=page?.querySelector('form.cb-filters'),grid=page?.querySelector('.cm-grid');
 const NX=window.NX,ar=NX.i18n.rtl,t=(en,a)=>ar?a:en;
 if(!page)return;
 function enhanceControls(target){
   for(const s of target.querySelectorAll('select:not([hidden])'))s.dataset.nxSelect='';
   if(NX.FormControls)NX.FormControls.enhance(target);
 }
 document.body.dataset.themedControls='';
 if(!document.getElementById('cm-controls-style')){const css=document.createElement('link');css.id='cm-controls-style';css.rel='stylesheet';css.href='/shared/components/form-controls.css?v=20261224-cm1';document.head.append(css);}
 if(!NX.FormControls){const script=document.createElement('script');script.src='/js/workspace-controls.js?v=20261224-cm1';script.onload=()=>{enhanceControls(page);const body=document.querySelector('#cmDialogBody');if(body)enhanceControls(body);};document.head.append(script);}
 const dialogBody=document.getElementById('cmDialogBody');
 if(dialogBody)new MutationObserver(()=>{if(dialogBody.querySelector('[data-cm-create]'))enhanceControls(dialogBody);}).observe(dialogBody,{childList:true,subtree:false});
 enhanceControls(page.querySelector('[data-cm-content]')||page);
 if(!filter||!grid)return;
 page.classList.add('cm-directory');const panel=filter.closest('.cb-panel');panel.classList.add('cm-directory-panel');
 const kind=filter.elements.kind,kindField=kind.closest('.cb-field'),group=filter.elements.group;
 kindField.hidden=true;kind.removeAttribute('data-nx-select');group.dataset.nxSelect='';
 const toolbar=document.createElement('div');toolbar.className='cm-directory-toolbar';const tabs=document.createElement('div');tabs.className='cm-kind-tabs';tabs.setAttribute('role','group');tabs.setAttribute('aria-label',t('Meeting type','نوع الاجتماع'));
 const labels={all:t('All meetings','كل الاجتماعات'),team:t('Team meetings','اجتماعات الفريق'),expert:t('Expert sessions','جلسات الخبراء')};
 for(const option of kind.options){const b=document.createElement('button');b.type='button';b.textContent=labels[option.value]||option.textContent;b.dataset.kind=option.value;b.setAttribute('aria-pressed',String(option.value===kind.value));b.addEventListener('click',()=>{if(kind.value===option.value)return;kind.value=option.value;filter.requestSubmit();});tabs.append(b);}
 const results=document.createElement('div');results.className='cm-directory-results';
 const note=panel.querySelector(':scope > p.cb-note');if(note){const count=note.querySelector('b'),label=document.createElement('span');label.textContent=t('matching meetings','اجتماعات مطابقة');if(count)results.append(count,label);note.remove();}
 if(filter.elements.q.value.trim()||group.value!=='upcoming'||kind.value!=='all'){
   const clear=document.createElement('a');clear.className='btn btn-ghost';clear.href='/Companies/Meetings';clear.textContent=t('Clear filters','مسح الفلاتر');results.append(clear);
 }
 toolbar.append(tabs,results);panel.prepend(toolbar);
 const intro=page.querySelector('.cb-intro p');if(intro)intro.textContent=t('All times use Amman time.','كل الأوقات بتوقيت عمّان.');
 const rows=[...grid.querySelectorAll('.cm-card')];if(!rows.length){enhanceControls(filter);return;}
 grid.classList.add('cm-meeting-list');
 const stateMap=[['Scheduled','scheduled'],['Confirmed','confirmed'],['Finished','finished'],['Completed','finished'],['Awaiting payment','pending'],['Payment expired','cancelled'],['Awaiting approval','pending'],['Pending','pending'],['Requested','pending'],['Approved','pending'],['Declined','cancelled'],['Cancelled','cancelled'],['Canceled','cancelled']];
 const el=cls=>{const d=document.createElement('div');d.className=cls;return d;};
 for(const row of rows){
   const header=row.querySelector('header'),title=row.querySelector('h3'),time=row.querySelector('.cm-time'),footer=row.querySelector('footer'),agenda=row.querySelector('.cm-agenda'),notes=[...row.querySelectorAll(':scope > p.cb-note')],badge=header?.querySelector('.cb-badge'),type=header?.querySelector('.cb-eyebrow');
   if(!title||!time||!footer||!badge||!type)continue;
   const main=el('cm-row-main'),kicker=el('cm-row-kicker'),when=el('cm-row-when'),status=el('cm-row-status');
   const reference=notes[0]?.querySelector('bdi');kicker.append(type);if(reference)kicker.append(reference);main.append(kicker,title);if(agenda)main.append(agenda);
   const clock=time.querySelector('strong'),date=time.querySelector(':scope > span');
   if(date){const d=el('cm-date-line');d.innerHTML=NX.ic('calendar');d.append(date);when.append(d);}
   if(clock){const d=el('cm-clock-line');d.innerHTML=NX.ic('clock');d.append(clock);when.append(d);}
   if(notes[0]){const duration=el('cm-duration');for(const s of notes[0].querySelectorAll(':scope > span'))duration.append(s);when.append(duration);}
   const state=stateMap.find(([english])=>[english,NX.i18n.t(english)].some(v=>v.toLowerCase()===badge.textContent.trim().toLowerCase()))?.[1];
   badge.classList.add('cm-row-badge');if(state)badge.dataset.cmState=state;status.append(badge);
   for(const n of notes.slice(1))status.append(n);
   footer.classList.add('cm-row-actions');for(const a of footer.querySelectorAll('a')){const isJoin=a.href.includes('/Join');a.innerHTML=NX.ic(isJoin?'video':'arrow-r')+'<span>'+t(isJoin?'Join meeting':'View details',isJoin?'انضم للاجتماع':'عرض التفاصيل')+'</span>';if(isJoin)a.classList.add('cm-join');}
   row.replaceChildren(main,when,status,footer);
 }
 enhanceControls(filter);
});


/* Meeting detail: show the reservation state and relevant action without duplicate headings. */
document.addEventListener('DOMContentLoaded',()=>{
 if(document.body.dataset.serverPage!=='company-meetings')return;
 const NX=window.NX,ar=NX.i18n.rtl,t=(en,a)=>ar?a:en;
 const dlg=document.getElementById('companyMeetingsDialog'),body=document.getElementById('cmDialogBody');
 const headerTitle=document.getElementById('cmDialogTitle'),back=dlg?.querySelector('[data-cm-close]');
 function decorate(box){
  if(!box||box.dataset.cmRefined)return;
  box.dataset.cmRefined='true';
  const form=box.querySelector('[data-cm-create]');
  if(dlg?.contains(box)){
   headerTitle.textContent=form?t('Schedule a meeting','جدولة اجتماع'):t('Meeting details','تفاصيل الاجتماع');
   if(back){back.className='btn btn-ghost cm-header-back';back.setAttribute('aria-label',t('Back to meetings','الرجوع للاجتماعات'));back.innerHTML=NX.ic('arrow-back')+'<span>'+t('Back to meetings','الرجوع للاجتماعات')+'</span>';}
   box.classList.add('cm-in-dialog');
   if(form)box.classList.add('cm-schedule-content');
  }
  if(form)return;
  const h2=box.querySelector(':scope > h2'),badge=box.querySelector(':scope > .cb-badge'),type=box.querySelector(':scope > .cb-eyebrow'),dl=box.querySelector(':scope > dl'),actions=box.querySelector(':scope > .cb-actions');
  if(!h2||!badge||!type||!dl)return;
  const original=[...box.children],make=cls=>{const d=document.createElement('div');d.className=cls;return d;};
  const headline=make('cm-detail-head'),identity=make('cm-detail-id');
  identity.append(type,h2);headline.append(identity,badge);box.insertBefore(headline,box.firstChild);
  const states=[['Scheduled','scheduled'],['Confirmed','confirmed'],['Finished','finished'],['Completed','finished'],['Awaiting payment','pending'],['Payment expired','cancelled'],['Awaiting approval','pending'],['Pending','pending'],['Requested','pending'],['Approved','pending'],['Declined','cancelled'],['Cancelled','cancelled'],['Canceled','cancelled']];
  const state=states.find(([english])=>[english,NX.i18n.t(english)].some(v=>v.toLowerCase()===badge.textContent.trim().toLowerCase()))?.[1];
  badge.classList.add('cm-row-badge');if(state)badge.dataset.cmState=state;
  const grid=make('cm-detail-grid'),facts=make('cm-detail-facts'),next=make('cm-detail-next');
  const label=document.createElement('h3');label.textContent=t('Meeting information','معلومات الاجتماع');facts.append(label);
  const parts=[...dl.children];for(let i=0;i+1<parts.length;i+=2){if(parts[i].tagName==='DT'&&parts[i+1].tagName==='DD'){const cell=make('cm-detail-fact');cell.append(parts[i],parts[i+1]);dl.append(cell);}}
  facts.append(dl);
  const note=original.find(n=>n.tagName==='P'&&n.classList.contains('cb-note')&&/Amman time|توقيت عمّان|توقيت عمان/i.test(n.textContent));if(note)facts.append(note);
  const heading=document.createElement('h3');heading.textContent=t('Next step','الخطوة التالية');next.append(heading);
  if(actions){actions.classList.add('cm-detail-buttons');if(actions.children.length)next.append(actions);else actions.remove();}
  const manage=original.find(n=>n.tagName==='A'&&n.href.includes('/Companies/Bookings/Details'));
  if(manage){manage.classList.remove('btn-ghost');manage.classList.add('btn-primary','cm-manage-booking');manage.innerHTML=NX.ic('arrow-r')+'<span>'+t('Manage expert reservation','إدارة حجز الخبير')+'</span>';next.append(manage);}
  for(const p of original.filter(n=>n.tagName==='P'&&n.classList.contains('cb-note')&&n!==note)){
   const text=p.textContent.trim();
   if(/joining opens|room is unavailable|confirmation and payment|only the booking account|الانضمام|غرفة الاجتماع|الدفع|صاحب الحجز/i.test(text))next.append(p);
  }
  grid.append(facts,next);headline.after(grid);
  const agenda=original.find(n=>n.classList.contains('cm-agenda')),agendaHeading=agenda?.previousElementSibling;
  if(agenda&&agendaHeading?.tagName==='H3'){const panel=make('cm-detail-agenda');agendaHeading.before(panel);panel.append(agendaHeading,agenda);}
  box.classList.add('cm-detail-refined');
 }
 const page=document.querySelector('#pg');
 page?.querySelectorAll('[data-cm-content]').forEach(decorate);
 if(body)new MutationObserver(()=>decorate(body.querySelector('[data-cm-content]'))).observe(body,{childList:true});
});


/* Meeting-specific date and minute selection, matching the venue calendar. */
document.addEventListener('DOMContentLoaded',()=>{
 if(document.body.dataset.serverPage!=='company-meetings'||!HTMLElement.prototype.showPopover)return;
 const ar=document.documentElement.dir==='rtl',tr=(en,a)=>ar?a:en,locale=ar?'ar-JO-u-nu-latn':'en-GB';
 const fmt=n=>String(n).padStart(2,'0'),make=(tag,cls,txt)=>{const e=document.createElement(tag);e.className=cls;if(txt)e.textContent=txt;return e};
 const jordanParts=ms=>Object.fromEntries(new Intl.DateTimeFormat('en-CA',{timeZone:'Asia/Amman',year:'numeric',month:'2-digit',day:'2-digit',hour:'2-digit',minute:'2-digit',hourCycle:'h23'}).formatToParts(new Date(ms)).filter(p=>p.type!=='literal').map(p=>[p.type,p.value]));
 const ymd=p=>p.year+'-'+p.month+'-'+p.day,parse=v=>new Date(v+'T12:00:00Z'),iso=d=>d.toISOString().slice(0,10);
 const shift=(d,n)=>new Date(Date.UTC(d.getUTCFullYear(),d.getUTCMonth(),d.getUTCDate()+n,12)),month=(d,n=0)=>new Date(Date.UTC(d.getUTCFullYear(),d.getUTCMonth()+n,1,12));
 const monthFmt=new Intl.DateTimeFormat(locale,{year:'numeric',month:'long',timeZone:'UTC'}),dayFmt=new Intl.DateTimeFormat(locale,{dateStyle:'full',timeZone:'UTC'}),weekFmt=new Intl.DateTimeFormat(locale,{weekday:'short',timeZone:'UTC'});
 const clockIcon='<svg viewBox="0 0 24 24" width="19" height="19" fill="none" stroke="currentColor" stroke-width="1.7" aria-hidden="true"><circle cx="12" cy="12" r="8.5"/><path d="M12 7v5l3 2" stroke-linecap="round"/></svg>';
 const calIcon='<svg viewBox="0 0 24 24" width="19" height="19" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" aria-hidden="true"><rect x="3.5" y="5.5" width="17" height="15" rx="3"/><path d="M7.5 3.5v4M16.5 3.5v4M3.5 10h17M8 14h2m4 0h2m-8 3h2"/></svg>';
 function enhance(form){
  if(!form||form.dataset.cmPickers)return;
  const date=form.querySelector('[name="Form.Date"]'),time=form.querySelector('[name="Form.Time"]');if(!date||!time)return;
  form.dataset.cmPickers='true';
  function limits(){
    const now=Date.now(),today=ymd(jordanParts(now)),first=jordanParts(Math.ceil((now+300000)/60000)*60000),earliest=ymd(first);
    date.min=earliest;date.max=iso(shift(parse(today),90));
    if(date.value===earliest)time.min=first.hour+':'+first.minute;else time.removeAttribute('min');
  }
  limits();date.addEventListener('change',limits);
  function setup(input,kind,title,icon){
    const wrap=make('div','cm-picker-wrap'),button=make('button','cm-picker-trigger'),popup=make('div','cm-picker-menu cm-'+kind+'-menu');
    input.before(wrap);wrap.append(input,button,popup);button.type='button';button.innerHTML=icon;button.setAttribute('aria-label',title);button.setAttribute('aria-haspopup','dialog');button.setAttribute('aria-expanded','false');
    popup.id='cm-picker-'+kind;popup.setAttribute('popover','auto');popup.setAttribute('role','dialog');popup.setAttribute('aria-label',title);popup.setAttribute('data-no-i18n','');button.setAttribute('aria-controls',popup.id);
    function position(){if(!popup.matches(':popover-open'))return;const r=wrap.getBoundingClientRect(),w=Math.min(325,innerWidth-20);popup.style.width=w+'px';const h=popup.offsetHeight;popup.style.left=Math.max(10,Math.min(innerWidth-w-10,ar?r.right-w:r.left))+'px';popup.style.top=Math.max(10,Math.min(innerHeight-h-10,r.bottom+h+8<=innerHeight?r.bottom+6:r.top-h-6))+'px';}
    function choose(value){input.value=value;input.dispatchEvent(new Event('input',{bubbles:true}));input.dispatchEvent(new Event('change',{bubbles:true}));popup.hidePopover();button.focus();}
    popup.addEventListener('toggle',()=>button.setAttribute('aria-expanded',String(popup.matches(':popover-open'))));
    popup.addEventListener('keydown',e=>{if(e.key==='Escape'){e.preventDefault();e.stopPropagation();popup.hidePopover();button.focus()}});
    window.addEventListener('resize',position);document.addEventListener('scroll',position,{capture:true,passive:true});
    return {wrap,button,popup,position,choose};
  }
  const d=setup(date,'date',tr('Choose meeting date','اختيار تاريخ الاجتماع'),calIcon);
  let active,display;
  function drawDate(focus=false){
    d.popup.replaceChildren();const head=make('div','cm-picker-head'),nav=(delta)=>{const b=make('button','cm-picker-nav',(delta<0)!==ar?'‹':'›');b.type='button';b.setAttribute('aria-label',delta<0?tr('Previous month','الشهر السابق'):tr('Next month','الشهر التالي'));const dest=month(display,delta);b.disabled=iso(shift(month(dest,1),-1))<date.min||iso(dest)>date.max;b.addEventListener('click',()=>{display=dest;active=iso(dest)<date.min?date.min:iso(dest);drawDate(true)});return b;};
    head.append(nav(-1),make('strong','cm-picker-month',monthFmt.format(display)),nav(1));d.popup.append(head);
    const grid=make('div','cm-cal-grid'),first=ar?6:0;for(let i=0;i<7;i++)grid.append(make('span','cm-cal-weekday',weekFmt.format(new Date(Date.UTC(2024,0,7+(first+i)%7,12)))));
    const offset=(display.getUTCDay()-first+7)%7,count=shift(month(display,1),-1).getUTCDate(),total=Math.ceil((offset+count)/7)*7,enabled=[];
    for(let i=0;i<total;i++){const day=shift(display,i-offset),value=iso(day),inMonth=day.getUTCMonth()===display.getUTCMonth(),b=make('button','cm-cal-day',String(day.getUTCDate()));b.type='button';b.dataset.date=value;b.disabled=!inMonth||value<date.min||value>date.max;b.tabIndex=-1;b.setAttribute('aria-label',dayFmt.format(day));b.setAttribute('aria-pressed',String(value===date.value));if(!inMonth)b.dataset.other='true';if(!b.disabled){enabled.push(b);b.addEventListener('click',()=>d.choose(value));}grid.append(b);}
    d.popup.append(grid);const b=enabled.find(x=>x.dataset.date===active)||enabled[0];if(b){b.tabIndex=0;if(focus)b.focus();}d.position();
  }
  function openDate(){if(d.popup.matches(':popover-open')){d.popup.hidePopover();return}limits();active=date.value>=date.min&&date.value<=date.max?date.value:date.min;display=month(parse(active));drawDate();d.popup.showPopover();drawDate(true)}
  d.button.addEventListener('click',openDate);date.addEventListener('click',e=>{e.preventDefault();if(!d.popup.matches(':popover-open'))openDate()});
  d.popup.addEventListener('keydown',e=>{let b=e.target.closest('[data-date]');const moves={ArrowLeft:ar?1:-1,ArrowRight:ar?-1:1,ArrowUp:-7,ArrowDown:7};if(!b||!(e.key in moves))return;e.preventDefault();const day=shift(parse(b.dataset.date),moves[e.key]),value=iso(day);if(value<date.min||value>date.max)return;active=value;display=month(day);drawDate(true);});
  const tm=setup(time,'time',tr('Choose start time','اختيار وقت البدء'),clockIcon);
  const mins=v=>/^\d\d:\d\d/.test(v||'')?Number(v.slice(0,2))*60+Number(v.slice(3)):0;
  let hour=9,minute=0;
  function drawTime(){
    tm.popup.replaceChildren();const top=make('div','cm-time-picker-head'),value=make('strong','cm-time-value',fmt(hour)+':'+fmt(minute));value.dir='ltr';top.append(make('span','',tr('Start time','وقت البدء')),value);tm.popup.append(top,make('div','cm-picker-caption',tr('Hour (24h)','الساعة (24)')));
    const grid=make('div','cm-hour-grid');grid.dir='ltr';const minimum=mins(time.min);
    for(let h=0;h<24;h++){const b=make('button','cm-time-option',fmt(h));b.type='button';b.disabled=h*60+59<minimum;b.setAttribute('aria-pressed',String(h===hour));b.addEventListener('click',()=>{hour=h;minute=Math.max(minute,minimum-hour*60,0);drawTime();tm.popup.querySelector('[aria-pressed=true]')?.focus()});grid.append(b);}
    tm.popup.append(grid,make('div','cm-picker-caption',tr('Minute (0–59)','الدقيقة (0–59)')));
    const line=make('div','cm-minute-line'),minuteField=make('input','cm-minute-field');minuteField.type='number';minuteField.min=String(Math.max(0,minimum-hour*60));minuteField.max='59';minuteField.step='1';minuteField.inputMode='numeric';minuteField.setAttribute('form','cm-picker-no-form');minuteField.value=String(minute);minuteField.setAttribute('aria-label',tr('Minute','الدقيقة'));line.append(minuteField);
    const apply=make('button','cm-time-apply',tr('Apply time','تأكيد الوقت'));apply.type='button';
    const valid=()=>minuteField.value!==''&&Number.isInteger(Number(minuteField.value))&&Number(minuteField.value)>=Number(minuteField.min)&&Number(minuteField.value)<=59;
    const update=()=>{apply.disabled=!valid();if(valid()){minute=Number(minuteField.value);value.textContent=fmt(hour)+':'+fmt(minute);}};
    minuteField.addEventListener('input',update);minuteField.addEventListener('keydown',e=>{if(e.key==='Enter'){e.preventDefault();if(valid())tm.choose(fmt(hour)+':'+fmt(Number(minuteField.value)))}});
    for(const n of [0,15,30,45]){const b=make('button','cm-time-option',':'+fmt(n));b.type='button';b.disabled=hour*60+n<minimum;b.addEventListener('click',()=>{minuteField.value=String(n);update();});line.append(b);}
    tm.popup.append(line,apply);apply.addEventListener('click',()=>{if(valid())tm.choose(fmt(hour)+':'+fmt(Number(minuteField.value)))});update();tm.position();
  }
  function openTime(){if(tm.popup.matches(':popover-open')){tm.popup.hidePopover();return}limits();const chosen=Math.max(mins(time.value),mins(time.min));hour=Math.floor(chosen/60);minute=chosen%60;drawTime();tm.popup.showPopover();drawTime();tm.popup.querySelector('[aria-pressed=true]')?.focus()}
  tm.button.addEventListener('click',openTime);time.addEventListener('click',e=>{e.preventDefault();if(!tm.popup.matches(':popover-open'))openTime()});
 }
 document.querySelectorAll('[data-cm-create]').forEach(enhance);
 const body=document.getElementById('cmDialogBody');if(body)new MutationObserver(()=>enhance(body.querySelector('[data-cm-create]'))).observe(body,{childList:true});
});


/* A direct close affordance next to the meeting return button. */
document.addEventListener('DOMContentLoaded',()=>{
 if(document.body.dataset.serverPage!=='company-meetings')return;
 const back=document.querySelector('#companyMeetingsDialog>header [data-cm-close]');if(!back||back.parentElement.classList.contains('cm-modal-nav'))return;
 const wrapper=document.createElement('div');wrapper.className='cm-modal-nav';back.before(wrapper);wrapper.append(back);
 const x=document.createElement('button');x.type='button';x.className='cm-close-x';x.textContent='×';x.setAttribute('aria-label',document.documentElement.dir==='rtl'?'إغلاق':'Close');x.addEventListener('click',()=>back.click());wrapper.append(x);
});
