(() => {
 const $=s=>document.querySelector(s);
 document.addEventListener('DOMContentLoaded',()=>{
  const form=$('#promotionForm'),type=$('#npDiscountType'),value=$('#npDiscountValue');
  if(form&&type&&value){
    function preview(){const fixed=type.value==='fixed',cap=$('#npCap');cap.hidden=fixed;value.max=fixed?'999999.99':'80';$('#npPreviewAmount').textContent=(Number(value.value)||0)+(fixed?' JOD':'%');$('#npPreviewTitle').textContent=form.querySelector('[name="Form.Title"]').value||'Your offer'}
    form.addEventListener('input',preview);form.addEventListener('change',preview);preview();
  }
  $('#npFilter')?.addEventListener('change',e=>{let count=0;document.querySelectorAll('.np-card').forEach(card=>{card.hidden=e.target.value!=='all'&&card.dataset.kind!=='any'&&card.dataset.kind!==e.target.value;if(!card.hidden)count++});$('#npNoMatches').hidden=count>0;});
  document.querySelectorAll('.np-copy').forEach(button=>button.addEventListener('click',async()=>{try{await navigator.clipboard.writeText(button.dataset.copy);button.textContent='Copied';setTimeout(()=>button.textContent='Copy',1500)}catch{const code=button.previousElementSibling;const range=document.createRange();range.selectNodeContents(code);const sel=getSelection();sel.removeAllRanges();sel.addRange(range);}}));
 });
})();
/* Company: three direct service filters with real result counts. */
document.addEventListener('DOMContentLoaded',()=>{
  if(!['company-promotions','user-promotions'].includes(document.body.dataset.serverPage))return;
  const select=document.getElementById('npFilter'),label=select?.closest('label'),grid=document.getElementById('npGrid');
  if(!label||!grid)return;
  const cards=[...grid.querySelectorAll('.np-card')];
  if(document.documentElement.lang==='ar'||document.documentElement.dir==='rtl'){const terms={'Expires':'ينتهي في','Minimum spend':'الحد الأدنى للشراء','Maximum discount':'الخصم الأقصى','Completed reservations required':'الحجوزات المكتملة المطلوبة','off':'خصم'};for(const el of grid.querySelectorAll('.np-facts>span>span,.np-ticket>div>span')){const key=el.textContent.trim();if(terms[key]){el.textContent=terms[key];el.setAttribute('data-no-i18n','');}}}
  const ar=document.documentElement.lang==='ar'||document.documentElement.dir==='rtl';
  const names={all:ar?'كل الخدمات':'All services',space:ar?'المساحات':'Workspaces',consultation:ar?'جلسات الخبراء':'Expert sessions'};
  const group=document.createElement('div');group.className='np-company-filter';group.setAttribute('role','group');group.setAttribute('aria-label',ar?'تصفية حسب الخدمة':'Filter by service');
  const buttons=[];
  for(const option of select.options){
    const value=option.value,button=document.createElement('button'),count=document.createElement('span'),txt=document.createElement('span');
    button.type='button';button.className='np-filter-chip';button.dataset.filter=value;
    txt.textContent=names[value]||option.textContent;count.className='np-chip-count';count.setAttribute('data-no-i18n','');
    count.textContent=String(cards.filter(c=>value==='all'||c.dataset.kind==='any'||c.dataset.kind===value).length);
    button.append(txt,count);button.setAttribute('aria-pressed',String(value===select.value));
    button.addEventListener('click',()=>{select.value=value;select.dispatchEvent(new Event('change',{bubbles:true}));});
    group.append(button);buttons.push(button);
  }
  select.addEventListener('change',()=>{for(const b of buttons)b.setAttribute('aria-pressed',String(b.dataset.filter===select.value));});
  label.before(group);label.hidden=true;
  grid.setAttribute('aria-live','polite');
});

