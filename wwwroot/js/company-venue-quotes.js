// Event-screen labels use the site renderer without adding a global translation override.
if (window.NX?.i18n?.rtl) Object.assign(window.NX.i18n.dict, {
  "Edit request": "تعديل الطلب",
  "Edit event request": "تعديل طلب الفعالية",
  "Save changes": "حفظ التعديلات",
  "Back to request": "الرجوع إلى الطلب",
  "Update the same request before it receives its first offer.": "عدّل نفس الطلب قبل وصول أول عرض.",
  "Event request updated. The same request is still open for workspace offers.": "تم تحديث طلب الفعالية. نفس الطلب لسه مفتوح لعروض المساحات.",
  "The event brief changed. Review the latest details before editing again.": "تغيّرت تفاصيل الفعالية. راجع آخر نسخة قبل محاولة التعديل من جديد.",
  "This request has already received an offer. To protect quoted prices, it cannot be edited, even if the offer expires.": "وصل عرض لهذا الطلب. حفاظًا على السعر المقدّم، ما بقدر يتعدّل الطلب حتى لو انتهت صلاحية العرض.",
  "This request is booked. Manage the reservations from the event bookings.": "تم حجز هذا الطلب. بتقدر تدير الحجوزات من حجوزات الفعالية.",
  "This request was withdrawn and cannot be edited.": "تم سحب هذا الطلب، وما بقدر يتعدّل.",
  "Past requests cannot be edited.": "ما بتقدر تعدّل الطلبات السابقة.",
  "The company updated this event brief. Open the request again, if it still matches a workspace you own.": "الشركة حدّثت تفاصيل الفعالية. افتح الطلب من جديد إذا لسه بناسب مساحتك.",
  "Withdraw request": "سحب الطلب",
  "Confirm withdrawal": "تأكيد السحب",
  "I want to withdraw this request.": "بدي أسحب هذا الطلب.",
  "Withdrawn": "تم السحب"
});



document.addEventListener('DOMContentLoaded', () => {
  const content = document.getElementById('venueQuotesContent');
  const role = document.body.dataset.portal;
  const page = document.body.dataset.page;
  const target = window.NX?.Portal?.init({role,page,title:role === 'owner'?'Event requests':'Events'});
  if (content && target) { target.replaceChildren(...content.childNodes); content.remove(); }
  for (const toggle of document.querySelectorAll('[data-vq-same-hours]')) {
    const form = toggle.form;
    const startDate = form.elements.VisitDate, endDate = form.elements.EndDate;
    const updateHours = () => {
      for(const section of form.querySelectorAll('[data-vq-time-field]'))section.hidden=!toggle.checked;
      for (const field of form.querySelectorAll('[data-vq-time]')) {
        field.disabled = !toggle.checked; field.required = toggle.checked;
      }
    };
    const initialMin = endDate.min;
    const updateDates = () => {
      if (!startDate.value) { endDate.min=initialMin;endDate.removeAttribute("max");return; }
      endDate.min = startDate.value;
      const limit = new Date(startDate.value + 'T00:00:00Z');
      limit.setUTCDate(limit.getUTCDate() + 6);
      endDate.max = limit.toISOString().slice(0,10);
    };
    toggle.addEventListener('change',updateHours);
    startDate.addEventListener('change',updateDates);
    updateHours();updateDates();
  }
  for (const form of document.querySelectorAll('[data-vq-offer]')) {
    const update = () => {
      const base = Number(form.elements.BasePrice.value);
      const needed = Number(form.dataset.needed || 0);
      const rooms = [...form.querySelectorAll('[data-room-capacity]:checked')];
      const seats = rooms.reduce((sum,item) => sum + Number(item.dataset.roomCapacity),0);
      const status=form.querySelector('[data-vq-capacity]');
      const send=form.querySelector('[data-vq-send]');
      if (status) { status.textContent = seats + ' of ' + needed + ' seats selected'; status.classList.toggle('is-enough',seats >= needed && needed > 0); }
      if (send) send.disabled = seats < needed || rooms.length > 20 || base <= 0;
      const extra = [...form.querySelectorAll('[data-addon]:checked')].reduce((sum, item) => sum + Math.round(Number(item.dataset.addon) * 100), 0);
      const cents = Math.round(base * 100) + extra;
      const fee = Math.round(cents * Number(form.dataset.fee) / 100 + Number.EPSILON);
      form.querySelector('[data-vq-total]').textContent = base > 0 ? ((cents + fee) * Number(form.dataset.days || 1) / 100).toFixed(2) + ' JOD' : '—';
    };
    form.addEventListener('input', update); form.addEventListener('change', update); update();
  }
});

