document.addEventListener('DOMContentLoaded',()=>{
 const NX=window.NX,pg=NX.Portal.init({role:'user',page:'user-pass',title:'NEXUS Pass',sub:'Your points, personal coupons and rewards, in one place.'});if(!pg)return;
 const content=document.getElementById('passContent');if(!content)return;pg.replaceChildren(...Array.from(content.childNodes));content.remove();
 const t=text=>NX.i18n.t(text);
 const status=document.getElementById('passCopyStatus');
 document.querySelectorAll('[data-copy-pass-code]').forEach(button=>button.addEventListener('click',async()=>{
  const code=button.closest('.mp-copy-row')?.querySelector('code');
  if(!code)return;
  try {
   await navigator.clipboard.writeText(code.textContent.trim());
   button.textContent=t('Copied');
   if(status)status.textContent=t('Discount code copied.');
  } catch (_) {
   const range=document.createRange();
   range.selectNodeContents(code);const sel=window.getSelection();sel.removeAllRanges();sel.addRange(range);
   if(status)status.textContent=t('Code selected. Copy it to use at checkout.');
  }
 }));
 window.addEventListener('pageshow',event=>{if(event.persisted)location.reload();});
 const dialog=document.getElementById('passConfirm');let form=null,opener=null;
 document.querySelectorAll('[data-pass-redeem]').forEach(f=>f.addEventListener('submit',event=>{if(!dialog?.showModal)return;event.preventDefault();form=f;opener=f.querySelector('button');document.getElementById('passRewardName').textContent=f.querySelector('.mp-form-title').textContent;document.getElementById('passRewardCost').textContent=f.querySelector('.mp-form-cost').textContent;dialog.showModal();}));
 dialog?.querySelector('[data-pass-close]').addEventListener('click',()=>dialog.close());dialog?.addEventListener('close',()=>{opener?.focus({preventScroll:true});form=null;});
 document.getElementById('passConfirmButton')?.addEventListener('click',event=>{if(!form)return;event.currentTarget.disabled=true;HTMLFormElement.prototype.submit.call(form);});
 document.querySelectorAll('.mp-time').forEach(t=>t.textContent=new Intl.DateTimeFormat(NX.i18n.rtl?'ar-JO-u-nu-latn':'en-GB',{timeZone:'Asia/Amman',dateStyle:'medium'}).format(new Date(t.dateTime)));
});
