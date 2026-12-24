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

/* Consistent empty-state visuals, role-specific copy and original permissions. */
document.addEventListener('DOMContentLoaded',()=>{
 const role=document.body.dataset.serverPage;
 if(!['messages','expert-messages','owner-messages','company-messages'].includes(role))return;
 const ar=window.NX.i18n.rtl,t=(en,a)=>ar?a:en,page=document.getElementById('pg');
 const copyByRole={
  'messages':['Use New conversation to message a contact from your bookings.','\u0627\u0628\u062f\u0623 \u0645\u062d\u0627\u062f\u062b\u0629 \u062c\u062f\u064a\u062f\u0629 \u0645\u0639 \u0623\u062d\u062f \u062c\u0647\u0627\u062a \u0627\u062a\u0635\u0627\u0644 \u062d\u062c\u0648\u0632\u0627\u062a\u0643.'],
  'expert-messages':['Use New conversation to message a client from your sessions.','\u0627\u0628\u062f\u0623 \u0645\u062d\u0627\u062f\u062b\u0629 \u0645\u0639 \u0623\u062d\u062f \u0639\u0645\u0644\u0627\u0621 \u062c\u0644\u0633\u0627\u062a\u0643.'],
  'owner-messages':['Use New conversation to message a guest from your workspace bookings.','\u0627\u0628\u062f\u0623 \u0645\u062d\u0627\u062f\u062b\u0629 \u0645\u0639 \u0623\u062d\u062f \u0636\u064a\u0648\u0641 \u0645\u0633\u0627\u062d\u062a\u0643.'],
  'company-messages':['Use New conversation to message a workspace owner or expert from a team booking.','\u0627\u0628\u062f\u0623 \u0645\u062d\u0627\u062f\u062b\u0629 \u0645\u0639 \u0635\u0627\u062d\u0628 \u0645\u0633\u0627\u062d\u0629 \u0623\u0648 \u062e\u0628\u064a\u0631 \u0645\u0646 \u062d\u062c\u0648\u0632\u0627\u062a \u0641\u0631\u064a\u0642\u0643.']
 };
 function refine(){
    const inbox=document.getElementById('mmInbox');if(!inbox||inbox.dataset.unifiedInbox)return;
    inbox.dataset.unifiedInbox='true';if(role==='company-messages')inbox.dataset.companyRefined='true';
    const newButton=inbox.querySelector('.mm-toolbar [data-mm-new]'),canSend=!!newButton&&!newButton.disabled;
    const toolbar=inbox.querySelector('.mm-toolbar p>span:last-child');
    if(toolbar){toolbar.textContent=t('Your booking conversations','\u0645\u062d\u0627\u062f\u062b\u0627\u062a \u062d\u062c\u0648\u0632\u0627\u062a\u0643');toolbar.setAttribute('data-no-i18n','');}
    const empty=inbox.querySelector('.mm-empty-pane');
    if(empty){
      const hasThreads=!!inbox.querySelector('.mm-thread'),filtered=!!inbox.querySelector('#mmSearch')?.value.trim()||inbox.querySelector('.mm-filters a[aria-current=page]')?.href.includes('unread=true');
      const title=empty.querySelector('h2'),copy=empty.querySelector('p'),link=empty.querySelector('.mm-text-link');
      if(title){title.textContent=hasThreads||filtered||!canSend?t('Select a conversation','\u0627\u062e\u062a\u0631 \u0645\u062d\u0627\u062f\u062b\u0629'):t('Start your first conversation','\u0627\u0628\u062f\u0623 \u0623\u0648\u0644 \u0645\u062d\u0627\u062f\u062b\u0629');title.setAttribute('data-no-i18n','');}
      if(copy&&canSend){copy.textContent=hasThreads||filtered?t('Open a conversation from your inbox, or start a new one with a booking contact.','\u0627\u0641\u062a\u062d \u0645\u062d\u0627\u062f\u062b\u0629 \u0645\u0646 \u0635\u0646\u062f\u0648\u0642\u0643 \u0623\u0648 \u0627\u0628\u062f\u0623 \u0648\u0627\u062d\u062f\u0629 \u062c\u062f\u064a\u062f\u0629.'):t(...copyByRole[role]);copy.setAttribute('data-no-i18n','');}
      if(link&&role==='company-messages'){link.textContent=t('View team bookings','\u062d\u062c\u0648\u0632\u0627\u062a \u0627\u0644\u0641\u0631\u064a\u0642');link.setAttribute('data-no-i18n','');}
    }
 }
 refine();if(page)new MutationObserver(refine).observe(page,{childList:true,subtree:true});
 const close=document.querySelector('#mmStartDialog>header [data-mm-close]');if(close){close.textContent='\u00d7';close.setAttribute('aria-label',t('Close new conversation','\u0625\u063a\u0644\u0627\u0642 \u0627\u0644\u0645\u062d\u0627\u062f\u062b\u0629'));}
});
 /* Keep the active chat fitted to the viewport. No data or send logic changes. */
