/* SQL owns wallet balances. This script only mounts the shared portal and enhances forms. */
if (document.body.dataset.serverPage === 'wallet') {
  document.addEventListener('DOMContentLoaded', () => {
    const NX = window.NX;
    const page = NX.Portal.init({role:'user', page:'user-wallet', title:document.body.dataset.pageTitle, sub:document.body.dataset.pageSubtitle});
    if (!page) return;
    const content = document.getElementById('walletContent');
    page.replaceChildren(...Array.from(content.childNodes)); content.remove();
    document.body.classList.add('wallet-mounted');
    // Keep the demo disclosure concise, including legacy Razor already loaded in development.
    if(page.querySelector('form input[name="Provider"]')){
      page.querySelectorAll('.mw-test-badge').forEach(badge=>{
        if(/TEST CHECKOUT|No real money/i.test(badge.textContent)){badge.textContent='SANDBOX';badge.dataset.noI18n='';}
      });
    }
    // CliQ is sandbox-only; the server already uses the default test account when alias is omitted.
    // Remove legacy markup from a still-running Razor view without touching other payment controls.
    const aliasInput=page.querySelector('#cliqAlias');
    if(aliasInput){
      const form=aliasInput.closest('form'),group=aliasInput.closest('[data-cliq-only]');
      if(group)group.remove();
      else{form?.querySelector('label[for="cliqAlias"]')?.remove();const field=aliasInput.closest('.mw-amount-field');if(field)field.remove();else aliasInput.remove();}
      form?.querySelector('.mw-simulation-note')?.remove();
    }
    // Reservation checkout: keep all real forms and links, make discount optional.
    const checkout=page.querySelector('.mw-checkout-grid.nx-payment-studio:has(.mw-discount-entry)');
    if(checkout){
      document.body.classList.add('mw-reservation-checkout');
      const ar=NX.i18n.rtl,tr=(en,a)=>ar?a:en;
      const intro=checkout.querySelector('.mw-intro'),badge=intro?.querySelector('.mw-test-badge'),nav=page.querySelector('.member-document-nav'),stepper=page.querySelector('.nx-reservation');
      if(nav&&stepper)stepper.after(nav);
      if(badge){const heading=checkout.querySelector('.mw-payment-panel .mw-panel-heading');if(heading){heading.append(badge);heading.classList.add('mw-aligned-payment-heading');}}
      const visit=intro?.querySelector('.nx-visit');
      if(visit){
        let foundDate=false,priorSpans=0;
        for(const row of [...visit.children]){
          let icon;
          if(row.tagName==='STRONG'){icon='building';row.classList.add('mw-visit-name');}
          else if(row.tagName==='TIME'){foundDate=true;icon='calendar';}
          else if(!foundDate){icon=priorSpans++===0?'pin':'desk';}
          else{icon=row.textContent.includes(':')?'clock':'layers';}
          const mark=document.createElement('span');mark.className='mw-visit-icon';mark.setAttribute('aria-hidden','true');mark.innerHTML=NX.ic(icon);
          const value=document.createElement('span');value.className='mw-visit-value';value.append(...row.childNodes);row.append(mark,value);row.classList.add('mw-visit-row');
        }
      }
      const wallet=checkout.querySelector('.mw-discount-entry'),discount=wallet.querySelector('.mw-discount-form'),links=wallet.querySelector('.mw-discount-links');
      const walletLink=links?.querySelector('a[href*="intent=pay"]'),coupons=links?.querySelector('a[href*="coupons"]'),help=wallet.querySelector(':scope > p');
      const title=wallet.querySelector('#walletDiscountTitle');
      if(title)title.textContent=tr('NEXUS wallet','\u0645\u062d\u0641\u0638\u0629 NEXUS');
      // Keep the separate wallet review reachable from Booking details, but not as a payment-method tile here.
      if(walletLink)walletLink.hidden=true;
      const walletHeading=wallet.querySelector('.mw-discount-heading');if(walletHeading)walletHeading.hidden=true;
      const separator=checkout.querySelector('.mw-method-separator');if(separator)separator.hidden=true;
      const form=checkout.querySelector('form.mw-form');
      const methods=form?.querySelector('.mw-methods');
      const panel=checkout.querySelector('.mw-payment-panel');
      if(methods&&panel){
        panel.querySelector('.mw-panel-heading p')?.setAttribute('hidden','');
        panel.append(wallet);
        const cta=form.querySelector('button[type="submit"]');
        if(cta){
          // Put optional discount before the checkout action, outside the provider form.
          form.after(wallet);
          const price=form.querySelector('.mb-price-lines');
          if(price&&checkout.querySelector('.mw-order-total'))price.classList.add('mw-duplicate-total');
        }
      }
      if(discount){
        const details=document.createElement('details');details.className='mw-coupon-collapse';const summary=document.createElement('summary');summary.textContent=tr('Have a discount code?','\u0647\u0644 \u0644\u062f\u064a\u0643 \u0631\u0645\u0632 \u062e\u0635\u0645\u061f');details.append(summary);
        if(help){help.textContent=tr('Discount review uses your internal account balance.','\u0645\u0631\u0627\u062c\u0639\u0629 \u0627\u0644\u062e\u0635\u0645 \u062a\u0633\u062a\u062e\u062f\u0645 \u0631\u0635\u064a\u062f \u062d\u0633\u0627\u0628\u0643 \u0627\u0644\u062f\u0627\u062e\u0644\u064a.');details.append(help);}details.append(discount);if(coupons)details.append(coupons);wallet.append(details);
        if(links&&!links.children.length)links.hidden=true;
      }
    }
    const paypalPage=page.querySelector('.nx-paypal-checkout:not(.nx-provider-completed)');
    if(paypalPage){
      document.body.classList.add('mw-paypal-compact');
      const ar=NX.i18n.rtl,tr=(en,a)=>ar?a:en;
      const panel=paypalPage.querySelector(':scope > .dpay-panel'),summary=paypalPage.querySelector('.dpay-summary');
      const reservation=page.querySelector('.member-document-nav a[href*="/Bookings/Details"]');
      if(panel&&summary){
        const heading=summary.querySelector('h2');
        if(reservation&&heading)heading.textContent=tr('Reservation payment review','\u0645\u0631\u0627\u062c\u0639\u0629 \u062f\u0641\u0639 \u0627\u0644\u062d\u062c\u0632');
        const row=summary.querySelector('.mw-summary > div:first-child dt');if(reservation&&row)row.textContent=tr('Amount credited (JOD)','\u0627\u0644\u0645\u0628\u0644\u063a \u0627\u0644\u0645\u0636\u0627\u0641 \u0628\u0627\u0644\u062f\u064a\u0646\u0627\u0631');
        const copy=[...panel.querySelectorAll(':scope > p:not(.mb-footnote):not([role])')];
        if(copy[0]){copy[0].textContent=tr('PayPal keeps your payment details secure.','يحافظ PayPal على أمان بيانات الدفع.');copy[0].dataset.noI18n='';}
        if(reservation&&copy[1]){copy[1].textContent=tr('Pay with PayPal, then return to confirm your reservation.','ادفع عبر PayPal، ثم عُد لتأكيد حجزك.');copy[1].dataset.noI18n='';copy[1].classList.add('nx-paypal-next-step');}
        const brand=document.createElement('div');brand.className='nx-paypal-nexus-brand';brand.innerHTML='<img src="/assets/nexus-portal-mark.svg" alt=""><b>NEXUS</b>';
        const badge=panel.querySelector('.mw-test-badge');if(badge)brand.append(badge);panel.prepend(brand);
        const check=panel.querySelector('.nx-paypal-check-form'),foot=panel.querySelector(':scope > .mb-footnote');
        const notice=page.querySelector(':scope > .mb-notice[role="alert"]');
        if(notice){
          if(/Start PayPal checkout first/i.test(notice.textContent)){
            notice.textContent=tr('Start with the PayPal button below. No payment has been started.','ابدأ من زر PayPal أدناه. لم تبدأ عملية الدفع بعد.');
            notice.dataset.noI18n='';
          }
          notice.classList.add('nx-paypal-inline-notice');
          const sdk=panel.querySelector('#nxPayPalCheckout');if(sdk)sdk.before(notice);else panel.append(notice);
        }
        if(check){
          const recovery=document.createElement('details');recovery.className='nx-paypal-recovery';
          const label=document.createElement('summary');label.textContent=tr('Already tried paying?','هل حاولت الدفع سابقًا؟');label.dataset.noI18n='';
          check.before(recovery);recovery.append(label);
          if(foot){foot.textContent=tr('If you closed PayPal or lost connection, check the previous payment before retrying.','إذا أغلقت PayPal أو انقطع الاتصال، تحقق من العملية السابقة قبل المحاولة مجددًا.');foot.dataset.noI18n='';recovery.append(foot);}
          recovery.append(check);
        }
        const fine=[...summary.querySelectorAll(':scope > p,:scope > small')];
        if(fine.length){
          const facts=document.createElement('details');facts.className='nx-paypal-extra';const label=document.createElement('summary');label.textContent=tr('Conversion & transaction details','\u062a\u0641\u0627\u0635\u064a\u0644 \u0627\u0644\u062a\u062d\u0648\u064a\u0644 \u0648\u0627\u0644\u0645\u0639\u0627\u0645\u0644\u0629');facts.append(label,...fine);summary.append(facts);
        }
      }
    }
    // The secure PayPal SDK stays intact inside one native dialog. Closing is not cancellation.
    if(paypalPage&&typeof HTMLDialogElement!=='undefined'){
      const ar=NX.i18n.rtl,tr=(en,a)=>ar?a:en;
      const modal=document.createElement('dialog');modal.id='nxPayPalWindow';modal.className='nx-paypal-window';modal.setAttribute('aria-labelledby','nxPayPalWindowTitle');
      const head=document.createElement('header');head.className='nx-paypal-window-head';
      const title=document.createElement('h2');title.id='nxPayPalWindowTitle';title.textContent=tr('PayPal checkout','\u0627\u0644\u062f\u0641\u0639 \u0639\u0628\u0631 PayPal');
      const close=document.createElement('button');close.type='button';close.className='nx-paypal-window-close';close.setAttribute('aria-label',tr('Close checkout','\u0625\u063a\u0644\u0627\u0642 \u0646\u0627\u0641\u0630\u0629 \u0627\u0644\u062f\u0641\u0639'));close.textContent='\u00d7';head.append(title,close);
      // Closing the payment sheet returns to the original reservation. No payment is cancelled.
      const back=page.querySelector('.member-document-nav a.nx-pay-back')||page.querySelector('.member-document-nav a[href]');
      const backHref=back?.href||'/Users/Bookings';
      paypalPage.before(modal);modal.append(head,paypalPage);
      function open(){try{modal.showModal();title.tabIndex=-1;title.focus({preventScroll:true});}catch(_){modal.before(paypalPage);modal.remove();}}
      close.addEventListener('click',()=>modal.close());
      modal.addEventListener('close',()=>{location.assign(backHref);});
      // History navigation may restore the existing checkout without running DOMContentLoaded again.
      window.addEventListener('pageshow',event=>{if(event.persisted&&modal.isConnected&&!modal.open)open();});
      open();
    }
    // Wallet homepage: only existing history sections; no changes to money, checkout or account state.
    if(page.querySelector('.mw-overview')){
      const sections=[...page.querySelectorAll(':scope > .mw-ledger')],ar=NX.i18n.rtl,tr=(en,a)=>ar?a:en;
      // Align already-rendered Razor markup during a running development session.
      // Only normalize section chrome; the actual simulated mode and references stay explicit.
      const oldHistory=sections.find(s=>s.querySelector('table.mw-payments') || /Recent test payments|\u0622\u062e\u0631 \u0627\u0644\u0645\u062f\u0641\u0648\u0639\u0627\u062a \u0627\u0644\u062a\u062c\u0631\u064a\u0628\u064a\u0629/.test(s.querySelector('h2')?.textContent||''));
      if(oldHistory){
        const label=tr('Payment history','\u0633\u062c\u0644 \u0627\u0644\u0645\u062f\u0641\u0648\u0639\u0627\u062a');
        oldHistory.querySelector('h2').textContent=label;
        const region=oldHistory.querySelector('.mw-table-wrap');if(region)region.setAttribute('aria-label',label);
        const caption=oldHistory.querySelector('caption');if(caption)caption.textContent=label;
        const hint=oldHistory.querySelector('header p');if(hint)hint.textContent=NX.i18n.t('Test payment records only. Pending checkouts expire after 10 minutes.');
      }
      if(sections.length>1){
        const tabs=document.createElement('div');tabs.className='mw-history-tabs';tabs.setAttribute('role','tablist');tabs.setAttribute('aria-label',tr('Payment history','\u0633\u062c\u0644 \u0627\u0644\u062f\u0641\u0639'));
        const buttons=sections.map((section,i)=>{
          section.id='mw-history-panel-'+i;section.setAttribute('role','tabpanel');
          const btn=document.createElement('button');btn.type='button';btn.id='mw-history-tab-'+i;btn.setAttribute('role','tab');btn.setAttribute('aria-controls',section.id);section.setAttribute('aria-labelledby',btn.id);
          btn.textContent=section.querySelector('h2')?.textContent.trim()||tr('History','\u0627\u0644\u0633\u062c\u0644');
          tabs.append(btn);return btn;
        });
        function select(index,focus=false){buttons.forEach((btn,i)=>{btn.setAttribute('aria-selected',String(i===index));btn.tabIndex=i===index?0:-1;sections[i].hidden=i!==index;});if(focus)buttons[index].focus();}
        buttons.forEach((btn,i)=>{btn.addEventListener('click',()=>select(i));btn.addEventListener('keydown',e=>{let n=i;if(e.key==='ArrowRight')n=(i+(ar?-1:1)+buttons.length)%buttons.length;else if(e.key==='ArrowLeft')n=(i+(ar?1:-1)+buttons.length)%buttons.length;else if(e.key==='Home')n=0;else if(e.key==='End')n=buttons.length-1;else return;e.preventDefault();select(n,true);});});
        sections[0].before(tabs);select(0);
      }
      sections.forEach(section=>{
        const table=section.querySelector('table'),wrap=section.querySelector('.mw-table-wrap');if(!table||!wrap)return;
        const heads=[...table.querySelectorAll('thead th')].map(th=>th.querySelector('span')?.textContent.trim()||th.textContent.trim());
        table.classList.add('mw-mobile-ledger');
        const rows=[...table.querySelectorAll('tbody tr')];rows.forEach(row=>[...row.cells].forEach((td,i)=>td.dataset.walletLabel=heads[i]||''));
        if(!rows.length)return;
        // Five rows at a time, retaining the authorized MVC links for older server pages.
        const serverNav=section.querySelector('.mb-pagination'),serverLinks=[...(serverNav?.querySelectorAll('a[href]')||[])];
        const serverPage=serverNav?Number(serverNav.querySelector('b')?.textContent)||1:1;
        const serverPrevious=serverLinks.find(a=>Number(new URL(a.href,location.href).searchParams.get('page'))<serverPage);
        const serverNext=serverLinks.find(a=>Number(new URL(a.href,location.href).searchParams.get('page'))>serverPage);
        if(serverNav)serverNav.hidden=true;
        const pageSize=5,initialLast=!!serverNav&&location.hash==='#wallet-last-page';
        let current=initialLast?Math.max(0,Math.ceil(rows.length/pageSize)-1):0;
        const bar=document.createElement('div');bar.className='mw-history-search';
        const field=document.createElement('div');field.className='mw-history-search-field';field.innerHTML=NX.ic('search');
        const input=document.createElement('input');input.type='search';input.autocomplete='off';input.placeholder=tr('Search transactions','ابحث عن عملية');input.setAttribute('aria-label',input.placeholder);field.append(input);
        const count=document.createElement('span');count.className='mw-history-search-status';count.setAttribute('role','status');
        const empty=document.createElement('p');empty.className='mw-history-empty';empty.textContent=tr('No matching transactions on this page.','لا توجد عمليات مطابقة في هذه الصفحة.');empty.hidden=true;
        const nav=document.createElement('nav');nav.className='mw-page-controls';nav.setAttribute('aria-label',tr('Transaction pages','صفحات العمليات'));
        const prev=document.createElement('button'),next=document.createElement('button'),status=document.createElement('span');
        prev.type=next.type='button';prev.className=next.className='mw-page-button';status.className='mw-page-number';
        prev.textContent=tr('Previous','السابق');next.textContent=tr('Next','التالي');status.setAttribute('aria-live','polite');nav.append(prev,status,next);
        function filter(){
          const q=input.value.trim().toLocaleLowerCase(),matches=rows.filter(row=>!q||row.textContent.toLocaleLowerCase().includes(q));
          const pages=Math.max(1,Math.ceil(matches.length/pageSize));current=Math.max(0,Math.min(current,pages-1));
          const first=current*pageSize,last=Math.min(first+pageSize,matches.length),visible=new Set(matches.slice(first,last));
          rows.forEach(row=>row.hidden=!visible.has(row));
          count.textContent=matches.length?(ar?(first+1)+'–'+last+' من '+matches.length:'Showing '+(first+1)+'–'+last+' of '+matches.length):tr('0 results','0 نتائج');
          empty.hidden=matches.length!==0;wrap.hidden=matches.length===0;
          const pageNo=(q?0:serverNav?(serverPage-1)*3:0)+current+1;
          const more=!!serverNext&&!q,knownTotal=(q?0:serverNav?(serverPage-1)*3:0)+pages;
          status.textContent=tr('Page ','صفحة ')+pageNo+(more?'':tr(' of ',' من ')+knownTotal);
          prev.disabled=current===0&&(!serverPrevious||!!q);next.disabled=current===pages-1&&(!serverNext||!!q);
          nav.hidden=matches.length===0;
          return pages;
        }
        prev.addEventListener('click',()=>{if(current>0){current--;filter()}else if(serverPrevious&&!input.value.trim()){const u=new URL(serverPrevious.href);u.hash='wallet-last-page';location.assign(u.href)}});
        next.addEventListener('click',()=>{if(current+1<filter()){current++;filter()}else if(serverNext&&!input.value.trim())location.assign(serverNext.href)});
        input.addEventListener('input',()=>{current=0;filter()});input.addEventListener('keydown',e=>{if(e.key==='Escape'&&input.value){input.value='';current=0;filter();}});
        bar.append(field,count);wrap.before(bar);wrap.after(empty,nav);filter();

      });
    }

    const locale = NX.i18n.rtl ? 'ar-JO-u-nu-latn' : 'en-GB';
    const formatDates = root => root.querySelectorAll('.mb-timestamp').forEach(element => {
      element.textContent = new Intl.DateTimeFormat(locale, {
        timeZone: 'Asia/Amman', dateStyle: 'short', timeStyle: 'short', hour12: false
      }).format(new Date(element.dateTime));
    });
    const formatWalletDates = root => root.querySelectorAll('.mw-date-time').forEach(element => {
      const date=new Date(element.dateTime); if(Number.isNaN(date.getTime()))return;
      element.querySelector('.mw-date').textContent=new Intl.DateTimeFormat(locale,{timeZone:'Asia/Amman',day:'2-digit',month:'short',year:'numeric'}).format(date);
      element.querySelector('.mw-time').textContent=new Intl.DateTimeFormat(locale,{timeZone:'Asia/Amman',hour:'2-digit',minute:'2-digit',hourCycle:'h23'}).format(date);
    });
    formatDates(document);formatWalletDates(document);

    // Native dialog provides keyboard focus trapping and Escape-to-close.
    const dialog = document.getElementById('mwReceiptDialog');
    const receiptBody = document.getElementById('mwReceiptBody');
    const printButton = dialog.querySelector('.mw-print');
    let receiptRequest = null;
    let receiptOpener = null;

    const openDialog = opener => {
      receiptOpener = opener;
      printButton.hidden = true;
      receiptBody.replaceChildren();
      dialog.showModal();
      document.body.classList.add('mw-dialog-open');
    };
    const showReceipt = template => {
      receiptBody.replaceChildren(template.content.cloneNode(true));
      formatDates(receiptBody);formatWalletDates(receiptBody);
      NX.i18n.walk?.(receiptBody);
      receiptBody.removeAttribute('aria-busy');
      printButton.hidden = false;
    };
    dialog.querySelectorAll('[data-close-payment-receipt]').forEach(button => {
      button.addEventListener('click', () => dialog.close());
    });
    dialog.addEventListener('close', () => {
      receiptRequest?.abort();
      document.body.classList.remove('mw-dialog-open');
      receiptBody.removeAttribute('aria-busy');
      receiptOpener?.focus({preventScroll: true});
    });
    dialog.addEventListener('click', event => {
      const rect = dialog.getBoundingClientRect();
      if (event.target === dialog && (event.clientX < rect.left || event.clientX > rect.right ||
          event.clientY < rect.top || event.clientY > rect.bottom)) dialog.close();
    });
    printButton.addEventListener('click', () => window.print());

    document.addEventListener('click', async event => {
      if (event.defaultPrevented || event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
      const opener = event.target.closest('[data-open-payment-receipt], a[data-payment-preview]');
      if (!opener || dialog.open) return;
      const localTemplate = document.getElementById('mw-receipt-template');
      if (opener.hasAttribute('data-open-payment-receipt')) {
        if (!localTemplate) return;
        openDialog(opener);
        showReceipt(localTemplate);
        return;
      }

      // Fetch the existing authorized MVC page. No payment or database changes happen here.
      const url = new URL(opener.href, location.href);
      if (url.origin !== location.origin) return;
      event.preventDefault();
      openDialog(opener);
      const loading = document.createElement('p');
      loading.textContent = NX.i18n.t('Loading payment details…');
      receiptBody.append(loading);
      receiptBody.setAttribute('aria-busy', 'true');
      receiptRequest = new AbortController();
      const request = receiptRequest;
      const timeout = setTimeout(() => request.abort(), 15000);
      try {
        const response = await fetch(url, {credentials: 'same-origin', cache: 'no-store', signal: request.signal});
        if (!response.ok) throw new Error('Payment details unavailable');
        const html = new DOMParser().parseFromString(await response.text(), 'text/html');
        const template = html.getElementById('mw-receipt-template');
        if (!template || !template.content.querySelector('[data-payment-receipt]')) throw new Error('No receipt');
        if (dialog.open && receiptRequest === request) showReceipt(template);
      } catch {
        if (!dialog.open || receiptRequest !== request) return;
        const message = document.createElement('p');
        message.textContent = NX.i18n.t("We couldn't load this receipt. Open the payment page to try again.");
        const fallback = document.createElement('a');
        fallback.href = url.href;
        fallback.className = 'btn btn-secondary';
        fallback.textContent = NX.i18n.t('Open payment page');
        receiptBody.replaceChildren(message, fallback);
        receiptBody.removeAttribute('aria-busy');
      } finally {
        clearTimeout(timeout);
      }
    });
    document.querySelectorAll('.mw-form').forEach(form => {
      let submitting = false;
      form.addEventListener('submit', event => {
        if (submitting) { event.preventDefault(); return; }
        submitting = true; form.setAttribute('aria-busy','true');
        const button = form.querySelector('button[type=submit]'); button.disabled = true;
        const label = button.querySelector('span') || button; label.textContent = NX.i18n.t('Processing…');
      });
    });
    window.addEventListener('pageshow', event => { if(event.persisted) location.reload(); });
  });
} else {
/* NEXUS — user: wallet & invoices */
document.addEventListener("DOMContentLoaded", () => {
  const NX = window.NX;
  const pg = NX.Portal.init({
    role: "user",
    page: "user-wallet",
    title: "Wallet & invoices",
    sub: "Balance, transactions and invoices.",
  });
  if (pg) NX.Wallet.mount(pg);
});

}
