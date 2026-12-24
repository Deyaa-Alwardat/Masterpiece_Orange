/* Native MVC forms and server-rendered SQL data. No demo store or browser API. */
document.addEventListener('DOMContentLoaded', () => {
  const NX = window.NX;
  const page = NX.Portal.init({ role: 'owner', page: 'owner-dashboard', title: 'Owner dashboard', sub: 'Your spaces, bookings and earnings.' });
  if (!page) return;
  const content = document.getElementById('ownerDashboardContent');
  page.replaceChildren(...Array.from(content.childNodes));
  content.remove();
  document.body.classList.add('owner-dashboard-mounted');
  const chartData = document.getElementById('od-chart-data');
  if (chartData) document.getElementById('odEarnings').innerHTML = NX.area(JSON.parse(chartData.textContent), { label: 'Net earnings per month', fmt: NX.jod, empty: 'Earnings appear after your first completed booking.' });
  page.querySelectorAll('.od-booking .od-actions button').forEach(btn=>{if(btn.value==='approve')btn.classList.add('od-accept');});
  const close=document.getElementById('ownerDecision');if(close){const x=document.createElement('button');x.type='button';x.className='od-dialog-x';x.setAttribute('aria-label',NX.i18n.t('Close'));x.textContent='×';x.addEventListener('click',()=>close.close());close.prepend(x);}

  const dialog = document.getElementById('ownerDecision');
  let activeForm, decision, opener;
  document.querySelectorAll('[data-owner-decision]').forEach(form => {
    form.addEventListener('submit', event => {
      // Without dialog support the same protected MVC form still works normally.
      if (!dialog.showModal || !event.submitter) return;
      event.preventDefault();
      activeForm = form; opener = event.submitter; decision = opener.value;
      for (const [id, value] of Object.entries({ odGuest: form.dataset.client, odSpace: form.dataset.space, odDate: form.dataset.date, odTotal: form.dataset.total })) document.getElementById(id).textContent = value;
      document.getElementById('odDecisionCopy').textContent = NX.i18n.t(decision === 'approve'
        ? 'Accept this request? The customer must pay or settle the company invoice before confirmation.'
        : 'Decline this request? The customer will be notified. No payment is taken for a pending request.');
      document.getElementById('odConfirm').disabled = false;
      dialog.showModal();
    });
  });
  dialog.querySelector('[data-od-close]').addEventListener('click', () => dialog.close());
  dialog.addEventListener('close', () => opener?.focus({ preventScroll: true }));
  document.getElementById('odConfirm').addEventListener('click', event => {
    if (!activeForm) return;
    event.currentTarget.disabled = true;
    let field = activeForm.querySelector('input[name="Decision"]');
    if (!field) { field = document.createElement('input'); field.type = 'hidden'; field.name = 'Decision'; activeForm.append(field); }
    field.value = decision;
    HTMLFormElement.prototype.submit.call(activeForm);
  });
  window.addEventListener('pageshow', () => { document.getElementById('odConfirm').disabled = false; });
});
