/* SQL owns wallet balances. This script only mounts the shared portal and enhances forms. */
if (document.body.dataset.serverPage === 'wallet') {
  document.addEventListener('DOMContentLoaded', () => {
    const NX = window.NX;
    const page = NX.Portal.init({role:'user', page:'user-wallet', title:document.body.dataset.pageTitle, sub:document.body.dataset.pageSubtitle});
    if (!page) return;
    const content = document.getElementById('walletContent');
    page.replaceChildren(...Array.from(content.childNodes)); content.remove();
    document.body.classList.add('wallet-mounted');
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
        const hint=oldHistory.querySelector('header p');if(hint)hint.textContent=NX.i18n.t('Simulated payments only. Pending checkouts expire after 10 minutes.');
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