document.addEventListener('DOMContentLoaded',()=>{
 if(document.body.dataset.serverPage!=='company-promotions')return;
 for(const anchor of document.querySelectorAll('.np-card[data-kind="consultation"] .np-primary')){
   const from=new URL(anchor.href);if(from.origin!==location.origin||from.pathname!=='/Companies/Experts/Expert')continue;
   const id=from.searchParams.get('id');if(!/^\d+$/.test(id||''))continue;const dest=new URL('/Home/Experts',location.origin);dest.searchParams.set('expert',id);if(from.searchParams.get('offer'))dest.searchParams.set('offer',from.searchParams.get('offer'));anchor.href=dest.href;
 }
});

/* Existing offers are the management priority; keep invalid/new forms first. */
document.addEventListener('DOMContentLoaded',()=>{
 const root=document.querySelector('.nx-promotion:has(.np-stats)'),form=root?.querySelector('#createPromotion'),list=root?.querySelector('#npGrid')?.closest('section');
 if(!root||!form||!list||!list.querySelector('.np-card')||root.querySelector('.np-error,.np-validation.validation-summary-errors')||location.hash==='#createPromotion')return;
 root.insertBefore(list,form);
});

/* Group the existing MVC controls without changing their names or validation. */
document.addEventListener('DOMContentLoaded',()=>{
 const form=document.getElementById('promotionForm'),fields=form?.querySelector('.np-fields');
 if(!form||!fields)return;
 const ar=document.documentElement.lang==='ar',tr=(en,a)=>ar?a:en;
 const group=(title,keys)=>{
  const section=document.createElement('section'),heading=document.createElement('h3'),grid=document.createElement('div');
  section.className='np-form-group';heading.textContent=title;grid.className='np-group-fields';
  section.append(heading,grid);
  for(const name of keys){const input=form.elements.namedItem('Form.'+name),label=input?.closest('label');if(label)grid.append(label);}
  fields.append(section);
 };
 group(tr('Offer details','\u062a\u0641\u0627\u0635\u064a\u0644 \u0627\u0644\u0639\u0631\u0636'),['SpaceId','Title','Code','Description']);
 group(tr('Discount & eligibility','\u0627\u0644\u062e\u0635\u0645 \u0648\u0627\u0644\u0623\u0647\u0644\u064a\u0629'),['RecipientRole','DiscountType','DiscountValue','MinSpend','MaxDiscount']);
 group(tr('Validity & usage','\u0627\u0644\u0635\u0644\u0627\u062d\u064a\u0629 \u0648\u0627\u0644\u0627\u0633\u062a\u062e\u062f\u0627\u0645'),['ExpiresAt','PerUserLimit','TotalLimit']);
 for(const select of form.querySelectorAll('select')){if(['owner-promotions','expert-promotions'].includes(document.body.dataset.serverPage)&&select.id==='npDiscountType')continue;select.dataset.nxSelect='';const label=select.closest('label')?.querySelector(':scope>span');if(label)select.setAttribute('aria-label',label.textContent.trim());}
 const date=form.querySelector('#Form_ExpiresAt');
 if(date){
  date.dataset.nxOfferDate='';
  const parts=new Intl.DateTimeFormat('en-CA',{timeZone:'Asia/Amman',year:'numeric',month:'2-digit',day:'2-digit'}).formatToParts(new Date());
  const unit=key=>Number(parts.find(p=>p.type===key)?.value),y=unit('year'),m=unit('month'),d=unit('day');
  const iso=(y,m,d)=>y+'-'+String(m).padStart(2,'0')+'-'+String(d).padStart(2,'0');
  if(y&&m&&d){date.min=iso(y,m,d);date.max=iso(y+1,m,Math.min(d,new Date(y+1,m,0).getDate()));}
 }
 document.body.dataset.themedControls='';
 const link=document.createElement('link');link.rel='stylesheet';link.href=window.NX?.versionedAsset?.('/shared/components/form-controls.css')||'/shared/components/form-controls.css';document.head.append(link);
 if(window.NX?.FormControls){window.NX.FormControls.enhance(form);}
 else{const script=document.createElement('script');script.src=window.NX?.versionedAsset?.('/js/workspace-controls.js')||'/js/workspace-controls.js';document.head.append(script);}
});
/* Provider offer management: a distinct discount, facts and action on each record. */
document.addEventListener('DOMContentLoaded',()=>queueMicrotask(()=>{
 if(!['owner-promotions','expert-promotions'].includes(document.body.dataset.serverPage))return;
 const root=document.querySelector('.nx-promotion'),grid=root?.querySelector('#npGrid');if(!grid)return;
 const NX=window.NX,t=s=>NX?.i18n?.t(s)||s,make=(tag,cls)=>{const e=document.createElement(tag);e.className=cls;return e};
 const cards=[...grid.querySelectorAll('.np-card')];
 for(const card of cards){
  const body=card.querySelector('.np-card-body'),facts=body?.querySelector('.np-facts'),code=body?.querySelector('.np-code'),form=body?.querySelector('form');if(!body||!facts||!code)continue;
  const identity=make('div','np-owner-identity');for(const node of [...body.children]){if(node===facts||node===code||node===form)continue;identity.append(node);}
  const actions=make('div','np-owner-actions');actions.append(code);if(form){const btn=form.querySelector('button');if(btn){const symbol=btn.textContent.includes('Resume')?'play':'pause';btn.insertAdjacentHTML('afterbegin',NX?.ic(symbol)||'');}actions.append(form)}
  body.replaceChildren(identity,facts,actions);
 }
 const section=grid.closest('section'),head=section?.querySelector('.np-section-head');if(cards.length>1&&head){
  const search=make('label','np-owner-search'),input=make('input','');input.type='search';input.placeholder=t('Search offers');input.setAttribute('aria-label',t('Search offers'));search.innerHTML=NX?.ic('search')||'';search.append(input);head.append(search);
  const none=root.querySelector('#npNoMatches');if(none)none.textContent=t('No matching offers');
  input.addEventListener('input',()=>{const v=input.value.trim().toLocaleLowerCase();let n=0;for(const card of cards){card.hidden=!!v&&!card.textContent.toLocaleLowerCase().includes(v);if(!card.hidden)n++;}if(none)none.hidden=n>0;window.NXRecordPaging?.scan();});
 }
 const create=root.querySelector('#createPromotion'),trigger=root.querySelector('.np-hero a[href="#createPromotion"]'),form=create?.querySelector('form');
 if(create&&trigger&&form&&typeof HTMLDialogElement!=='undefined'){
  const initial=location.hash==='#createPromotion'||!!root.querySelector(document.body.dataset.serverPage==='expert-promotions'?'.np-create .np-error,.np-validation.validation-summary-errors':'.np-error,.np-validation.validation-summary-errors');
  const dialog=make('dialog','np-owner-modal');dialog.id='npCreateOfferDialog';dialog.setAttribute('aria-labelledby','npCreateOfferTitle');
  const heading=create.querySelector('.np-section-head h2');if(heading)heading.id='npCreateOfferTitle';
  const closer=make('button','np-owner-close np-secondary');closer.type='button';closer.setAttribute('aria-label',t('Close form'));closer.innerHTML=NX?.ic('close')||'×';create.querySelector('.np-section-head')?.append(closer);
  create.before(dialog);dialog.append(create);create.hidden=false;
  trigger.setAttribute('aria-haspopup','dialog');trigger.setAttribute('aria-controls',dialog.id);trigger.setAttribute('aria-expanded','false');
  const show=()=>{if(!dialog.open){dialog.showModal();trigger.setAttribute('aria-expanded','true');closer.focus({preventScroll:true});}};
  trigger.addEventListener('click',event=>{event.preventDefault();show();});
  closer.addEventListener('click',()=>dialog.close());
  dialog.addEventListener('close',()=>{trigger.setAttribute('aria-expanded','false');if(location.hash==='#createPromotion')history.replaceState(null,'',location.pathname+location.search);trigger.focus({preventScroll:true});});
  if(initial)show();
 }
}));

