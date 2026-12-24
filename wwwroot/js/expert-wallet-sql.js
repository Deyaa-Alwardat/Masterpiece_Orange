/* MVC wallet: ordinary protected forms; no browser balance or payout storage. */
document.addEventListener('DOMContentLoaded', () => {
 const NX = window.NX, t = value => NX.i18n.t(value);
 const owner = document.body.dataset.serverPage === 'owner-financials';
 const page = NX.Portal.init({role:owner?'owner':'expert',page:owner?'owner-financials':'expert-wallet',title:owner?'Financials & payouts':'Earnings wallet',sub:owner?'Your workspace earnings and payout history, clearly organized.':'Your completed earnings, upcoming sessions and payout history.'});
 const content = document.getElementById('expertWalletContent');
 if (!page || !content) return;
 page.replaceChildren(...Array.from(content.childNodes)); content.remove(); document.body.classList.add('expert-wallet-mounted');
 // Render the same read-only payout-method overview on older compiled views during development.
 // It never creates a payout action or changes server eligibility.
 const overview=page.querySelector('.ew-overview');
 if(overview && !page.querySelector('[data-payout-method-summary]')){
  const tpl=page.querySelector('#ewRequestTemplate');
  const connected=Boolean(tpl?.content.querySelector('input[name="Method"][value="paypal"]:not(:disabled)'));
  const eligible=Boolean(tpl?.content.querySelector('.ew-draft'));
  const summary=document.createElement('section');summary.className='ew-payout-method-summary';summary.dataset.payoutMethodSummary='';summary.setAttribute('aria-label',t('Payout methods'));
  const header=document.createElement('header'),intro=document.createElement('div'),heading=document.createElement('h3'),desc=document.createElement('p'),badge=document.createElement('span');
  heading.textContent=t('Payout methods');desc.textContent=t('Select a method when you are eligible to request earnings.');intro.append(heading,desc);badge.className='ew-method-summary-badge';badge.textContent=t(eligible?'Requests available':'Eligibility required');header.append(intro,badge);
  const grid=document.createElement('div');grid.className='ew-method-summary-grid';
  for(const [icon,label,detail] of [['P','PayPal',connected?'Sandbox connected':'Activation required'],['B','Bank transfer','Internal record'],['C','CliQ','Internal record']]){
    const card=document.createElement('article'),sign=document.createElement('span'),body=document.createElement('div'),name=document.createElement('strong'),sub=document.createElement('small');sign.className='ew-method-summary-icon';sign.setAttribute('aria-hidden','true');sign.textContent=icon;name.textContent=t(label);sub.textContent=t(detail);body.append(name,sub);card.append(sign,body);grid.append(card);
  }
  summary.append(header,grid);const notice=page.querySelector('p.ew-notice');(notice||overview).after(summary);
 }

    // Balance, related metrics and deductions belong together; payout methods follow.
    if(!owner){
      const methods=page.querySelector('[data-payout-method-summary]'),stats=page.querySelector('.ew-stats'),reconciliation=page.querySelector('.ew-reconciliation');
      if(methods&&stats)methods.before(stats);
      if(methods&&reconciliation)methods.before(reconciliation);
      if(reconciliation&&!reconciliation.querySelector('.ew-breakdown-heading')){
        const h=document.createElement('h3');h.className='ew-breakdown-heading';h.innerHTML='<svg class="i" aria-hidden="true"><use href="#i-wallet"></use></svg>';
        const label=document.createElement('span');label.textContent=t('Completed earnings breakdown');h.append(label);reconciliation.prepend(h);
      }
      const search=page.querySelector('#ewSearch');
      if(search&&!search.closest('.ew-searchbox')){
        const wrap=document.createElement('span');wrap.className='ew-searchbox';
        wrap.innerHTML='<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" aria-hidden="true"><circle cx="10.5" cy="10.5" r="6.5"/><path d="m16 16 4 4"/></svg>';
        search.before(wrap);wrap.append(search);
      }

    }
    // Expert wallet matches the same existing select component used by owner reports.
    if(!owner){
      document.body.dataset.themedControls='';
      page.querySelectorAll('.ew-filters select').forEach(select=>select.dataset.nxSelect='');
      const template=document.getElementById('ewRequestTemplate');
      const requestLink=page.querySelector('.ew-balance [data-ew-request]');
      // The server-rendered flow has a real draft form only when payout is eligible.
      if(requestLink && template && !template.content.querySelector('form.ew-draft')){
        const disabled=document.createElement('button');disabled.type='button';disabled.className='btn btn-primary';disabled.disabled=true;disabled.textContent=t('Request payout');
        requestLink.replaceWith(disabled);
        const note=template.content.querySelector('.ew-notice');
        const approvalNotice=page.querySelector('.ew-notice a[href="/Experts/Profile"]')?.closest('.ew-notice'); if(approvalNotice){approvalNotice.id='expertWalletApproval';disabled.setAttribute('aria-describedby',approvalNotice.id);} else if(note){const p=document.createElement('p');p.className='ew-payout-reason';p.id='expertPayoutReason';p.textContent=note.textContent;disabled.setAttribute('aria-describedby',p.id);disabled.after(p);}
      }
      if(!document.getElementById('nx-wallet-controls-style')){
        const css=document.createElement('link');css.rel='stylesheet';css.id='nx-wallet-controls-style';css.href='/shared/components/form-controls.css?v=20261224-wallet1';document.head.appendChild(css);
      }
      if(NX.FormControls)NX.FormControls.enhance(page);
      else if(!document.getElementById('nx-wallet-controls-script')){
        const script=document.createElement('script');script.id='nx-wallet-controls-script';script.src='/js/workspace-controls.js?v=20261224-wallet1';document.head.appendChild(script);
      }
    }
 const dialog = document.getElementById('expertWalletDialog'), body = document.getElementById('ewDialogBody'), title = document.getElementById('ewDialogTitle');
 let opener = null, request = null, generation = 0, submitting = false;
 function updatePayoutForm(form){
  const selected=form.querySelector('input[name="Method"]:checked')?.value;
  const fields=form.querySelector('[data-paypal-fields]');if(!fields||!selected)return;
  const active=selected==="paypal", email=fields.querySelector('input[type=email]');fields.hidden=!active;
  if(email){email.disabled=!active;email.required=active;}
  const input=form.querySelector('input[name="Amount"]'), output=fields.querySelector('[data-paypal-estimate]');
  const rate=Number(form.dataset.paypalRate), value=Number(input?.value);
  if(output)output.textContent=active&&value>0&&rate>0?new Intl.NumberFormat('en-US',{minimumFractionDigits:2,maximumFractionDigits:2}).format(value*rate)+' USD':'— USD';
 }
 document.addEventListener('change', e=>{const form=e.target.closest('.ew-draft');if(form)updatePayoutForm(form);});
 document.addEventListener('input', e=>{const form=e.target.closest('.ew-draft');if(form&&e.target.name==='Amount')updatePayoutForm(form);});
 function enhance(root = document) {
  root.querySelectorAll('.ew-draft').forEach(updatePayoutForm);
  root.querySelectorAll(".ew-draft select").forEach(select=>select.dataset.nxSelect="");NX.FormControls?.enhance(root);
  root.querySelectorAll('.ew-date').forEach(e => { const value = new Date(e.dateTime); if (!Number.isNaN(value.getTime())) e.textContent = new Intl.DateTimeFormat(NX.i18n.rtl ? 'ar-JO-u-nu-latn' : 'en-GB',{timeZone:'Asia/Amman',day:'numeric',month:'short',year:'numeric'}).format(value); });
  NX.i18n.walk?.(root === document ? document.body : root);
 }
 enhance();
 if (!dialog || typeof dialog.showModal !== 'function') return;
 const open = (link, heading) => { opener = link; title.textContent = t(heading); dialog.showModal(); document.body.classList.add('ew-modal-open'); };
 dialog.querySelector('[data-ew-close]').addEventListener('click', () => { if (!submitting) dialog.close(); });
 dialog.addEventListener('cancel', event => { if (submitting) event.preventDefault(); });
 dialog.addEventListener('close', () => { generation++; request?.abort(); request=null; body.replaceChildren(); body.removeAttribute('aria-busy'); document.body.classList.remove('ew-modal-open'); opener?.focus({preventScroll:true}); });
 dialog.addEventListener('click', event => { const r=dialog.getBoundingClientRect(); if (!submitting && event.target===dialog && (event.clientX<r.left||event.clientX>r.right||event.clientY<r.top||event.clientY>r.bottom)) dialog.close(); });
 document.addEventListener('click', async event => {
  const back = event.target.closest('[data-ew-back]');
  if (back) { const flow=back.closest('[data-ew-flow]'), edit=flow?.querySelector('[data-ew-edit]'); if (!edit) return; event.preventDefault(); const heading=document.createElement('h3'); heading.textContent=t('Request a payout'); const badge=flow.querySelector('.ew-payout-stage')?.cloneNode(true); const draft=edit.content.cloneNode(true); if(badge){badge.dataset.step='1';const steps=badge.querySelectorAll('li');steps.forEach((step,i)=>step.setAttribute('aria-current',i===0?'step':'false'));}flow.replaceChildren(...(badge?[badge]:[]),heading,draft); enhance(flow); flow.querySelector('input[type=number]')?.focus(); return; }
  const link=event.target.closest('[data-ew-request],[data-ew-details]');
  if (!link || event.button!==0 || event.ctrlKey||event.metaKey||event.shiftKey||event.altKey || dialog.open) return;
  const url=new URL(link.href); if (url.origin!==location.origin) return;
  if (link.matches('[data-ew-request]')) { const template=document.getElementById('ewRequestTemplate'); if (!template) return; event.preventDefault(); body.replaceChildren(template.content.cloneNode(true)); open(link,'Request payout'); enhance(body); return; }
  if (!/^\/(?:Experts\/Wallet|Owners\/Financials)\/Details(?:\/[1-9]\d*)?$/.test(url.pathname)) return;
  event.preventDefault(); const current=++generation; request=new AbortController(); const active=request, timer=setTimeout(()=>active.abort(),10000);
  const loading=document.createElement('p'); loading.textContent=t('Loading payout details…'); body.replaceChildren(loading); body.setAttribute('aria-busy','true'); open(link,'Payout details');
  try { url.searchParams.set('partial','true'); const response=await fetch(url,{credentials:'same-origin',cache:'no-store',signal:active.signal}); if(!response.ok)throw new Error(); const html=new DOMParser().parseFromString(await response.text(),'text/html'), receipt=html.querySelector('[data-ew-receipt]'); if(!receipt)throw new Error(); if(current===generation&&dialog.open){body.replaceChildren(receipt);enhance(body);} }
  catch { if(current===generation&&dialog.open){const message=document.createElement('p');message.setAttribute('role','alert');message.textContent=t('Payout details could not be loaded. Open the page to try again.');const fallback=document.createElement('a');fallback.href=link.href;fallback.className='btn btn-primary';fallback.textContent=t('Open payout page');body.replaceChildren(message,fallback);} }
  finally { clearTimeout(timer); if(current===generation){request=null;body.removeAttribute('aria-busy');} }
 });
 document.addEventListener('submit', async event => {
  const form=event.target;
  if(form.matches('[data-ew-confirm]')) { if(submitting){event.preventDefault();return;}submitting=true;form.setAttribute('aria-busy','true');form.querySelector('button[type=submit]').disabled=true;return; }
  if(!form.matches('[data-ew-review]')||!form.closest('#ewDialogBody'))return;
  event.preventDefault();if(submitting||!form.reportValidity())return;
  const payload=new FormData(form),controls=Array.from(form.querySelectorAll('input:not([type=hidden]),select,button'));
  const disabled=controls.map(control=>control.disabled);
  submitting=true;controls.forEach(control=>control.disabled=true);form.setAttribute('aria-busy','true');
  request=new AbortController();const active=request,timer=setTimeout(()=>active.abort(),15000),current=generation;
  try { const response=await fetch(form.action,{method:'POST',body:payload,credentials:'same-origin',cache:'no-store',signal:active.signal,headers:{'X-Nexus-Partial':'payout'}});if(!response.ok&&response.status!==422)throw new Error();const html=new DOMParser().parseFromString(await response.text(),'text/html'),flow=html.querySelector('[data-ew-flow]');if(!flow)throw new Error();if(current===generation&&dialog.open){body.replaceChildren(flow);enhance(body);dialog.scrollTop=0;body.querySelector('h3')?.setAttribute('tabindex','-1');body.querySelector('h3')?.focus({preventScroll:true});} }
  catch { if(current===generation&&dialog.open){let error=form.querySelector('[role=alert]');if(!error){error=document.createElement('p');error.className='ew-notice error';error.setAttribute('role','alert');form.prepend(error);}error.textContent=t('The review could not be loaded. Your amount is still here; try again.');} }
  finally {clearTimeout(timer);submitting=false;request=null;controls.forEach((control,index)=>control.disabled=disabled[index]);form.removeAttribute('aria-busy');}
 });
 window.addEventListener('pageshow', event => {if(event.persisted)location.reload();});
});
