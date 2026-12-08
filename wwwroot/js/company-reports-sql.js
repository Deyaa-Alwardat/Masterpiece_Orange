/* SQL-backed MVC reports; only navigation preferences are held by the shared shell. */
document.addEventListener('DOMContentLoaded', () => {
 const NX=window.NX,content=document.getElementById('companyReportsContent'),t=text=>NX.i18n.t(text);
 const page=NX.Portal.init({role:'company',page:'company-reports',title:'Reports',sub:'Understand your team activity, paid reservations and pending commitments.'});
 if(!page||!content)return;page.replaceChildren(...Array.from(content.childNodes));content.remove();
 const dialog=document.getElementById('companyReportsDialog'),body=document.getElementById('crDialogBody');let loading=false,posting=false,lastFocus;
 function close(){if(loading||posting)return;dialog.close();lastFocus?.focus()}
 dialog.querySelector('[data-cr-close]').addEventListener('click',close);
 dialog.addEventListener('cancel',event=>{if(loading||posting)event.preventDefault()});
 page.addEventListener('click',async event=>{
  const link=event.target.closest('[data-cr-details]');if(!link||event.ctrlKey||event.metaKey||event.shiftKey||event.altKey||!dialog.showModal)return;
  event.preventDefault();if(loading)return;loading=true;lastFocus=link;body.textContent=t('Loading reservation details…');dialog.showModal();
  const abort=new AbortController(),timer=setTimeout(()=>abort.abort(),20000);
  try{
   const url=new URL(link.href);url.searchParams.set('partial','true');const response=await fetch(url,{credentials:'same-origin',signal:abort.signal});
   if(response.redirected||![200,503].includes(response.status))throw Error();
   const parsed=new DOMParser().parseFromString(await response.text(),'text/html'),detail=parsed.querySelector('[data-ct-detail-content]');if(!detail)throw Error();
   body.replaceChildren(document.importNode(detail,true));NX.i18n.walk?.(body);
  }catch{body.textContent=t('Details are unavailable. Close this window and refresh the report.')}
  finally{clearTimeout(timer);loading=false}
 });
 dialog.addEventListener('click',event=>{if(event.target.closest('[data-ct-back]')){event.preventDefault();close()}});
 dialog.addEventListener('submit',event=>{
  const form=event.target;if(!form.matches('[data-ct-cancel]'))return;
  if(posting){event.preventDefault();return}posting=true;form.setAttribute('aria-busy','true');form.querySelector('button[type=submit]').disabled=true;
 });
 page.querySelector('.cr-filter-panel form')?.addEventListener('submit',event=>{const form=event.target;form.setAttribute('aria-busy','true');form.querySelector('button[type=submit]').disabled=true});
 NX.i18n.walk?.(page);window.addEventListener('pageshow',event=>{if(event.persisted)location.reload()});
});