/* NEXUS event calendar: enhanced native date input, with dynamic event limits. */
document.addEventListener('DOMContentLoaded', () => {
  if (!HTMLElement.prototype.showPopover) return;
  const form = document.querySelector('#venue-event-editor .vq-form');
  if (!form) return;
  const ar = document.documentElement.lang === 'ar' || document.documentElement.dir === 'rtl';
  const locale = ar ? 'ar-JO-u-nu-latn' : 'en-GB';
  const tr = (en, arabic) => ar ? arabic : en;
  const parts = Object.fromEntries(new Intl.DateTimeFormat('en-CA', {
    timeZone:'Asia/Amman',year:'numeric',month:'2-digit',day:'2-digit'
  }).formatToParts(new Date()).filter(p=>p.type!=='literal').map(p=>[p.type,p.value]));
  const today = parts.year+'-'+parts.month+'-'+parts.day;
  const parse = v => new Date(v+'T12:00:00Z');
  const iso = d => d.toISOString().slice(0,10);
  const shift = (d,n)=>new Date(Date.UTC(d.getUTCFullYear(),d.getUTCMonth(),d.getUTCDate()+n,12));
  const month = (d,n=0)=>new Date(Date.UTC(d.getUTCFullYear(),d.getUTCMonth()+n,1,12));
  const monthFormat = new Intl.DateTimeFormat(locale,{month:'long',year:'numeric',timeZone:'UTC'});
  const weekdayFormat = new Intl.DateTimeFormat(locale,{weekday:'short',timeZone:'UTC'});
  const fullFormat = new Intl.DateTimeFormat(locale,{dateStyle:'full',timeZone:'UTC'});
  const make=(tag,cls,txt)=>{const el=document.createElement(tag);el.className=cls;if(txt)el.textContent=txt;return el;};
  for (const name of ['VisitDate','EndDate']) {
    const input=form.elements[name], label=input?.closest('label');
    if (!label) continue;
    const optional=name==='EndDate';
    const id='vqDate'+name, field=make('div','vq-date-field'), wrap=make('div','vq-date-wrap');
    const trigger=make('button','vq-cal-trigger'), menu=make('div','vq-cal-menu');
    input.id=id; label.htmlFor=id; label.before(field); field.append(label,wrap); wrap.append(input,trigger,menu); if(ar){const text=[...label.childNodes].find(n=>n.nodeType===Node.TEXT_NODE&&n.textContent.trim());if(text)text.textContent=optional?"تاريخ الانتهاء ":"تاريخ البدء ";}
    trigger.type='button';
    const caption=optional?tr('Choose end date','اختيار تاريخ الانتهاء'):tr('Choose start date','اختيار تاريخ البدء');
    trigger.setAttribute('aria-label',caption); trigger.setAttribute('aria-haspopup','dialog');
    trigger.setAttribute('aria-expanded','false'); trigger.setAttribute('aria-controls',id+'Menu');
    trigger.innerHTML='<svg viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="3.5" y="5.5" width="17" height="15" rx="3"/><path d="M7.5 3.5v4M16.5 3.5v4M3.5 10h17M8 14h2m4 0h2m-8 3h2"/></svg>';
    menu.id=id+'Menu';menu.setAttribute('popover','auto');menu.setAttribute('role','dialog');
    menu.setAttribute('aria-label',caption);menu.setAttribute('data-no-i18n','');
    let current=month(parse(today)), active=today;
    const min=()=>input.min||today, max=()=>input.max||'9999-12-31';
    const permitted=v=>v>=min()&&v<=max();
    const clamp=v=>v<min()?min():v>max()?max():v;

    function position() {
      if(!menu.matches(':popover-open'))return;
      const r=wrap.getBoundingClientRect(),w=Math.min(326,window.innerWidth-20);
      menu.style.width=w+'px';
      const h=menu.offsetHeight;
      menu.style.left=Math.max(10,Math.min(window.innerWidth-w-10,ar?r.right-w:r.left))+'px';
      menu.style.top=Math.max(10,Math.min(window.innerHeight-h-10,r.bottom+h+8<=window.innerHeight?r.bottom+6:r.top-h-6))+'px';
    }
    function choose(v) {
      input.value=v;input.dispatchEvent(new Event('input',{bubbles:true}));
      input.dispatchEvent(new Event('change',{bubbles:true}));
      menu.hidePopover(); trigger.focus();
    }
    function render(focus=false) {
      menu.replaceChildren();
      const head=make('div','vq-cal-head'),prev=make('button','vq-cal-nav',ar?'›':'‹'),
        next=make('button','vq-cal-nav',ar?'‹':'›'),heading=make('strong','vq-cal-month',monthFormat.format(current));
      for(const [b,title,delta] of [[prev,tr('Previous month','الشهر السابق'),-1],[next,tr('Next month','الشهر التالي'),1]]) {
        b.type='button';b.setAttribute('aria-label',title);b.dataset.nav=String(delta);
        const dest=month(current,delta),last=shift(month(dest,1),-1);
        b.disabled=iso(last)<min()||iso(dest)>max();
        b.addEventListener('click',()=>{current=dest;active=clamp(iso(dest));render();const nav=menu.querySelector('[data-nav="'+delta+'"]');if(nav&&!nav.disabled)nav.focus();else menu.querySelector('[data-day][tabindex="0"]')?.focus();});
      }
      head.append(prev,heading,next);menu.append(head);
      const grid=make('div','vq-cal-grid'),start=ar?6:0;
      for(let i=0;i<7;i++) grid.append(make('span','vq-cal-weekday',weekdayFormat.format(new Date(Date.UTC(2024,0,7+(start+i)%7,12)))));
      const offset=(current.getUTCDay()-start+7)%7, count=shift(month(current,1),-1).getUTCDate();
      const cells=Math.ceil((offset+count)/7)*7, enabled=[];
      for(let i=0;i<cells;i++) {
        const d=shift(current,i-offset),v=iso(d),inMonth=d.getUTCMonth()===current.getUTCMonth();
        const b=make('button','vq-cal-day',String(d.getUTCDate()));
        b.type='button';b.dataset.day=v;b.disabled=!inMonth||!permitted(v);b.tabIndex=-1;
        b.setAttribute('aria-label',fullFormat.format(d));b.setAttribute('aria-pressed',String(v===input.value));
        if(v===today)b.dataset.today='true'; if(!inMonth)b.dataset.other='true';
        if(!b.disabled){enabled.push(b);b.addEventListener('click',()=>choose(v));}grid.append(b);
      }
      menu.append(grid);
      if(optional) {
        const footer=make('div','vq-cal-footer'),clear=make('button','vq-cal-clear',tr('Clear end date','مسح تاريخ الانتهاء'));
        clear.type='button';clear.disabled=!input.value;clear.addEventListener('click',()=>choose(''));footer.append(clear);menu.append(footer);
      }
      const selected=enabled.find(b=>b.dataset.day===active)||enabled.find(b=>b.dataset.day===input.value)||enabled[0];
      if(selected){selected.tabIndex=0;if(focus)selected.focus();}
      position();
    }
    function open() {
      if(menu.matches(':popover-open')){menu.hidePopover();return;}
      active=clamp(input.value||min());current=month(parse(active));
      render();menu.showPopover();render(true);
    }
    trigger.addEventListener('click',open);
    input.addEventListener('click',e=>{e.preventDefault();if(!menu.matches(':popover-open'))open();});
    input.addEventListener('keydown',e=>{if(e.altKey&&e.key==='ArrowDown'){e.preventDefault();open();}});
    menu.addEventListener('toggle',()=>trigger.setAttribute('aria-expanded',String(menu.matches(':popover-open'))));
    menu.addEventListener('keydown',e=>{
      if(e.key==='Escape'){e.preventDefault();menu.hidePopover();trigger.focus();return;}
      const b=e.target.closest('[data-day]'), moves={ArrowLeft:ar?1:-1,ArrowRight:ar?-1:1,ArrowUp:-7,ArrowDown:7};
      if(!b||!(e.key in moves))return;e.preventDefault();
      const d=shift(parse(b.dataset.day),moves[e.key]),v=iso(d);if(!permitted(v))return;
      current=month(d);active=v;render(true);
    });
    window.addEventListener('resize',position);
    document.addEventListener('scroll',position,{capture:true,passive:true});
  }
});

