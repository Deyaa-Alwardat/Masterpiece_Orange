/* Desk service forms and status refresh for the authorized booking details page. */
document.addEventListener('DOMContentLoaded', () => {
  const localize = text => window.NX?.i18n?.t(text) || text;
  for (const form of document.querySelectorAll('[data-desk-service-form], .mb-assistance-form')) {
    const choices = [...form.querySelectorAll('input[type="checkbox"][name="serviceIds"]')];
    const submit = form.querySelector('button[type="submit"]');
    if (!submit) continue;
    const buttonLabel = submit.querySelector('span');
    const updateLabel = () => {
      if (!buttonLabel || !choices.length) return;
      const count = choices.filter(choice => choice.checked).length;
      const label = localize(count === 1 ? 'Send request' : 'Send requests');
      buttonLabel.textContent = count ? `${label} (${count})` : label;
      buttonLabel.dataset.noI18n = '';
    };
    form.addEventListener('change', () => {
      choices[0]?.setCustomValidity('');
      updateLabel();
    });
    form.addEventListener('submit', event => {
      if (form.dataset.submitting === 'true') {
        event.preventDefault();
        return;
      }
      if (choices.length && !choices.some(choice => choice.checked)) {
        event.preventDefault();
        choices[0].setCustomValidity(localize('Select at least one desk service.'));
        choices[0].reportValidity();
        return;
      }
      form.dataset.submitting = 'true';
      submit.disabled = true;
    });
    window.addEventListener('pageshow', () => {
      delete form.dataset.submitting;
      submit.disabled = false;
      choices[0]?.setCustomValidity('');
      updateLabel();
    });
  }
  const section = document.querySelector('[data-booking-assistance]');
  if (!section) return;
  const bookingId = Number(section.dataset.bookingId);
  if (!Number.isInteger(bookingId) || bookingId < 1) return;
  const note = section.querySelector('#bookingAssistanceNote');
  if (note) note.placeholder = localize(note.placeholder);
  if (location.hash === '#booking-assistance') requestAnimationFrame(() => {
    section.scrollIntoView({block:'start',behavior:'auto'});
    section.querySelector('#bookingAssistanceTitle')?.focus({preventScroll:true});
  });
  const labels = {open:'Received',progress:'In progress',done:'Completed'};
  const tickets = new Map([...section.querySelectorAll('[data-assistance-request-id]')].map(node => [Number(node.dataset.assistanceRequestId),node]));
  if (!tickets.size) return;
  let pending = false;
  async function refreshStatuses() {
    if (pending || document.hidden) return;
    pending = true;
    try {
      const response = await fetch('/api/v1/service-requests/mine?bookingId=' + encodeURIComponent(bookingId), {credentials:'same-origin',cache:'no-store',headers:{Accept:'application/json'}});
      if (!response.ok) return;
      const list = await response.json();
      if (!Array.isArray(list)) return;
      for (const request of list) {
        if (request.bookingId !== bookingId || !Number.isInteger(request.id) || !labels[request.status]) continue;
        const badge = tickets.get(request.id)?.querySelector('.mb-assistance-status');
        if (badge && badge.dataset.status !== request.status) {
          badge.dataset.status = request.status;
          badge.textContent = localize(labels[request.status]);
        }
      }
    } catch { /* Manual refresh remains available. */ }
    finally { pending = false; }
  }
  setInterval(refreshStatuses,20000);
  document.addEventListener('visibilitychange',refreshStatuses);
});
