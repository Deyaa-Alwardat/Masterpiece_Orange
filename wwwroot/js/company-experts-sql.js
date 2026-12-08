// SQL-backed MVC page. JavaScript only arranges the page and opens expert previews.
document.addEventListener('DOMContentLoaded', () => {
    const NX = window.NX;
    const page = NX.Portal.init({role: 'company', page: 'company-experts', title: 'Expert matching', sub: 'Tell us what you need. Find an expert to move forward.'});
    const content = document.getElementById('matchingContent');
    if (!page || !content) return;
    page.replaceChildren(...Array.from(content.childNodes));
    content.remove();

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
