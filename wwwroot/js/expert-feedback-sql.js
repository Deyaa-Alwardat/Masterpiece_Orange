/* Native expert review reader: HTML from MVC; no browser-stored reviews or API calls. */
document.addEventListener('DOMContentLoaded', () => {
 const NX = window.NX, t = value => NX.i18n.t(value);
 const owner = document.body.dataset.serverPage === 'owner-feedback';
 const page = NX.Portal.init({role:owner?'owner':'expert',page:owner?'owner-feedback':'expert-feedback',title:owner?'Guest reviews':'My reviews',sub:owner?'What guests say about your spaces.':'What clients say about your sessions.'});
 const content = document.getElementById('expertFeedbackContent');
 if (!page || !content) return;
 page.replaceChildren(...Array.from(content.childNodes)); content.remove(); document.body.classList.add('expert-feedback-mounted');
    // Reuse exactly the application's own keyboard-accessible themed selects.
    if(!owner){
      document.body.dataset.themedControls='';
      page.querySelectorAll('.ef-filters select').forEach(select=>select.dataset.nxSelect='');
      if(!document.getElementById('nx-review-controls-style')){
        const css=document.createElement('link');css.id='nx-review-controls-style';css.rel='stylesheet';
        css.href='/shared/components/form-controls.css?v=20261224-review1';document.head.appendChild(css);
      }
      if(NX.FormControls) NX.FormControls.enhance(page);
      else if(!document.getElementById('nx-review-controls-script')){
        const script=document.createElement('script');script.id='nx-review-controls-script';script.src='/js/workspace-controls.js?v=20261224-review1';document.head.appendChild(script);
      }
    }
 const dialog = document.getElementById('expertFeedbackDialog'), body = document.getElementById('efDialogBody');
 let opener = null, request = null, generation = 0;
 function enhance(root = document) {
  root.querySelectorAll('.ef-date').forEach(date => {
   const value = new Date(date.dateTime);
   if (!Number.isNaN(value.getTime())) date.textContent = new Intl.DateTimeFormat(NX.i18n.rtl ? 'ar-JO-u-nu-latn' : 'en-GB', {timeZone: 'Asia/Amman', day: 'numeric', month: 'short', year: 'numeric'}).format(value);
  });
  NX.i18n.walk?.(root === document ? document.body : root);
 }
 enhance();
 if (!dialog || typeof dialog.showModal !== 'function') return;
 dialog.querySelector('[data-ef-close]').addEventListener('click', () => dialog.close());
 dialog.addEventListener('close', () => {
  generation++; request?.abort(); request = null; body.removeAttribute('aria-busy');
  body.replaceChildren(); document.body.classList.remove('ef-modal-open'); opener?.focus({preventScroll: true});
 });
 dialog.addEventListener('click', event => {
  const r = dialog.getBoundingClientRect();
  if (event.target === dialog && (event.clientX < r.left || event.clientX > r.right || event.clientY < r.top || event.clientY > r.bottom)) dialog.close();
 });
 document.addEventListener('click', async event => {
  const link = event.target.closest('[data-ef-review]');
  if (!link || event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
  const url = new URL(link.href);
  if (url.origin !== location.origin || !/^\/(?:Experts|Owners)\/Feedback\/Details(?:\/[1-9]\d*)?$/.test(url.pathname)) return;
  event.preventDefault(); if (dialog.open) return;
  opener = link; const current = ++generation;
  request = new AbortController(); const active = request;
  const timer = setTimeout(() => active.abort(), 10000);
  const loading = document.createElement('p'); loading.textContent = t('Loading review…'); loading.className = 'ef-loading';
  body.replaceChildren(loading); body.setAttribute('aria-busy', 'true'); dialog.showModal(); document.body.classList.add('ef-modal-open');
  try {
   url.searchParams.set('partial', 'true');
   const response = await fetch(url, {credentials: 'same-origin', cache: 'no-store', signal: active.signal});
   if (!response.ok) throw new Error('Review unavailable');
   const html = new DOMParser().parseFromString(await response.text(), 'text/html');
   const details = html.querySelector('[data-ef-detail]');
   if (!details) throw new Error('Review unavailable');
   if (!dialog.open || current !== generation) return;
   body.replaceChildren(details); enhance(body);
  } catch {
   if (!dialog.open || current !== generation) return;
   const notice = document.createElement('p'); notice.setAttribute('role', 'alert'); notice.textContent = t('We could not load this review. Open its page to try again.');
   const fallback = document.createElement('a'); fallback.className = 'btn btn-primary'; fallback.href = link.href; fallback.textContent = t('Open review page');
   body.replaceChildren(notice, fallback);
  } finally {
   clearTimeout(timer);
   if (current === generation) { body.removeAttribute('aria-busy'); request = null; }
  }
 });
 window.addEventListener('pageshow', event => { if (event.persisted) location.reload(); });
});
