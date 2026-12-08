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
