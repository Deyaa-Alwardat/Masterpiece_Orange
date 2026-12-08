document.addEventListener('DOMContentLoaded',()=>{
 const NX=window.NX,pg=NX.Portal.init({role:'user',page:'user-pass',title:'NEXUS Pass',sub:'Your points, personal coupons and rewards, in one place.'});if(!pg)return;
 const content=document.getElementById('passContent');if(!content)return;pg.replaceChildren(...Array.from(content.childNodes));content.remove();
 const dialog=document.getElementById('passConfirm');let form=null,opener=null;
 document.querySelectorAll('[data-pass-redeem]').forEach(f=>f.addEventListener('submit',event=>{event.preventDefault();form=f;opener=f.querySelector('button');document.getElementById('passRewardName').textContent=f.querySelector('.mp-form-title').textContent;document.getElementById('passRewardCost').textContent=f.querySelector('.mp-form-cost').textContent;dialog.showModal();}));
 dialog?.querySelector('[data-pass-close]').addEventListener('click',()=>dialog.close());dialog?.addEventListener('close',()=>opener?.focus({preventScroll:true}));
 document.getElementById('passConfirmButton')?.addEventListener('click',event=>{if(!form)return;event.currentTarget.disabled=true;HTMLFormElement.prototype.submit.call(form);});
 document.querySelectorAll('.mp-time').forEach(t=>t.textContent=new Intl.DateTimeFormat(NX.i18n.rtl?'ar-JO-u-nu-latn':'en-GB',{timeZone:'Asia/Amman',dateStyle:'medium'}).format(new Date(t.dateTime)));
});