/* Branded time chooser: 24-hour display and the existing 30-minute booking intervals. */
document.addEventListener('DOMContentLoaded', () => {
  if (!HTMLElement.prototype.showPopover) return;
  const form=document.querySelector('#venue-event-editor .vq-form');
  const toggle=form?.querySelector('[data-vq-same-hours]');
  if(!toggle)return;
  const ar=document.documentElement.lang==='ar'||document.documentElement.dir==='rtl';
  const tr=(en,arabic)=>ar?arabic:en;
  const start=form.elements.Starts,end=form.elements.Ends;
  const toMinutes=v=>v&&/^\d\d:\d\d$/.test(v)?Number(v.slice(0,2))*60+Number(v.slice(3)):null;
  const fmt=n=>String(n).padStart(2,'0');
  const make=(tag,cls,txt)=>{const e=document.createElement(tag);e.className=cls;if(txt)e.textContent=txt;return e};
  function validateRange(){
    const a=toMinutes(start.value),b=toMinutes(end.value);
    end.setCustomValidity(toggle.checked&&a!==null&&b!==null&&b<=a?tr('End time must be after start time.','يجب أن يكون وقت الانتهاء بعد وقت البدء.'): '');
  }
  start.addEventListener('change',validateRange);end.addEventListener('change',validateRange);
  toggle.addEventListener('change',validateRange);
  for(const [input,isEnd] of [[start,false],[end,true]]){
    const label=input.closest('label'), id='vqTime'+input.name;
    const field=make('div','vq-date-field vq-time-field'),wrap=make('div','vq-date-wrap vq-time-wrap');
    const trigger=make('button','vq-cal-trigger vq-time-trigger'),menu=make('div','vq-cal-menu vq-time-menu');
    field.setAttribute('data-vq-time-field','');field.hidden=label.hidden;
    label.removeAttribute('data-vq-time-field');label.hidden=false;input.id=id;label.htmlFor=id;
    label.before(field);field.append(label,wrap);wrap.append(input,trigger,menu);
    if(ar){const txt=[...label.childNodes].find(n=>n.nodeType===Node.TEXT_NODE&&n.textContent.trim());if(txt)txt.textContent=isEnd?'وقت الانتهاء':'وقت البدء';}
    trigger.type='button';trigger.disabled=!toggle.checked;
    const title=isEnd?tr('End time','وقت الانتهاء'):tr('Start time','وقت البدء');
    trigger.setAttribute('aria-label',title);trigger.setAttribute('aria-haspopup','dialog');
    trigger.setAttribute('aria-expanded','false');trigger.setAttribute('aria-controls',id+'Menu');
    trigger.innerHTML='<svg viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="12" cy="12" r="8.5"/><path d="M12 7v5l3 2"/></svg>';
    menu.id=id+'Menu';menu.setAttribute('popover','auto');menu.setAttribute('role','dialog');
    menu.setAttribute('aria-label',title);menu.setAttribute('data-no-i18n','');
    let h=9,m=0;
    const minimum=()=>isEnd&&toMinutes(start.value)!==null?toMinutes(start.value)+30:0;
    const maximum=()=>isEnd?1410:1380;
    const allowed=(hour,minute)=>hour*60+minute>=minimum()&&hour*60+minute<=maximum();
    function position(){
      if(!menu.matches(':popover-open'))return;
      const r=wrap.getBoundingClientRect(),w=Math.min(326,innerWidth-20);
      menu.style.width=w+'px';const height=menu.offsetHeight;
      menu.style.left=Math.max(10,Math.min(innerWidth-w-10,ar?r.right-w:r.left))+'px';
      menu.style.top=Math.max(10,Math.min(innerHeight-height-10,r.bottom+height+8<=innerHeight?r.bottom+6:r.top-height-6))+'px';
    }
    function render(focus){
      menu.replaceChildren();
      const heading=make('div','vq-time-head'),headingText=make('strong','vq-time-title',title),
      value=make('span','vq-time-value',fmt(h)+':'+fmt(m));value.dir='ltr';heading.append(headingText,value);menu.append(heading);
      const caption=make('div','vq-time-caption',tr('Hour','الساعة'));menu.append(caption);
      const hours=make('div','vq-time-grid');hours.dir='ltr';hours.setAttribute('role','group');hours.setAttribute('aria-label',tr('Hour','الساعة'));
      for(let hour=0;hour<24;hour++){
        const b=make('button','vq-time-option',fmt(hour));b.type='button';b.dataset.hour=String(hour);b.disabled=![0,30].some(minute=>allowed(hour,minute));
        b.setAttribute('aria-pressed',String(hour===h));b.addEventListener('click',()=>{h=hour;if(!allowed(h,m))m=[0,30].find(minute=>allowed(h,minute))??0;render('[data-hour="'+h+'"]');});hours.append(b);
      }
      menu.append(hours,make('div','vq-time-caption',tr('Minutes','الدقائق')));
      const minutes=make('div','vq-time-minutes');minutes.dir='ltr';minutes.setAttribute('role','group');minutes.setAttribute('aria-label',tr('Minutes','الدقائق'));
      for(const minute of [0,30]){const b=make('button','vq-time-option',':'+fmt(minute));b.type='button';b.dataset.minute=String(minute);b.disabled=!allowed(h,minute);b.setAttribute('aria-pressed',String(minute===m));b.addEventListener('click',()=>{m=minute;render('[data-minute="'+m+'"]');});minutes.append(b);}
      menu.append(minutes);
      const footer=make('div','vq-time-footer'),note=make('small','vq-time-note',tr('Amman time · 24h','توقيت عمّان · 24 ساعة')),apply=make('button','vq-time-apply',tr('Apply time','تأكيد الوقت'));
      apply.type='button';apply.disabled=!allowed(h,m);apply.addEventListener('click',()=>{input.value=fmt(h)+':'+fmt(m);input.dispatchEvent(new Event('input',{bubbles:true}));input.dispatchEvent(new Event('change',{bubbles:true}));menu.hidePopover();trigger.focus();});footer.append(note,apply);menu.append(footer);position();
      if(focus)menu.querySelector(focus)?.focus();
    }
    function open(){
      if(input.disabled)return;
      if(menu.matches(':popover-open')){menu.hidePopover();return;}
      let selected=toMinutes(input.value);
      if(selected===null)selected=isEnd?Math.max(600,minimum()):540;
      selected=Math.max(minimum(),Math.min(maximum(),Math.floor(selected/30)*30));
      h=Math.floor(selected/60);m=selected%60;
      render();menu.showPopover();render('[data-hour="'+h+'"]');
    }
    trigger.addEventListener('click',open);
    input.addEventListener('click',e=>{e.preventDefault();if(!menu.matches(':popover-open'))open()});
    input.addEventListener('keydown',e=>{if(e.altKey&&e.key==='ArrowDown'){e.preventDefault();open()}});
    menu.addEventListener('toggle',()=>trigger.setAttribute('aria-expanded',String(menu.matches(':popover-open'))));
    menu.addEventListener('keydown',e=>{if(e.key==='Escape'){e.preventDefault();menu.hidePopover();trigger.focus()}});
    toggle.addEventListener('change',()=>{trigger.disabled=!toggle.checked;if(!toggle.checked&&menu.matches(':popover-open'))menu.hidePopover()});
    window.addEventListener('resize',position);document.addEventListener('scroll',position,{capture:true,passive:true});
  }
  validateRange();
});

