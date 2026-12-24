/* Progressive MVC review forms. Business records are stored in SQL. */
document.addEventListener('DOMContentLoaded',()=>{
 const NX=window.NX,t=s=>NX.i18n.t(s),content=document.getElementById('companyFeedbackContent');
 const page=NX.Portal.init({role:'company',page:'company-feedback',title:'Reviews',sub:'Share your experience with workspaces and experts after your company reservations.'});
 if(!page||!content)return;page.replaceChildren(...Array.from(content.childNodes));content.remove();
 const dialog=document.getElementById('companyFeedbackDialog'),body=document.getElementById('cfDialogBody');let busy=false,lastFocus;
 function close(){if(busy)return;dialog.close();lastFocus?.focus()}
 function highlights(root){const form=root.querySelector('[data-cf-create]');if(!form)return;const boxes=Array.from(form.querySelectorAll('input[name="Form.Tags"]')),count=boxes.filter(box=>box.checked).length;boxes.forEach(box=>box.disabled=!box.checked&&count>=3)}
 dialog.querySelector('[data-cf-close]').addEventListener('click',close);dialog.addEventListener('cancel',e=>{if(busy)e.preventDefault()});
 function render(html,target){const parsed=new DOMParser().parseFromString(html,'text/html'),form=parsed.querySelector('[data-cf-content]');if(!form)throw Error();target.replaceChildren(document.importNode(form,true));highlights(target);NX.i18n.walk?.(target)}
 page.addEventListener('click',async e=>{
  const link=e.target.closest('[data-cf-write]');if(!link||e.ctrlKey||e.metaKey||e.shiftKey||e.altKey||!dialog.showModal)return;
  e.preventDefault();if(busy)return;busy=true;lastFocus=link;body.textContent=t('Loading review form…');dialog.showModal();
  const abort=new AbortController(),timer=setTimeout(()=>abort.abort(),20000);
  try{const response=await fetch(link.href,{headers:{'X-Nexus-Partial':'company-feedback'},credentials:'same-origin',signal:abort.signal});if(response.redirected||![200,503].includes(response.status))throw Error();render(await response.text(),body)}
  catch{body.textContent=t('The review form is unavailable. Close this window and refresh your reviews.')}
  finally{clearTimeout(timer);busy=false}
 });
 dialog.addEventListener('click',e=>{if(e.target.closest('[data-cf-back]')){e.preventDefault();close()}});
 document.addEventListener('change',e=>{if(e.target.matches('input[name="Form.Tags"]'))highlights(e.target.closest('[data-cf-content]'))});
 document.addEventListener('submit',async e=>{
  const form=e.target;if(!form.matches('[data-cf-create]'))return;e.preventDefault();if(busy)return;busy=true;
  const data=new FormData(form),controls=Array.from(form.elements).map(el=>[el,el.disabled]);controls.forEach(([el])=>el.disabled=true);form.setAttribute('aria-busy','true');
  const target=form.closest('[data-cf-content]').parentElement,abort=new AbortController(),timer=setTimeout(()=>abort.abort(),30000);
  try{
   const response=await fetch(form.action,{method:'POST',body:data,headers:{'X-Nexus-Partial':'company-feedback'},credentials:'same-origin',signal:abort.signal});
   if(response.status===429||response.redirected||[400,401,403].includes(response.status)){
    const feedback=form.querySelector('[data-cf-feedback]');feedback.textContent=t(response.status===429?'Too many attempts. Wait a minute and try again.':'Your session may have expired. Refresh the page before trying again.');feedback.setAttribute('role','alert');return;
   }
   if(response.ok){const result=await response.json(),url=new URL(result.redirect,location.origin);if(url.origin!==location.origin||!/^\/Companies\/Feedback(?:\/Index)?\/?$/i.test(url.pathname))throw Error();location.assign(url.href);return}
   if([422,409,503].includes(response.status))render(await response.text(),target);else throw Error();
  }catch{const feedback=form.querySelector('[data-cf-feedback]');feedback.textContent=t('We could not confirm the result. Check your submitted reviews before trying again.');feedback.setAttribute('role','alert')}
  finally{clearTimeout(timer);busy=false;controls.forEach(([el,disabled])=>el.disabled=disabled);form.removeAttribute('aria-busy')}
 });
 highlights(page);NX.i18n.walk?.(page);window.addEventListener('pageshow',e=>{if(e.persisted)location.reload()});
});

