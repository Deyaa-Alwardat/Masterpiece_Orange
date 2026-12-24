// SQL-backed MVC page. JavaScript only arranges the page and opens expert previews.
document.addEventListener('DOMContentLoaded', () => {
    const NX = window.NX;
    // Older full-page consultation links return to the one public directory.
    if(document.querySelector('#matchingContent > .mt-expert')){
      const params=new URLSearchParams(location.search),id=params.get('id');
      if(/^\d+$/.test(id||'')){const dest=new URL('/Home/Experts',location.origin);dest.searchParams.set('expert',id);if(params.get('offer'))dest.searchParams.set('offer',params.get('offer'));if(params.get('lang'))dest.searchParams.set('lang',params.get('lang'));location.replace(dest.href);return;}
    }
    const fullBooking=!!document.querySelector('#matchingContent > .mt-expert');const isAr=document.documentElement.lang==='ar'||document.documentElement.dir==='rtl';const page = NX.Portal.init({role: 'company', page: 'company-experts', title: fullBooking?(isAr?'حجز جلسة خبير':'Book an expert session'):'Expert matching', sub: fullBooking?(isAr?'اختاري الموعد وراجعي سعر الجلسة.':'Choose an available time and review the session total.'):'Tell us what you need. Find an expert to move forward.'});
    const content = document.getElementById('matchingContent');
    if (!page || !content) return;
    page.replaceChildren(...Array.from(content.childNodes));
    content.remove(); if(fullBooking&&isAr){const back=page.querySelector('a[href="/Home/Experts"]');if(back)back.textContent='الرجوع إلى الخبراء';}

    document.addEventListener('submit', event => {
        if (!event.target.matches('#matchForm,.mt-request')) return;
        const button = event.target.querySelector('button[type=submit]');
        if (!button) return;
        if (button.disabled) { event.preventDefault(); return; }
        button.disabled = true;
        (button.querySelector('span') || button).textContent = NX.i18n.t('Please wait…');
    });
    document.querySelectorAll('.mt-time').forEach(element => {
        const date = new Date(element.dateTime);
        if (!Number.isNaN(date.getTime())) element.textContent = new Intl.DateTimeFormat(NX.i18n.rtl ? 'ar-JO-u-nu-latn' : 'en-GB', {timeZone: 'Asia/Amman', dateStyle: 'medium'}).format(date);
    });
    window.addEventListener('pageshow', event => { if (event.persisted) location.reload(); });

    const dialog = document.getElementById('expertDialog');
    const body = document.getElementById('expertDialogBody');
    if (!dialog?.showModal || !body) return; // Older browsers keep the normal MVC link.
    let opener = null, request = null;
    document.getElementById('expertClose').addEventListener('click', () => dialog.close());
    dialog.addEventListener('close', () => {
        document.body.classList.remove('mt-dialog-open');
        request?.abort(); request = null;
        body.replaceChildren(); body.removeAttribute('aria-busy');
        opener?.focus({preventScroll: true});
    });
    document.addEventListener('click', async event => {
        const link = event.target.closest('[data-expert-preview]');
        if (!link || event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
        const url = new URL(link.href);
        if (url.origin !== location.origin || !url.pathname.startsWith('/Companies/Experts/Expert')) return;
        event.preventDefault();
        if (dialog.open) return;
        opener = link;
        request?.abort(); request = new AbortController();
        const current = request, timer = setTimeout(() => current.abort(), 15000);
        body.textContent = NX.i18n.t('Loading expert details…');
        body.setAttribute('aria-busy', 'true');
        dialog.showModal(); document.body.classList.add('mt-dialog-open');
        try {
            const response = await fetch(url, {credentials: 'same-origin', cache: 'no-store', signal: current.signal});
            if (!response.ok) throw new Error('Preview unavailable');
            const html = new DOMParser().parseFromString(await response.text(), 'text/html');
            const expert = html.querySelector('.mt-expert');
            if (!expert) throw new Error('Preview unavailable');
            if (dialog.open && request === current) { body.replaceChildren(expert); NX.i18n.walk?.(body); }
        } catch {
            if (dialog.open && request === current) body.textContent = NX.i18n.t('This expert is unavailable right now. Close this window and refresh your matches.');
        } finally {
            clearTimeout(timer);
            if (request === current) body.removeAttribute('aria-busy');
        }
    });
});

/* Give the Company expert booking page a real two-column booking workspace. */
document.addEventListener('DOMContentLoaded', () => {
 if(document.body.dataset.serverPage!=='company-experts')return;
 const ar=document.documentElement.lang==='ar'||document.documentElement.dir==='rtl';
 const tr=(en,arabic)=>ar?arabic:en;
 const div=(cls)=>{const n=document.createElement('div');n.className=cls;return n;};
 function enhance(expert){
   if(!expert||expert.dataset.ceArranged)return;
   const children=[...expert.children],price=expert.querySelector(':scope > dl'),headings=children.filter(n=>n.tagName==='H3');
   const requestTitle=headings[1],profileTitle=headings[0],promo=expert.querySelector('#companyExpertOffer')?.form;
   if(!price||!requestTitle||!profileTitle||!promo)return;
   const save=children.find(n=>n.tagName==='FORM'&&n.querySelector('input[name="kind"][value="experts"]'));
   expert.dataset.ceArranged='true';
   const header=div('ce-expert-profile'),info=div('ce-expert-info'),actions=div('ce-profile-actions');
   const grid=div('ce-book-grid'),summary=div('ce-price-panel'),booking=div('ce-book-panel');
   const sumTitle=document.createElement('h3');sumTitle.textContent=tr('Price summary','ملخص السعر');sumTitle.setAttribute('data-no-i18n','');
   const discountRows=price.querySelectorAll(':scope > div');
   if(discountRows.length>3)discountRows[discountRows.length-2]?.classList.add('ce-discount-row');
   price.classList.add('ce-price-table');promo.classList.add('ce-promo-form');
   if(save){save.classList.add('ce-save-form');actions.append(save);}
   for(const child of children){
      if(child===price||child===save||child===promo||child===requestTitle)continue;
      if(children.indexOf(child)<children.indexOf(price))info.append(child);
   }
   header.append(info,actions);
   summary.append(sumTitle,price,promo);
   const promoError=children.find(n=>n.getAttribute('role')==='alert'&&n.classList.contains('mb-notice'));
   if(promoError)summary.append(promoError);
   for(const child of children.slice(children.indexOf(requestTitle))){
      if(child===promoError||child===price||child===promo||child===save)continue;
      booking.append(child);
   }
   const form=booking.querySelector('form.mt-request');if(form)form.classList.add('ce-session-form');
   const note=booking.querySelector(':scope > p');
   if(note&&note.textContent.includes('One-hour sessions'))note.textContent=tr('One-hour online session · Amman time. Expert approval is required; approved requests are billed to your company invoice.','جلسة أونلاين لمدة ساعة بتوقيت عمّان. بعد موافقة الخبير، تُصدر فاتورة باسم الشركة.');
   grid.append(summary,booking);expert.replaceChildren(header,grid);
 }
 document.querySelectorAll('.mt-expert').forEach(enhance);
 const dialogBody=document.getElementById('expertDialogBody');
 if(dialogBody)new MutationObserver(()=>dialogBody.querySelectorAll('.mt-expert').forEach(enhance)).observe(dialogBody,{childList:true,subtree:true});
});
