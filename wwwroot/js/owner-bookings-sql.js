/* Owner bookings use native MVC forms and HTML details, with no browser business-data store. */
document.addEventListener('DOMContentLoaded',()=>{
 const NX=window.NX;
 const page=NX.Portal.init({role:'owner',page:'owner-bookings',title:'Bookings & service requests',sub:'Your reservations and guest requests, connected.'});
 if(!page)return;const content=document.getElementById('ownerBookingsContent');page.replaceChildren(...Array.from(content.childNodes));content.remove();
 const dialog=document.getElementById('ownerBookingDialog'),body=document.getElementById('ownerBookingDialogBody');
 const t=s=>NX.i18n.t(s);let pending,opener,submitting=false;
 document.querySelector('[data-ob-close]').addEventListener('click',()=>dialog.close());
 dialog.addEventListener('close',()=>{pending?.abort();opener?.focus({preventScroll:true});});
 async function show(link){
  pending?.abort();pending=new AbortController();const abort=pending;const fallback=new URL(link.href,location.origin);
  if(!dialog.open){opener=link;dialog.showModal();}
  body.setAttribute('aria-busy','true');const loading=document.createElement('p');loading.textContent=t('Loading reservation details…');body.replaceChildren(loading);
  const url=new URL(fallback);url.searchParams.set('partial','true');
  try{
   const response=await fetch(url,{credentials:'same-origin',headers:{Accept:'text/html'},cache:'no-store',signal:abort.signal});
   if(response.redirected){location.assign(fallback.href);return;}
   const html=await response.text();if(abort!==pending||!dialog.open)return;
   if(!response.ok||!html.includes('data-owner-booking-detail'))throw Error('Details unavailable');
   body.innerHTML=html;body.querySelector('[data-owner-booking-detail]').setAttribute('tabindex','-1');body.querySelector('[data-owner-booking-detail]').focus({preventScroll:true});
  }catch(error){
   if(error.name==='AbortError')return;body.replaceChildren();const box=document.createElement('div');box.setAttribute('role','alert');box.className='ob-notice error';
   const message=document.createElement('p');message.textContent=t('We could not load these details. Open the full page to review the latest information.');
   const retry=document.createElement('a');retry.href=fallback.href;retry.className='btn btn-secondary';retry.textContent=t('Open full details');box.append(message,retry);body.append(box);
  }finally{if(abort===pending)body.removeAttribute('aria-busy');}
 }
 document.addEventListener('click',event=>{
  const link=event.target.closest('a[data-owner-details]');if(!link||event.ctrlKey||event.metaKey||event.shiftKey||event.altKey||event.button!==0||!dialog.showModal)return;
  event.preventDefault();show(link);
 });
 document.addEventListener('submit',event=>{
  if(!event.target.matches('[data-owner-confirm]'))return;
  if(submitting){event.preventDefault();return;}
  submitting=true;const button=event.target.querySelector('button[type=submit]');button.dataset.ownerOriginalLabel=button.textContent;button.disabled=true;button.textContent=t('Confirming…');
 });
 window.addEventListener('pageshow',()=>{submitting=false;document.querySelectorAll('[data-owner-confirm] button[type=submit]').forEach(button=>{button.disabled=false;if(button.dataset.ownerOriginalLabel){button.textContent=button.dataset.ownerOriginalLabel;delete button.dataset.ownerOriginalLabel;}});});
 document.querySelector('.ob-notice[tabindex]')?.focus({preventScroll:true});
});
