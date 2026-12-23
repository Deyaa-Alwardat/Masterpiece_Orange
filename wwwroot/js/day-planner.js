/* The server owns validation and pricing. This file keeps planning and previews on one screen. */
document.addEventListener('DOMContentLoaded', () => {
  const NX = window.NX, t = value => NX.i18n.t(value);
  const page = NX.Portal.init({role:'user',page:'user-planner',title:'Plan my day',sub:'Your workspace, your team and the right expertise — one clear plan.'});
  const content = document.getElementById('plannerContent');
  if (!page || !content) return;
  page.replaceChildren(...Array.from(content.childNodes)); content.remove();
  let pending = false, observer, maps = [], detailRequest;

  function mount(host) {
    if (host.dataset.mounted || !NX.Room3D || !host.clientWidth) return;
    const source = JSON.parse(host.previousElementSibling.textContent), space = source.data.space;
    const picked = [...space.desks,...space.rooms].filter(u=>source.picked.includes(u.sqlId)).map(u=>u.id);
    host.dataset.mounted = 'true';
    maps.push({host,map:NX.Room3D.mount(host,{...space,picked,manage:true,readOnly:true,label:t('Suggested workspace arrangement')})});
  }
  function releaseMaps(container) {
    maps = maps.filter(item=>{
      if (container && !container.contains(item.host)) return true;
      item.map.destroy(); return false;
    });
  }
  function watchMaps(container) {
    container.querySelectorAll('[data-plan-map]').forEach(host=>observer ? observer.observe(host) : mount(host));
  }
  function showError(container, message) {
    const p = document.createElement('p'); p.className='dp-notice dp-error';p.setAttribute('role','alert');p.textContent=t(message);container.replaceChildren(p);
  }
  function wire() {
    const prompt=page.querySelector('#plannerPrompt'),count=page.querySelector('#promptCount');
    prompt?.addEventListener('input',()=>{
      count.textContent=prompt.value.length;
      page.querySelector('[name="Form.Prompt"]').value=prompt.value;
      page.querySelector('[name="Form.AnalysisId"]').value='';
    });
    page.querySelectorAll('[data-plan-example]').forEach(button=>button.addEventListener('click',()=>{
      prompt.value=button.dataset.planExample;prompt.dispatchEvent(new Event('input'));prompt.focus();
    }));
    prompt?.addEventListener('keydown',event=>{
      if(event.key==='Enter'&&!event.shiftKey&&!event.isComposing){event.preventDefault();if(!pending&&!prompt.closest('form').querySelector('button[type=submit]').disabled)prompt.closest('form').requestSubmit();}
    });
    page.querySelectorAll('[data-edit-plan]').forEach(button=>button.addEventListener('click',()=>{
      page.querySelector('.dp-request-shell').open=true;
      const details=page.querySelector('#plannerAdvanced');details.open=true;details.scrollIntoView({block:'center'});details.querySelector('input[type=date]').focus();
    }));
    page.querySelector('[data-rewrite-plan]')?.addEventListener('click',()=>{page.querySelector('.dp-request-shell').open=true;prompt.focus();});
    page.querySelector('[data-plan-budget]')?.addEventListener('click',event=>{
      const budget=page.querySelector('#Form_MaxBudget');budget.value=event.currentTarget.dataset.planBudget;budget.closest('form').requestSubmit();
    });
    function fields(){
      const hourly=page.querySelector('#Form_DurationType')?.value==='hourly';
      page.querySelectorAll('.dp-hours').forEach(row=>{row.hidden=!hourly;row.querySelector('input').required=hourly;row.querySelector('input').disabled=!hourly;});
      const need=page.querySelector('#Form_NeedExpert')?.checked,expertise=page.querySelector('#plannerExpertTopic');
      if(expertise){expertise.hidden=!need;expertise.querySelector('input').required=need;}
    }
    page.querySelector('#Form_DurationType')?.addEventListener('change',fields);
    page.querySelector('#Form_NeedExpert')?.addEventListener('change',fields);fields();

    page.querySelectorAll('[data-planner-form]').forEach(form=>form.addEventListener('submit',async event=>{
      event.preventDefault();if(pending)return;
      pending=true;form.setAttribute('aria-busy','true');document.body.classList.add('dp-thinking');document.body.classList.toggle('dp-ai-thinking',form.dataset.plannerForm==='ai');
      const button=form.querySelector('button[type=submit]'),working=page.querySelector('#plannerWorking');button.disabled=true;working.hidden=false;
      working.querySelector('.dp-spinner').hidden=false;
      working.querySelector('[data-working-text]').textContent=t(form.dataset.plannerForm==='ai'?'AI is planning your day…':'Checking workspace prices, availability and expert times…');
      const request=new AbortController(),timer=setTimeout(()=>request.abort(),75000);
      try{
        const response=await fetch(form.action,{method:'POST',body:new FormData(form),credentials:'same-origin',signal:request.signal});
        const url=new URL(response.url);
        if(url.origin!==location.origin||!url.pathname.startsWith('/Users/Planner')){location.assign(response.url);return;}
        const documentResult=new DOMParser().parseFromString(await response.text(),'text/html'),next=documentResult.getElementById('plannerContent');
        if(!next)throw Error('Unexpected planning response');
        observer?.disconnect();releaseMaps();
        page.replaceChildren(...Array.from(next.childNodes));
        document.body.classList.toggle('dp-show-results',documentResult.body.classList.contains('dp-show-results'));
        // A successful POST redirects to this saved GET URL. Refresh never resubmits it.
        if(response.redirected)history.replaceState(null,'',url.pathname+url.search);
        wire();
        const result=page.querySelector('#plannerResults');
        if(result){result.scrollIntoView({block:'start'});result.setAttribute('tabindex','-1');result.focus({preventScroll:true});}
      }catch(error){
        working.querySelector('.dp-spinner').hidden=true;
        const text=working.querySelector('[data-working-text]');text.textContent=t('We could not finish this request. Your message is still here. Please try again.');
      }finally{
        clearTimeout(timer);pending=false;document.body.classList.remove('dp-thinking','dp-ai-thinking');
        if(form.isConnected){form.removeAttribute('aria-busy');button.disabled=false;}
      }
    }));

    const dialog=page.querySelector('#planDialog'),dialogContent=dialog?.querySelector('[data-plan-content]');
    page.querySelectorAll('[data-plan-open]').forEach(link=>link.addEventListener('click',async event=>{
      if(event.ctrlKey||event.metaKey||event.shiftKey||event.altKey||!dialog?.showModal)return;
      event.preventDefault();detailRequest?.abort();detailRequest=new AbortController();
      const loading=document.createElement('p');loading.className='dp-dialog-loading';loading.textContent=t('Checking this plan…');dialogContent.replaceChildren(loading);
      dialog.showModal();document.body.classList.add('dp-dialog-open');
      try{
        const response=await fetch(link.href,{headers:{'X-Requested-With':'XMLHttpRequest'},credentials:'same-origin',signal:detailRequest.signal});
        if(!response.ok||response.redirected)throw Error('Plan unavailable');
        const doc=new DOMParser().parseFromString(await response.text(),'text/html');
        dialogContent.replaceChildren(...Array.from(doc.body.childNodes));NX.i18n.walk?.(dialogContent);watchMaps(dialogContent);
      }catch(error){if(error.name!=='AbortError')showError(dialogContent,'This plan could not be loaded. Close this window and try again.');}
    }));
    dialog?.querySelector('[data-close-plan]')?.addEventListener('click',()=>dialog.close());
    dialog?.addEventListener('click',event=>{if(event.target===dialog){const box=dialog.getBoundingClientRect();if(event.clientX<box.left||event.clientX>box.right||event.clientY<box.top||event.clientY>box.bottom)dialog.close();}});
    dialog?.addEventListener('close',()=>{detailRequest?.abort();dialogContent.querySelectorAll('[data-plan-map]').forEach(host=>observer?.unobserve(host));releaseMaps(dialogContent);dialogContent.replaceChildren();document.body.classList.remove('dp-dialog-open');});
    observer='IntersectionObserver' in window?new IntersectionObserver(entries=>entries.forEach(entry=>{if(entry.isIntersecting){mount(entry.target);observer.unobserve(entry.target);}}),{rootMargin:'120px'}):null;
    watchMaps(page);NX.i18n.walk?.(page);
  }
  wire();
  window.addEventListener('pagehide',()=>{detailRequest?.abort();observer?.disconnect();releaseMaps();});
  window.addEventListener('pageshow',event=>{if(event.persisted)location.reload();});
});