/* Present existing eligibility and review counts; publishing rules stay on the server. */
document.addEventListener('DOMContentLoaded',()=>{
 if(document.body.dataset.serverPage!=='company-feedback')return;
 const page=document.getElementById('pg'),dialog=document.getElementById('companyFeedbackDialog'),ar=window.NX.i18n.rtl;
 const tr=(en,a)=>ar?a:en,make=(tag,value,cls)=>{const e=document.createElement(tag);if(value!=null)e.textContent=value;if(cls)e.className=cls;e.setAttribute('data-no-i18n','');return e;};
 function icon(name){const s=document.createElementNS('http://www.w3.org/2000/svg','svg'),u=document.createElementNS('http://www.w3.org/2000/svg','use');s.setAttribute('class','i');s.setAttribute('aria-hidden','true');u.setAttribute('href','#i-'+name);s.append(u);return s}
 const intro=page?.querySelector('.cf-intro'),stats=page?.querySelector('.cf-stats'),tabs=page?.querySelector('.cf-tabs'),filters=page?.querySelector('section.cb-panel:has(#cfSearch)'),scope=page?.querySelector('.cf-scope');
 if(intro&&stats&&tabs&&filters&&scope){
  const h=intro.querySelector('h2'),desc=intro.querySelector('p'),booking=intro.querySelector('a');h.textContent=tr('Your review activity','\u0646\u0634\u0627\u0637 \u0627\u0644\u062a\u0642\u064a\u064a\u0645\u0627\u062a');h.setAttribute('data-no-i18n','');desc.remove();booking.prepend(icon('calendar'));
  const cards=[...stats.querySelectorAll('article')];cards.forEach((card,i)=>{card.querySelector('.cf-stat-icon')?.replaceChildren(icon(['clock','check','star'][i]));const note=card.querySelector('div>small');if(note)note.remove();});
  const average=cards[2]?.querySelector('strong');if(average&&cards[1]?.querySelector('strong')?.textContent.trim()==='0'){average.textContent='\u2014';average.title=tr('No ratings submitted yet','\u0644\u0627 \u062a\u0648\u062c\u062f \u062a\u0642\u064a\u064a\u0645\u0627\u062a \u0628\u0639\u062f');}
  const form=filters.querySelector('form'),result=filters.querySelector('.cb-note b')?.textContent.trim()||'0',search=form.querySelector('#cfSearch'),kind=form.querySelector('#cfKind'),tab=form.querySelector('[name=tab]')?.value;
  const panel=make('section',null,'cf-control-panel'),head=make('div',null,'cf-control-head'),count=make('span',result+' '+tr('matching reservations','\u062d\u062c\u0648\u0632\u0627\u062a \u0645\u0637\u0627\u0628\u0642\u0629'),'cf-count');
  for(const a of tabs.querySelectorAll('a')){
   if(a.classList.contains('active'))a.setAttribute('aria-current','page');
   const s=a.querySelector('span');if(s){s.textContent=a.href.includes('tab=given')?tr('Submitted','\u0627\u0644\u0645\u0631\u0633\u0644\u0629'):tr('Ready to review','\u062c\u0627\u0647\u0632\u0629 \u0644\u0644\u062a\u0642\u064a\u064a\u0645');s.setAttribute('data-no-i18n','');}
  }
  if(search)search.placeholder=tr('Search workspace or expert','\u0627\u0628\u062d\u062b \u0639\u0646 \u0645\u0633\u0627\u062d\u0629 \u0623\u0648 \u062e\u0628\u064a\u0631');
  form.querySelector('button[type=submit]')?.prepend(icon('filter'));
  scope.prepend(icon('help'));
  filters.before(panel);head.append(tabs,count);panel.append(head,form,scope);filters.remove();
  const empty=page.querySelector('.cb-empty:has(.cf-empty-star)');
  if(empty){
   empty.classList.add('cf-empty-state');empty.querySelector('.cf-empty-star').replaceChildren(icon('star'));
   const title=empty.querySelector('h2'),msg=empty.querySelector('p'),clear=empty.querySelector('a'),filtered=!!search?.value.trim()||kind?.value!=='all';
   title.textContent=filtered?tr('No reviews match your filters','\u0644\u0627 \u062a\u0648\u062c\u062f \u0646\u062a\u0627\u0626\u062c \u0645\u0637\u0627\u0628\u0642\u0629'):tab==='pending'?tr('No reviews waiting for you','\u0644\u0627 \u062a\u0648\u062c\u062f \u062a\u0642\u064a\u064a\u0645\u0627\u062a \u0645\u0639\u0644\u0642\u0629'):tr('No submitted reviews yet','\u0644\u0627 \u062a\u0648\u062c\u062f \u062a\u0642\u064a\u064a\u0645\u0627\u062a \u0645\u0631\u0633\u0644\u0629');
   msg.textContent=filtered?tr('Try another search or clear the filters.','\u062c\u0631\u0651\u0628 \u0628\u062d\u062b\u064b\u0627 \u0622\u062e\u0631 \u0623\u0648 \u0623\u0632\u0644 \u0627\u0644\u0641\u0644\u0627\u062a\u0631.'):tab==='pending'?tr('Completed and paid reservations booked by you will appear here when eligible for a review.','\u062a\u0638\u0647\u0631 \u062d\u062c\u0648\u0632\u0627\u062a\u0643 \u0627\u0644\u0645\u0643\u062a\u0645\u0644\u0629 \u0648\u0627\u0644\u0645\u062f\u0641\u0648\u0639\u0629 \u0647\u0646\u0627 \u0639\u0646\u062f \u0623\u0647\u0644\u064a\u062a\u0647\u0627 \u0644\u0644\u062a\u0642\u064a\u064a\u0645.'):tr('Reviews you submit for company reservations will appear here.','\u062a\u0638\u0647\u0631 \u062a\u0642\u064a\u064a\u0645\u0627\u062a\u0643 \u0639\u0646 \u062d\u062c\u0648\u0632\u0627\u062a \u0627\u0644\u0634\u0631\u0643\u0629 \u0647\u0646\u0627.');
   for(const n of [title,msg])n.setAttribute('data-no-i18n','');if(!filtered)clear?.remove();
  }
  for(const r of page.querySelectorAll('.cf-rating')){
   const score=Number.parseInt(r.querySelector('bdi')?.textContent),stars=r.querySelector('span[role=img]');if(stars&&score>=1&&score<=5){stars.replaceChildren(...Array.from({length:5},(_,i)=>{const s=icon('star');s.dataset.filled=String(i<score);return s;}));}
  }
  page.dataset.companyFeedbackRefined='true';
 }
 function refineForms(){
  for(const content of document.querySelectorAll('[data-cf-content]')){
   if(content.dataset.cfRefined)return;content.dataset.cfRefined='true';
   for(const radio of content.querySelectorAll('.cf-star-options input[type=radio]')){
     const span=radio.closest('label')?.querySelector('span');if(span){span.replaceChildren(document.createTextNode(radio.value),icon('star'));radio.setAttribute('aria-label',radio.value+' / 5');}
   }
   const field=content.querySelector('textarea'),limit=content.querySelector('#cfLimit');
   if(field&&limit){const counter=make('span','', 'cf-live-count');const update=()=>counter.textContent=field.value.length+' / 1000';limit.append(document.createTextNode('  '),counter);field.addEventListener('input',update);update();}
  }
 }
 const close=dialog?.querySelector('[data-cf-close]');if(close)close.textContent='\u00d7';
 refineForms();const body=document.getElementById('cfDialogBody');if(body)new MutationObserver(refineForms).observe(body,{childList:true,subtree:true});
});
