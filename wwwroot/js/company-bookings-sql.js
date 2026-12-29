/* Progressive MVC detail dialogs; no business data is stored in the browser. */
document.addEventListener('DOMContentLoaded',()=>{
 const NX=window.NX,t=text=>NX.i18n.t(text),content=document.getElementById('companyBookingsContent');
 const isDetail=!!content?.querySelector('[data-ct-detail-content]');
 const page=NX.Portal.init({role:'company',page:'company-bookings',title:isDetail?'Reservation details':'Team bookings',sub:isDetail?'Review your reservation and its next step.':'Your company workspaces and expert sessions, organised in one place.'});if(!page||!content)return;
 page.replaceChildren(...Array.from(content.childNodes));content.remove();
 const dialog=document.getElementById('companyBookingsDialog'),body=document.getElementById('ctDialogBody');let busy=false,loading=false,lastFocus;
 function close(){if(busy||loading)return;dialog.close();lastFocus?.focus()}
 dialog.querySelector('[data-ct-close]').addEventListener('click',close);dialog.addEventListener('cancel',event=>{if(busy||loading)event.preventDefault()});
 page.addEventListener('click',async event=>{
  const link=event.target.closest('[data-ct-details]');if(!link||event.ctrlKey||event.metaKey||event.shiftKey||event.altKey||!dialog.showModal||!window.fetch)return;
  event.preventDefault();if(loading)return;loading=true;lastFocus=link;body.textContent=t('Loading reservation details…');dialog.showModal();
  const abort=new AbortController(),timer=setTimeout(()=>abort.abort(),30000);
  try{const url=new URL(link.href);url.searchParams.set('partial','true');const response=await fetch(url,{credentials:'same-origin',signal:abort.signal});if(response.redirected||![200,503].includes(response.status))throw Error();const html=await response.text(),parsed=new DOMParser().parseFromString(html,'text/html'),detail=parsed.querySelector('[data-ct-detail-content]');if(!detail)throw Error();body.replaceChildren(document.importNode(detail,true));NX.i18n.walk?.(body)}
  catch{body.textContent=t('Details are unavailable. Close this window and reload your team bookings.')}
  finally{clearTimeout(timer);loading=false}
 });
 document.addEventListener('click',event=>{if(event.target.closest('[data-ct-back]')&&dialog.open){event.preventDefault();close()}});
 document.addEventListener('submit',event=>{const form=event.target;if(!form.matches('[data-ct-cancel]'))return;if(busy){event.preventDefault();return;}busy=true;form.setAttribute('aria-busy','true');form.querySelector('button[type=submit]').disabled=true});
 window.addEventListener('pageshow',event=>{if(event.persisted)location.reload()});NX.i18n.walk?.(page);
});

/* Team booking directory: a compact toolbar and scan-friendly reservation rows. */
document.addEventListener('DOMContentLoaded',()=>{
 const page=document.querySelector('body[data-server-page="company-bookings"] #pg'),form=page?.querySelector('form.cb-filters'),tabs=page?.querySelector('.ct-tabs');
 if(!form||!tabs||page.querySelector('[data-ct-detail-content]'))return;
 const panel=form.closest('.cb-panel');if(!panel)return;
 const NX=window.NX,ar=NX.i18n.rtl,tr=(en,a)=>ar?a:en;
 page.classList.add('ct-directory');panel.classList.add('ct-directory-panel');panel.prepend(tabs);
 for(const a of tabs.querySelectorAll('a')){if(a.classList.contains('active'))a.setAttribute('aria-current','page');}
 const selectFields=form.querySelectorAll('select');for(const s of selectFields)s.dataset.nxSelect='';
 const result=panel.querySelector('.ct-results'),exportLink=result?.querySelector('a');
 if(result&&exportLink){
   const actions=document.createElement('div');actions.className='ct-directory-actions';result.append(actions);actions.append(exportLink);
   exportLink.innerHTML=NX.ic('download')+'<span>'+tr('Export CSV','تصدير CSV')+'</span>';exportLink.setAttribute('title',tr('Export matching reservations (up to 500)','تنزيل الحجوزات المطابقة (حتى 500)'));
   const params=new URLSearchParams(location.search);
   if((form.elements.q.value||'').trim()||form.elements.status.value||form.elements.group.value!=='upcoming'){
     const clear=document.createElement('a');clear.className='btn btn-ghost ct-clear';clear.href='/Companies/Bookings?'+new URLSearchParams({tab:form.elements.tab.value,group:'upcoming'});clear.textContent=tr('Clear filters','مسح الفلاتر');actions.prepend(clear);
   }
 }
 for(const card of page.querySelectorAll('.ct-card')){
   const meta=card.querySelector('.ct-meta');if(meta){
     const fields=[...meta.children];for(const [i,icon] of ['calendar','clock'].entries())if(fields[i])fields[i].insertAdjacentHTML('afterbegin',NX.ic(icon));
   }
   const footer=card.querySelector('footer'),action=footer?.querySelector('a');if(action){action.innerHTML='<span>'+tr('View details','عرض التفاصيل')+'</span>'+NX.ic('arrow-r');}
   const pay=footer?.querySelector('div>span');if(pay){
     const value=pay.textContent.trim().toLowerCase();
     if(/^(paid|settled)$/.test(value))pay.classList.add('ct-pay-paid');
     else if(/unpaid|awaiting|pending|payment required|awaiting payment/i.test(value))pay.classList.add('ct-pay-pending');
   }
 }
 document.body.dataset.themedControls='';
 if(!document.getElementById('ct-directory-controls-style')){const css=document.createElement('link');css.id='ct-directory-controls-style';css.rel='stylesheet';css.href='/shared/components/form-controls.css?v=20261224-ctdir1';document.head.append(css);}
 if(NX.FormControls)NX.FormControls.enhance(form);else{const script=document.createElement('script');script.src='/js/workspace-controls.js?v=20261224-ctdir1';document.head.append(script);}
});


