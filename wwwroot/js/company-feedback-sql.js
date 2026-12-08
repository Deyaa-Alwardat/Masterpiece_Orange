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
