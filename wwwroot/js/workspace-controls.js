/* NEXUS themed form controls. Native fields remain the no-JavaScript fallback.
   Icons use the existing local Bootstrap Icons sprite (MIT, The Bootstrap Authors). */
function initWorkspaceControls() {
  'use strict';
  const root = document.querySelector('body[data-page="spaces"][data-server-page="workspaces"],body[data-page="contact"],body[data-page="register"],body[data-themed-controls],body[data-portal="user"],body[data-card-role="user"]');
  if (!root) return;
  if (window.NX?.FormControls) { window.NX.FormControls.enhance(root); return; }
  const memberScope = root.dataset.portal === "user" || root.dataset.cardRole === "user"; let generatedId=0;
  const t = value => window.NX.i18n.t(value);
  const locale = document.documentElement.lang.startsWith('ar') ? 'ar-JO-u-nu-latn' : 'en-GB';
  const icon = name => `<svg class="i" aria-hidden="true"><use href="#i-${name}" /></svg>`;
  let active = null;
  function close(restore = false) {
    if (!active) return;
    const previous = active;
    active = null;
    previous.panel.remove();
    previous.trigger.setAttribute('aria-expanded', 'false');
    if (restore) previous.trigger.focus({ preventScroll: true });
  }
  function position() {
    if (!active) return;
    const { trigger, panel } = active, rect = trigger.getBoundingClientRect();
    const width = Math.min(innerWidth - 24, Math.max(rect.width, panel.classList.contains('wd-calendar') ? 300 : 230));
    panel.style.width = `${width}px`;
    panel.style.maxHeight = `${Math.min(innerHeight - 24, panel.classList.contains('wd-select-options') ? 320 : innerHeight - 24)}px`;
    const height = panel.getBoundingClientRect().height;
    const start = document.documentElement.dir === 'rtl' ? rect.right - width : rect.left;
    const offset = panel.classList.contains('wd-calendar') && innerWidth > 540 ? 36 : 0;
    const left = Math.max(12, Math.min(innerWidth - width - 12, start - offset));
    const below = innerHeight - rect.bottom - 12;
    const top = height > below && rect.top > below ? Math.max(12, rect.top - height - 7) : Math.min(rect.bottom + 7, innerHeight - height - 12);
    // Physical viewport coordinates stay correct in both writing directions.
    Object.assign(panel.style, { left: `${left}px`, right: 'auto', top: `${Math.max(12, top)}px` });
  }
  function open(trigger, panel) {
    close();
    active = { trigger, panel };
    trigger.setAttribute('aria-expanded', 'true');
    (trigger.closest("dialog[open]") || document.body).append(panel);
    position();
  }
  document.addEventListener('close', event => {
    if(active && event.target.contains(active.trigger))close();
  },true);
  document.addEventListener('pointerdown', event => {
    if (active && !active.panel.contains(event.target) && !active.trigger.contains(event.target)) close();
  });
  document.addEventListener('keydown', event => {
    if (event.key === 'Escape' && active) { event.preventDefault(); close(true); }
    if (event.key === 'Tab' && active) close(true);
  });
  document.addEventListener('scroll', event => {
    if (active && !active.panel.contains(event.target)) {
      const rect = active.trigger.getBoundingClientRect();
      if (rect.bottom < 0 || rect.top > innerHeight) close();
      else position();
    }
  }, true);
  window.addEventListener('resize', () => close());
  document.querySelectorAll('.wd-filter-group').forEach(group => group.addEventListener('toggle', () => close()));

  function triggerFor(field, kind) {
    const label = document.querySelector(`label[for="${field.id}"]`) || (memberScope ? field.closest(".field,.settings-field,.dp-field-grid>div,.br-field,.mb-studio-field,.mm-field,.contact-field")?.querySelector("label") : null);
    const trigger = document.createElement('button');
    trigger.type = 'button';
    trigger.id = field.id + 'Trigger';
    trigger.className = 'wd-control-trigger ' + kind;
    trigger.setAttribute('aria-label', t(field.getAttribute('aria-label') || label?.textContent.trim() || 'Choose an option'));
    trigger.setAttribute('aria-expanded', 'false');
    if (label) label.htmlFor = trigger.id;
    field.insertAdjacentElement('afterend', trigger);
    return trigger;
  }

  const enhanced = new WeakSet();
  const selectSelector = '.wd-search select,.wd-group-body select,.contact-field select,body.register-arranged #authRoot select,select[data-nx-select]';
  function enhanceSelect(select) {
    if (enhanced.has(select) || select.multiple || select.size>1) return;
    if(memberScope && !select.id) { do { select.id="memberSelect"+(++generatedId); } while(document.getElementById(select.id)!==select); }
    enhanced.add(select);
    const trigger = triggerFor(select, 'wd-select-trigger');
    const value = document.createElement('span');
    value.dataset.noI18n = '';
    trigger.append(value);
    trigger.insertAdjacentHTML('beforeend', icon('chev-d'));
    trigger.setAttribute('aria-haspopup', 'listbox');
    const label = trigger.getAttribute('aria-label');
    const update = () => { value.textContent = t(select.selectedOptions[0]?.textContent || '');trigger.setAttribute('aria-label', label + ': ' + value.textContent); if(memberScope){trigger.disabled=select.disabled; const invalid=select.getAttribute("aria-invalid");if(invalid)trigger.setAttribute("aria-invalid",invalid);else trigger.removeAttribute("aria-invalid");} };
    update();
    select.addEventListener('invalid', event => { event.preventDefault();trigger.setAttribute('aria-invalid','true');trigger.focus();show(); });
    select.addEventListener('change', () => trigger.removeAttribute('aria-invalid'));
    select.addEventListener('input', update);
    select.hidden = true; if(memberScope)select.classList.add("nx-member-native-select");
    select.addEventListener('change', update);
    select.form?.addEventListener('reset', () => queueMicrotask(update));
    if(memberScope){const observer=new MutationObserver(update);observer.observe(select,{attributes:true,attributeFilter:["disabled","aria-invalid"],childList:true,subtree:true});}
    function show(direction = 0) {
      const panel = document.createElement('div');
      panel.className = 'wd-control-popover wd-select-options';
      panel.id = select.id + 'Options';
      panel.setAttribute('role', 'listbox');
      panel.setAttribute('aria-label', trigger.getAttribute('aria-label'));
      trigger.setAttribute('aria-controls', panel.id);
      const options = [...select.options];
      let current = Math.max(0, select.selectedIndex), typed = '', typedAt = 0;
      const buttons = options.map((option, index) => {
        const button = document.createElement('button');
        button.type = 'button';button.setAttribute('role', 'option');
        button.setAttribute('aria-selected', String(option.selected));button.disabled = option.disabled || (option.parentElement?.tagName==="OPTGROUP" && option.parentElement.disabled);
        const text = document.createElement('span');text.textContent = t(option.textContent);
        button.append(text);button.insertAdjacentHTML('beforeend', icon('check'));
        button.addEventListener('click', () => {
          select.value = option.value;
          if(memberScope)select.dispatchEvent(new Event('input', { bubbles: true }));
          select.dispatchEvent(new Event('change', { bubbles: true }));
          update();close(true);
        });
        panel.append(button);return button;
      });
      function focus(index) {
        current = Math.max(0, Math.min(buttons.length - 1, index));
        if (buttons[current].disabled) current = buttons.findIndex(button => !button.disabled);
        if (current < 0) return;
        buttons.forEach((button, i) => { button.tabIndex = i === current ? 0 : -1; });
        buttons[current].focus({ preventScroll: true });buttons[current].scrollIntoView({ block: 'nearest' });
      }
      panel.addEventListener('keydown', event => {
        const moves = { ArrowDown: 1, ArrowUp: -1 };
        if (event.key in moves) { event.preventDefault();focus((current + moves[event.key] + buttons.length) % buttons.length); }
        else if (event.key === 'Home' || event.key === 'End') { event.preventDefault();focus(event.key === 'Home' ? 0 : buttons.length - 1); }
        else if (event.key.length === 1 && event.key !== ' ') {
          if (Date.now() - typedAt > 700) typed = '';
          typed += event.key.toLocaleLowerCase();typedAt = Date.now();
          const index = buttons.findIndex(button => button.textContent.trim().toLocaleLowerCase().startsWith(typed));
          if (index >= 0) focus(index);
        }
      });
      open(trigger, panel);focus(direction ? (current + direction + buttons.length) % buttons.length : current);
    }
    trigger.addEventListener('click', () => active?.trigger === trigger ? close(true) : show());
    trigger.addEventListener('keydown', event => {
      if (event.key === 'ArrowDown' || event.key === 'ArrowUp') { event.preventDefault();show(event.key === 'ArrowDown' ? 1 : -1); }
    });
  }
  function enhance(container = document) {
    container.querySelectorAll(selectSelector).forEach(enhanceSelect);
  }
  enhance();
  window.NX.FormControls = { enhance, close };
  if (root.dataset.page === 'register') {
    new MutationObserver(() => {
      if (active && (!active.trigger.isConnected || !active.trigger.getClientRects().length)) close();
      enhance(root);
    }).observe(document.getElementById('authRoot'), { childList:true, subtree:true, attributes:true, attributeFilter:['hidden'] });
  }

  const date = document.getElementById('visitDate');
  if (!date) return;
  const trigger = triggerFor(date, 'wd-date-trigger'), text = document.createElement('span');
  text.dataset.noI18n = '';trigger.append(text);trigger.insertAdjacentHTML('beforeend', icon('chev-d'));
  trigger.setAttribute('aria-haspopup', 'dialog');
  const parse = iso => new Date(iso + 'T12:00:00');
  const iso = day => `${day.getFullYear()}-${String(day.getMonth() + 1).padStart(2, '0')}-${String(day.getDate()).padStart(2, '0')}`;
  const min = date.min, max = date.max;
  const allowed = value => (!min || value >= min) && (!max || value <= max);
  const update = () => {
    const format = innerWidth < 540 ? { dateStyle: 'short' } : { day: 'numeric', month: 'short', year: 'numeric' };
    text.textContent = date.value ? new Intl.DateTimeFormat(locale, format).format(parse(date.value)) : t('Choose a date');
    trigger.setAttribute('aria-label', t('Visit date') + ': ' + text.textContent);
  };
  update();date.type = 'hidden';date.addEventListener('change', update);
  date.form?.addEventListener('reset', () => queueMicrotask(update));
  trigger.addEventListener('click', () => {
    if (active?.trigger === trigger) { close(true);return; }
    const panel = document.createElement('section');panel.className = 'wd-control-popover wd-calendar';
    panel.id = 'visitCalendar';panel.setAttribute('role', 'dialog');panel.setAttribute('aria-label', t('Choose visit date'));
    trigger.setAttribute('aria-controls', panel.id);
    let focused = date.value || min || iso(new Date()), month = parse(focused);month.setDate(1);
    function choose(value) {
      if (!allowed(value)) return;
      date.value = value;date.dispatchEvent(new Event('change', { bubbles: true }));update();close(true);
    }
    function draw(focusDate = false) {
      panel.replaceChildren();
      const header = document.createElement('header'), title = document.createElement('strong');
      title.textContent = new Intl.DateTimeFormat(locale, { month: 'long', year: 'numeric' }).format(month);
      title.id = 'visitCalendarTitle';title.setAttribute('aria-live', 'polite');panel.setAttribute('aria-labelledby', title.id);
      for (const step of [-1, 1]) {
        const button = document.createElement('button');button.type = 'button';button.className = 'wd-month-nav';button.dataset.step = step;
        button.setAttribute('aria-label', t(step < 0 ? 'Previous month' : 'Next month'));
        button.innerHTML = icon(step < 0 ? 'arrow-back' : 'arrow-go');
        const target = new Date(month.getFullYear(), month.getMonth() + step, 1, 12);
        const edge = step < 0 ? iso(new Date(target.getFullYear(), target.getMonth() + 1, 0, 12)) : iso(target);
        button.disabled = step < 0 ? !!min && edge < min : !!max && edge > max;
        button.addEventListener('click', () => { month = target;draw();panel.querySelector(`[data-step="${step}"]`)?.focus({ preventScroll: true }); });
        header.append(button);if (step < 0) header.append(title);
      }
      const weekdays = document.createElement('div');weekdays.className = 'wd-calendar-weekdays';weekdays.setAttribute('aria-hidden', 'true');
      for (let i = 0; i < 7; i++) { const label = document.createElement('span');label.textContent = new Intl.DateTimeFormat(locale, { weekday: 'short' }).format(new Date(2026, 10, 1 + i));weekdays.append(label); }
      const grid = document.createElement('div');grid.className = 'wd-calendar-days';grid.setAttribute('role', 'group');grid.setAttribute('aria-label', title.textContent);
      const length = new Date(month.getFullYear(), month.getMonth() + 1, 0).getDate();
      for (let i = 0; i < month.getDay(); i++) grid.append(document.createElement('span'));
      for (let d = 1; d <= length; d++) {
        const day = new Date(month.getFullYear(), month.getMonth(), d, 12), value = iso(day), button = document.createElement('button');
        button.type = 'button';button.dataset.date = value;button.textContent = d;
        button.disabled = !allowed(value);button.tabIndex = focused === value ? 0 : -1;
        button.setAttribute('aria-label', new Intl.DateTimeFormat(locale, { dateStyle: 'full' }).format(day));
        button.setAttribute('aria-pressed', String(value === date.value));
        if (value === iso(new Date())) button.classList.add('is-today');
        button.addEventListener('click', () => choose(value));grid.append(button);
      }
      const footer = document.createElement('footer'), today = document.createElement('button'), done = document.createElement('button');
      today.type = done.type = 'button';today.textContent = t('Today');today.disabled = !allowed(iso(new Date()));today.addEventListener('click', () => choose(iso(new Date())));
      done.textContent = t('Close calendar');done.addEventListener('click', () => close(true));footer.append(today, done);
      panel.append(header, weekdays, grid, footer);
      if (!grid.querySelector('button[tabindex="0"]')) { const first = grid.querySelector('button:not(:disabled)');if (first) { first.tabIndex = 0;focused = first.dataset.date; } }
      position();if (focusDate) grid.querySelector('button[tabindex="0"]')?.focus({ preventScroll: true });
    }
    panel.addEventListener('keydown', event => {
      const button = event.target.closest('[data-date]');if (!button) return;
      const target = parse(button.dataset.date), rtl = document.documentElement.dir === 'rtl';
      const moves = { ArrowLeft: rtl ? 1 : -1, ArrowRight: rtl ? -1 : 1, ArrowUp: -7, ArrowDown: 7 };
      if (event.key in moves) target.setDate(target.getDate() + moves[event.key]);
      else if (event.key === 'Home') target.setDate(target.getDate() - target.getDay());
      else if (event.key === 'End') target.setDate(target.getDate() + 6 - target.getDay());
      else if (event.key === 'PageUp' || event.key === 'PageDown') {
        const day = target.getDate();target.setDate(1);target.setMonth(target.getMonth() + (event.key === 'PageUp' ? -1 : 1));
        target.setDate(Math.min(day, new Date(target.getFullYear(), target.getMonth() + 1, 0).getDate()));
      }
      else return;
      event.preventDefault();if (!allowed(iso(target))) return;
      focused = iso(target);month = new Date(target.getFullYear(), target.getMonth(), 1, 12);draw(true);
    });
    draw();open(trigger, panel);panel.querySelector('[data-date][tabindex="0"]')?.focus({ preventScroll: true });
  });
}
if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded',initWorkspaceControls);
else initWorkspaceControls();
