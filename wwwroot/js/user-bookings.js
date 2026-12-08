/* SQL renders reservations. JavaScript only enhances the shared shell, dates and forms. */
document.addEventListener('DOMContentLoaded', () => {
  const NX = window.NX, user = NX.Auth?.session();
  if (!user) { location.replace('/Users/Account/Login'); return; }
  try { sessionStorage.setItem('nx_store_session', JSON.stringify(user)); } catch (_) {}
  const page = NX.Portal.init({ role: 'user', page: 'user-bookings', title: document.body.dataset.pageTitle, sub: document.body.dataset.pageSubtitle,
    actions: '<a class="btn btn-primary" href="/pages/spaces.html">' + NX.ic('plus') + '<span>New booking</span></a>' });
  if (!page) return;
  const content = document.getElementById('bookingsContent');
  page.replaceChildren(...Array.from(content.childNodes)); content.remove(); document.body.classList.add('bookings-mounted');
  const locale = NX.i18n.rtl ? 'ar-JO-u-nu-latn' : 'en-GB';
  document.querySelectorAll('.mb-date').forEach(e => { e.textContent = new Intl.DateTimeFormat(locale, { dateStyle: 'medium' }).format(new Date(e.dateTime + 'T12:00:00')); });
  document.querySelectorAll('.mb-timestamp').forEach(e => { e.textContent = new Intl.DateTimeFormat(locale, { timeZone: 'Asia/Amman', dateStyle: 'short', timeStyle: 'short', hour12: false }).format(new Date(e.dateTime)); });
  document.getElementById('bookingNotice')?.focus({ preventScroll: true });
  const confirmation = document.getElementById('confirm-action');
  if (confirmation) { confirmation.setAttribute('tabindex', '-1'); confirmation.focus({ preventScroll: true }); confirmation.scrollIntoView({ block: 'center', behavior: 'instant' }); }
  document.querySelector('.mb-print')?.addEventListener('click', () => window.print());
  document.querySelectorAll('.mb-action-form').forEach(form => {
    let submitting = false;
    form.addEventListener('submit', event => {
      if (submitting) { event.preventDefault(); return; }
      submitting = true; const button = form.querySelector('button[type="submit"]'); button.disabled = true;
      button.querySelector('span').textContent = NX.i18n.t('Processing…'); form.setAttribute('aria-busy', 'true');
    });
  });
  window.addEventListener('pageshow', event => { if (event.persisted) location.reload(); });
});
