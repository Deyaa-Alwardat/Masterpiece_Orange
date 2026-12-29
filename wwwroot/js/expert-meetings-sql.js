document.addEventListener('DOMContentLoaded',()=>{
 const NX=window.NX,page=NX.Portal.init({role:'expert',page:'expert-meetings',title:'Session requests',sub:'Manage your client sessions, payments and meeting access.'});if(!page)return;
 const content=document.getElementById('expertMeetingsContent');page.replaceChildren(...Array.from(content.childNodes));content.remove();document.body.classList.add('expert-meetings-mounted');
 const dialog=document.getElementById('expertMeetingDialog'),body=document.getElementById('emDialogBody');let opener,controller;
 // The server's existing detail review decides which quick actions are allowed.
 // GET only: selecting a button opens the existing protected confirmation, never commits a decision.
 for(const row of page.querySelectorAll('.nx-request-row:has(.nx-request-status[data-status="requested"])')){
  const actions=row.querySelector('.meeting-actions'),view=actions?.querySelector('[data-meeting-preview]');if(!actions||!view)continue;
  const url=new URL(view.href,location.href);url.searchParams.set('partial','true');
  fetch(url,{credentials:'same-origin',cache:'no-store'}).then(async res=>{
    if(!res.ok||res.redirected||!row.isConnected)return;
    const parsed=new DOMParser().parseFromString(await res.text(),'text/html');
    for(const allowed of parsed.querySelectorAll('.meeting-actions a[data-meeting-preview]')){
      const target=new URL(allowed.getAttribute('href'),location.href),intent=target.searchParams.get('intent');
      if(target.origin!==location.origin||target.pathname.toLowerCase()!=='/experts/meetings/details'||!['approve','decline'].includes(intent)||actions.querySelector('[data-em-quick="'+intent+'"]'))continue;
      const link=document.createElement('a');link.href=target.href;link.className='btn btn-sm em-quick-action '+(intent==='approve'?'nx-ex-accept':'nx-ex-decline');link.dataset.meetingPreview='';link.dataset.emQuick=intent;
      link.textContent=NX.i18n.t(intent==='approve'?'Approve':'Decline');actions.append(link);
    }
    if(actions.querySelector('[data-em-quick]'))row.classList.add('em-has-quick');
  }).catch(()=>{});
 }


 // During the running 12-row build, group the existing results into four-row pages.
 // Once the server uses four-row pagination, keep its native links unchanged.
 const list=page.querySelector('.meetings-list'),cards=list?[...list.querySelectorAll('.nx-request-row')]:[];
 const oldNav=page.querySelector('.em-pagination'),total=Number(page.querySelector('.meetings-filter-bar .hint b')?.textContent||cards.length);
 const oldNumbers=oldNav?[...oldNav.querySelectorAll('span b')].map(x=>Number(x.textContent)):[],serverPage=oldNumbers[0]||1,serverPages=oldNumbers[1]||1;
 const fullPages=Math.ceil(total/4);
 if(cards.length>4||(oldNav&&serverPages<fullPages)){
  const localPages=Math.max(1,Math.ceil(cards.length/4));let slice=Math.max(1,Math.min(localPages,Number(new URL(location.href).searchParams.get('slice'))||1));
  const nav=document.createElement('nav');nav.className='em-pagination em-four-pager';nav.setAttribute('aria-label',NX.i18n.t('Session pages'));
  const prev=document.createElement('button'),next=document.createElement('button'),count=document.createElement('span');prev.type=next.type='button';prev.className=next.className='btn btn-secondary';prev.textContent=NX.i18n.t('Previous');next.textContent=NX.i18n.t('Next');count.setAttribute('aria-live','polite');nav.append(prev,count,next);
  if(oldNav)oldNav.replaceWith(nav);else list.after(nav);
  const global=()=>((serverPage-1)*3)+slice;
  function render(){cards.forEach((card,i)=>{card.hidden=i<(slice-1)*4||i>=slice*4;});count.textContent=NX.i18n.t('Page')+' '+global()+' / '+fullPages;prev.disabled=global()<=1;next.disabled=global()>=fullPages;}
  function navigate(direction){const newSlice=slice+direction;if(newSlice>=1&&newSlice<=localPages){slice=newSlice;render();return;}
    const dest=new URL(location.href);dest.searchParams.set('page',String(serverPage+direction));dest.searchParams.set('slice',direction<0?'3':'1');location.assign(dest.href);
  }
  prev.addEventListener('click',()=>navigate(-1));next.addEventListener('click',()=>navigate(1));render();
 }
 function compactDecision(intent){
   if(!['approve','decline'].includes(intent))return;
   const form=body.querySelector('form.em-confirm-form'),notice=body.querySelector('.em-details>.em-notice:not(.error)'),submit=form?.querySelector('button[type=submit]');
   if(!form||!notice||!submit||form.querySelector('[name=Action]')?.value!==intent||!form.querySelector('[name=ReviewToken]')?.value||body.querySelector('.em-notice.error'))return;
   const approve=intent==='approve',section=document.createElement('section');section.className='em-decision '+(approve?'em-approve':'em-decline');
   const icon=document.createElement('div');icon.className='em-decision-icon';icon.setAttribute('aria-hidden','true');
   icon.innerHTML=approve?'<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" stroke-linejoin="round"><path d="m5 12 4 4L19 6"/></svg>':'<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round"><path d="m6 6 12 12M18 6 6 18"/></svg>';
   const heading=document.createElement('h2');heading.textContent=NX.i18n.t(approve?'Approve session?':'Decline session?');
   const ref=body.querySelector('.em-details>.em-badge');const label=document.createElement('span');label.className='em-decision-ref';label.textContent=ref?.textContent||'';
   notice.querySelector('h3')?.remove();submit.textContent=NX.i18n.t(approve?'Approve':'Decline');const cancel=form.querySelector('[data-em-back]');if(cancel)cancel.textContent=NX.i18n.t('Cancel');
   section.append(icon,heading,label,notice,form);body.replaceChildren(section);dialog.classList.add('em-decision-mode');
 }
 document.addEventListener('click',async event=>{
  const back=event.target.closest('[data-em-back]');if(back&&dialog.contains(back)){event.preventDefault();dialog.close();return;}
  const link=event.target.closest('[data-meeting-preview]');if(!link||event.ctrlKey||event.metaKey||event.shiftKey||event.altKey||event.button!==0||!dialog.showModal)return;
  event.preventDefault();if(!dialog.contains(link))opener=link;controller?.abort();controller=new AbortController();const signal=controller.signal;
  body.textContent=NX.i18n.t('Loading session details…');body.setAttribute('aria-busy','true');if(!dialog.open)dialog.showModal();document.body.classList.add('em-dialog-open');
  try{const url=new URL(link.href,location.href);url.searchParams.set('partial','true');const response=await fetch(url,{signal,credentials:'same-origin',cache:'no-store'});if(!response.ok||response.redirected)throw new Error();const html=await response.text();if(signal.aborted||!dialog.open)return;body.innerHTML=html;compactDecision(url.searchParams.get('intent'));const take=body.querySelector('.sa-published>p.sa-hint');if(take)take.textContent=document.documentElement.lang==='ar'?'\u0628\u0639\u062f \u0627\u0646\u062a\u0647\u0627\u0621 \u0627\u0644\u062c\u0644\u0633\u0629\u060c \u064a\u0645\u0643\u0646\u0643 \u0645\u0634\u0627\u0631\u0643\u0629 \u0645\u0644\u062e\u0635 \u0645\u064f\u0631\u0627\u062c\u064e\u0639 \u0648\u062e\u0637\u0648\u0627\u062a \u0639\u0645\u0644\u064a\u0629 \u0645\u0639 \u0627\u0644\u0639\u0645\u064a\u0644.':'After the session, you can share a reviewed summary and practical next steps with your client.';}
  catch(error){if(signal.aborted)return;body.replaceChildren();const note=document.createElement('p');note.textContent=NX.i18n.t('Session details are unavailable. Refresh the page and try again.');body.append(note);const fallback=document.createElement('a');fallback.href=link.href;fallback.className='btn btn-secondary';fallback.textContent=NX.i18n.t('Open session details');body.append(fallback);}
  finally{if(!signal.aborted)body.removeAttribute('aria-busy');}
 });
 dialog.querySelector('[data-em-close]').addEventListener('click',()=>dialog.close());dialog.addEventListener('close',()=>{document.body.classList.remove('em-dialog-open');dialog.classList.remove('em-decision-mode');controller?.abort();body.removeAttribute('aria-busy');opener?.focus({preventScroll:true});});
 document.addEventListener('submit',event=>{if(!event.target.matches('.em-confirm-form'))return;event.target.querySelector('button[type=submit]').disabled=true;});
 window.addEventListener('pageshow',()=>document.querySelectorAll('.em-confirm-form button[type=submit]').forEach(button=>button.disabled=false));
});


