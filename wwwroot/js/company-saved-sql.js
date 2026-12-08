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
