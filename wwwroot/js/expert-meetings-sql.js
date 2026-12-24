document.addEventListener('DOMContentLoaded',()=>{
 const NX=window.NX,page=NX.Portal.init({role:'expert',page:'expert-meetings',title:'Session requests',sub:'Manage your client sessions, payments and meeting access.'});if(!page)return;
 const content=document.getElementById('expertMeetingsContent');page.replaceChildren(...Array.from(content.childNodes));content.remove();document.body.classList.add('expert-meetings-mounted');
 const dialog=document.getElementById('expertMeetingDialog'),body=document.getElementById('emDialogBody');let opener,controller;
 document.addEventListener('click',async event=>{
  const back=event.target.closest('[data-em-back]');if(back&&dialog.contains(back)){event.preventDefault();dialog.close();return;}
  const link=event.target.closest('[data-meeting-preview]');if(!link||event.ctrlKey||event.metaKey||event.shiftKey||event.altKey||event.button!==0||!dialog.showModal)return;
  event.preventDefault();if(!dialog.contains(link))opener=link;controller?.abort();controller=new AbortController();const signal=controller.signal;
  body.textContent=NX.i18n.t('Loading session details…');body.setAttribute('aria-busy','true');if(!dialog.open)dialog.showModal();document.body.classList.add('em-dialog-open');
  try{const url=new URL(link.href,location.href);url.searchParams.set('partial','true');const response=await fetch(url,{signal,credentials:'same-origin',cache:'no-store'});if(!response.ok||response.redirected)throw new Error();const html=await response.text();if(signal.aborted||!dialog.open)return;body.innerHTML=html;const take=body.querySelector('.sa-published>p.sa-hint');if(take)take.textContent=document.documentElement.lang==='ar'?'\u0628\u0639\u062f \u0627\u0646\u062a\u0647\u0627\u0621 \u0627\u0644\u062c\u0644\u0633\u0629\u060c \u064a\u0645\u0643\u0646\u0643 \u0645\u0634\u0627\u0631\u0643\u0629 \u0645\u0644\u062e\u0635 \u0645\u064f\u0631\u0627\u062c\u064e\u0639 \u0648\u062e\u0637\u0648\u0627\u062a \u0639\u0645\u0644\u064a\u0629 \u0645\u0639 \u0627\u0644\u0639\u0645\u064a\u0644.':'After the session, you can share a reviewed summary and practical next steps with your client.';}
  catch(error){if(signal.aborted)return;body.replaceChildren();const note=document.createElement('p');note.textContent=NX.i18n.t('Session details are unavailable. Refresh the page and try again.');body.append(note);const fallback=document.createElement('a');fallback.href=link.href;fallback.className='btn btn-secondary';fallback.textContent=NX.i18n.t('Open session details');body.append(fallback);}
  finally{if(!signal.aborted)body.removeAttribute('aria-busy');}
 });
 dialog.querySelector('[data-em-close]').addEventListener('click',()=>dialog.close());dialog.addEventListener('close',()=>{document.body.classList.remove('em-dialog-open');controller?.abort();body.removeAttribute('aria-busy');opener?.focus({preventScroll:true});});
 document.addEventListener('submit',event=>{if(!event.target.matches('.em-confirm-form'))return;event.target.querySelector('button[type=submit]').disabled=true;});
 window.addEventListener('pageshow',()=>document.querySelectorAll('.em-confirm-form button[type=submit]').forEach(button=>button.disabled=false));
});
