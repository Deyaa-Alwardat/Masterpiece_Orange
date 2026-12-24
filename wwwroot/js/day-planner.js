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
  function enhancePlannerLayout(){
    const layout=page.querySelector('.dp-chat-layout'), panel=layout?.querySelector('.dp-prompt');
    if(!layout||!panel||layout.querySelector('.dp-guide'))return;
    const ar=NX.i18n.rtl,tr=(en,a)=>ar?a:en;
    const header=panel.querySelector('header');if(header){header.classList.remove('sr');header.className='dp-composer-heading';const title=header.querySelector('h2');if(title)title.textContent=tr('Tell us what you need','\u0627\u062d\u0643\u0650 \u0644\u0646\u0627 \u0645\u0627 \u062a\u062d\u062a\u0627\u062c');const hint=document.createElement('p');hint.textContent=tr('Include the city, date, group size, budget and expertise if needed.','\u062d\u062f\u062f \u0627\u0644\u0645\u062d\u0627\u0641\u0638\u0629 \u0648\u0627\u0644\u062a\u0627\u0631\u064a\u062e \u0648\u0639\u062f\u062f \u0627\u0644\u0623\u0634\u062e\u0627\u0635 \u0648\u0627\u0644\u0645\u064a\u0632\u0627\u0646\u064a\u0629 \u0648\u0627\u0644\u062e\u0628\u0631\u0629 \u0625\u0646 \u0644\u0632\u0645.');header.append(hint);}
    const examples=panel.querySelector('.dp-examples');if(examples){const label=examples.querySelector('.sr');if(label){label.className='dp-example-label';label.textContent=tr('Try an example','\u062c\u0631\u0628 \u0645\u062b\u0627\u0644\u0627');}}
    const guide=document.createElement('aside');guide.className='dp-panel dp-guide';
    guide.setAttribute('aria-labelledby','dpGuideTitle');
    const heading=document.createElement('h2');heading.id='dpGuideTitle';heading.textContent=tr('How it works','\u0643\u064a\u0641 \u064a\u0639\u0645\u0644');
    const ol=document.createElement('ol');
    const steps=[
      [tr('Describe your day','\u0635\u0641 \u064a\u0648\u0645\u0643'),tr('One message with your needs.','\u0631\u0633\u0627\u0644\u0629 \u0648\u0627\u062d\u062f\u0629 \u062a\u0648\u0636\u062d \u0627\u062d\u062a\u064a\u0627\u062c\u0627\u062a\u0643.')],
      [tr('Compare your options','\u0642\u0627\u0631\u0646 \u0627\u0644\u062e\u064a\u0627\u0631\u0627\u062a'),tr('Available workspaces, expert times and total cost.','\u0627\u0644\u0645\u0633\u0627\u062d\u0627\u062a \u0627\u0644\u0645\u062a\u0627\u062d\u0629 \u0648\u0645\u0648\u0627\u0639\u064a\u062f \u0627\u0644\u062e\u0628\u0631\u0627\u0621 \u0648\u0627\u0644\u062a\u0643\u0644\u0641\u0629.')],
      [tr('Choose your plan','\u0627\u062e\u062a\u0631 \u062e\u0637\u062a\u0643'),tr('Review the details and book only when ready.','\u0631\u0627\u062c\u0639 \u0627\u0644\u062a\u0641\u0627\u0635\u064a\u0644 \u0648\u0627\u062d\u062c\u0632 \u0639\u0646\u062f\u0645\u0627 \u062a\u0643\u0648\u0646 \u062c\u0627\u0647\u0632\u0627.')]
    ];
    steps.forEach(([title,sub],i)=>{const li=document.createElement('li'),num=document.createElement('span');num.className='dp-guide-number';num.textContent=String(i+1);num.setAttribute('aria-hidden','true');const copy=document.createElement('div'),name=document.createElement('strong'),desc=document.createElement('small');name.textContent=title;desc.textContent=sub;copy.append(name,desc);li.append(num,copy);ol.append(li);});
    guide.append(heading,ol);
    const fields=layout.querySelector('.dp-fields');
    const sidebar=document.createElement('div');sidebar.className='dp-side-controls';panel.after(sidebar);sidebar.append(guide);
    function disclosureCopy(summary,title,description){
      const copy=document.createElement('span');copy.className='dp-disclosure-copy';
      const b=document.createElement('strong');b.textContent=title;const small=document.createElement('small');small.textContent=description;copy.append(b,small);summary.append(copy);
    }
    if(fields){
      sidebar.append(fields);const summary=fields.querySelector('summary');
      summary.querySelector('span')?.remove();
      disclosureCopy(summary,tr('Set preferences manually','\u0636\u0628\u0637 \u062a\u0641\u0636\u064a\u0644\u0627\u062a \u0627\u0644\u062e\u0637\u0629 \u064a\u062f\u0648\u064a\u0627'),tr('Choose date, group size, budget and workspace filters. Works without AI.','\u062d\u062f\u062f \u0627\u0644\u062a\u0627\u0631\u064a\u062e \u0648\u0639\u062f\u062f \u0627\u0644\u0623\u0634\u062e\u0627\u0635 \u0648\u0627\u0644\u0645\u064a\u0632\u0627\u0646\u064a\u0629 \u0648\u0646\u0648\u0639 \u0627\u0644\u0645\u0633\u0627\u062d\u0629. \u064a\u0639\u0645\u0644 \u0628\u062f\u0648\u0646 \u0627\u0644\u0630\u0643\u0627\u0621 \u0627\u0644\u0627\u0635\u0637\u0646\u0627\u0639\u064a.'));
    }
    const history=page.querySelector('.dp-history');
    if(history){
      const summary=history.querySelector('summary'),links=[...history.querySelectorAll(':scope > div > a')];
      summary.replaceChildren();const icon=document.createElement('span');icon.className='dp-disclosure-icon';icon.innerHTML=NX.ic('clock');summary.append(icon);
      disclosureCopy(summary,tr('Your recent plans','\u062e\u0637\u0637\u0643 \u0627\u0644\u0623\u062e\u064a\u0631\u0629'),tr('Reopen a previous request and check updated availability and prices.','\u0627\u0641\u062a\u062d \u0637\u0644\u0628\u0627 \u0633\u0627\u0628\u0642\u0627 \u0648\u062a\u062d\u0642\u0642 \u0645\u0646 \u0627\u0644\u062a\u0648\u0641\u0631 \u0648\u0627\u0644\u0623\u0633\u0639\u0627\u0631 \u0627\u0644\u0645\u062d\u062f\u062b\u0629.'));
      const count=document.createElement('b');count.className='dp-history-count';count.textContent=String(links.length);count.setAttribute('data-no-i18n','');summary.append(count);
      links.forEach(link=>{const arrow=document.createElement('span');arrow.className='dp-history-arrow';arrow.innerHTML=NX.ic('arrow-r');arrow.setAttribute('aria-hidden','true');link.append(arrow);});
      if(!page.querySelector('#plannerResults'))history.open=true;
    }

  }
  function wire() {
    enhancePlannerLayout();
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
