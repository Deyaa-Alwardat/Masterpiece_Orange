/* Shared native shortlist enhancement. SQL and MVC forms own every saved item. */
document.addEventListener('DOMContentLoaded', () => {
 const NX = window.NX, expert = document.body.dataset.serverPage === 'expert-saved';
 const page = NX.Portal.init({role: expert ? 'expert' : 'user', page: expert ? 'expert-saved' : 'user-saved', title: 'Saved', sub: expert ? 'Spaces you saved for client meetings.' : 'Your shortlist of workspaces and experts, all in one place.'});
 const content = document.getElementById('savedContent');
 if (!page || !content) return;
 page.replaceChildren(...Array.from(content.childNodes)); content.remove(); document.body.classList.add('saved-mounted');
 if(expert){
  const search=page.querySelector('#savedSearch'),controls=page.querySelector('.ms-controls'),count=page.querySelector('.ms-result-count');
  if(search&&!search.closest('.es-search-field')){const wrap=document.createElement('div');wrap.className='es-search-field';wrap.innerHTML=NX.ic('search');search.before(wrap);wrap.append(search);}
  if(controls&&count&&!controls.contains(count)){controls.append(count);count.classList.add('es-result-count');}
 }
 if(!expert){
  const ar=NX.i18n.rtl,tr=(en,a)=>ar?a:en,top=page.querySelector('.ms-top'),controls=page.querySelector('.ms-controls'),count=page.querySelector('.ms-result-count'),search=page.querySelector('#savedSearch');
  const kind=page.querySelector('.ms-controls nav a[aria-current="page"]')?.href?.includes('kind=experts')?'experts':'spaces';
  const title=top?.querySelector('h2');if(title)title.textContent=tr('Your private shortlist','قائمتك المفضلة');
  const note=top?.querySelector('p');if(note)note.textContent=tr('Keep the workspaces and experts you want to come back to.','احتفظ بالمساحات والخبراء الذين تريد العودة إليهم.');
  if(top?.querySelector('.btn')&&!top.querySelector('.btn .i')){const icon=document.createElement('span');icon.className='ms-action-icon';icon.innerHTML=NX.ic('plus');top.querySelector('.btn').prepend(icon);}
  if(controls&&count){const row=document.createElement('div');row.className='ms-control-row';while(controls.firstChild)row.append(controls.firstChild);controls.append(row,count);const order=document.createElement('span');order.className='ms-newest';order.textContent=tr('Newest saved first','الأحدث حفظًا أولًا');count.append(order);}
  if(search){search.placeholder=tr('Name, area or specialty','الاسم أو المنطقة أو التخصص');const field=document.createElement('div');field.className='ms-search-field';field.innerHTML=NX.ic('search');search.before(field);field.append(search);}
  const empty=page.querySelector('.ms-controls + .mb-empty');if(empty){empty.classList.add('ms-empty-state');const h=empty.querySelector('h2'),p=empty.querySelector('p'),action=empty.querySelector('a');if(search?.value.trim()){if(action){action.href=location.pathname+'?kind='+kind;action.textContent=tr('Clear search','مسح البحث');}}else{if(h)h.textContent=kind==='experts'?tr('No saved experts yet','لا يوجد خبراء محفوظون بعد'):tr('No saved workspaces yet','لا توجد مساحات محفوظة بعد');if(p)p.textContent=kind==='experts'?tr('Save an expert from their profile to find them here later.','احفظ خبيرًا من ملفه لتجده هنا لاحقًا.'):tr('Save a workspace from its details page to find it here later.','احفظ مساحة من صفحة تفاصيلها لتجدها هنا لاحقًا.');}}
  page.querySelectorAll('.ms-card-actions>a').forEach(a=>{a.textContent=tr('View details','عرض التفاصيل');});
 }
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
