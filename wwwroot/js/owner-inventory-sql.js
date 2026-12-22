/* Native owner inventory: protected MVC forms with accessible, branded dialogs. */
document.addEventListener('DOMContentLoaded', () => {
  const NX = window.NX;
  const page = NX.Portal.init({ role: 'owner', page: 'owner-inventory', title: 'Space inventory', sub: 'Manage your listings, desks, rooms and photos.' });
  if (!page) return;
  const content = document.getElementById('ownerInventoryContent');
  page.replaceChildren(...Array.from(content.childNodes));
  content.remove();
  const t = text => NX.i18n.t(text);
  const baselines = new WeakMap(), openers = new WeakMap();
  let submitting = false, resolveConfirmation = null;
  const confirmation = document.getElementById('inventoryConfirm');
  const confirmButton = document.getElementById('inventoryConfirmButton');
  const snapshot = form => JSON.stringify([...new FormData(form)].map(([key, value]) => [key, value instanceof File ? value.name + ':' + value.size : value]));
  function dirty(dialog) {
    const form = dialog?.querySelector('[data-inventory-submit]');
    return form && baselines.has(form) && snapshot(form) !== baselines.get(form);
  }
  function open(dialog, opener) {
    if (!dialog?.showModal || dialog.open) return;
    openers.set(dialog, opener || document.activeElement);
    const form = dialog.querySelector('form');
    if (form) baselines.set(form, snapshot(form));
    dialog.showModal();
    dialog.querySelector('[role="alert"]')?.focus({ preventScroll: true });
  }
  function ask(title, copy, label = 'Confirm') {
    if (confirmation.open) return Promise.resolve(false);
    document.getElementById('inventoryConfirmTitle').textContent = t(title);
    document.getElementById('inventoryConfirmCopy').textContent = t(copy);
    confirmButton.textContent = t(label);
    confirmButton.disabled = false;
    confirmation.querySelector('footer [data-close-dialog]').textContent = t(title === 'Leave without saving?' ? 'Keep editing' : 'Go back');
    return new Promise(resolve => { resolveConfirmation = resolve; open(confirmation); confirmation.querySelector('footer [data-close-dialog]').focus(); });
  }
  NX.Inventory = { ask };
  async function close(dialog) {
    if (dirty(dialog) && !await ask('Leave without saving?', 'Your changes have not been saved. Keep editing or discard these changes.', 'Discard changes')) return;
    dialog.close();
  }
  document.querySelectorAll('.oi-dialog').forEach(dialog => {
    dialog.querySelectorAll('[data-close-dialog]').forEach(button => button.addEventListener('click', () => close(dialog)));
    dialog.addEventListener('cancel', event => { event.preventDefault(); close(dialog); });
    dialog.addEventListener('close', () => {
      if (dialog === confirmation && resolveConfirmation) { resolveConfirmation(false); resolveConfirmation = null; }
      const hall = dialog.querySelector('[data-create-hall="true"]');
      if (hall) {
        const workspace = hall.querySelector('[name="UnitEdit.SpaceId"]')?.value;
        if (workspace) location.replace('/Owners/Inventory?space=' + encodeURIComponent(workspace) + '&step=2');
        return;
      }
      openers.get(dialog)?.focus({ preventScroll: true });
    });
  });
  confirmButton.addEventListener('click', () => {
    const resolve = resolveConfirmation; resolveConfirmation = null;
    confirmation.close(); resolve?.(true);
  });
  const unitForm = document.getElementById('unitForm');
  const field = name => unitForm?.querySelector('[name="UnitEdit.' + name + '"]');
  function capacity() {
    if (!unitForm) return;
    const type = field('Type').value, input = field('Capacity');
    const isNewHall = unitForm.dataset.createHall === 'true';
    input.min = isNewHall ? input.dataset.hallMin : '1';
    input.max = type === 'desk' ? '1' : type === 'private' ? '8' : input.dataset.hallMax;
    input.readOnly = type === 'desk';
    if (type === 'desk') input.value = '1';
  }
  document.querySelectorAll('[data-edit-unit]').forEach(button => button.addEventListener('click', () => {
    const u = JSON.parse(button.dataset.editUnit);
    const values = { Id: u.id, Code: u.code, Name: u.name, Type: u.type, Capacity: u.capacity, Zone: u.zone, DailyPrice: u.dailyPrice, HourlyPrice: u.hourlyPrice, Blocked: u.blocked };
    for (const [key, value] of Object.entries(values)) {
      const input = field(key);
      if (!input) continue;
      if (input.type === 'checkbox') input.checked = !!value; else input.value = value ?? '';
    }
    capacity();
    document.getElementById('unitDialogCode').textContent = u.code;
    const prices = document.getElementById('unitPriceOptions');
    if (prices) prices.open = u.dailyPrice != null || u.hourlyPrice != null;
    open(document.getElementById('unitDialog'), button);
  }));
  if (unitForm) { field('Type').addEventListener('change', capacity); capacity(); }
  document.querySelectorAll('form[data-confirm]').forEach(form => form.addEventListener('submit', async event => {
    event.preventDefault();
    if (submitting || !await ask('Review workspace change', form.dataset.confirm)) return;
    submitting = true;
    if (event.submitter?.name) {
      const input = document.createElement('input'); input.type = 'hidden'; input.name = event.submitter.name; input.value = event.submitter.value; form.append(input);
    }
    HTMLFormElement.prototype.submit.call(form);
  }));
  document.querySelectorAll('[data-inventory-submit]').forEach(form => {
    const button = form.querySelector('button[type="submit"]');
    button.dataset.serverDisabled = String(button.disabled);
    form.addEventListener('submit', event => {
      if (event.defaultPrevented) return;
      if (submitting) { event.preventDefault(); return; }
      submitting = true; button.disabled = true; button.setAttribute('aria-busy', 'true');
    });
  });
  window.addEventListener('beforeunload', event => {
    const selectedFiles = [...document.querySelectorAll('[data-media-form] input[type=file]')].some(input => input.files.length);
    if (!submitting && (dirty(document.querySelector('.oi-dialog[open]:not(#inventoryConfirm)')) || selectedFiles)) { event.preventDefault(); event.returnValue = ''; }
  });
  window.addEventListener('pageshow', () => {
    submitting = false;
    document.querySelectorAll('[data-inventory-submit] button[type="submit"]').forEach(button => {
      button.removeAttribute('aria-busy');
      if (!document.querySelector('[data-reload-inventory]') && button.dataset.serverDisabled !== 'true') button.disabled = false;
    });
  });
  const initial = document.body.dataset.openDialog;
  if (initial === 'space' || initial === 'unit') open(document.getElementById(initial === 'space' ? 'spaceDialog' : 'unitDialog'));
  const notice = document.querySelector('.oi-notice'); if (notice && !initial) notice.focus({ preventScroll: true });
});