document.addEventListener('DOMContentLoaded',()=>{
 if(!['messages','expert-messages','owner-messages','company-messages'].includes(document.body.dataset.serverPage))return;
 const page=document.getElementById('pg'), ar=window.NX.i18n.rtl;
 let current=null,currentList=null,scheduled=0;
 function fit(){
   scheduled=0;
   const thread=document.getElementById('mmThread'), workspace=thread?.closest('.mm-workspace');
   if(!workspace)return;
   const viewport=window.visualViewport;
   const top=workspace.getBoundingClientRect().top;
   const bottom=viewport ? viewport.offsetTop+viewport.height : window.innerHeight;
   const maximum=thread.querySelectorAll('.mm-message').length<=4?(window.innerWidth<=760?550:520):680;
   // Use the visible viewport when a phone keyboard opens. Document scrollY
   // is not a viewport coordinate and previously pushed Send below the screen.
   const available=Math.max(220,Math.min(maximum,Math.floor(bottom-Math.max(top,viewport?.offsetTop||0)-12)));
   workspace.style.setProperty('--mm-chat-height',available+'px');
 }
 function schedule(){if(!scheduled)scheduled=requestAnimationFrame(fit);}
 function refineThread(){
   const thread=document.getElementById('mmThread');
   if(!thread){current=null;currentList=null;return;} if(currentList!==thread.querySelector('#mmMessageList')){currentList=thread.querySelector('#mmMessageList');schedule();}
   if(thread!==current){
     current=thread;
     const heading=thread.querySelector('.mm-conversation-header>div'),context=thread.querySelector('.mm-conversation-context'),back=thread.querySelector('.mm-back');
     if(heading&&context)heading.append(context);
     if(back){const title=ar?'\u0625\u063a\u0644\u0627\u0642 \u0627\u0644\u0645\u062d\u0627\u062f\u062b\u0629':'Close conversation';back.textContent='\u00d7';back.setAttribute('aria-label',title);back.title=title;}
     const refresh=thread.querySelector('.mm-refresh');if(refresh)refresh.title=ar?'\u062a\u062d\u062f\u064a\u062b \u0627\u0644\u0645\u062d\u0627\u062f\u062b\u0629':'Refresh conversation';
     thread.dataset.focusedChat='true';schedule();
   }
 }
 refineThread();
 if(page)new MutationObserver(refineThread).observe(page,{childList:true,subtree:true});
 window.addEventListener('resize',schedule,{passive:true});
 document.fonts?.ready.then(schedule);
 window.visualViewport?.addEventListener('resize',schedule,{passive:true});
 window.visualViewport?.addEventListener('scroll',schedule,{passive:true});
});
/* Dates and compact layout are derived from the original server-rendered conversation. */
document.addEventListener('DOMContentLoaded',()=>{
 if(!['messages','expert-messages','owner-messages','company-messages'].includes(document.body.dataset.serverPage))return;
 const ar=window.NX.i18n.rtl,locale=ar?'ar-JO-u-nu-latn':'en-GB',page=document.getElementById('pg');
 const dateFormat=new Intl.DateTimeFormat(locale,{timeZone:'Asia/Amman',weekday:'short',day:'numeric',month:'short',year:'numeric'});
 const keyFormat=new Intl.DateTimeFormat('en-CA',{timeZone:'Asia/Amman',year:'numeric',month:'2-digit',day:'2-digit'});
 const timeFormat=new Intl.DateTimeFormat(locale,{timeZone:'Asia/Amman',hour:'2-digit',minute:'2-digit',hour12:false});
 function enhanceChat(){
   const inbox=document.getElementById('mmInbox'),thread=inbox?.querySelector('#mmThread');
   if(!thread)return;
   const heading=thread.querySelector('.mm-conversation-header>div');if(heading)heading.classList.add('mm-identity');
   const side=inbox.querySelector('.mm-sidebar'),button=inbox.querySelector('.mm-toolbar .mm-new-button');
   if(side&&!side.querySelector('.mm-inbox-top')&&button){
     const top=document.createElement('div');top.className='mm-inbox-top';
     const label=document.createElement('strong');label.textContent=ar?'\u0627\u0644\u0645\u062d\u0627\u062f\u062b\u0627\u062a':'Inbox';label.setAttribute('data-no-i18n','');
     const copy=button.cloneNode(true);copy.hidden=false;
     top.append(label,copy);side.prepend(top);
   }
   const search=side?.querySelector('#mmSearch');if(search&&!search.dataset.mmShort){search.dataset.mmShort='true';search.placeholder=ar?'\u0627\u0628\u062d\u062b \u0641\u064a \u0627\u0644\u0631\u0633\u0627\u0626\u0644':'Search messages';}
   const list=thread.querySelector('#mmMessageList');if(!list||list.dataset.mmGrouped)return;list.dataset.mmGrouped='true';
   let last='';
   for(const message of [...list.querySelectorAll('.mm-message')]){
     const when=message.querySelector('time[datetime]'),sender=message.querySelector('.mm-sender');
     if(sender&&message.classList.contains('mm-mine')){sender.title=sender.textContent;sender.textContent=ar?'\u0623\u0646\u062a':'You';}
     const date=new Date(when?.dateTime);if(!when||Number.isNaN(+date))continue;
     const key=keyFormat.format(date);
     if(key!==last){const divider=document.createElement('div');divider.className='mm-day-divider';divider.textContent=dateFormat.format(date);divider.setAttribute('data-no-i18n','');message.before(divider);last=key;}
     when.title=dateFormat.format(date)+' '+timeFormat.format(date);when.textContent=timeFormat.format(date);when.setAttribute('data-no-i18n','');
   }
 }
 enhanceChat();
 if(page)new MutationObserver(enhanceChat).observe(page,{childList:true,subtree:true});
});
