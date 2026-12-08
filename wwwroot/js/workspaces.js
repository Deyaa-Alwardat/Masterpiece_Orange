/* SQL renders the catalogue and availability. These enhancements never store reservations. */
document.addEventListener('DOMContentLoaded', () => {
  const NX = window.NX, t = text => NX.i18n.t(text);
  document.getElementById('workspaceNotice')?.focus({ preventScroll: true });
  const map = document.getElementById('workspaceMap');
  if (map) (async () => {
    try {
      const response = await fetch('/assets/maps/jordan-governorates.svg', { cache: 'no-cache' });
      if (!response.ok) return;
      const parsed = new DOMParser().parseFromString(await response.text(), 'image/svg+xml');
      if (parsed.querySelector('parsererror') || parsed.documentElement.localName !== 'svg') return;
      const svg = document.importNode(parsed.documentElement, true); svg.style.background = 'transparent';
      const theme = () => svg.classList.toggle('theme-dark', document.documentElement.dataset.theme !== 'light');
      theme(); new MutationObserver(theme).observe(document.documentElement, { attributes: true, attributeFilter: ['data-theme'] });
      document.querySelectorAll('.wx-map-label').forEach(link => {
        const shape = svg.querySelector('#' + link.dataset.shape); if (!shape) return;
        shape.classList.add('gov-area'); shape.classList.toggle('gov-selected', link.classList.contains('active'));
        shape.setAttribute('tabindex', '0'); shape.setAttribute('role', 'link'); shape.setAttribute('aria-label', link.textContent.trim());
        shape.addEventListener('click', () => location.assign(link.href));
        shape.addEventListener('keydown', event => { if (event.key === 'Enter' || event.key === ' ') { event.preventDefault(); location.assign(link.href); } });
      });
      map.replaceChildren(svg);
    } catch (_) { /* The governorate links and search remain usable if the map cannot load. */ }
  })();

  const schedule = document.getElementById('workspaceSchedule'), selection = document.getElementById('workspaceSelection');
  if (schedule && selection) {
    const duration = document.getElementById('slotDuration'), people = document.getElementById('bookingPeople');
    const button = document.getElementById('reviewWorkspace'), feedback = document.getElementById('selectionFeedback');
    const fieldsets = [...selection.querySelectorAll('fieldset')].map(element => ({ element, disabled: element.disabled }));
    const originalButtonDisabled = !!button?.disabled;
    const snapshot = () => JSON.stringify([...new FormData(schedule)]);
    let dirty = false, sending = false;
    function hoursVisibility() {
      document.querySelectorAll('.wx-hourly').forEach(field => {
        field.hidden = duration.value !== 'hourly'; const input = field.querySelector('input');
        input.disabled = field.hidden; input.required = !field.hidden;
      });
    }
    hoursVisibility(); const original = snapshot();
    const round = value => Math.round((value + Number.EPSILON) * 100) / 100;
    const money = value => new Intl.NumberFormat(NX.i18n.rtl ? 'ar-JO-u-nu-latn' : 'en-GB', { minimumFractionDigits: 2, maximumFractionDigits: 2 }).format(value) + ' JOD';
    function update() {
      const units = [...selection.querySelectorAll('[name="Selection.UnitIds"]:checked')];
      const extras = [...selection.querySelectorAll('[name="Selection.ServiceIds"]:checked')];
      const count = Number(people.value), capacity = units.reduce((sum, unit) => sum + Number(unit.dataset.capacity), 0);
      const base = round(units.reduce((sum, unit) => sum + Number(unit.dataset.price), 0) * Number(selection.dataset.hours));
      const fee = round(base * Number(selection.dataset.fee) / 100), addons = round(extras.reduce((sum, extra) => sum + Number(extra.dataset.price), 0));
      document.getElementById('selectedUnitCount').textContent = units.length;
      document.getElementById('estimatedBase').textContent = money(base); document.getElementById('estimatedFee').textContent = money(fee);
      document.getElementById('estimatedAddons').textContent = money(addons); document.getElementById('estimatedTotal').textContent = money(round(base + fee + addons));
      let error = units.length === 0 ? 'Choose your units to review the exact price.' : units.length > 20 || extras.length > 20 ? 'Choose at most 20 units and 20 extras per reservation.'
        : !Number.isInteger(count) || count < 1 || count > 100 ? 'Enter a group size from 1 to 100.'
        : count > capacity ? 'Your selected units do not have enough capacity for this group.' : 'Your selection is ready. Review the exact price before reserving.';
      feedback.textContent = t(error);
      if (button) button.disabled = originalButtonDisabled || dirty || sending || units.length === 0 || units.length > 20 || extras.length > 20 || !Number.isInteger(count) || count < 1 || count > 100 || count > capacity;
    }
    schedule.addEventListener('input', () => {
      hoursVisibility(); dirty = snapshot() !== original;
      document.getElementById('scheduleChanged').hidden = !dirty;
      fieldsets.forEach(({ element, disabled }) => { element.disabled = dirty || disabled; });
      update();
    });
    selection.addEventListener('input', update);
    selection.addEventListener('submit', event => {
      if (sending || dirty || button?.disabled) { event.preventDefault(); return; }
      sending = true; if (button) { button.disabled = true; button.querySelector('span').textContent = t('Preparing your review…'); }
    });
    update();
  }
  const confirmation = document.getElementById('confirmWorkspace');
  if (confirmation) {
    let sending = false;
    confirmation.addEventListener('submit', event => {
      if (sending) { event.preventDefault(); return; }
      sending = true; const button = confirmation.querySelector('button'); button.disabled = true; button.querySelector('span').textContent = t('Reserving your spot…');
    });
  }
  window.addEventListener('pageshow', event => { if (event.persisted) location.reload(); });
});
