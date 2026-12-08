document.addEventListener('DOMContentLoaded', () => {
  const NX = window.NX;
  const page = NX.Portal.init({role:'expert',page:'expert-profile',title:'Expert profile',sub:'Your personal details and how members see you.'});
  if (!page) return;
  const content = document.getElementById('expertProfileContent');
  page.replaceChildren(...Array.from(content.childNodes)); content.remove();
  document.body.classList.add('expert-profile-mounted');
  const form = document.getElementById('expertProfileForm');
  if (!form) return;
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
