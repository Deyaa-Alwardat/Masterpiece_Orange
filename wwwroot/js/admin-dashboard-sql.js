/* The portal only arranges MVC markup; it does not create business records. */
document.addEventListener('DOMContentLoaded', () => {
    const NX = window.NX;
    const page = NX.Portal.init({role:'admin',page:'admin-dashboard',title:'Administration overview',sub:'Platform activity and the queues that need your attention.'});
    const content = document.getElementById('adminDashboardContent');
    if (!page || !content) return;
    page.replaceChildren(...Array.from(content.childNodes)); content.remove();
    document.querySelectorAll('.ad-refreshed time,.ad-audit time').forEach(element => {
        const date = new Date(element.dateTime);
        if (!Number.isNaN(date.getTime())) element.textContent = new Intl.DateTimeFormat(NX.i18n.rtl ? 'ar-JO-u-nu-latn' : 'en-GB', {timeZone:'Asia/Amman',dateStyle:'medium',timeStyle:'short'}).format(date);
    });
    NX.i18n.walk?.(page);
    window.addEventListener('pageshow', event => { if (event.persisted) location.reload(); });
});
