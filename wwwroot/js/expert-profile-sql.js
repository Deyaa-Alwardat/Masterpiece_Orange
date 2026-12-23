document.addEventListener('DOMContentLoaded', () => {
  const NX = window.NX;
  const page = NX.Portal.init({role:'expert',page:'expert-profile',title:'Expert profile',sub:'Your personal details and how members see you.'});
  if (!page) return;
  const content = document.getElementById('expertProfileContent');
  page.replaceChildren(...Array.from(content.childNodes)); content.remove();
  document.body.classList.add('expert-profile-mounted');
  const form = document.getElementById('expertProfileForm');
  if (!form) return;
  // Native select fallback and the existing NEXUS accessible selector.
  document.body.dataset.themedControls='';
  form.querySelectorAll('select').forEach(select=>select.dataset.nxSelect='');
  if(!document.getElementById('nx-expert-profile-controls-style')){
    const css=document.createElement('link');css.id='nx-expert-profile-controls-style';css.rel='stylesheet';css.href='/shared/components/form-controls.css?v=20261224-expert-profile1';document.head.appendChild(css);
  }
  if(NX.FormControls)NX.FormControls.enhance(form);
  else if(!document.getElementById('nx-expert-profile-controls-script')){
    const script=document.createElement('script');script.id='nx-expert-profile-controls-script';script.src='/js/workspace-controls.js?v=20261224-expert-profile1';document.head.appendChild(script);
  }
  // Draft image preview stays local; nothing is uploaded until the user saves.
  const avatar=page.querySelector('.ep-avatar'),upload=form.elements['Edit.AvatarUpload'],remove=form.elements['Edit.RemoveAvatar'];
  const originalAvatar=avatar?.innerHTML; let objectUrl=null;
  function previewPhoto(){
    if(!avatar||!upload)return;
    if(objectUrl){URL.revokeObjectURL(objectUrl);objectUrl=null;}
    const file=upload.files?.[0];
    if(file&&file.size<=3*1024*1024&&['image/jpeg','image/png','image/webp'].includes(file.type)){
      objectUrl=URL.createObjectURL(file);const img=document.createElement('img');img.alt='';img.src=objectUrl;avatar.replaceChildren(img);
    } else if(remove?.checked){
      const label=document.createElement('span');label.dataset.noI18n='';label.textContent=(form.elements['Edit.Name']?.value||'').trim().split(/\s+/).slice(0,2).map(p=>Array.from(p)[0]||'').join('').toUpperCase();avatar.replaceChildren(label);
    }else if(originalAvatar!==undefined){avatar.innerHTML=originalAvatar;}
  }
  upload?.addEventListener('change',previewPhoto);remove?.addEventListener('change',previewPhoto);
  window.addEventListener('pagehide',()=>{if(objectUrl)URL.revokeObjectURL(objectUrl);});
  const name = form.elements['Edit.Name'], title = form.elements['Edit.Title'], rate = form.elements['Edit.HourlyRate'], skills = form.elements['Edit.SkillsText'];
  const preview = () => {
    document.getElementById('epPreviewTitle').textContent = name.value;
    document.getElementById('epPreviewHeadline').textContent = title.value;
    const amount = Number(rate.value);
    document.getElementById('epPreviewRate').textContent = Number.isFinite(amount) ? amount.toFixed(2) + ' JOD' : '—';
    document.querySelectorAll('[data-ep-skill]').forEach(button => {
      const selected = skills.value.split(/[,،]/).some(s => s.trim().toLocaleLowerCase() === button.dataset.epSkill.toLocaleLowerCase());
      button.setAttribute('aria-pressed', String(selected));
    });
  };
  form.addEventListener('input', () => { preview(); document.getElementById('epSaveStatus').textContent = NX.i18n.t('You have unsaved changes.'); });
  document.querySelectorAll('[data-ep-skill]').forEach(button => {
    button.hidden = false;
    button.addEventListener('click', () => {
      let values = skills.value.split(/[,،]/).map(s => s.trim()).filter(Boolean);
      if (button.getAttribute('aria-pressed') === 'true') values = values.filter(s => s.toLocaleLowerCase() !== button.dataset.epSkill.toLocaleLowerCase());
      else if (values.length < 20) values.push(button.dataset.epSkill);
      skills.value = values.join(', '); skills.dispatchEvent(new Event('input', {bubbles:true}));
    });
  });
  preview();
  form.addEventListener('submit', () => { document.getElementById('epSave').disabled = true; document.getElementById('epSaveStatus').textContent = NX.i18n.t('Saving your profile…'); });
  window.addEventListener('pageshow', () => { document.getElementById('epSave').disabled = false; });
  const errors = page.querySelector('.validation-summary-errors');
  if (errors) errors.focus({preventScroll:false});
});
