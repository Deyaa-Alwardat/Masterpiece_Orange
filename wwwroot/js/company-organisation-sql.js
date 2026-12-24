
/* Payment page: submit only the action the company explicitly chose. GET review remains the no-JS fallback. */
document.addEventListener('DOMContentLoaded',()=>{
 const content=document.getElementById('organisationContent'),invoice=content?.querySelector('.company-invoice-checkout'),paypal=content?.querySelector('.nx-paypal-checkout'),checkout=invoice||paypal;
 const page=NX.Portal.init({role:'company',page:checkout?.dataset.paymentReservation==='true'?'company-bookings':'company-settings',title:paypal?'Pay with PayPal':invoice?'Invoice payment':'Settings & billing',sub:paypal?'Complete or check your payment.':invoice?'Choose a method to pay the invoice.':'Manage your team contacts and company invoices.'});
 if(page&&content){page.replaceChildren(...Array.from(content.childNodes));content.remove();NX.i18n.walk?.(page)}
 const picker=document.querySelector('[data-cic-method-select]');
 if(picker){
  const action=picker.querySelector('[data-cic-continue]'),btn=picker.querySelector('button[type=submit]'),t=x=>NX.i18n.t(x);
  const paypalForm=document.getElementById('cicPayPalStart'),transferForm=document.getElementById('cicTransferStart');
  function update(){
   const method=picker.querySelector('input[name=method]:checked:not(:disabled)')?.value;
   btn.disabled=!method;
   action.textContent=t(method==='paypal'?'Continue to PayPal Sandbox':method?'Submit reference for review':'Continue');
  }
  picker.addEventListener('change',update);update();
  picker.addEventListener('submit',event=>{
   if(!picker.reportValidity()||picker.dataset.busy){event.preventDefault();return}
   const method=picker.querySelector('input[name=method]:checked:not(:disabled)')?.value,target=method==='paypal'?paypalForm:transferForm;
   if(!target||typeof target.requestSubmit!=='function')return;
   event.preventDefault();picker.dataset.busy='true';btn.disabled=true;
   if(method!=='paypal')target.querySelector('[name=DemoMethod]').value=method;
   target.requestSubmit();
  });
 }
 document.addEventListener('submit',e=>{if(e.target instanceof HTMLFormElement && (e.target.getAttribute('method')||'get').toLowerCase()==='post'){if(e.target.dataset.busy){e.preventDefault();return}e.target.dataset.busy='true';e.target.querySelectorAll('button[type=submit]').forEach(button=>button.disabled=true)}});
});
