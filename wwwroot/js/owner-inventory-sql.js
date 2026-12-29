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
    const validationAlert=dialog.querySelector('[role="alert"]');
    if(validationAlert)validationAlert.focus({preventScroll:true});
    else if(dialog.id==='unitDialog' && form?.dataset.createHall==='true') form.querySelector('[name="UnitEdit.Code"]')?.focus({preventScroll:true});
  }
  function ask(title, copy, label = 'Confirm') {
    if (confirmation.open) return Promise.resolve(false);
    document.getElementById('inventoryConfirmTitle').textContent = t(title);
    document.getElementById('inventoryConfirmCopy').textContent = t(copy);
    confirmButton.textContent = t(label);
    confirmButton.disabled = false;
    confirmButton.classList.toggle("oi-delete-confirm", label === "Delete draft" || label === "حذف المسودة");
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
  const manageAvailability = document.querySelector('[data-manage-unit-availability]');
  const unitList = document.getElementById('ownerUnitList');
  if (manageAvailability && unitList) {
    const syncDisclosure = () => manageAvailability.setAttribute('aria-expanded', String(unitList.open));
    unitList.addEventListener('toggle', syncDisclosure);
    manageAvailability.addEventListener('click', () => {
      unitList.open = true; syncDisclosure();
      unitList.querySelector('summary')?.focus({preventScroll:true});
      unitList.scrollIntoView({block:'start', behavior:matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth'});
    });
    syncDisclosure();
  }
  const unitForm = document.getElementById('unitForm');
  const field = name => unitForm?.querySelector('[name="UnitEdit.' + name + '"]');
  // Keep price fields visible inside the same unit details grid (blank means inherited).
  if(unitForm){
    const grid=unitForm.querySelector('.os-modal-fields>.oi-form'),priceOptions=document.getElementById('unitPriceOptions'),priceGrid=priceOptions?.querySelector('.oi-form');
    const rtl=document.documentElement.dir==='rtl',tr=(en,ar)=>rtl?ar:en;
    if(grid&&priceGrid){
      const heading=document.createElement('div');heading.className='oi-wide os-inline-price-heading';
      const label=document.createElement('strong');label.dataset.noI18n='';label.textContent=tr('Pricing (optional)','السعر (اختياري)');
      const help=document.createElement('small');help.dataset.noI18n='';help.textContent=tr('Leave blank to use the default workspace rate.','اتركي الحقول فارغة لاستخدام سعر المساحة الافتراضي.');
      heading.append(label,help);grid.append(heading,...Array.from(priceGrid.children));priceOptions.hidden=true;
      const defaults=rootDefaultPrices();
      ['DailyPrice','HourlyPrice'].forEach((name,i)=>{const input=field(name);if(input)input.placeholder=defaults[i]?tr('Default: ','الافتراضي: ')+defaults[i]:tr('Workspace default','سعر المساحة الافتراضي')});
    }
    if(unitForm.dataset.createHall==='true'){
      const fixed=field('Type')?.closest('.oi-field');if(fixed){fixed.classList.add('os-unit-fixed-type');const caption=fixed.querySelector('span');if(caption)caption.classList.add('os-unit-type-label');}
    }
    function rootDefaultPrices(){
      return [...document.querySelectorAll('#selectedWorkspace [data-step-panel="1"] .os-summary dd')].slice(0,2).map(n=>n.textContent.trim().match(/^[\d.]+(?=\s*JOD)/i)?.[0]||'');
    }
  }
  // Only existing units expose the booking-access switch. An untouched edit
  // retains the saved Blocked value; opening another unit loads its own value.
  const availabilitySection = unitForm?.querySelector('[data-unit-availability]');
  const availabilitySwitch = availabilitySection?.querySelector('input[type="checkbox"]');
  const availabilityStatus = availabilitySection?.querySelector('[data-unit-availability-status]');
  function syncAvailability() {
    if (!availabilitySection || !availabilitySwitch || !availabilityStatus) return;
    const existing = unitForm.dataset.createHall !== 'true' && Number(field('Id')?.value) > 0;
    availabilitySection.hidden = !existing;
    availabilitySwitch.disabled = !existing;
    if (!existing) availabilitySwitch.checked = false;
    const blocked = availabilitySwitch.checked;
    availabilityStatus.dataset.state = blocked ? 'blocked' : 'available';
    const ar = document.documentElement.dir === 'rtl';
    availabilityStatus.setAttribute('data-no-i18n', '');
    availabilityStatus.textContent = blocked ? (ar ? 'محظور' : 'Blocked') : (ar ? 'متاح' : 'Available');
  }
  availabilitySwitch?.addEventListener('change', syncAvailability);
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
    syncAvailability();
    document.getElementById('unitDialogCode').textContent = u.code;
    const prices = document.getElementById('unitPriceOptions');
    if (prices) prices.open = true;
    open(document.getElementById('unitDialog'), button);
  }));
  if (unitForm) { field('Type').addEventListener('change', capacity); capacity(); syncAvailability(); }
  document.querySelectorAll('form[data-confirm]').forEach(form => form.addEventListener('submit', async event => {
    event.preventDefault();
        const deleting = form.hasAttribute("data-delete-draft");
    const removing = form.hasAttribute("data-request-removal");
    const ar = document.documentElement.dir === "rtl";
    const label = removing ? (ar ? "طلب إزالة" : "Request removal") : deleting ? (ar ? "حذف المسودة" : "Delete draft") : "Confirm";
    const title = removing ? (ar ? "طلب إزالة المساحة؟" : "Request workspace removal?") : deleting ? (ar ? "حذف مساحة العمل؟" : "Delete workspace draft?") : "Review workspace change";
    const copy = removing
      ? (ar ? "إرسال طلب إزالة «"+form.dataset.workspaceName+"» إلى الإدارة؟ لن تُحذف بيانات الحجوزات السابقة، وستبقى المساحة بحالتها حتى الموافقة." : "Request admin review to archive \""+form.dataset.workspaceName+"\"? The listing stays unchanged until approval; historical bookings and payments are retained.")
      : deleting
      ? (ar ? "سيتم حذف مسودة «"+form.dataset.workspaceName+"» ووحداتها وصورها المحفوظة نهائياً. لا يمكن التراجع عن هذا الإجراء."
            : "Permanently delete \""+form.dataset.workspaceName+"\" and its saved draft units and photos? This cannot be undone.")
      : form.dataset.confirm;
    if (submitting || !await ask(title, copy, label)) return;
    if(deleting || removing) form.elements.namedItem("Confirmed").value="true";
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