/* Direct discount selection and reliable numeric input, including Arabic keyboards. */
document.addEventListener('DOMContentLoaded',()=>queueMicrotask(()=>{
 if(!['owner-promotions','expert-promotions'].includes(document.body.dataset.serverPage))return;
 const form=document.getElementById('promotionForm'),type=document.getElementById('npDiscountType'),value=document.getElementById('npDiscountValue');if(!form||!type||!value)return;
 const ar=document.documentElement.lang==='ar',t=(en,a)=>ar?a:en;
 const group=document.createElement('div');group.className='np-discount-choices';group.setAttribute('role','group');group.setAttribute('aria-label',t('Discount type','نوع الخصم'));
 type.removeAttribute('data-nx-select');type.hidden=true;document.getElementById(type.id+'Trigger')?.remove();type.after(group);
 const buttons=[['percent',t('Percentage (%)','نسبة مئوية (%)')],['fixed',t('Fixed (JOD)','مبلغ ثابت (د.أ)')]].map(([key,text])=>{const b=document.createElement('button');b.type='button';b.textContent=text;b.dataset.kind=key;b.addEventListener('click',()=>{type.value=key;type.dispatchEvent(new Event('change',{bubbles:true}));});group.append(b);return b});
 value.type='text';value.inputMode='decimal';value.autocomplete='off';value.setAttribute('maxlength','10');
 const helper=document.createElement('small');helper.className='np-discount-help';helper.id='npDiscountHelp';value.after(helper);value.setAttribute('aria-describedby',helper.id);
 const clean=v=>v.replace(/[٠-٩۰-۹]/g,c=>String((c.charCodeAt(0)>0x6ef?c.charCodeAt(0)-0x6f0:c.charCodeAt(0)-0x660))).replace(/[٫,]/g,'.').replace(/٬/g,'');
 function valid(){const n=Number(value.value),fixed=type.value==='fixed',max=fixed?999999.99:80;const good=/^\d+(?:\.\d{1,2})?$/.test(value.value)&&n>=.01&&n<=max;
  value.setCustomValidity(!value.value?'':good?'':fixed?t('Enter a positive amount with up to two decimal places.','أدخل مبلغاً موجباً بمنزلتين عشريتين كحد أقصى.'):t('Enter a percentage from 0.01 to 80.','أدخل نسبة من 0.01 إلى 80.'));
 }
 function sync(){const fixed=type.value==='fixed';for(const b of buttons)b.setAttribute('aria-pressed',String(b.dataset.kind===type.value));value.placeholder=fixed?'e.g. 5.00':'e.g. 15';helper.textContent=fixed?t('JOD · Set minimum spend; discount cannot exceed 80% of it.','د.أ · حدد الحد الأدنى للإنفاق؛ الخصم لا يتجاوز 80% منه.'):t('Enter a percentage, up to 80%.','أدخل نسبة مئوية حتى 80%.');valid();}
 value.addEventListener('input',()=>{const pos=value.selectionStart,next=clean(value.value);if(next!==value.value){value.value=next;try{value.setSelectionRange(pos,pos)}catch{}}valid();});
 type.addEventListener('change',sync);value.addEventListener('blur',valid);form.addEventListener('submit',e=>{valid();if(!value.checkValidity()){e.preventDefault();value.reportValidity();}});sync();
}));
/* A focused, three-step creation flow, retaining the real MVC form and validation. */
document.addEventListener('DOMContentLoaded',()=>queueMicrotask(()=>{
 if(!['owner-promotions','expert-promotions'].includes(document.body.dataset.serverPage))return;
 const root=document.querySelector('.nx-promotion'),form=document.getElementById('promotionForm'),grid=root?.querySelector('#npGrid');
 if(grid){const section=grid.closest('section');section?.classList.add('np-owner-offer-list');const h=section?.querySelector('.np-section-head h2');if(h){const count=document.createElement('span');count.className='np-owner-offer-count';count.textContent=grid.querySelectorAll('.np-card').length;h.append(count);}}
 if(!form)return;
 const sections=[...form.querySelectorAll('.np-form-group')],preview=form.querySelector('.np-preview'),submit=preview?.querySelector('button[type=submit]');
 if(sections.length!==3||!preview||!submit)return;
 const NX=window.NX,ar=document.documentElement.lang==='ar',t=(en,a)=>ar?a:en;
 const make=(tag,cls,text)=>{const e=document.createElement(tag);e.className=cls;if(text)e.textContent=text;return e};
 form.classList.add('np-owner-wizard');
 const labels=[t('Offer details','تفاصيل العرض'),t('Discount','الخصم'),t('Validity & usage','الصلاحية والاستخدام')];
 const steps=make('div','np-wizard-steps');steps.setAttribute('aria-label',t('Offer creation steps','خطوات إنشاء العرض'));
 const markers=labels.map((label,i)=>{const m=make('div','np-wizard-step');m.append(make('b','',String(i+1)),make('span','',label));steps.append(m);return m});
 form.prepend(steps);
 const footer=make('div','np-wizard-footer'),back=make('button','np-secondary',t('Back','رجوع')),next=make('button','np-primary',t('Next','التالي'));back.type=next.type='button';
 const progress=make('span','np-wizard-position');progress.setAttribute('role','status');
 footer.append(back,progress,next,submit);form.append(footer);
 const desc=preview.querySelectorAll('p')[1];if(desc)desc.textContent=t('Discount comes from your earnings.','الخصم من أرباحك.');
 let step=0;
 function render(focus=false){sections.forEach((s,i)=>s.hidden=i!==step);markers.forEach((m,i)=>{m.classList.toggle('is-complete',i<step);if(i===step)m.setAttribute('aria-current','step');else m.removeAttribute('aria-current')});back.hidden=step===0;next.hidden=step===2;submit.hidden=step!==2;progress.textContent=(step+1)+' / 3';if(focus){const h=sections[step].querySelector('h3');h?.setAttribute('tabindex','-1');h?.focus({preventScroll:true});form.closest('dialog')?.scrollTo({top:0});}}
 function currentValid(){for(const el of sections[step].querySelectorAll('input,select,textarea')){if(!el.disabled&&!el.checkValidity()){el.reportValidity();return false}}return true}
 next.addEventListener('click',()=>{if(step<2&&currentValid()){step++;render(true)}});back.addEventListener('click',()=>{if(step>0){step--;render(true)}});
 form.addEventListener('invalid',e=>{const idx=sections.findIndex(s=>s.contains(e.target));if(idx>=0&&idx!==step){step=idx;render();}},true);
 form.addEventListener('keydown',e=>{if(e.key==='Enter'&&step<2&&e.target.matches('input:not([type=button])')){e.preventDefault();next.click();}});
 form.addEventListener('submit',e=>{if(step<2){e.preventDefault();next.click();}});
 const bad=form.querySelector('.field-validation-error,.input-validation-error,.settings-field-error:not(:empty)');if(bad){const i=sections.findIndex(s=>s.contains(bad));if(i>=0)step=i;}
 render();
}));
/* For new owner offers, a single percentage field keeps creation simple. */
document.addEventListener('DOMContentLoaded',()=>queueMicrotask(()=>{
 if(document.body.dataset.serverPage!=='owner-promotions')return;
 const type=document.getElementById('npDiscountType'),value=document.getElementById('npDiscountValue');if(!type||!value)return;
 const field=type.closest('label');if(field)field.hidden=true;
 // Preserve the existing server model binding, validation and legacy fixed offers.
 type.value='percent';type.dispatchEvent(new Event('change',{bubbles:true}));
 const label=value.closest('label')?.querySelector(':scope>span');if(label)label.textContent=document.documentElement.lang==='ar'?'نسبة الخصم (%)':'Discount (%)';
}));
