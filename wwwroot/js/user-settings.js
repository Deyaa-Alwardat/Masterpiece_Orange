/* Settings use native MVC forms. Only unsaved input and previews live in this page. */
document.addEventListener('DOMContentLoaded', () => {
  const NX = window.NX;
  const expert = document.body.dataset.serverPage === 'expert-settings';
  const company = document.body.dataset.serverPage === 'company-settings';
  const owner = document.body.dataset.serverPage === 'owner-settings';
  const provider = expert || owner || company;
  const supportOnly = !provider && document.body.dataset.supportOnly === "true";
  const settingsUrl = company ? '/Companies/Settings' : owner ? '/Owners/Settings' : expert ? '/Experts/Settings' : '/Users/Settings';
  const snapshotElement = document.getElementById('nx-server-user');
  if (!snapshotElement) { location.replace(settingsUrl + location.search); return; }
  const page = NX.Portal.init({ role: company ? 'company' : owner ? 'owner' : expert ? 'expert' : 'user', page: company ? 'company-settings' : owner ? 'owner-settings' : expert ? 'expert-settings' : supportOnly ? 'user-support' : 'user-settings', title: supportOnly ? 'Support' : 'Settings & support', sub: supportOnly ? 'Send and follow your support requests.' : 'Manage your preferences and get help with your account.' });
  if (!page) return;
  const content = document.getElementById('settingsContent');
  page.replaceChildren(...Array.from(content.childNodes)); content.remove(); document.body.classList.add('settings-mounted');
  const t = text => NX.i18n.t(text);
  const notice = document.getElementById('settingsNotice');
  if (notice) notice.focus({ preventScroll: true });
  const form = document.getElementById('preferencesForm');
  if (!form && supportOnly) {
    const form = document.getElementById('supportForm');
    const subject = document.getElementById('supportSubject');
    const body = document.getElementById('supportMessage');
    const count = document.getElementById('supportCount');
    const list = document.querySelector('.settings-request-list');
    if (list) list.querySelectorAll('.ticket-time').forEach(time => {
      try { time.textContent = new Intl.DateTimeFormat(NX.i18n.rtl ? 'ar-JO-u-nu-latn' : 'en-GB', { timeZone: list.dataset.timeZone, dateStyle: 'medium', timeStyle: 'short' }).format(new Date(time.dateTime)); } catch (_) {}
    });
    if (/^#request-\d+$/.test(location.hash)) {
      const ticket = document.getElementById(location.hash.slice(1));
      if (ticket) { ticket.open = true; ticket.scrollIntoView({ block: 'start' }); }
    }
    let sent = false;
    if (form && subject && body) {
      form.noValidate = false;
      body.addEventListener('input', () => { if (count) count.textContent = body.value.length + ' / 2000'; });
      form.addEventListener('submit', event => {
        if (sent) { event.preventDefault(); return; }
        if (subject.value.trim().length < 4 || body.value.trim().length < 10) {
          event.preventDefault();
          const invalid = subject.value.trim().length < 4 ? subject : body;
          invalid.setCustomValidity(t(invalid === subject ? 'Add a subject of 4-150 characters.' : 'Describe your request in 10-2000 characters.'));
          invalid.reportValidity(); invalid.focus(); return;
        }
        sent = true;
        const button = form.querySelector('button[type=submit]');
        if (button) { button.disabled = true; button.querySelector('span').textContent = t('Sending.'); }
      });
      [subject, body].forEach(input => input.addEventListener('input', () => input.setCustomValidity('')));
      window.addEventListener('beforeunload', event => {
        if (!sent && (subject.value.trim() || body.value.trim())) { event.preventDefault(); event.returnValue = ''; }
      });
      window.addEventListener('pageshow', event => { if (event.persisted) location.reload(); });
    }
    return;
  }
  if (!form) return;
  const support = document.getElementById('supportForm');
  const save = document.getElementById('saveSettings');
  const state = document.getElementById('settingsSaveState');
  const zone = document.getElementById('settingsTimeZone');
  const subject = document.getElementById('supportSubject');
  const message = document.getElementById('supportMessage');
  const original = snapshot();
  const passwordForm = document.getElementById('expertPasswordForm');
  let dirty = false, submitting = false;
  function hasPassword() { return !!passwordForm && [...passwordForm.querySelectorAll('input[type=password]')].some(input => input.value.length > 0); }
  passwordForm?.addEventListener('submit', event => {
    if (submitting || !passwordForm.reportValidity()) { event.preventDefault(); return; }
    const next = passwordForm.querySelector('[name="Password.NewPassword"]'), confirmPassword = passwordForm.querySelector('[name="Password.ConfirmPassword"]');
    confirmPassword.setCustomValidity(confirmPassword.value === next.value ? '' : t('The new passwords do not match.'));
    if (!passwordForm.reportValidity()) { event.preventDefault(); return; }
    if ((dirty || hasMessage()) && !confirm(t('Your unsaved settings and support draft will be lost. Continue?'))) { event.preventDefault(); return; }
    submitting = true; passwordForm.querySelector('button[type=submit]').disabled = true;
  });
  passwordForm?.addEventListener('input', () => passwordForm.querySelector('[name="Password.ConfirmPassword"]').setCustomValidity(''));
  function snapshot() { return JSON.stringify([...new FormData(form)].filter(([name]) => name !== '__RequestVerificationToken')); }
  function hasMessage() { return !!(subject.value.trim() || message.value.trim()); }
  function update() {
    dirty = snapshot() !== original;
    state.textContent = t(dirty ? 'You have unsaved changes' : 'No unsaved changes');
    state.classList.toggle('is-dirty', dirty);
    save.disabled = form.dataset.conflict === 'true' || (!dirty && form.dataset.retry !== 'true');
    const preview = document.getElementById('timePreview');
    try { preview.textContent = new Intl.DateTimeFormat(NX.i18n.rtl ? 'ar-JO-u-nu-latn' : 'en-GB', { timeZone: zone.value, dateStyle: 'medium', timeStyle: 'short' }).format(new Date()); }
    catch (_) { preview.textContent = t('Choose a time zone from the list.'); }
  }
  function fieldError(input, text) {
    const hint = input.closest('.settings-field')?.querySelector('.settings-field-error');
    if (hint) { hint.textContent = text ? t(text) : ''; hint.setAttribute('role', 'alert'); }
    input.setAttribute('aria-invalid', text ? 'true' : 'false');
  }
  message.placeholder = t('Tell us what happened and how we can help.');
  form.addEventListener('change', () => { fieldError(zone, ''); update(); });
  document.getElementById('cancelSettings').addEventListener('click', () => {
    if (form.dataset.retry === 'true' || form.dataset.conflict === 'true') {
      if ((hasMessage() || hasPassword()) && !confirm(t(provider ? 'Your unsent support message or password draft will be lost. Continue?' : 'Your unsent support message will be lost. Continue?'))) return;
      submitting = true; location.assign(settingsUrl); return;
    }
    form.reset(); update();
  });
  form.addEventListener('submit', event => {
    if (submitting || form.dataset.conflict === 'true') { event.preventDefault(); return; }
    if ((hasMessage() || hasPassword()) && !confirm(t(provider ? 'Your unsent support message or password draft will be lost. Continue?' : 'Your unsent support message will be lost. Continue?'))) { event.preventDefault(); return; }
    submitting = true; save.disabled = true; save.querySelector('span').textContent = t('Saving…');
  });
  support.addEventListener('input', event => {
    if (event.target.matches('input,textarea,select')) fieldError(event.target, '');
    document.getElementById('supportCount').textContent = message.value.length + ' / 2000';
  });
  support.addEventListener('submit', event => {
    if (submitting) { event.preventDefault(); return; }
    let valid = true;
    if (subject.value.trim().length < 4 || subject.value.length > 150) { fieldError(subject, 'Add a subject of 4–150 characters.'); valid = false; }
    if (message.value.trim().length < 10 || message.value.length > 2000) { fieldError(message, 'Describe your request in 10–2000 characters.'); valid = false; }
    if (!valid) { event.preventDefault(); support.querySelector('[aria-invalid="true"]')?.focus(); return; }
    if ((dirty || hasPassword()) && !confirm(t(provider ? 'Your unsaved settings or password draft will be lost. Continue?' : 'Your unsaved settings will be lost. Continue?'))) { event.preventDefault(); return; }
    submitting = true; const button = support.querySelector('button[type=submit]'); button.disabled = true; button.querySelector('span').textContent = t('Sending…');
  });
  document.querySelectorAll('.ticket-time').forEach(time => {
    time.textContent = new Intl.DateTimeFormat(NX.i18n.rtl ? 'ar-JO-u-nu-latn' : 'en-GB', { timeZone: document.querySelector('.settings-request-list').dataset.timeZone, dateStyle: 'medium', timeStyle: 'short' }).format(new Date(time.dateTime));
  });
  if (/^#request-[0-9]+$/.test(location.hash)) {
    const ticket = document.getElementById(location.hash.slice(1));
    if (ticket) { ticket.open = true; ticket.scrollIntoView({ block: 'start' }); }
  }
  const avatar = document.querySelector('.settings-avatar img');
  if (avatar) {
    avatar.addEventListener('error', () => avatar.remove());
    if (avatar.complete && !avatar.naturalWidth) avatar.remove();
  }
  window.addEventListener('beforeunload', event => { if (!submitting && (dirty || hasMessage() || hasPassword())) { event.preventDefault(); event.returnValue = ''; } });
  window.addEventListener('pageshow', event => { if (event.persisted) location.reload(); });
  NX.BrowserPush?.mount({ canReload: () => !dirty && !hasMessage() && !hasPassword() && !submitting && form.dataset.conflict !== 'true', reload: () => { submitting = true; location.reload(); } });
  update();
});
