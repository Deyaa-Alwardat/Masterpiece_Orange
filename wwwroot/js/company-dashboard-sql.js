/* Native company overview: protected SQL reads and progressively enhanced MVC details. */
document.addEventListener('DOMContentLoaded',()=>{
 const NX=window.NX,t=value=>NX.i18n.t(value);
 const page=NX.Portal.init({role:'company',page:'company-dashboard',title:'Company dashboard',sub:'Team bookings, commitments and invoices in one place.'});
 const content=document.getElementById('companyDashboardContent');if(!page||!content)return;
 page.replaceChildren(...Array.from(content.childNodes));content.remove();document.body.classList.add('company-dashboard-mounted');
 const dialog=document.getElementById('companyDashboardDialog'),body=document.getElementById('cdDialogBody');let opener=null,request=null,generation=0;
 function enhance(root){
 root.querySelectorAll('[data-cd-month],[data-cd-calendar-month]').forEach(el=>{const date=new Date((el.dataset.cdMonth||el.dataset.cdCalendarMonth)+'T12:00:00+03:00');el.textContent=new Intl.DateTimeFormat(NX.i18n.rtl?'ar-JO-u-nu-latn':'en-GB',{timeZone:'Asia/Amman',month:'short',...(el.dataset.cdMonth?{year:'numeric'}:{})}).format(date)});
 root.querySelectorAll('.cd-time').forEach(el=>{const date=new Date(el.dateTime);if(!Number.isNaN(date.getTime()))el.textContent=new Intl.DateTimeFormat(NX.i18n.rtl?'ar-JO-u-nu-latn':'en-GB',{timeZone:'Asia/Amman',dateStyle:'medium'}).format(date)});NX.i18n.walk?.(root)}
 enhance(document.body);if(!dialog?.showModal)return;
 dialog.querySelector('[data-cd-close]').addEventListener('click',()=>dialog.close());
 dialog.addEventListener('close',()=>{generation++;request?.abort();request=null;body.replaceChildren();body.removeAttribute('aria-busy');document.body.classList.remove('cd-modal-open');opener?.focus({preventScroll:true})});
 dialog.addEventListener('click',event=>{const r=dialog.getBoundingClientRect();if(event.target===dialog&&(event.clientX<r.left||event.clientX>r.right||event.clientY<r.top||event.clientY>r.bottom))dialog.close()});
 document.addEventListener('click',async event=>{
 const link=event.target.closest('[data-cd-detail]');if(!link||event.button!==0||event.ctrlKey||event.metaKey||event.shiftKey||event.altKey)return;
 const url=new URL(link.href);if(url.origin!==location.origin||!/^\/Companies\/Dashboard\/Details(?:\/[1-9]\d*)?$/.test(url.pathname))return;
 event.preventDefault();if(dialog.open)return;opener=link;const current=++generation;request=new AbortController();const active=request,timer=setTimeout(()=>active.abort(),10000);
 const loading=document.createElement('p');loading.textContent=t('Loading record…');body.replaceChildren(loading);body.setAttribute('aria-busy','true');dialog.showModal();document.body.classList.add('cd-modal-open');
 try{url.searchParams.set('partial','true');const response=await fetch(url,{credentials:'same-origin',cache:'no-store',signal:active.signal});if(!response.ok)throw new Error();const html=new DOMParser().parseFromString(await response.text(),'text/html'),record=html.querySelector('[data-cd-record]');if(!record)throw new Error();if(current===generation&&dialog.open){body.replaceChildren(record);enhance(body)}}
 catch{if(current===generation&&dialog.open){const alert=document.createElement('p');alert.setAttribute('role','alert');alert.textContent=t('This record could not be loaded. Refresh or open its page to try again.');const fallback=document.createElement('a');fallback.href=link.href;fallback.className='btn btn-primary';fallback.textContent=t('Open record page');body.replaceChildren(alert,fallback)}}
 finally{clearTimeout(timer);if(current===generation){request=null;body.removeAttribute('aria-busy')}}
 });
 window.addEventListener('pageshow',event=>{if(event.persisted)location.reload()});
});
