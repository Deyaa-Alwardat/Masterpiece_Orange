/* NEXUS — public experts page: AI matchmaker, directory and consultation booking (shared component) */
document.addEventListener("DOMContentLoaded", async () => {
  const NX = window.NX;
  const root = NX.$("#mmRoot");
  try {
    await NX.expertsReady;
    await NX.Matchmaker.mount(root, { showUpcomingSessions: false });
    await NX.MatchStudio.decorate(root);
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
