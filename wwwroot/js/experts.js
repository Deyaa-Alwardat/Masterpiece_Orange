/* NEXUS — public experts page: AI matchmaker, directory and consultation booking (shared component) */
document.addEventListener("DOMContentLoaded", async () => {
  const NX = window.NX;
  const root = NX.$("#mmRoot");
  try {
    await NX.expertsReady;
    await NX.Matchmaker.mount(root, { showUpcomingSessions: false, publicDirectory: true });
    await NX.MatchStudio.decorate(root);
    // All public visitors get the same accessible directory controls.
    const tr = value => NX.i18n.rtl ? ({'Search experts':'البحث عن الخبراء','Keyboard shortcut':'اختصار لوحة المفاتيح'}[value] || NX.i18n.t(value)) : NX.i18n.t(value);
    const row = root.querySelector('.ex-market .tools-row');
    if(row){
      const names={eQ:'Search experts',eNeed:'Specialty',eCity:NX.i18n.rtl?'المحافظة':'Governorate',eWhere:'Location'};
      for(const [id,label] of Object.entries(names)){
        const tag=row.querySelector('label[for="'+id+'"]');
        if(tag){tag.classList.remove('sr');tag.textContent=tr(label);}
      }
      const selects=[...row.querySelectorAll('select')];selects.forEach(select=>{select.dataset.nxSelect='';if(select.id==='eCity')select.dataset.nxSearchSelect=NX.i18n.rtl?'ابحث عن محافظة':'Search governorates';if(select.id==='eNeed')select.dataset.nxSearchSelect=NX.i18n.rtl?'ابحث عن تخصص':'Search specialties';});
      const search=row.querySelector('#eQ'),open=row.querySelector('#eOpen'),count=row.querySelector('#exCount');
      if(search){search.autocomplete='off';search.placeholder=NX.i18n.rtl?'الاسم، التخصص أو المحافظة':'Name, specialty or governorate';} const description=root.querySelector('.ex-market .section-head p');if(description){description.textContent=NX.i18n.rtl?'ابحث بالاسم أو التخصص أو المحافظة واحجز الموعد المناسب.':'Search by name, specialty or governorate and book an available session.';description.setAttribute('data-no-i18n','');}
      if(count){
        count.setAttribute('role','status');count.setAttribute('aria-live','polite');
        const end=document.createElement('div');end.className='nx-filter-end';
        const clear=document.createElement('button');clear.type='button';clear.className='nx-filter-clear';clear.textContent=tr('Clear filters');
        count.before(end);end.append(clear,count);
        const state=()=>clear.hidden=![search?.value,open?.checked,...selects.map(s=>s.value)].some(Boolean);
        row.addEventListener('input',state);row.addEventListener('change',state);
        clear.addEventListener('click',()=>{
          if(search){search.value='';search.dispatchEvent(new Event('input',{bubbles:true}));}
          if(open){open.checked=false;open.dispatchEvent(new Event('change',{bubbles:true}));}
          selects.forEach(select=>{select.value='';select.dispatchEvent(new Event('change',{bubbles:true}));});
          state();search?.focus({preventScroll:true});
        });state();
      }
      document.body.dataset.themedControls='';
      if(!document.getElementById('nx-public-expert-controls-style')){
        const css=document.createElement('link');css.id='nx-public-expert-controls-style';css.rel='stylesheet';css.href=NX.versionedAsset('/shared/components/form-controls.css?v=20261224-public-expert-combo3');document.head.appendChild(css);
      }
      if(NX.FormControls)NX.FormControls.enhance(row);
      else if(!document.getElementById('nx-public-expert-controls-script')){
        const script=document.createElement('script');script.id='nx-public-expert-controls-script';script.src=NX.versionedAsset('/js/workspace-controls.js?v=20261224-public-expert-combo3');document.head.appendChild(script);
      }
    }
    const button=root.querySelector('#mtGo'),shortcut=button?.querySelector('kbd');
    if(button&&shortcut){
      const box=document.createElement('div');box.className='nx-match-action';
      const hint=document.createElement('span');hint.className='nx-match-shortcut';
      hint.textContent=tr('Keyboard shortcut')+': ';hint.append(shortcut);
      button.before(box);box.append(button,hint);
    }
    if(new URL(location.href).searchParams.get('from')==='home'){
      try {
        const raw=sessionStorage.getItem('nx_expert_home_draft');
        sessionStorage.removeItem('nx_expert_home_draft');
        const draft=raw?JSON.parse(raw):null,user=NX.Auth?.user(),scope=user?String(user.id)+':'+user.role:'guest',input=root.querySelector('#mtIn');
        if(input && !input.value.trim() && draft?.scope===scope && typeof draft.prompt==='string' && draft.prompt.trim().length>=12 && draft.prompt.length<=1200 && Number.isFinite(draft.createdAt) && Date.now()-draft.createdAt>=0 && Date.now()-draft.createdAt<=300000){
          input.value=draft.prompt;input.dispatchEvent(new Event('input',{bubbles:true}));
          input.focus({preventScroll:true});
          const note=document.createElement('p');note.className='matchmaking-input-help';note.textContent=NX.i18n.t('Your request is ready. Review it, then find your expert matches.');input.after(note);
        }
      }catch(_){ /* An optional draft must never block the expert directory. */ }
      const clean=new URL(location.href);clean.searchParams.delete('from');history.replaceState(null,'',clean.pathname+clean.search+clean.hash);
    }
    const handoff = new URL(location.href).searchParams.get('handoff');
    if (handoff) {
      try {
      const response = await fetch('/AI/Assistant/ExpertDraft?handoff=' + encodeURIComponent(handoff), { credentials: 'same-origin', cache: 'no-store' });
      if (response.ok) {
        const draft = await response.json(), input = root.querySelector('#mtIn');
        if (input && !input.value.trim() && typeof draft.prompt === 'string') {
          input.value = draft.prompt;
          input.dispatchEvent(new Event('input', { bubbles: true }));
          const note = document.createElement('p');
          note.className = 'matchmaking-input-help';
          note.textContent = NX.i18n.t('Your request is ready. Review it, then find your expert matches.');
          input.after(note);
        }
      }
      } catch (_) { /* Optional draft loading must not replace the expert directory. */ }
      const clean = new URL(location.href); clean.searchParams.delete('handoff'); history.replaceState(null, '', clean.pathname + clean.search + clean.hash);
    }
  } catch (error) {
    root.innerHTML = NX.errorBox(error.message);
  }
});
