/* Workspace setup: server saves each step; this script only controls navigation and preview. */
document.addEventListener('DOMContentLoaded', () => {
  const root = document.querySelector('.os-workspace');
  if (!root) return;
  const t = text => window.NX.i18n.t(text);
  const tabs = [...root.querySelectorAll('[data-setup-step]')];
  const panels = [...root.querySelectorAll('[data-step-panel]')];
  const back = root.querySelector('[data-step-back]');
  const next = root.querySelector('[data-step-next]');
  const nextLabels = ['Next: desks & rooms →', 'Next: cover & photos →', 'Next: review & submit →'];
  let current = Number(document.body.dataset.setupStep) || 2;
  let map;
  function show(step, updateUrl = true) {
    current = Math.max(1, Math.min(4, step));
    panels.forEach(panel => { panel.hidden = Number(panel.dataset.stepPanel) !== current; });
    tabs.forEach(tab => {
      if (Number(tab.dataset.setupStep) === current) tab.setAttribute('aria-current', 'step');
      else tab.removeAttribute('aria-current');
    });
    back.hidden = current === 1;
    next.hidden = current === 4;
    if (current < 4) next.textContent = t(current === 3 && root.dataset.management === "true" ? "Next: overview" : nextLabels[current - 1]);
    [ [back, current - 1], [next, current + 1] ].forEach(([link, target]) => { const url = new URL(link.href); url.searchParams.set("step", Math.max(1, Math.min(4, target))); link.href = url.href; });
    document.getElementById('setupProgress').textContent = t('Step') + ' \u2066' + current + ' / 4\u2069';
    if (updateUrl) {
      const url = new URL(location.href);
      url.searchParams.set('step', current);
      url.hash = '';
      history.replaceState(null, '', url);
    }
    if (current === 2) requestAnimationFrame(mountMap);
    if (updateUrl) {
      panels[current - 1].querySelector('h3')?.focus({ preventScroll: true });
      root.querySelector('.os-steps').scrollIntoView({ block: 'start', behavior: matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth' });
    }
  }
  function navigate(step) {
    if (current === 3 && step !== 3) {
      const pending = [...root.querySelectorAll('[data-media-form]')].find(form => form.querySelector('input[type=file]').files.length);
      if (pending) {
        pending.querySelector('[data-file-error]').textContent = t('Save or clear your selected images before moving to another step.');
        pending.querySelector('button[type=submit]').focus();
        return;
      }
    }
    if (current === 2 && step > 2) {
      const form = root.querySelector('.os-batch');
      const initial = JSON.parse(form.dataset.counts || '[0,0,0]');
      const changed = ['Desks', 'PrivateRooms', 'TeamRooms'].some((name, index) => Number(form.elements.namedItem(name).value) !== initial[index]);
      if (changed) {
        if (!form.reportValidity()) return;
        let target = form.querySelector('[name=nextStep]');
        if (!target) { target = document.createElement('input'); target.type = 'hidden'; target.name = 'nextStep'; form.append(target); }
        target.value = '3'; form.requestSubmit(); return;
      }
    }
    show(step);
  }
  tabs.forEach(tab => tab.addEventListener('click', event => {
    event.preventDefault(); navigate(Number(tab.dataset.setupStep));
  }));
  back.addEventListener('click', event => { event.preventDefault(); navigate(current - 1); });
  next.addEventListener('click', event => { event.preventDefault(); navigate(current + 1); });
  function mountMap() {
    const host = document.getElementById('ownerUnitMap');
    if (map || !host || !window.NX.Room3D) return;
    const data = JSON.parse(document.getElementById('ownerUnitVisual').textContent);
    map = window.NX.Room3D.mount(host, {
      ...data, manage: true, label: t('Your workspace units'),
      onPick: id => {
        const button = [...root.querySelectorAll('[data-edit-unit]')].find(button => String(JSON.parse(button.dataset.editUnit).id) === String(id));
        button?.click();
      }
    });
  }
  const batch = root.querySelector('.os-batch');
  if (batch) {
    const fields = ['Desks', 'PrivateRooms', 'TeamRooms'].map(name => batch.elements.namedItem(name));
    const update = () => {
      const total = fields.reduce((n, input) => n + Math.max(0, Number(input.value) || 0), Number(batch.dataset.eventHalls) || 0);
      document.getElementById('batchPreview').textContent = total + ' ' + t('total units. Existing custom prices are kept; only the count difference is applied.');
      delete batch.dataset.countsApproved;
      fields[0].setCustomValidity(total < 1 || total > 200 ? t('Add between 1 and 200 desks and rooms in total.') : '');
    };
    fields.forEach(input => input.addEventListener('input', update));
    batch.addEventListener('submit', async event => {
      const saved = JSON.parse(batch.dataset.counts || '[0,0,0]');
      const reducing = fields.some((input, index) => Number(input.value) < saved[index]);
      if (!reducing || batch.dataset.countsApproved === 'true') return;
      event.preventDefault();
      const proceed = await window.NX.Inventory.ask('Reduce unit counts?', 'Only units with no booking or service history can be removed. Existing reservations and their units are protected.', 'Apply new totals');
      if (proceed) { batch.dataset.countsApproved = 'true'; batch.requestSubmit(); }
    }, true);
    update();
  }
  panels.forEach(panel => panel.querySelector('h3')?.setAttribute('tabindex', '-1'));
  show(document.body.dataset.openDialog === 'batch' ? 2 : current, false);
});
