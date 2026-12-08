document.addEventListener('DOMContentLoaded',()=>{
 const NX=window.NX,pg=NX.Portal.init({role:'user',page:'user-feedback',title:'My reviews',sub:'Share your experience after a completed booking or expert session.'});if(!pg)return;
 const content=document.getElementById('reviewsContent');pg.replaceChildren(...Array.from(content.childNodes));content.remove();
 const host=document.getElementById('reviewFormHost'),open=document.getElementById('reviewOpen');if(!host||!open)return;
 const dialog=document.createElement('dialog');dialog.className='mr-dialog';dialog.setAttribute('aria-labelledby','reviewFormTitle');dialog.append(...Array.from(host.childNodes));host.remove();document.body.append(dialog);
 open.hidden=false;const close=document.getElementById('reviewClose');close.hidden=false;open.addEventListener('click',()=>{dialog.showModal();document.body.classList.add('mr-open');});close.addEventListener('click',()=>dialog.close());dialog.addEventListener('close',()=>{document.body.classList.remove('mr-open');open.focus({preventScroll:true});});
 const select=document.getElementById('reviewTarget');function target(){document.getElementById('reviewBooking').disabled=false;document.getElementById('reviewSession').disabled=false;const[k,id]=(select?.value||'').split(':');document.getElementById('reviewBooking').value=k==='spaces'?id:'';document.getElementById('reviewSession').value=k==='sessions'?id:'';}select?.addEventListener('change',target);if(select)target();
 document.getElementById('reviewForm')?.addEventListener('submit',e=>{target();const b=e.target.querySelector('button[type=submit]');if(b.disabled){e.preventDefault();return;}b.disabled=true;b.querySelector('span').textContent=NX.i18n.t('Publishing…');});
 document.querySelectorAll('.mr-time').forEach(t=>{t.textContent=new Intl.DateTimeFormat(NX.i18n.rtl?'ar-JO-u-nu-latn':'en-GB',{timeZone:'Asia/Amman',dateStyle:'medium'}).format(new Date(t.dateTime));});
 if(document.querySelector('.mb-notice.error')){dialog.showModal();document.body.classList.add('mr-open');}
});
