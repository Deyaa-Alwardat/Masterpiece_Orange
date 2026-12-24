document.addEventListener('DOMContentLoaded',()=>{
 const NX=window.NX,pg=NX.Portal.init({role:'user',page:'user-pass',title:'NEXUS Pass',sub:'Your points, personal coupons and rewards, in one place.'});if(!pg)return;
 const content=document.getElementById('passContent');if(!content)return;pg.replaceChildren(...Array.from(content.childNodes));content.remove();
 const nav=pg.querySelector('.mp-section-nav'),overview=pg.querySelector('.mp-savings-overview');
 const activeTab=new URL(nav?.querySelector('[aria-current="page"]')?.href||location.href,location.href).searchParams.get('tab')||'rewards';
 pg.dataset.passTab=activeTab;if(nav&&overview)overview.before(nav);
 if(activeTab!=='rewards'){
   const balance=overview?.querySelector('.mp-balance-number');
   if(balance){balance.setAttribute('role','group');balance.setAttribute('aria-label',NX.i18n.t('points available'));}
 }
 if(activeTab==='history'){
   const icons=['star','receipt','clock'];
   pg.querySelectorAll('.mp-history-stats>div').forEach((card,i)=>{const el=document.createElement('span');el.className='mp-history-icon';el.setAttribute('aria-hidden','true');el.innerHTML=NX.ic(icons[i]);card.prepend(el);});
   pg.querySelectorAll('.mp-ledger>article').forEach(row=>{let amount=row.querySelector(':scope > b');if(!amount)return;const value=Number(amount.textContent.trim());row.dataset.pointsChange=value>0?'positive':value<0?'negative':'neutral';const icon=document.createElement('span');icon.className='mp-ledger-icon';icon.setAttribute('aria-hidden','true');icon.innerHTML=NX.ic(value>0?'plus':'receipt');row.prepend(icon);});
 }
 pg.querySelectorAll('.mp-section-head + .mb-empty,.mp-history-stats + .mb-empty').forEach(empty=>{if(empty.querySelector('.mp-empty-icon'))return;const span=document.createElement('span');span.className='mp-empty-icon';span.setAttribute('aria-hidden','true');span.innerHTML=NX.ic(activeTab==='coupons'?'receipt':activeTab==='history'?'clock':'star');empty.prepend(span);});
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
