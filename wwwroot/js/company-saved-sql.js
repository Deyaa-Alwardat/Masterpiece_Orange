/* Private SQL shortlists with progressive MVC browse and preview dialogs. */
document.addEventListener('DOMContentLoaded',()=>{
 const NX=window.NX,t=s=>NX.i18n.t(s),content=document.getElementById('companySavedContent');
 const page=NX.Portal.init({role:'company',page:'company-saved',title:'Saved',sub:'Your private shortlist of workspaces and experts.'});if(!page||!content)return;
 page.replaceChildren(...Array.from(content.childNodes));content.remove();
 const dialog=document.getElementById('companySavedDialog'),body=document.getElementById('csDialogBody');let busy=false,changed=false,lastFocus;
 function close(){if(busy)return;dialog.close();if(changed){location.reload();return}lastFocus?.focus()}
 dialog.querySelector('[data-cs-close]').addEventListener('click',close);dialog.addEventListener('cancel',e=>{e.preventDefault();close()});
 async function open(url,trigger){
  if(busy)return;busy=true;
  if(!dialog.open){lastFocus=trigger;body.textContent=t('Loading saved listingsâ€¦');dialog.showModal()}
  const abort=new AbortController(),timer=setTimeout(()=>abort.abort(),20000);
  try{const response=await fetch(url,{headers:{'X-Nexus-Partial':'company-saved'},credentials:'same-origin',signal:abort.signal});if(response.redirected||![200,503].includes(response.status))throw Error();const parsed=new DOMParser().parseFromString(await response.text(),'text/html'),node=parsed.querySelector('[data-cs-content]');if(!node)throw Error();body.replaceChildren(document.importNode(node,true));NX.i18n.walk?.(body);dialog.scrollTop=0}
  catch{body.textContent=t('The listings are unavailable. Close this window and refresh your saved items.')}
  finally{clearTimeout(timer);busy=false}
 }
 document.addEventListener('click',e=>{
  const link=e.target.closest('[data-cs-open]');if(link&&!e.ctrlKey&&!e.metaKey&&!e.shiftKey&&!e.altKey&&dialog.showModal){e.preventDefault();open(link.href,link)}
  if(e.target.closest('[data-cs-back]')&&dialog.open){e.preventDefault();close()}
 });
 document.addEventListener('submit',async e=>{
  const form=e.target;
  if(form.matches('[data-cs-search]')&&dialog.open){e.preventDefault();const url=new URL(form.action);url.search=new URLSearchParams(new FormData(form)).toString();open(url.href,form);return}
  if(form.matches('[data-cs-remove]')){if(busy){e.preventDefault();return}busy=true;form.querySelector('button[type=submit]').disabled=true;return}
  if(!form.matches('[data-cs-save]'))return;e.preventDefault();if(busy||form.dataset.saved==='true')return;busy=true;
  const data=new FormData(form),controls=Array.from(form.elements).map(el=>[el,el.disabled]),button=form.querySelector('button[type=submit]'),feedback=form.querySelector('[data-cs-feedback]');let completed=false;
  controls.forEach(([el])=>el.disabled=true);form.setAttribute('aria-busy','true');const abort=new AbortController(),timer=setTimeout(()=>abort.abort(),30000);
  try{
   const response=await fetch(form.action,{method:'POST',body:data,credentials:'same-origin',headers:{'X-Nexus-Partial':'company-saved'},signal:abort.signal});
   if(response.redirected||[400,401,403].includes(response.status)){feedback.textContent=t('Your session may have expired. Refresh the page before trying again.');return}
   if(response.status===429){feedback.textContent=t('Too many attempts. Wait a minute and try again.');return}
   const result=await response.json();if(!response.ok){feedback.textContent=t(result.error||'The listing could not be saved. Refresh and try again.');return}
   if(!result.saved)throw Error();completed=true;changed=true;form.dataset.saved='true';button.textContent=t('Saved');feedback.textContent=t('Added to your saved items.');
  }catch{feedback.textContent=t('We could not confirm the change. Refresh your saved items before trying again.')}
  finally{clearTimeout(timer);busy=false;controls.forEach(([el,disabled])=>el.disabled=disabled);if(completed)button.disabled=true;form.removeAttribute('aria-busy')}
 });
 NX.i18n.walk?.(page);window.addEventListener('pageshow',e=>{if(e.persisted)location.reload()});
});

