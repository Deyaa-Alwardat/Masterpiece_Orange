// Enhance native MVC review forms; only the server validates and saves settings.
document.addEventListener('DOMContentLoaded',()=>{
 const NX=window.NX,page=NX.Portal.init({role:'admin',page:'admin-settings',title:'Platform settings',sub:'Review platform rules before applying changes.'});
 const content=document.getElementById('adminSettingsContent');if(!page||!content)return;
 page.replaceChildren(...Array.from(content.childNodes));content.remove();NX.i18n.walk?.(page);
 const icons=['<path d="M4 7h16v12H4zM4 7l12-3 3 3M15 13h5"/>','<rect x="3" y="5" width="18" height="16" rx="2"/><path d="M16 3v4M8 3v4M3 11h18"/>','<path d="M12 3l8 3v6c0 5-3 8-8 10-5-2-8-5-8-10V6z"/><path d="m9 12 2 2 4-4"/>','<path d="m12 3 2.7 5.5 6.1.9-4.4 4.3 1 6.1-5.4-2.9-5.4 2.9 1-6.1-4.4-4.3 6.1-.9z"/>'];
 page.querySelectorAll('.am-tabs a').forEach((a,i)=>{if(icons[i])a.insertAdjacentHTML('afterbegin','<svg aria-hidden="true" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linejoin="round" stroke-linecap="round">'+icons[i]+'</svg>');});
 const previewPanel=page.querySelector('.as-preview');
 if(previewPanel){
  previewPanel.parentElement.prepend(previewPanel);
  const rtl=NX.i18n.rtl, localized=(en,ar)=>rtl?ar:en;
  const charts=document.createElement('div');charts.className='as-fee-charts';
  for(const [key,en,ar] of [['workspace','Workspace booking','حجز المساحة'],['expert','Expert session','جلسة الخبير']]){
   const item=document.createElement('div');item.className='as-fee-chart';item.dataset.feeChart=key;
   item.innerHTML='<div class="as-chart-title"><strong>'+localized(en,ar)+'</strong><span data-chart-total dir="ltr"></span></div><div class="as-bar" aria-hidden="true"><span class="as-provider-bar"></span><span class="as-platform-bar"></span></div><div class="as-chart-values"><span><i></i>'+localized('Provider','مقدم الخدمة')+' <b data-chart-provider dir="ltr"></b></span><span><i></i>NEXUS <b data-chart-platform dir="ltr"></b></span></div>';
   charts.append(item);
  }
  previewPanel.querySelector('.am-facts')?.after(charts);
 }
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
  const number=key=>{const raw=document.getElementById('setting-'+key)?.value;const value=Number(raw);return raw!=null&&raw.trim()!==''&&Number.isFinite(value)&&value>=0&&value<=100?value:null;};
  for(const [name,key,sign] of [['workspace-total','workspace_user_fee',1],['workspace-net','workspace_commission',-1],['expert-total','consultation_user_fee',1],['expert-net','consultation_commission',-1]]){
   const target=page.querySelector('[data-preview="'+name+'"]');if(!target)continue;const value=number(key);target.textContent=value===null?'—':(100+sign*value).toFixed(2)+' JOD';
  }
  for(const [kind,feeKey,commissionKey] of [['workspace','workspace_user_fee','workspace_commission'],['expert','consultation_user_fee','consultation_commission']]){
   const chart=page.querySelector('[data-fee-chart="'+kind+'"]');if(!chart)continue;
   const fee=number(feeKey),commission=number(commissionKey),valid=fee!==null&&commission!==null;
   const total=valid?100+fee:0,provider=valid?100-commission:0,platform=valid?fee+commission:0;
   const value=n=>valid?n.toFixed(2)+' JOD':'-';
   chart.querySelector('[data-chart-total]').textContent=value(total);
   chart.querySelector('[data-chart-provider]').textContent=value(provider);
   chart.querySelector('[data-chart-platform]').textContent=value(platform);
   chart.querySelector('.as-provider-bar').style.width=(valid?provider/total*100:0)+'%';
   chart.querySelector('.as-platform-bar').style.width=(valid?platform/total*100:0)+'%';
  }
 }
 page.querySelectorAll('.as-form input').forEach(input=>input.addEventListener('input',preview));preview();
});
