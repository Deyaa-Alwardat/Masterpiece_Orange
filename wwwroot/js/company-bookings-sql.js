/* Progressive MVC detail dialogs; no business data is stored in the browser. */
document.addEventListener('DOMContentLoaded',()=>{
 const NX=window.NX,t=text=>NX.i18n.t(text),content=document.getElementById('companyBookingsContent');
 const page=NX.Portal.init({role:'company',page:'company-bookings',title:'Team bookings',sub:'Your company workspaces and expert sessions, organised in one place.'});if(!page||!content)return;
 page.replaceChildren(...Array.from(content.childNodes));content.remove();
 const dialog=document.getElementById('companyBookingsDialog'),body=document.getElementById('ctDialogBody');let busy=false,loading=false,lastFocus;
 function close(){if(busy||loading)return;dialog.close();lastFocus?.focus()}
 dialog.querySelector('[data-ct-close]').addEventListener('click',close);dialog.addEventListener('cancel',event=>{if(busy||loading)event.preventDefault()});
 page.addEventListener('click',async event=>{
  const link=event.target.closest('[data-ct-details]');if(!link||event.ctrlKey||event.metaKey||event.shiftKey||event.altKey||!dialog.showModal||!window.fetch)return;
  event.preventDefault();if(loading)return;loading=true;lastFocus=link;body.textContent=t('Loading reservation details…');dialog.showModal();
  const abort=new AbortController(),timer=setTimeout(()=>abort.abort(),30000);
  try{const url=new URL(link.href);url.searchParams.set('partial','true');const response=await fetch(url,{credentials:'same-origin',signal:abort.signal});if(response.redirected||![200,503].includes(response.status))throw Error();const html=await response.text(),parsed=new DOMParser().parseFromString(html,'text/html'),detail=parsed.querySelector('[data-ct-detail-content]');if(!detail)throw Error();body.replaceChildren(document.importNode(detail,true));NX.i18n.walk?.(body)}
  catch{body.textContent=t('Details are unavailable. Close this window and reload your team bookings.')}
  finally{clearTimeout(timer);loading=false}
 });
 document.addEventListener('click',event=>{if(event.target.closest('[data-ct-back]')&&dialog.open){event.preventDefault();close()}});
 document.addEventListener('submit',event=>{const form=event.target;if(!form.matches('[data-ct-cancel]'))return;if(busy){event.preventDefault();return;}busy=true;form.setAttribute('aria-busy','true');form.querySelector('button[type=submit]').disabled=true});
 window.addEventListener('pageshow',event=>{if(event.persisted)location.reload()});NX.i18n.walk?.(page);
});
