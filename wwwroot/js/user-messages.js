/* Native MVC inbox. SQL owns conversations; no message text is stored in the browser. */
if (['messages', 'expert-messages', 'owner-messages', 'company-messages'].includes(document.body.dataset.serverPage)) {
  document.addEventListener('DOMContentLoaded', () => {
    const NX = window.NX;
    const expert = document.body.dataset.serverPage === 'expert-messages';
    const company = document.body.dataset.serverPage === 'company-messages';
    const owner = document.body.dataset.serverPage === 'owner-messages';
    const page = NX.Portal.init({role: company ? 'company' : owner ? 'owner' : expert ? 'expert' : 'user', page: company ? 'company-messages' : owner ? 'owner-messages' : expert ? 'expert-messages' : 'user-messages', title: 'Messages', sub: owner ? 'Your guests and workspace conversations, in one inbox.' : expert ? 'Your clients and session conversations, in one inbox.' : 'Your workspace owners and experts, in one inbox.'});
    if (!page) return;
    const content = document.getElementById('messagesContent');
    page.replaceChildren(...Array.from(content.childNodes)); content.remove();
    document.body.classList.add('messages-mounted');
    const dialog = document.getElementById('mmStartDialog');
    const locale = NX.i18n.rtl ? 'ar-JO-u-nu-latn' : 'en-GB';
    let initialStartSubject = document.getElementById('mmSubject')?.value || '';
    let initialStartContact = document.getElementById('mmContact')?.value || '';
    let submitting = false, refreshing = false, reading = false, opener = null, lastRead = '';
    const text = s => NX.i18n.t(s);
    const nearBottom = e => e && e.scrollHeight - e.scrollTop - e.clientHeight < 80;
    function notice(message) {
      const status = document.getElementById('mmStatus');
      if (!status) return;
      status.textContent = text(message); status.hidden = false; status.classList.add('mm-error'); status.focus();
    }
    function enhance(root = document) {
      root.querySelectorAll('.mm-new-button').forEach(b => { b.hidden = false; });
      // Translate hints without touching the member's draft text.
      root.querySelectorAll('textarea[placeholder]').forEach(e => { e.placeholder = text(e.placeholder); });
      root.querySelectorAll('.mm-list-time,.mm-message-time').forEach(e => {
        const format = e.classList.contains('mm-list-time') ? {day: 'numeric', month: 'short'} : {day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit', hour12: false};
        e.textContent = new Intl.DateTimeFormat(locale, {timeZone: 'Asia/Amman', ...format}).format(new Date(e.dateTime));
      });
      NX.i18n.walk?.(root === document ? document.body : root);
      updateCount(); updateBadge();
    }
    function updateCount() {
      const body = document.getElementById('mmBody'), counter = document.getElementById('mmBodyCount');
      if (body && counter) counter.textContent = body.value.length + ' / 2000';
    }
    function updateBadge() {
      const total = Number(document.getElementById('mmInbox')?.dataset.unread || 0);
      document.querySelectorAll('[data-badge="msg"]').forEach(b => { b.textContent = total > 9 ? '9+' : total; b.hidden = !total; });
    }
    function showDialog(button) {
      if (!dialog || dialog.open) return;
      opener = button; dialog.showModal(); document.body.classList.add('mm-dialog-open');
    }
    dialog?.addEventListener('close', () => { document.body.classList.remove('mm-dialog-open'); opener?.focus({preventScroll: true}); });
    dialog?.addEventListener('click', event => {
      const r = dialog.getBoundingClientRect();
      if (!submitting && event.target === dialog && (event.clientX < r.left || event.clientX > r.right || event.clientY < r.top || event.clientY > r.bottom)) dialog.close();
    });
    dialog?.addEventListener('cancel', event => { if (submitting) event.preventDefault(); });
    document.addEventListener('click', event => {
      if (event.target.closest('[data-mm-new]')) showDialog(event.target.closest('button'));
      if (event.target.closest('[data-mm-close]') && !submitting) dialog?.close();
    });
    document.addEventListener('input', event => { if (event.target.id === 'mmBody') updateCount(); });

    // Only acknowledge messages actually displayed at the bottom of the current conversation.
    async function markRead() {
      const form = document.querySelector('.mm-read-form');
      const scroll = document.getElementById('mmMessageScroll');
      if (!form || reading || document.hidden || !nearBottom(scroll)) return;
      const data = new FormData(form), key = data.get('threadId') + ':' + data.get('lastMessageId');
      if (lastRead === key) return;
      reading = true;
      try {
        const response = await fetch(form.action, {method: 'POST', body: data, credentials: 'same-origin', cache: 'no-store', headers: {'X-Nexus-Partial': 'read'}});
        if (response.status === 204) {
          lastRead = key;
          const active = document.querySelector('.mm-thread[aria-current="page"]');
          const count = Number(active?.querySelector('.mm-unread')?.textContent || 0);
          active?.querySelector('.mm-unread')?.remove(); active?.classList.remove('mm-thread-unread');
          const inbox = document.getElementById('mmInbox');
          if (inbox) inbox.dataset.unread = Math.max(0, Number(inbox.dataset.unread) - count);
          document.querySelectorAll('[data-mm-unread-total]').forEach(e => { e.textContent = inbox?.dataset.unread || '0'; });
          updateBadge();
        }
      } catch { /* Reading can be acknowledged on the next refresh. */ }
      finally { reading = false; }
    }
    document.addEventListener('scroll', event => { if (event.target.id === 'mmMessageScroll') markRead(); }, true);

    // Submit the ordinary, antiforgery-protected MVC form and display its rendered response in place.
    document.addEventListener('submit', async event => {
      const form = event.target;
      if (!form.matches('[data-mm-submit]')) return;
      event.preventDefault(); if (submitting || !form.reportValidity()) return;
      const payload = new FormData(form);
      const controls = Array.from(form.querySelectorAll('textarea,input:not([type=hidden]),select'), control => ({control, disabled: control.disabled}));
      controls.forEach(({control}) => { control.disabled = true; });
      submitting = true;
      const button = form.querySelector('button[type=submit]');
      const label = button.querySelector('span'), previousLabel = label.textContent;
      const draftFocus = form.id === 'mmSendForm';
      button.disabled = true; form.setAttribute('aria-busy', 'true'); label.textContent = text('Sendingâ€¦');
      const timeout = new AbortController(), timer = setTimeout(() => timeout.abort(), 20000);
      try {
        const response = await fetch(form.action, {method: 'POST', body: payload, credentials: 'same-origin', cache: 'no-store', signal: timeout.signal});
        const html = new DOMParser().parseFromString(await response.text(), 'text/html');
        const inbox = html.getElementById('mmInbox');
        if ((!response.ok && response.status !== 422) || !inbox) throw new Error('No inbox response');
        if (response.status === 422 && draftFocus) {
          // MVC normalizes whitespace-only values; keep exactly what the member typed.
          const draft = inbox.querySelector('#mmBody');
          if (draft) draft.value = form.querySelector('[name=Body]').value;
        }
        document.getElementById('mmInbox').replaceWith(inbox);
        const nextStart = html.getElementById('mmStartForm'), currentStart = document.getElementById('mmStartForm');
        if (nextStart && currentStart) currentStart.replaceWith(nextStart);
        if (response.ok) {
          initialStartSubject = document.getElementById('mmSubject')?.value || '';
          initialStartContact = document.getElementById('mmContact')?.value || '';
          dialog?.close();
          const url = new URL(response.url);
          history.replaceState(null, '', url.pathname + url.search);
        } else if (form.id === 'mmStartForm') {
          showDialog(opener);
        }
        enhance();
        const scroll = document.getElementById('mmMessageScroll');
        if (scroll) scroll.scrollTop = scroll.scrollHeight;
        if (draftFocus) document.getElementById('mmBody')?.focus({preventScroll: true});
        markRead();
      } catch {
        const message = 'We could not confirm delivery. Refresh this conversation before sending again.';
        if (dialog?.open) {
          let status = dialog.querySelector('.mm-status');
          if (!status) { status = document.createElement('p'); status.className = 'mm-status'; status.setAttribute('role', 'alert'); form.prepend(status); }
          status.textContent = text(message);
        } else notice(message);
      } finally {
        clearTimeout(timer); submitting = false;
        controls.forEach(({control, disabled}) => { control.disabled = disabled; });
        button.disabled = false; form.removeAttribute('aria-busy'); label.textContent = previousLabel;
      }
    });

    // Read-only HTML refresh, paused while composing, in a dialog, or in a background tab.
    async function refreshConversation() {
      const thread = document.getElementById('mmThread'), draft = document.getElementById('mmBody') || document.getElementById('mmUnsentDraft');
      if (!thread || thread.dataset.earlier === 'true' || submitting || refreshing || document.hidden || dialog?.open || draft?.value.trim()) return;
      refreshing = true;
      const timeout = new AbortController(), timer = setTimeout(() => timeout.abort(), 10000);
      try {
        const response = await fetch(location.href, {credentials: 'same-origin', cache: 'no-store', signal: timeout.signal});
        if (!response.ok) throw new Error('Refresh unavailable');
        const html = new DOMParser().parseFromString(await response.text(), 'text/html');
        const next = html.getElementById('mmThread');
        if (!next || next.dataset.thread !== thread.dataset.thread) throw new Error('No conversation');
        if (next.dataset.latest !== thread.dataset.latest || next.dataset.writable !== thread.dataset.writable) {
          const scroll = document.getElementById('mmMessageScroll'), stick = nearBottom(scroll);
          document.getElementById('mmMessageList').replaceWith(next.querySelector('#mmMessageList'));
          const read = next.querySelector('.mm-read-form'), existing = document.querySelector('.mm-read-form');
          if (read && existing) existing.replaceWith(read);
          else if (read) thread.insertBefore(read, document.getElementById('mmSendForm'));
          const composer = thread.querySelector('.mm-composer'), nextComposer = next.querySelector('.mm-composer');
          if (thread.dataset.writable !== next.dataset.writable && composer && nextComposer) composer.replaceWith(nextComposer);
          thread.dataset.latest = next.dataset.latest; thread.dataset.writable = next.dataset.writable;
          if (!document.activeElement?.closest('.mm-sidebar')) document.querySelector('.mm-sidebar').replaceWith(html.querySelector('.mm-sidebar'));
          document.getElementById('mmInbox').dataset.unread = html.getElementById('mmInbox').dataset.unread;
          enhance();
          if (stick) scroll.scrollTop = scroll.scrollHeight;
          markRead();
        }
        document.getElementById('mmRefreshStatus').textContent = text('Messages are up to date.');
      } catch { document.getElementById('mmRefreshStatus')?.replaceChildren(document.createTextNode(text('Connection interrupted. Refresh to check for replies.'))); }
      finally { clearTimeout(timer); refreshing = false; }
    }
    enhance();
    const scroll = document.getElementById('mmMessageScroll');
    if (scroll && document.getElementById('mmThread')?.dataset.earlier !== 'true') scroll.scrollTop = scroll.scrollHeight;
    markRead();
    if (dialog?.dataset.autoOpen === 'true') showDialog(null);
    // Drafts remain in this page's memory; warn before navigation without storing their text.
    window.addEventListener('beforeunload', event => {
      const body = document.getElementById('mmBody') || document.getElementById('mmUnsentDraft');
      const start = document.getElementById('mmStartForm');
      const dirty = body?.value.trim() || start?.querySelector('[name=Body]')?.value.trim() ||
        (start?.querySelector('[name=Subject]')?.value || '') !== initialStartSubject ||
        (start?.querySelector('[name=Contact]')?.value || '') !== initialStartContact;
      if (!submitting && dirty) { event.preventDefault(); event.returnValue = ''; }
    });
    setInterval(refreshConversation, 15000);
    document.addEventListener('visibilitychange', () => { if (!document.hidden) { refreshConversation(); markRead(); } });
    window.addEventListener('pageshow', event => { if (event.persisted) location.reload(); });
  });
} else {
/* NEXUS â€” user: inbox & messages */
document.addEventListener("DOMContentLoaded", () => {
  const NX = window.NX;
  const pg = NX.Portal.init({
    role: "user",
    page: "user-messages",
    title: "Messages",
    sub: "Conversations with experts, space owners and NEXUS support.",
  });
  if (pg) NX.Messages.mount(pg);
});

}