/* Owner event workspace choices. The server still checks each selected workspace's availability. */
document.addEventListener('DOMContentLoaded',()=>{
 const page=document.querySelector('body[data-server-page="owner-venue-quotes"] .vq-owner');
 if(!page)return;
 const action=page.querySelector('.vq-owner-action'),form=action?.querySelector('form.vq-choose'),select=form?.querySelector('select[name="spaceId"]');
 const t=x=>window.NX?.i18n?.t(x)||x;
 if(!form||!select){
   const current=action?.querySelector('.vq-owner-space');
   if(current){current.classList.add('vq-selected-workspace');const heading=current.querySelector('h2');if(heading){const mark=document.createElement('span');mark.className='vq-workspace-icon';mark.innerHTML=window.NX.ic('building');heading.prepend(mark);}}
   return;
 }
 const items=[...select.options].filter(o=>o.value&&!o.disabled);if(!items.length)return;
 const grid=document.createElement('div');grid.className='vq-workspace-options';grid.setAttribute('role','group');grid.setAttribute('aria-label',t('Choose your workspace'));
 const heading=action.querySelector('.vq-section-head');if(heading){heading.querySelector('.vq-kicker')?.remove();const help=heading.querySelector('p');if(help)help.textContent=t('Select a workspace to check availability.');}
 const selected=document.createElement('input');selected.type='hidden';selected.name='spaceId';selected.value=select.value;const submit=form.querySelector('button[type="submit"]');
 const chosen=()=>{for(const button of grid.querySelectorAll('button'))button.setAttribute('aria-pressed',String(button.dataset.spaceId===selected.value));if(submit)submit.disabled=!selected.value;};
 for(const option of items){const button=document.createElement('button');button.type='button';button.className='vq-workspace-choice';button.dataset.spaceId=option.value;const icon=document.createElement('span');icon.className='vq-workspace-icon';icon.innerHTML=window.NX.ic('building');const copy=document.createElement('span');copy.className='vq-workspace-copy';const name=document.createElement('strong');name.textContent=option.textContent;name.dir='auto';copy.append(name);const check=document.createElement('span');check.className='vq-workspace-indicator';check.setAttribute('aria-hidden','true');button.append(icon,copy,check);button.addEventListener('click',()=>{selected.value=option.value;chosen();});grid.append(button);}
 const label=select.closest('label');if(label){label.before(grid,selected);label.remove();}else{select.before(grid,selected);select.remove();}
 form.classList.add('vq-choose-cards');chosen();form.addEventListener('submit',e=>{if(!selected.value){e.preventDefault();grid.querySelector('button')?.focus();}});
});
/* Visual hierarchy for request facts; original labels remain available to assistive technology. */
document.addEventListener('DOMContentLoaded',()=>{
 const facts=document.querySelectorAll('body[data-server-page="owner-venue-quotes"] .vq-owner-facts dt');
 const paths=['<rect x="3" y="5" width="18" height="16" rx="2"/><path d="M16 3v4M8 3v4M3 10h18"/>','<circle cx="12" cy="12" r="9"/><path d="M12 7v5l3 2"/>','<circle cx="9" cy="8" r="3"/><path d="M3 19v-2a6 6 0 0 1 12 0v2M16 5a3 3 0 0 1 0 6m2 3a5 5 0 0 1 3 5"/>','<path d="M20 10c0 5-8 11-8 11S4 15 4 10a8 8 0 1 1 16 0Z"/><circle cx="12" cy="10" r="2.5"/>'];
 facts.forEach((dt,i)=>{if(!paths[i])return;const icon=document.createElement('span');icon.className='vq-owner-fact-icon';icon.setAttribute('aria-hidden','true');icon.innerHTML='<svg width="15" height="15" viewBox="0 0 24 24" stroke="currentColor" stroke-width="1.65" fill="none" stroke-linecap="round" stroke-linejoin="round">'+paths[i]+'</svg>';dt.prepend(icon);});
});
/* Company: expose acceptance directly; retain original protected form in a confirmation dialog. */
document.addEventListener('DOMContentLoaded',()=>{
 if(!HTMLDialogElement.prototype.showModal)return;
 const t=x=>window.NX?.i18n?.t(x)||x;
 for(const details of document.querySelectorAll('body[data-server-page="company-venue-quotes"] .vq-offer .vq-confirm')){
  const form=details.querySelector('form[method="post"]'),card=details.closest('.vq-offer');
  if(!form?.querySelector('input[name="offerId"]')||!form.querySelector('input[name="requestId"]'))continue;
  const submit=form.querySelector('button[type="submit"]'),description=details.querySelector('p');
  if(!submit||!description)continue;
  const button=document.createElement('button');button.type='button';button.className='btn btn-primary vq-offer-accept';
  button.textContent=t('Accept offer');button.setAttribute('aria-haspopup','dialog');
  const dialog=document.createElement('dialog');dialog.className='vq-accept-dialog';dialog.setAttribute('aria-label',t('Confirm offer'));
  const icon=document.createElement('span');icon.className='vq-accept-icon';icon.setAttribute('aria-hidden','true');icon.innerHTML='<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="m5 12 4 4L19 6"/></svg>';
  const heading=document.createElement('h2');heading.textContent=t('Confirm offer');
  const space=document.createElement('p');space.className='vq-accept-space';space.textContent=card.querySelector('h3')?.textContent.trim()||'';
  const total=document.createElement('strong');total.className='vq-accept-total';total.textContent=card.querySelector('.vq-total')?.textContent.trim()||'';
  const cancel=document.createElement('button');cancel.type='button';cancel.className='btn btn-secondary vq-accept-cancel';cancel.textContent=t('Cancel');
  submit.textContent=t('Accept offer');form.classList.add('vq-accept-actions');form.append(cancel);
  dialog.append(icon,heading,space,total,description,form);details.after(button);details.hidden=true;document.body.append(dialog);
  button.addEventListener('click',()=>dialog.showModal());cancel.addEventListener('click',()=>dialog.close());
  dialog.addEventListener('close',()=>button.focus());
 }
});