// The browser arranges MVC markup. SQL and protected native forms make every decision.
document.addEventListener('DOMContentLoaded', () => {
    const NX = window.NX;
    const isReport = document.body.dataset.page === 'admin-reports';
    const page = NX.Portal.init({role:'admin', page:isReport ? 'admin-reports' : 'admin-financials', title:isReport ? 'Reports' : 'Financials & payouts', sub:isReport ? '' : 'Review the money trail. Every decision stays accountable.'});
    const content = document.getElementById('adminFinancialsContent');
    if (!page || !content) return;
    page.replaceChildren(...Array.from(content.childNodes)); content.remove();
    window.addEventListener('pageshow', event => { if (event.persisted) location.reload(); });
    const dialog = document.getElementById('adminFinancialsDialog'), body = document.getElementById('afDialogBody');
    let request = null, opener = null;
    const enhance = () => {
        document.querySelectorAll('.af-time').forEach(element => {
            const date = new Date(element.dateTime);
            if (!Number.isNaN(date.getTime())) element.textContent = new Intl.DateTimeFormat(NX.i18n.rtl?'ar-JO-u-nu-latn':'en-GB',{timeZone:'Asia/Amman',dateStyle:'medium',timeStyle:'short'}).format(date);
        });
        NX.i18n.walk?.(page);
    };
    enhance();
    if (dialog?.showModal) {
        dialog.querySelector('[data-af-close]').addEventListener('click', () => dialog.close());
        dialog.addEventListener('close', () => {
            request?.abort(); request = null; body.replaceChildren(); body.removeAttribute('aria-busy');
            document.body.classList.remove('am-modal-open'); opener?.focus({preventScroll:true});
        });
        document.addEventListener('click', event => {
            const link = event.target.closest('[data-af-detail]');
            if (!link || event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
            const url = new URL(link.href);
            if (url.origin !== location.origin || !/^\/Admin\/Financials\/Details(?:\/[1-9]\d*)?$/.test(url.pathname)) return;
            event.preventDefault();
            if (!dialog.open) { opener = link; dialog.showModal(); document.body.classList.add('am-modal-open'); }
            load(url);
        });
    }
    async function load(url, form) {
        request?.abort(); request = new AbortController();
        const active = request, timer = setTimeout(() => active.abort(), 15000);
        url.searchParams.set('partial','true');
        body.textContent = NX.i18n.t('Loading record…'); body.setAttribute('aria-busy','true');
        try {
            const response = await fetch(url, {method:form?'POST':'GET', body:form, credentials:'same-origin', cache:'no-store', signal:active.signal});
            const html = new DOMParser().parseFromString(await response.text(), 'text/html');
            const record = html.querySelector('[data-af-record]');
            if (!record) throw new Error('Record unavailable');
            if (dialog.open && request === active) { body.replaceChildren(record); enhance(); NX.i18n.walk?.(body); const confirmation=body.querySelector('.am-confirm');
                if(confirmation){confirmation.querySelector('button[type=submit]')?.focus({preventScroll:true});confirmation.scrollIntoView({block:'nearest',behavior:'auto'});}
                else{const heading=body.querySelector('h3,h2');heading?.setAttribute('tabindex','-1');heading?.focus({preventScroll:true});} }
        } catch {
            if (dialog.open && request === active) body.textContent = NX.i18n.t('This record could not be loaded. Close the window and refresh before trying again.');
        } finally {
            clearTimeout(timer); if (request === active) body.removeAttribute('aria-busy');
        }
    }
    document.addEventListener('change',event=>{
        if(event.target.id!=='financeDecision')return;
        const note=document.getElementById('financeNote');
        if(note){note.required=event.target.value==='rejected';note.minLength=note.required?5:0;}
    });
    document.addEventListener('submit', event => {
        const form = event.target;
        if (form.method.toLowerCase() !== 'post') return;
        if (form.dataset.busy) { event.preventDefault(); return; }
        if (form.matches('[data-af-review]') && dialog?.open) {
            event.preventDefault(); const data = new FormData(form);
            load(new URL(form.action), data); return;
        }
        form.dataset.busy = 'true';
        form.querySelectorAll('button[type=submit]').forEach(button => { button.disabled = true; });
    });
});
