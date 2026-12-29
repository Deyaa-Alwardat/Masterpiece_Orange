(() => {
  'use strict';
  const init = () => {
    // Present the current CliQ request without initiating, cancelling or verifying it.
    const cliq=document.querySelector('.nx-cliq-checkout');
    const cliqGrid=cliq?.querySelector('.dpay-grid:not(.nx-provider-completed)');
    if(cliqGrid?.querySelector('form[data-jopacc-confirm]')&&typeof HTMLDialogElement!=='undefined'&&!cliq.querySelector('#nxCliqWindow')){
      const ar=document.documentElement.lang==='ar',tr=(en,a)=>ar?a:en;
      const modal=document.createElement('dialog');modal.id='nxCliqWindow';modal.className='nx-cliq-window';modal.setAttribute('aria-labelledby','nxCliqWindowTitle');
      const head=document.createElement('header');head.className='nx-cliq-window-head';
      const brand=document.createElement('span');brand.className='nx-cliq-window-brand';brand.innerHTML='<img src="/assets/nexus-portal-mark.svg" alt=""><b>NEXUS</b>';
      const title=document.createElement('h2');title.id='nxCliqWindowTitle';title.textContent=tr('CliQ checkout','\u0627\u0644\u062f\u0641\u0639 \u0639\u0628\u0631 CliQ');
      const close=document.createElement('button');close.type='button';close.className='nx-cliq-window-close';close.setAttribute('aria-label',tr('Close checkout','\u0625\u063a\u0644\u0627\u0642 \u0646\u0627\u0641\u0630\u0629 \u0627\u0644\u062f\u0641\u0639'));close.textContent='\u00d7';head.append(brand,title,close);
      // Dismissal returns to the existing booking/invoice, never confirms or cancels payment.
      const back=cliq.querySelector('.nx-pay-back')||cliq.querySelector('nav a[href]');
      const backHref=back?.href||'/Users/Bookings';
      cliqGrid.before(modal);modal.append(head,cliqGrid);
      function open(){try{modal.showModal();title.tabIndex=-1;title.focus({preventScroll:true});}catch(_){modal.before(cliqGrid);modal.remove();}}
      close.addEventListener('click',()=>modal.close());
      modal.addEventListener('close',()=>location.assign(backHref));
      window.addEventListener('pageshow',event=>{if(event.persisted&&modal.isConnected&&!modal.open)open();});
      open();
    }
    // Company PayPal: keep the original SDK host and verification form in the same window.
    const companyPayPal=document.querySelector('.cic-paypal-compact:not(.nx-provider-completed)');
    if(companyPayPal?.querySelector('#nxPayPalCheckout')&&typeof HTMLDialogElement!=='undefined'){
      const ar=document.documentElement.lang==='ar',tr=(en,a)=>ar?a:en;
      const modal=document.createElement('dialog');modal.id='nxCompanyPayPalWindow';modal.className='nx-paypal-window nx-company-paypal-window';document.body.classList.add('mw-paypal-compact');modal.setAttribute('aria-labelledby','nxCompanyPayPalTitle');
      const head=document.createElement('header');head.className='nx-cliq-window-head';
      const brand=document.createElement('span');brand.className='nx-cliq-window-brand';brand.innerHTML='<img src="/assets/nexus-portal-mark.svg" alt=""><b>NEXUS</b>';
      const title=document.createElement('h2');title.id='nxCompanyPayPalTitle';head.className='nx-paypal-window-head';title.textContent=tr('PayPal checkout','\u0627\u0644\u062f\u0641\u0639 \u0639\u0628\u0631 PayPal');
      const close=document.createElement('button');close.type='button';close.className='nx-paypal-window-close';close.setAttribute('aria-label',tr('Close checkout','\u0625\u063a\u0644\u0627\u0642 \u0646\u0627\u0641\u0630\u0629 \u0627\u0644\u062f\u0641\u0639'));close.textContent='\u00d7';head.append(title,close);const methodPanel=companyPayPal.querySelector('.cic-paypal-method');if(methodPanel){brand.className='nx-paypal-nexus-brand';methodPanel.prepend(brand);}
      const changeForm=document.querySelector('.nx-pay-back-form[data-unstarted-checkout="true"]');
      if(changeForm&&methodPanel){const switchBtn=document.createElement('button');switchBtn.type='button';switchBtn.className='btn btn-secondary nx-company-switch-method';switchBtn.textContent=tr('Change payment method','\u062a\u063a\u064a\u064a\u0631 \u0637\u0631\u064a\u0642\u0629 \u0627\u0644\u062f\u0641\u0639');switchBtn.addEventListener('click',()=>{switchBtn.disabled=true;changeForm.requestSubmit();});methodPanel.append(switchBtn);}
      const resume=document.createElement('section');resume.className='nx-cliq-resume';resume.hidden=true;
      const text=document.createElement('p');text.textContent=tr('Payment is not confirmed by closing this window. Reopen to continue or check the existing payment.','\u0625\u063a\u0644\u0627\u0642 \u0627\u0644\u0646\u0627\u0641\u0630\u0629 \u0644\u0627 \u064a\u0624\u0643\u062f \u0627\u0644\u062f\u0641\u0639.');
      const reopen=document.createElement('button');reopen.type='button';reopen.className='btn btn-primary';reopen.textContent=tr('Reopen PayPal checkout','\u0625\u0639\u0627\u062f\u0629 \u0641\u062a\u062d PayPal');resume.append(text,reopen);
      companyPayPal.before(resume,modal);modal.append(head,companyPayPal);
      const open=()=>{try{modal.showModal();resume.hidden=true;close.focus({preventScroll:true});}catch(_){resume.before(companyPayPal);modal.remove();resume.remove();}};
      close.addEventListener('click',()=>modal.close());reopen.addEventListener('click',open);modal.addEventListener('close',()=>{resume.hidden=false;reopen.focus({preventScroll:true});});open();
    }
    // Motion is presentation only. This element is rendered by the server ONLY
    // when the existing provider/payment status already indicates success.
    document.querySelectorAll('[data-nx-receipt-motion]').forEach(region => {
      const animation = region.querySelector('[data-nx-receipt-animation]');
      const final = region.querySelector('[data-nx-receipt-final]');
      const skip = region.querySelector('[data-nx-receipt-skip]');
      const print = region.querySelector('[data-nx-print]');
      // Completed PayPal checkout stays inside a receipt window, including the real next step.
      const completed=region.nextElementSibling;
      const paypal=completed?.matches('.nx-paypal-checkout.nx-provider-completed');
      const cliqReceipt=completed?.matches('.dpay-grid.nx-provider-completed')&&!!region.closest('.nx-cliq-checkout');
      const nav=region.previousElementSibling;
      const pdf=paypal&&(nav?.querySelector('a.nx-invoice-file')||region.parentElement?.querySelector('nav.company-payment-back a.nx-invoice-file'));
      const ar=document.documentElement.lang==='ar',tr=(en,a)=>ar?a:en;
      let cliqReturnUrl;
      if (cliqReceipt) {
        region.classList.add('nx-cliq-receipt');
        completed.classList.add('nx-cliq-receipt-actions');
        // Older running builds still render the wallet shortcut in the verified receipt.
        completed.querySelectorAll('a.btn-ghost[href]').forEach(link => {
          if (/^\/Users\/Wallet\/?$/i.test(link.pathname)) link.remove();
        });
        const next = completed.querySelector('a.btn-primary[href]');
        const back = region.closest('.nx-cliq-checkout').querySelector('a.nx-pay-back[href]');
        cliqReturnUrl = (next ?? back)?.href;
        if (next && /^\/Users\/Bookings\/Details(?:\/|$)/i.test(next.pathname)) {
          next.textContent = tr('Back to booking', 'العودة إلى الحجز');
          next.dataset.noI18n = '';
        }
      }
      if((paypal||cliqReceipt)&&typeof HTMLDialogElement!=='undefined'){
        const modal=document.createElement('dialog');modal.id='nxVerifiedReceiptWindow';modal.className='nx-verified-receipt-window';modal.setAttribute('aria-labelledby','nxVerifiedReceiptTitle');
        if (cliqReceipt) modal.classList.add('nx-cliq-receipt-window');
        const head=document.createElement('header');head.className='nx-cliq-window-head';
        const brand=document.createElement('span');brand.className='nx-cliq-window-brand';brand.innerHTML='<img src="/assets/nexus-portal-mark.svg" alt=""><b>NEXUS</b>';
        const title=document.createElement('h2');title.id='nxVerifiedReceiptTitle';title.textContent=tr('Payment receipt','\u0625\u064a\u0635\u0627\u0644 \u0627\u0644\u062f\u0641\u0639');
        const close=document.createElement('button');close.type='button';close.className='nx-cliq-window-close';close.textContent='\u00d7';close.setAttribute('aria-label',tr('Close receipt','\u0625\u063a\u0644\u0627\u0642 \u0627\u0644\u0625\u064a\u0635\u0627\u0644'));head.append(brand,title,close);
        region.before(modal);modal.append(head,region,completed);
        if(pdf){region.querySelector('.nx-receipt-document-head')?.append(pdf);pdf.classList.add('nx-receipt-download');}
        const restoreInline = () => {
          modal.before(region, completed);
          modal.remove();
        };
        close.addEventListener('click', () => modal.close());
        if (cliqReceipt) {
          modal.addEventListener('close', () => {
            if (cliqReturnUrl) location.replace(cliqReturnUrl);
            else restoreInline();
          });
          try {
            modal.showModal();
            close.focus({preventScroll:true});
          } catch (_) {
            restoreInline();
          }
        } else {
          const resume = document.createElement('section');
          resume.className = 'nx-cliq-resume';
          resume.hidden = true;
          const reopen = document.createElement('button');
          reopen.type = 'button';
          reopen.className = 'btn btn-primary';
          reopen.textContent = tr('View payment receipt','عرض إيصال الدفع');
          resume.append(reopen);
          modal.before(resume);
          const show = () => {
            try {
              modal.showModal();
              resume.hidden = true;
              close.focus({preventScroll:true});
            } catch (_) {
              restoreInline();
              resume.remove();
            }
          };
          reopen.addEventListener('click', show);
          modal.addEventListener('close', () => {
            resume.hidden = false;
            reopen.focus({preventScroll:true});
          });
          show();
        }
      }
      if (print) {
        print.hidden = !!pdf && !completed?.classList.contains('cic-paypal-compact');
        print.addEventListener('click', () => window.print());
      }
      if (!animation || !final || !skip || window.matchMedia('(prefers-reduced-motion: reduce)').matches) return;
      // Do not replay on reload; never store card/account details in browser storage.
      const key = 'nx-receipt-motion:' + region.dataset.nxReceiptKey;
      try { if (sessionStorage.getItem(key)) return; sessionStorage.setItem(key, '1'); } catch { /* storage may be disabled */ }
      let timer;
      const motion = window.matchMedia('(prefers-reduced-motion: reduce)');
      const finish = () => {
        clearTimeout(timer);
        motion.removeEventListener('change', finish);
        window.removeEventListener('beforeprint', finish);
        const hadFocus = animation.contains(document.activeElement);
        animation.hidden = true; animation.setAttribute('aria-hidden','true');
        skip.tabIndex = -1;
        final.hidden = false;
        region.classList.remove('nx-receipt-playing');
        if (hadFocus) { final.tabIndex = -1; final.focus({preventScroll:true}); }
      };
      skip.addEventListener('click', finish, {once:true});
      animation.hidden = false; animation.removeAttribute('aria-hidden'); skip.tabIndex = 0;
      final.hidden = true;
      region.classList.add('nx-receipt-playing');
      requestAnimationFrame(() => requestAnimationFrame(() => region.classList.add('nx-paper-emerge')));
      motion.addEventListener('change', finish);
      window.addEventListener('beforeprint', finish);
      timer = window.setTimeout(finish, 5000);
    });
  };
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init);
  else init();
})();
