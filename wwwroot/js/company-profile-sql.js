/* Native profile forms. Drafts stay in memory and company records are never browser-stored. */
document.addEventListener('DOMContentLoaded',()=>{
 const NX=window.NX,t=text=>NX.i18n.t(text),content=document.getElementById('companyProfileContent');
 const page=NX.Portal.init({role:'company',page:'company-profile',title:'Company profile',sub:'Your account and company details, clearly separated.'});if(!page||!content)return;
 page.replaceChildren(...Array.from(content.childNodes));content.remove();document.body.classList.add('company-profile-mounted');

 // Preserve each native form, including its draft, validation and original submit endpoint.
 const tabs=page.querySelector('.cp-tabs'),account=page.querySelector('.cp-account'),intro=page.querySelector('.cp-intro');
 const svg=name=>{const s=document.createElementNS('http://www.w3.org/2000/svg','svg');s.setAttribute('class','i');s.setAttribute('aria-hidden','true');const u=document.createElementNS(s.namespaceURI,'use');u.setAttribute('href','#i-'+name);s.append(u);return s;};
 if(tabs&&account&&intro){
   const identity=document.createElement('div');identity.className='cp-identity';
   const actions=document.createElement('div');actions.className='cp-summary-actions';
   const avatar=account.querySelector('.cp-avatar'),label=account.querySelector('.cp-eyebrow'),title=account.querySelector('h2'),email=account.querySelector('p[data-no-i18n]'),status=account.querySelector('.cp-status'),signin=account.querySelector('.cp-small'),back=intro.querySelector('a');
   const raw=status?.textContent.trim();if(status){status.dataset.state=['approved','pending','suspended'].find((s,i)=>[ ['Approved company',t('Approved company')],['Under review',t('Under review')],['Company access is paused',t('Company access is paused')] ][i].includes(raw))||'missing';if(status.dataset.state==='approved')status.prepend(svg('check'));}
   if(avatar&&label&&title&&email&&status&&signin&&back){
     identity.append(label,title,email);actions.append(status,back);const arrow=svg('arrow-left');arrow.replaceChildren();arrow.setAttribute('viewBox','0 0 24 24');const path=document.createElementNS(arrow.namespaceURI,'path');path.setAttribute('d','M14 6l-6 6 6 6M8 12h12');path.setAttribute('fill','none');path.setAttribute('stroke','currentColor');path.setAttribute('stroke-width','2');path.setAttribute('stroke-linecap','round');path.setAttribute('stroke-linejoin','round');arrow.append(path);arrow.style.transform=document.documentElement.dir==='rtl'?'rotate(180deg)':'';back.prepend(arrow);
     signin.classList.add('cp-signin');account.replaceChildren(avatar,identity,actions,signin);account.classList.add('cp-summary');intro.before(account);intro.remove();
   }
   const links=[...tabs.querySelectorAll('a[href^="#"]')],panels=links.map(a=>page.querySelector(a.getAttribute('href'))).filter(Boolean);
   links.forEach((a,i)=>{a.prepend(svg(['user','building','shield'][i]));});
   const defaultId='personal-details';
   const idFromHash=()=>panels.some(p=>'#'+p.id===location.hash)?location.hash.slice(1):defaultId;
   function show(id){window.NX.FormControls?.close();panels.forEach(p=>p.hidden=p.id!==id);links.forEach(a=>{if(a.getAttribute('href')==='#'+id)a.setAttribute('aria-current','page');else a.removeAttribute('aria-current');});}
   const errorPanel=panels.find(p=>p.querySelector('.field-validation-error,.input-validation-error,[data-conflict="true"]'))||panels.find(p=>p.id==='account-security'&&p.querySelector('details[open]'));
   show(errorPanel?.id||idFromHash());
   links.forEach(a=>a.addEventListener('click',event=>{if(event.ctrlKey||event.metaKey||event.shiftKey||event.altKey)return;event.preventDefault();const hash=a.getAttribute('href');if(location.hash!==hash)history.pushState(null,'',hash);show(hash.slice(1));}));
   window.addEventListener('popstate',()=>show(idFromHash()));window.addEventListener('hashchange',()=>show(idFromHash()));

   // Company identity comes from the existing server-backed company fields, not sample data.
   const companyName=page.querySelector('#CompanyEdit_Name')?.defaultValue.trim(),industry=page.querySelector('#CompanyEdit_Industry')?.defaultValue.trim(),city=page.querySelector('#CompanyEdit_City');
   const companyBlock=document.createElement('div');companyBlock.className='cp-business-identity';
   if(companyName&&account.classList.contains('cp-summary')){
     const companyLabel=document.createElement('span');companyLabel.className='cp-eyebrow';companyLabel.textContent=t('Company');
     const companyTitle=document.createElement('h2');companyTitle.textContent=companyName;companyTitle.setAttribute('data-no-i18n','');companyTitle.dir='auto';
     const meta=document.createElement('p');meta.className='cp-business-meta';
     if(industry){const industryText=document.createElement('span');industryText.textContent=industry;industryText.setAttribute('data-no-i18n','');meta.append(svg('building'),industryText);}
     if(city?.value){const cityText=document.createElement('span');cityText.textContent=t(city.selectedOptions[0]?.textContent.trim()||city.value);if(industry)meta.append(document.createTextNode(' · '));meta.append(cityText);}
     companyBlock.append(companyLabel,companyTitle);if(meta.childNodes.length)companyBlock.append(meta);
     const representative=document.createElement('div');representative.className='cp-representative';representative.append(avatar,identity);
     account.prepend(companyBlock);companyBlock.after(representative);account.classList.add('cp-company-summary');
   }
   const upload=page.querySelector('#Personal_AvatarUpload');
   if(upload&&avatar&&identity){
     const changePhoto=document.createElement('button');changePhoto.type='button';changePhoto.className='cp-change-photo';changePhoto.setAttribute('data-no-i18n','');
     changePhoto.textContent=document.documentElement.lang==='ar'||document.documentElement.dir==='rtl'?'\u062a\u063a\u064a\u064a\u0631 \u0627\u0644\u0635\u0648\u0631\u0629':'Change photo';
     const photoIcon=document.createElementNS('http://www.w3.org/2000/svg','svg');photoIcon.setAttribute('class','i');photoIcon.setAttribute('viewBox','0 0 24 24');photoIcon.setAttribute('aria-hidden','true');const camera=document.createElementNS(photoIcon.namespaceURI,'path');camera.setAttribute('d','M4 6h4l2-3h4l2 3h4a2 2 0 0 1 2 2v11a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2Zm8 4a4 4 0 1 0 0 8 4 4 0 0 0 0-8Z');camera.setAttribute('fill','none');camera.setAttribute('stroke','currentColor');camera.setAttribute('stroke-width','1.7');camera.setAttribute('stroke-linejoin','round');photoIcon.append(camera);changePhoto.prepend(photoIcon);identity.append(changePhoto);
     changePhoto.addEventListener('click',()=>{if(location.hash!=='#personal-details')history.pushState(null,'','#personal-details');show('personal-details');upload.click();});
     const original=[...avatar.childNodes].map(n=>n.cloneNode(true));let previewUrl=null;
     const restorePhoto=()=>{if(previewUrl){URL.revokeObjectURL(previewUrl);previewUrl=null;avatar.replaceChildren(...original.map(n=>n.cloneNode(true)));}};
     upload.addEventListener('change',()=>{restorePhoto();const file=upload.files?.[0];if(!file||!['image/jpeg','image/png','image/webp'].includes(file.type)||file.size>3*1024*1024)return;previewUrl=URL.createObjectURL(file);const img=document.createElement('img');img.alt=t('Profile photo');img.addEventListener('error',restorePhoto,{once:true});img.src=previewUrl;avatar.replaceChildren(img);});
     upload.form?.addEventListener('reset',()=>setTimeout(()=>{if(!upload.files?.length)restorePhoto();},0));
   }


   // Layout the company and the representative as two distinct identities.
   if(account.classList.contains('cp-company-summary')&&upload?.form){
     const rep=account.querySelector('.cp-representative'),fields=upload.form.querySelector('.cp-fields'),photoField=upload.closest('.cp-field');
     if(rep&&fields&&photoField){
       const businessMark=document.createElement('span');businessMark.className='cp-business-mark';businessMark.append(svg('building'));
       companyBlock.before(businessMark);account.classList.add('cp-business-banner');
       const split=document.createElement('div');split.className='cp-personal-layout';
       const photoPane=document.createElement('div');photoPane.className='cp-personal-photo';
       const selected=document.createElement('p');selected.className='cp-selected-photo';selected.setAttribute('data-no-i18n','');selected.setAttribute('role','status');
       photoField.classList.add('cp-photo-input');upload.tabIndex=-1;
       photoField.prepend(selected);photoPane.append(rep,photoField,signin);fields.before(split);split.append(photoPane,fields);
       upload.addEventListener('change',()=>{selected.textContent=upload.files?.[0]?.name||'';});
       upload.form.addEventListener('reset',()=>setTimeout(()=>{selected.textContent=upload.files?.[0]?.name||'';},0));
       const edit=page.querySelector('.cp-change-photo');if(edit)edit.classList.add('btn','btn-ghost');

       const photoHint=photoField.querySelector('p.cp-small');
       const rtl=document.documentElement.dir==='rtl'||document.documentElement.lang==='ar';
       if(photoHint&&upload.form.dataset.retry!=='true'){photoHint.textContent=rtl?'JPG, PNG, WebP \u00b7 \u062d\u062a\u0649 3 MB':'JPG, PNG or WebP \u00b7 up to 3 MB';photoHint.setAttribute('data-no-i18n','');}
       signin.textContent=rtl?'\u0628\u0631\u064a\u062f \u062a\u0633\u062c\u064a\u0644 \u0627\u0644\u062f\u062e\u0648\u0644 \u0645\u062d\u0645\u064a \u0648\u0645\u0646\u0641\u0635\u0644 \u0639\u0646 \u0628\u0631\u064a\u062f \u0627\u0644\u0634\u0631\u0643\u0629.':'Protected sign-in email, separate from business contact.';
       signin.setAttribute('data-no-i18n','');

       page.classList.add('cp-profile-editor');
     }
   }

   page.dataset.companyProfileRefined='true';
 }

 const forms=Array.from(page.querySelectorAll('[data-cp-form]')),initial=new Map(),dirty=new Map();let submitting=false;
 const state=form=>JSON.stringify(Array.from(new FormData(form)).filter(([key])=>key!=='__RequestVerificationToken').map(([key,value])=>[key,value instanceof File?{name:value.name,size:value.size,lastModified:value.name?value.lastModified:0}:value]));
 const changed=form=>state(form)!==initial.get(form);
 function update(form){dirty.set(form,changed(form));const label=form.querySelector('[data-cp-state]');if(label)label.textContent=t(dirty.get(form)?'You have unsaved changes':'No unsaved changes');const save=form.querySelector('button[type=submit]');if(save)save.disabled=form.dataset.conflict==='true'||(!dirty.get(form)&&form.dataset.retry!=='true');}
 forms.forEach(form=>{
 initial.set(form,state(form));dirty.set(form,false);form.addEventListener('input',()=>{form.querySelector('[name="Password.ConfirmPassword"]')?.setCustomValidity('');update(form)});form.addEventListener('change',()=>update(form));
 form.addEventListener('reset',event=>{if(form.dataset.conflict==='true'){event.preventDefault();if(Array.from(dirty.values()).some(Boolean)&&!confirm(t('Reloading will discard unsaved profile changes. Continue?')))return;submitting=true;location.assign('/Companies/Profile');return;}setTimeout(()=>update(form),0)});
 form.addEventListener('submit',event=>{
 if(submitting||form.dataset.conflict==='true'){event.preventDefault();return;}if(!form.reportValidity()){event.preventDefault();return;}
 const next=form.querySelector('[name="Password.NewPassword"]'),confirmPassword=form.querySelector('[name="Password.ConfirmPassword"]');if(next&&next.value!==confirmPassword.value){event.preventDefault();confirmPassword.setCustomValidity(t('The new passwords do not match.'));confirmPassword.reportValidity();return;}
 if(forms.some(other=>other!==form&&changed(other))&&!confirm(t('The other form has unsaved changes. Saving this form will discard them. Continue?'))){event.preventDefault();return;}
 if(form.matches('[data-company-form]')){const name=form.querySelector('[name="CompanyEdit.Name"]'),tax=form.querySelector('[name="CompanyEdit.TaxId"]');if((name.value.trim()!==name.defaultValue.trim()||tax.value.trim().toUpperCase()!==tax.defaultValue.trim().toUpperCase())&&!confirm(t('Changing company identity may send the company back for review and pause new bookings. Continue?'))){event.preventDefault();return;}}
 submitting=true;form.querySelector('button[type=submit]').disabled=true;form.setAttribute('aria-busy','true');
 });update(form);
 });

 // Apply the platform's existing themed controls to these native MVC fields.
 const profileSelects=[...page.querySelectorAll('.cp-field select')];
 if(profileSelects.length){
   document.body.setAttribute('data-themed-controls','');
   for(const select of profileSelects){
     select.dataset.nxSelect='true';
     if(select.id==='Personal_City'||select.id==='CompanyEdit_City')select.dataset.nxSearchSelect=t('Choose a governorate');
   }
   const loadControls=()=>window.NX.FormControls?.enhance(page);
   if(!document.querySelector('link[href*="/shared/components/form-controls"]')){
     const styles=document.createElement('link');styles.rel='stylesheet';styles.href=NX.versionedAsset('/shared/components/form-controls.css?v=20261224-company-profile-forms1');document.head.append(styles);
   }
   if(window.NX.FormControls)loadControls();
   else if(!document.querySelector('script[src*="/js/workspace-controls.js"]')){
     const script=document.createElement('script');script.src=NX.versionedAsset('/js/workspace-controls.js?v=20261224-company-profile-forms1');script.onload=loadControls;document.head.append(script);
   }
 }

 page.querySelectorAll('img').forEach(img=>img.addEventListener('error',()=>img.remove()));
 window.addEventListener('beforeunload',event=>{if(!submitting&&forms.some(changed)){event.preventDefault();event.returnValue=''}});
 window.addEventListener('pageshow',event=>{if(event.persisted)location.reload()});page.querySelector('.cp-notice[tabindex]')?.focus({preventScroll:true});NX.i18n.walk?.(page);
});
