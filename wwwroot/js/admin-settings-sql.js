// Enhance native MVC review forms; only the server validates and saves settings.
document.addEventListener('DOMContentLoaded',()=>{
 const NX=window.NX,page=NX.Portal.init({role:'admin',page:'admin-settings',title:'Platform settings',sub:'Review platform rules before applying changes.'});
 const content=document.getElementById('adminSettingsContent');if(!page||!content)return;
 page.replaceChildren(...Array.from(content.childNodes));content.remove();NX.i18n.walk?.(page);
 window.addEventListener('pageshow',event=>{if(event.persisted)location.reload();});
 const dialog=document.getElementById('adminSettingsDialog'),body=document.getElementById('asDialogBody');
 let active=null,opener=null;
 dialog?.querySelector('[data-as-close]').addEventListener('click',()=>dialog.close());
 dialog?.addEventListener('close',()=>{active?.abort();body.replaceChildren();document.body.classList.remove('am-modal-open');opener?.focus({preventScroll:true});});
 document.addEventListener('submit',async event=>{
  const form=event.target;if(!form.matches('[data-as-review]')||!dialog?.showModal)return;
  event.preventDefault();if(form.dataset.busy)return;
  form.dataset.busy='true';opener=event.submitter;const url=new URL(form.action);
  if(url.origin!==location.origin||url.pathname!=='/Admin/Settings/Review'){delete form.dataset.busy;return;}
  const controller=new AbortController();active=controller;const timer=setTimeout(()=>controller.abort(),15000);
  body.textContent=NX.i18n.t('Loading record…');body.setAttribute('aria-busy','true');dialog.showModal();document.body.classList.add('am-modal-open');
  try{
   const response=await fetch(url+'?partial=true',{method:'POST',body:new FormData(form),credentials:'same-origin',cache:'no-store',signal:controller.signal});
   const html=new DOMParser().parseFromString(await response.text(),'text/html'),section=html.querySelector('[data-as-record]');
   if(!section)throw Error('Review unavailable');
   if(dialog.open&&active===controller){body.replaceChildren(section);NX.i18n.walk?.(body);body.querySelector('button[type=submit]')?.focus({preventScroll:true});}
  }catch{if(dialog.open&&active===controller)body.textContent=NX.i18n.t('This record could not be loaded. Close the window and refresh before trying again.');}
  finally{clearTimeout(timer);delete form.dataset.busy;if(active===controller)body.removeAttribute('aria-busy');}
 });
 document.addEventListener('submit',event=>{const form=event.target;if(!form.matches('.as-confirm'))return;if(form.dataset.busy){event.preventDefault();return;}form.dataset.busy='true';form.querySelector('button[type=submit]').disabled=true;});
 function preview(){
  const number=key=>{const value=Number(document.getElementById('setting-'+key)?.value);return Number.isFinite(value)&&value>=0&&value<=100?value:null;};
  for(const [name,key,sign] of [['workspace-total','workspace_user_fee',1],['workspace-net','workspace_commission',-1],['expert-total','consultation_user_fee',1],['expert-net','consultation_commission',-1]]){
   const target=page.querySelector('[data-preview="'+name+'"]');if(!target)continue;const value=number(key);target.textContent=value===null?'—':(100+sign*value).toFixed(2)+' JOD';
  }
 }
 page.querySelectorAll('.as-form input').forEach(input=>input.addEventListener('input',preview));preview();
});