/* Only restructure existing server-rendered controls: SQL and forms are unchanged. */
document.addEventListener('DOMContentLoaded',()=>{
 if(document.body.dataset.serverPage!=='company-saved')return;
 const page=document.getElementById('pg'),dialog=document.getElementById('companySavedDialog'),body=document.getElementById('csDialogBody'),ar=window.NX.i18n.rtl;
 const tr=(en,a)=>ar?a:en,txt=(tag,value)=>{const e=document.createElement(tag);e.textContent=value;e.setAttribute('data-no-i18n','');return e;};
 function icon(name){const s=document.createElementNS('http://www.w3.org/2000/svg','svg'),u=document.createElementNS('http://www.w3.org/2000/svg','use');s.setAttribute('class','i');s.setAttribute('aria-hidden','true');u.setAttribute('href','#i-'+name);s.append(u);return s}
 const intro=page?.querySelector('.cs-intro'),summary=page?.querySelector('.cs-summary'),tabs=page?.querySelector('.cs-tabs'),filter=page?.querySelector('.cs-filters');
 if(intro&&summary&&tabs&&filter){
  const text=intro.querySelector('div'),add=intro.querySelector('[data-cs-open]');
  const privateNote=txt('p',tr('Only you can see your saved items.','\u0645\u062d\u0641\u0648\u0638\u0627\u062a\u0643 \u062e\u0627\u0635\u0629 \u0628\u062d\u0633\u0627\u0628\u0643.'));privateNote.className='cs-private';privateNote.prepend(icon('heart'));text.replaceChildren(privateNote);
  if(add){add.prepend(icon('plus'));}
  summary.remove();
  const form=filter.querySelector('form'),note=filter.querySelector('.cb-note'),count=note?.querySelector('b')?.textContent.trim()||'0',search=form.querySelector('#csSearch'),kind=form.querySelector('[name=kind]')?.value;
  const panel=document.createElement('section');panel.className='cs-control-panel';panel.setAttribute('aria-label',tr('Saved item filters','\u062a\u0635\u0641\u064a\u0629 \u0627\u0644\u0645\u062d\u0641\u0648\u0638\u0627\u062a'));
  const row=document.createElement('div');row.className='cs-control-row';
  const searchIcon=icon('search');searchIcon.classList.add('cs-search-icon');form.querySelector('.cb-field')?.append(searchIcon);
  if(search)search.placeholder=tr('Search saved items','\u0627\u0628\u062d\u062b \u0641\u064a \u0627\u0644\u0645\u062d\u0641\u0648\u0638\u0627\u062a');
  for(const a of tabs.querySelectorAll('a'))if(a.classList.contains('active'))a.setAttribute('aria-current','page');
  const line=document.createElement('p');line.className='cs-result-line';line.append(txt('strong',count+' '+tr('saved items','\u0639\u0646\u0627\u0635\u0631 \u0645\u062d\u0641\u0648\u0638\u0629')),txt('span',tr('Newest saved first','\u0627\u0644\u0623\u062d\u062f\u062b \u0623\u0648\u0644\u0627\u064b')));
  filter.before(panel);row.append(tabs,form);panel.append(row,line);filter.remove();
  const empty=page.querySelector('.cb-empty:has(.cs-empty)');
  if(empty){
    empty.classList.add('cs-empty-state');empty.querySelector('.cs-empty').replaceChildren(icon('heart'));
    const title=empty.querySelector('h2'),msg=empty.querySelector('p'),duplicate=empty.querySelector('[data-cs-open]');
    const filtered=!!search?.value.trim();title.textContent=filtered?tr('No matching saved items','\u0644\u0627 \u062a\u0648\u062c\u062f \u0646\u062a\u0627\u0626\u062c \u0645\u0637\u0627\u0628\u0642\u0629'):kind==='experts'?tr('No saved experts yet','\u0644\u0627 \u064a\u0648\u062c\u062f \u062e\u0628\u0631\u0627\u0621 \u0645\u062d\u0641\u0648\u0638\u0648\u0646'):tr('No saved workspaces yet','\u0644\u0627 \u062a\u0648\u062c\u062f \u0645\u0633\u0627\u062d\u0627\u062a \u0645\u062d\u0641\u0648\u0638\u0629');
    msg.textContent=filtered?tr('Try a different name, area or specialty.','\u062c\u0631\u0651\u0628 \u0627\u0633\u0645\u064b\u0627 \u0623\u0648 \u0645\u0646\u0637\u0642\u0629 \u0623\u0648 \u062a\u062e\u0635\u0635\u064b\u0627 \u0622\u062e\u0631.'):kind==='experts'?tr('Add experts you want to consult later to your shortlist.','\u0623\u0636\u0641 \u0627\u0644\u062e\u0628\u0631\u0627\u0621 \u0627\u0644\u0630\u064a\u0646 \u062a\u0631\u063a\u0628 \u0641\u064a \u0627\u0644\u062a\u0648\u0627\u0635\u0644 \u0645\u0639\u0647\u0645 \u0644\u0627\u062d\u0642\u064b\u0627.'):tr('Add workspaces you want to revisit for a future team booking.','\u0623\u0636\u0641 \u0627\u0644\u0645\u0633\u0627\u062d\u0627\u062a \u0627\u0644\u062a\u064a \u062a\u0631\u063a\u0628 \u0641\u064a \u062d\u062c\u0632\u0647\u0627 \u0644\u0644\u0641\u0631\u064a\u0642 \u0644\u0627\u062d\u0642\u064b\u0627.');
    for(const e of [title,msg])e?.setAttribute('data-no-i18n','');duplicate?.remove();
  }
  for(const card of page.querySelectorAll('.cs-card')){
    const cardIcon=card.querySelector('.cs-card-icon');cardIcon?.replaceChildren(icon(kind==='experts'?'briefcase':'building'));
    const badge=card.querySelector('.cb-badge');if(badge)badge.dataset.active=String(!!card.querySelector('footer [data-cs-open]'));
    const rate=card.querySelector('.cs-rating>span:first-child');rate?.replaceChildren(icon('star'));
  }
  page.dataset.savedRefined='true';
 }
 const close=dialog?.querySelector('[data-cs-close]');if(close){close.textContent='\u00d7';close.setAttribute('aria-label',tr('Close shortlist','\u0625\u063a\u0644\u0627\u0642'));}
 function refineDialog(){
   const content=body?.querySelector('[data-cs-content]');if(!content||content.dataset.savedRefined)return;content.dataset.savedRefined='true';
   const isPicker=!!content.querySelector('.cs-picker-tabs'),title=dialog.querySelector('#csDialogTitle');title.textContent=isPicker?tr('Add to shortlist','\u0623\u0636\u0641 \u0625\u0644\u0649 \u0627\u0644\u0645\u062d\u0641\u0648\u0638\u0627\u062a'):tr('Listing details','\u062a\u0641\u0627\u0635\u064a\u0644 \u0627\u0644\u0639\u0646\u0635\u0631');title.setAttribute('data-no-i18n','');
   for(const a of content.querySelectorAll('.cs-picker-tabs a.active'))a.setAttribute('aria-current','page');
   const rate=content.querySelector('.cs-rating>span:first-child');rate?.replaceChildren(icon('star'));
 }
 if(body)new MutationObserver(refineDialog).observe(body,{childList:true,subtree:true});
});
