
/* Payment page: submit only the action the company explicitly chose. GET review remains the no-JS fallback. */
document.addEventListener('DOMContentLoaded',()=>{
 const content=document.getElementById('organisationContent'),invoice=content?.querySelector('.company-invoice-checkout'),paypal=content?.querySelector('.nx-paypal-checkout'),checkout=invoice||paypal;
 const page=NX.Portal.init({role:'company',page:checkout?.dataset.paymentReservation==='true'?'company-bookings':'company-settings',title:paypal?'Pay with PayPal':invoice?'Invoice payment':'Settings & billing',sub:paypal?'Complete or check your payment.':invoice?'Choose a method to pay the invoice.':'Manage your team contacts and company invoices.'});
 if(page&&content){page.replaceChildren(...Array.from(content.childNodes));content.remove();NX.i18n.walk?.(page)}
 if(checkout&&page){
  const timeline=page.querySelector('.company-payment-timeline'),nav=page.querySelector('.company-payment-back');
  if(timeline&&nav)timeline.after(nav);
  const glyphs=['<rect x="3" y="5" width="18" height="14" rx="3"/><path d="M3 10h18M7 15h3"/>','<path d="m12 3 8 3v5c0 5-3 8-8 10-5-2-8-5-8-10V6l8-3Zm-4 9 3 3 5-5"/>','<circle cx="12" cy="12" r="9"/><path d="m8 12 3 3 5-6"/>'];
  timeline?.querySelectorAll('.cpt-steps li').forEach((li,i)=>{const badge=li.querySelector('.cpt-circle');if(badge)badge.innerHTML='<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">'+(li.dataset.state==='complete'?'<path d="m5 12 4 4 10-10"/>':glyphs[i]||'')+'</svg>';});
  if(invoice){
   const resume=invoice.querySelector('.cic-payment>a[href*="/PayPal/Checkout"]');
   if(resume){invoice.classList.add('cic-resuming');invoice.querySelector('.cic-status')?.classList.add('cic-review-badge');resume.classList.add('cic-resume-paypal');}
  }
 }
 const picker=document.querySelector('[data-cic-method-select]');
 if(picker){
  const action=picker.querySelector('[data-cic-continue]'),btn=picker.querySelector('button[type=submit]'),t=x=>NX.i18n.t(x);
  const paypalForm=document.getElementById('cicPayPalStart'),cliqForm=document.getElementById('cicCliqStart');
  function update(){
   const method=picker.querySelector('input[name=method]:checked:not(:disabled)')?.value;
   btn.disabled=!method;
   action.textContent=t(method==='paypal'?'Continue to PayPal Sandbox':method?'Continue to CliQ':'Continue');
  }
  picker.addEventListener('change',update);update();
  picker.addEventListener('submit',event=>{
   if(!picker.reportValidity()||picker.dataset.busy){event.preventDefault();return}
   const method=picker.querySelector('input[name=method]:checked:not(:disabled)')?.value,target=method==='paypal'?paypalForm:method==='cliq'?cliqForm:null;
   if(!target||typeof target.requestSubmit!=='function')return;
   event.preventDefault();picker.dataset.busy='true';btn.disabled=true;
   // Both explicitly selected providers use their existing protected POST; GET review is the fallback.
   target.requestSubmit();
  });
 }
 document.addEventListener('submit',e=>{if(e.target instanceof HTMLFormElement && (e.target.getAttribute('method')||'get').toLowerCase()==='post'){if(e.target.dataset.busy){e.preventDefault();return}e.target.dataset.busy='true';e.target.querySelectorAll('button[type=submit]').forEach(button=>button.disabled=true)}});
});

// Show the actual invoice lines on the method-selection screen; keep the real details control.
document.addEventListener("DOMContentLoaded",function(){
 const chooser=document.querySelector(".cic-grid:has([data-cic-method-select])");
 if(chooser){const details=chooser.querySelector("details.cic-cost-details");if(details)details.open=true;}
});


// Use the same payment summary/card and method layout as the member reservation checkout.
// The company invoice, status and all original protected forms/links are retained.
document.addEventListener('DOMContentLoaded',()=>{
 const grid=document.querySelector('.company-invoice-checkout:has([data-cic-method-select])');
 if(!grid)return;
 const summary=grid.querySelector('.cic-summary'),panel=grid.querySelector('.cic-payment'),head=summary?.querySelector('.cic-card-heading'),amount=summary?.querySelector('.cic-amount');
 if(!summary||!panel||!head||!amount)return;
 const t=x=>NX.i18n.t(x);document.body.classList.add('mw-reservation-checkout','cic-member-flow');
 grid.classList.remove('cic-grid','cic-compact','nx-invoice-studio');grid.classList.add('nx-payment-studio');
 summary.classList.add('mw-intro');const card=document.createElement('div');card.className='mw-order-card cic-member-order';
 const icon=document.createElement('span');icon.className='mw-order-icon';icon.innerHTML=NX.ic('wallet');
 const status=head.querySelector('.cic-status'),kicker=head.querySelector('.cic-kicker'),title=head.querySelector('h2');
 if(kicker){kicker.className='mb-eyebrow';card.append(icon,kicker);}else card.append(icon);
 if(title){const h=document.createElement('h3');h.id=title.id;h.setAttribute('data-no-i18n','');h.textContent=title.textContent;card.append(h);}
 if(status){status.classList.add('cic-member-status');card.append(status);}
 const name=document.createElement('p');name.className='cic-member-invoice-note';name.textContent=t('Company invoice');card.append(name);
 amount.classList.remove('cic-amount');amount.classList.add('mw-order-total');const extras=[...summary.querySelectorAll(':scope>details')];extras.forEach(x=>{x.open=false;card.append(x);});card.append(amount);summary.replaceChildren(card);
 const heading=panel.querySelector('.mw-panel-heading');if(heading){heading.classList.add('mw-aligned-payment-heading');heading.querySelector('p')?.setAttribute('hidden','');const badge=document.createElement('span');badge.className='mw-test-badge';badge.textContent=t('SANDBOX');heading.append(badge);}
 const nav=document.querySelector('.company-payment-back');nav?.classList.add('member-document-nav');
 // Keep manual transfer reachable but outside the primary two-method flow.
 const reference=panel.querySelector('.cic-reference-alt');if(reference)reference.open=false;
 NX.i18n.walk?.(grid);
});
document.addEventListener('DOMContentLoaded',()=>{
 const alias=document.querySelector('.company-invoice-checkout #companyCliqAlias');
 if(alias){alias.type='hidden';alias.value='0790000000';alias.closest('form')?.querySelector('label[for="companyCliqAlias"]')?.remove();}
});