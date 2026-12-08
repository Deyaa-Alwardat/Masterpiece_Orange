/* Shared native shortlist enhancement. SQL and MVC forms own every saved item. */
document.addEventListener('DOMContentLoaded', () => {
 const NX = window.NX, expert = document.body.dataset.serverPage === 'expert-saved';
 const page = NX.Portal.init({role: expert ? 'expert' : 'user', page: expert ? 'expert-saved' : 'user-saved', title: 'Saved', sub: expert ? 'Spaces you saved for client meetings.' : 'Your shortlist of workspaces and experts, all in one place.'});
 const content = document.getElementById('savedContent');
 if (!page || !content) return;
 page.replaceChildren(...Array.from(content.childNodes)); content.remove(); document.body.classList.add('saved-mounted');
 const dialog = document.getElementById('savedConfirm'), confirm = document.getElementById('savedConfirmRemove');
 if (!dialog || !confirm || typeof dialog.showModal !== 'function') return;
 let form = null, opener = null, submitting = false;
 document.querySelectorAll('[data-ms-remove]').forEach(f => f.addEventListener('submit', event => {
  event.preventDefault(); if (submitting || dialog.open) return;
  form = f; opener = f.querySelector('button');
  const name = dialog.querySelector('[data-ms-name]');
  if (name) name.textContent = f.closest('.ms-card')?.querySelector('h3')?.textContent || '';
  dialog.showModal();
 }));
 dialog.querySelector('[data-ms-close]').addEventListener('click', () => { if (!submitting) dialog.close(); });
 dialog.addEventListener('cancel', event => { if (submitting) event.preventDefault(); });
 dialog.addEventListener('close', () => { if (!submitting) { form = null; opener?.focus({preventScroll: true}); } });
 dialog.addEventListener('click', event => {
  const r = dialog.getBoundingClientRect();
  if (!submitting && event.target === dialog && (event.clientX < r.left || event.clientX > r.right || event.clientY < r.top || event.clientY > r.bottom)) dialog.close();
 });
 confirm.addEventListener('click', () => {
  if (!form || submitting) return;
  submitting = true; confirm.disabled = true; dialog.setAttribute('aria-busy', 'true');
  HTMLFormElement.prototype.submit.call(form);
 });
 window.addEventListener('pageshow', event => { if (event.persisted) location.reload(); });
});
