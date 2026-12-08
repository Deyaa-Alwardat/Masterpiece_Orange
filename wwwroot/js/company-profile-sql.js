/* Native profile forms. Drafts stay in memory and company records are never browser-stored. */
document.addEventListener('DOMContentLoaded',()=>{
 const NX=window.NX,t=text=>NX.i18n.t(text),content=document.getElementById('companyProfileContent');
 const page=NX.Portal.init({role:'company',page:'company-profile',title:'Company profile',sub:'Your account and company details, clearly separated.'});if(!page||!content)return;
 page.replaceChildren(...Array.from(content.childNodes));content.remove();document.body.classList.add('company-profile-mounted');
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
 page.querySelectorAll('img').forEach(img=>img.addEventListener('error',()=>img.remove()));
 window.addEventListener('beforeunload',event=>{if(!submitting&&forms.some(changed)){event.preventDefault();event.returnValue=''}});
 window.addEventListener('pageshow',event=>{if(event.persisted)location.reload()});page.querySelector('.cp-notice[tabindex]')?.focus({preventScroll:true});NX.i18n.walk?.(page);
});