/* Use one aligned reservation table, with responsive cards on narrow screens. */
document.addEventListener('DOMContentLoaded',()=>{
 const page=document.querySelector('body[data-server-page="company-bookings"] #pg.ct-directory'),panel=page?.querySelector('.ct-directory-panel'),cards=page?.querySelector('.ct-cards');
 if(!panel||!cards)return;
 const ar=window.NX.i18n.rtl,t=(en,a)=>ar?a:en;
 const toolbar=document.createElement('div');toolbar.className='ct-list-toolbar';
 const tabs=panel.querySelector('.ct-tabs'),results=panel.querySelector('.ct-results');
 if(tabs&&results){panel.prepend(toolbar);toolbar.append(tabs,results);}
 const notes=[...panel.querySelectorAll(':scope > .cb-note')];if(notes.length){const foot=document.createElement('div');foot.className='ct-list-footnotes';foot.append(...notes);cards.after(foot);}
 const rows=[...cards.querySelectorAll('.ct-card')];if(!rows.length)return;
 cards.classList.add('ct-reservation-table');cards.setAttribute('role','table');cards.setAttribute('aria-label',t('Team reservations','حجوزات الفريق'));
 const titles=[t('Reservation','الحجز'),t('Date & time','التاريخ والوقت'),t('Booked by','المسؤول عن الحجز'),t('Status','الحالة'),t('Total','المبلغ'),t('Details','التفاصيل')];
 const head=document.createElement('div');head.className='ct-list-head';head.setAttribute('role','row');
 for(const title of titles){const s=document.createElement('span');s.setAttribute('role','columnheader');s.textContent=title;head.append(s);}
 cards.prepend(head);
 function cell(cls){const n=document.createElement('div');n.className=cls;n.setAttribute('role','cell');return n;}
 for(const row of rows){
   const header=row.querySelector(':scope > header'),meta=row.querySelector(':scope > .ct-meta'),rep=row.querySelector(':scope > .ct-representative'),footer=row.querySelector(':scope > footer');
   const badge=header?.querySelector('.cb-badge'),amount=footer?.querySelector('strong'),pay=footer?.querySelector('div>span'),action=footer?.querySelector('a');
   if(!header||!meta||!rep||!footer||!badge||!amount||!pay||!action)continue;
   const status=cell('ct-list-status'),total=cell('ct-list-total'),act=cell('ct-list-action');
   status.append(badge,pay);total.append(amount);act.append(action);
   header.setAttribute('role','cell');meta.setAttribute('role','cell');rep.setAttribute('role','cell');
   row.setAttribute('role','row');row.replaceChildren(header,meta,rep,status,total,act);
 }
});

/* Four visible rows, preserving the server's filters and paging across old eight-row batches. */
document.addEventListener('DOMContentLoaded',()=>{
 const page=document.querySelector('body[data-server-page="company-bookings"] #pg.ct-directory'),table=page?.querySelector('.ct-reservation-table');if(!table)return;
 const rows=[...table.querySelectorAll('.ct-card')],total=Number(page.querySelector('.ct-results p>b')?.textContent||rows.length);
 const native=page.querySelector('.cb-pagination'),numbers=native?.querySelector('span[data-no-i18n]')?.textContent.trim().split('/').map(Number)||[];
 const serverPage=numbers[0]||1,serverPages=numbers[1]||1,fullPages=Math.ceil(total/4);
 if(rows.length<=4&&(!native||serverPages>=fullPages))return;
 const local=Math.ceil(rows.length/4);let slice=Math.max(1,Math.min(local,Number(new URL(location.href).searchParams.get('slice'))||1));
 const t=window.NX.i18n.t.bind(window.NX.i18n),nav=document.createElement('nav');nav.className='cb-pagination ct-four-pager';nav.setAttribute('aria-label',t('Reservation pages'));
 const previous=document.createElement('button'),next=document.createElement('button'),label=document.createElement('span');previous.type=next.type='button';previous.className=next.className='btn btn-ghost';previous.textContent=t('Previous');next.textContent=t('Next');label.setAttribute('aria-live','polite');nav.append(previous,label,next);
 if(native)native.replaceWith(nav);else table.after(nav);
 const current=()=>((serverPage-1)*2)+slice;
 function render(){rows.forEach((row,i)=>row.hidden=i<(slice-1)*4||i>=slice*4);label.textContent=t('Page')+' '+current()+' / '+fullPages;previous.disabled=current()<=1;next.disabled=current()>=fullPages;}
 function move(delta){const dest=slice+delta;if(dest>=1&&dest<=local){slice=dest;render();return;}const url=new URL(location.href);url.searchParams.set('page',String(serverPage+delta));url.searchParams.set('slice',delta<0?'2':'1');location.assign(url.href);}
 previous.addEventListener('click',()=>move(-1));next.addEventListener('click',()=>move(1));render();
});