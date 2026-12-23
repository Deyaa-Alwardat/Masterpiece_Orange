/* Native MVC forms and server-rendered SQL data. No demo store or browser API. */
document.addEventListener('DOMContentLoaded', () => {
  const NX = window.NX;
  const page = NX.Portal.init({ role: 'expert', page: 'expert-dashboard', title: 'Expert dashboard',
    sub: 'Your requests, upcoming sessions and earnings.',
    actions: `<a class="btn btn-secondary" href="/Experts/Reports"><span>View reports</span></a><a class="btn btn-primary" href="${NX.page('expert-calendar')}">${NX.ic('calendar')}<span>Manage availability</span></a>` });
  if (!page) return;
  const content = document.getElementById('expertDashboardContent');
  page.replaceChildren(...Array.from(content.childNodes));
  content.remove();
  document.body.classList.add('expert-dashboard-mounted');
  const chartData = document.getElementById('ed-chart-data');
  if (chartData) {
    const data = JSON.parse(chartData.textContent);
    const earnings = document.getElementById('edEarnings'); if(earnings) earnings.innerHTML = NX.area(data.earnings, { label: 'Net earnings per month', fmt: NX.jod, empty: 'Earnings appear after your first completed session.' });
    const formats = document.getElementById('edFormats'); if(formats) formats.innerHTML = NX.donut(data.formats, { label: 'Sessions by format', center: { v: String(data.formats.reduce((n, x) => n + x.value, 0)), l: 'sessions' }, empty: 'No sessions yet.', kind: 'desk' });
    const stars = document.getElementById('edStars'); if(stars) stars.innerHTML = data.reviews ? NX.hbars(data.stars, { label: 'Reviews by star rating', max: data.reviews }) : NX.vizEmpty('Reviews appear after completed sessions.', 'star');
  }
  const dialog = document.getElementById('expertDecision');
  let activeForm, decision, opener;
  document.querySelectorAll('[data-expert-decision]').forEach(form => {
    form.addEventListener('submit', event => {
      // Without dialog support the same protected MVC form still works normally.
      if (!dialog.showModal || !event.submitter) return;
      event.preventDefault();
      activeForm = form; opener = event.submitter; decision = opener.value;
      document.getElementById('edDecisionClient').textContent = form.dataset.client;
      document.getElementById('edDecisionCopy').textContent = NX.i18n.t(decision === 'approve'
        ? 'Accept this request? The member will need to pay before the session is confirmed.'
        : 'Decline this request? The member will be notified. No payment is taken for a pending request.');
      const confirm = document.getElementById('edConfirm');
      confirm.disabled = false; confirm.classList.remove('btn-primary','nx-ex-accept','nx-ex-decline');
      confirm.classList.add(decision === 'approve' ? 'nx-ex-accept' : 'nx-ex-decline');
      dialog.showModal();
    });
  });
  dialog.querySelector('[data-ed-close]').addEventListener('click', () => dialog.close());
  dialog.addEventListener('close', () => opener?.focus({ preventScroll: true }));
  document.getElementById('edConfirm').addEventListener('click', event => {
    if (!activeForm) return;
    event.currentTarget.disabled = true;
    let field = activeForm.querySelector('input[name="Decision"]');
    if (!field) { field = document.createElement('input'); field.type = 'hidden'; field.name = 'Decision'; activeForm.append(field); }
    field.value = decision;
    HTMLFormElement.prototype.submit.call(activeForm);
  });
  window.addEventListener('pageshow', () => { document.getElementById('edConfirm').disabled = false; });
});
