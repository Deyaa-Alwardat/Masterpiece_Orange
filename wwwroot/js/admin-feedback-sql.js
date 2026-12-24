// Reviews stay server-rendered and read-only; this script provides the details dialog.
document.addEventListener('DOMContentLoaded', () => {
    const NX=window.NX;
    const page=NX.Portal.init({role:'admin',page:'admin-feedback',title:'Reviews',sub:'Customer feedback, provider ratings and the reservation behind each review.'});
    const content=document.getElementById('adminReviewsContent');
    if(!page||!content)return;
    page.replaceChildren(...Array.from(content.childNodes));content.remove();
    const filters=document.getElementById('reviewFilters');
    const t=v=>NX.i18n.t(v), stats=page.querySelector('.ar-stats');
    if(stats&&filters){filters.before(stats);const icons=['i-star','i-check-c','i-chart'];stats.querySelectorAll('article').forEach((tile,i)=>{const icon=document.createElement('span');icon.className='ar-metric-icon';icon.innerHTML='<svg class="i" aria-hidden="true"><use href="#'+icons[i]+'"></use></svg>';tile.append(icon);});}
    if(filters){
        document.body.dataset.themedControls='';filters.querySelectorAll('select').forEach(el=>el.dataset.nxSelect='');const search=filters.querySelector('#reviewSearch');if(search){const wrap=document.createElement('span');wrap.className='ar-search-wrap';wrap.innerHTML='<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" aria-hidden="true"><circle cx="10.5" cy="10.5" r="6.5"/><path d="m16 16 4 4"/></svg>';search.before(wrap);wrap.append(search);search.placeholder=t('Search reviews');}
        if(!document.getElementById('nx-ar-controls-style')){const css=document.createElement('link');css.id='nx-ar-controls-style';css.rel='stylesheet';css.href='/shared/components/form-controls.css?v=20261224-review';document.head.append(css);}
        if(NX.FormControls)NX.FormControls.enhance(filters);else if(!document.getElementById('nx-ar-controls-script')){const script=document.createElement('script');script.id='nx-ar-controls-script';script.src='/js/workspace-controls.js?v=20261224-review';document.head.append(script);}
    }
    const spread=page.querySelector('.ar-spread');if(spread&&[...spread.querySelectorAll('progress')].every(p=>p.value===0)){const note=document.createElement('p');note.className='ar-empty-rating';note.textContent=t('No eligible ratings yet.');spread.after(note);}


    if(filters){const summary=filters.querySelector('summary');if(summary){const icon=document.createElement('span');icon.className='ar-filter-icon';icon.innerHTML='<svg viewBox="0 0 24 24" stroke="currentColor" stroke-width="1.8" fill="none" stroke-linecap="round" aria-hidden="true"><path d="M4 6h16M6 12h12M9 18h6"/></svg>';summary.prepend(icon);}for(const [id,label] of [['reviewRole','Reviewer role'],['reviewEligibility','Eligibility'],['reviewSort','Sort']]){const el=filters.querySelector('label[for="'+id+'"]');if(el)el.textContent=t(label);}}
    const empty=page.querySelector('.ar-layout .am-empty');if(empty){const icon=document.createElement('span');icon.className='ar-empty-icon';icon.innerHTML='<svg class="i" aria-hidden="true"><use href="#i-star"></use></svg>';empty.prepend(icon);}
    page.querySelectorAll('.ar-spread>div>span').forEach(el=>{const number=el.textContent.match(/\d+/)?.[0];if(number){el.textContent=number;const icon=document.createElementNS('http://www.w3.org/2000/svg','svg');icon.setAttribute('viewBox','0 0 24 24');icon.setAttribute('fill','currentColor');icon.setAttribute('aria-hidden','true');icon.innerHTML='<path d="m12 2 3.1 6.4 7.1 1-5.1 5 1.2 7-6.3-3.3-6.3 3.3 1.2-7-5.1-5 7.1-1z"/>';el.append(icon);}});
    if(filters&&matchMedia('(max-width:700px)').matches)filters.open=false;
    function enhance(root){
        root.querySelectorAll('.ar-time').forEach(element=>{
            const date=new Date(element.dateTime);
            if(!Number.isNaN(date.getTime()))element.textContent=new Intl.DateTimeFormat(NX.i18n.rtl?'ar-JO-u-nu-latn':'en-GB',{timeZone:'Asia/Amman',dateStyle:'medium'}).format(date);
        });
        NX.i18n.walk?.(root);
    }
    enhance(page);
    window.addEventListener('pageshow',event=>{if(event.persisted)location.reload()});
    const dialog=document.getElementById('adminReviewsDialog'),body=document.getElementById('arDialogBody');
    if(!dialog?.showModal||!body)return;
    let request=null,opener=null;
    dialog.querySelector('[data-ar-close]').addEventListener('click',()=>dialog.close());
    dialog.addEventListener('close',()=>{
        request?.abort();request=null;body.replaceChildren();body.removeAttribute('aria-busy');
        document.body.classList.remove('am-modal-open');opener?.focus({preventScroll:true});
    });
    document.addEventListener('click',async event=>{
        const link=event.target.closest('[data-ar-detail]');
        if(!link||event.button!==0||event.ctrlKey||event.metaKey||event.shiftKey||event.altKey)return;
        const url=new URL(link.href);
        if(url.origin!==location.origin||!/^\/Admin\/Feedback\/Details(?:\/[1-9]\d*)?$/.test(url.pathname))return;
        event.preventDefault();if(dialog.open)return;
        opener=link;request?.abort();request=new AbortController();
        const active=request,timer=setTimeout(()=>active.abort(),15000);
        body.textContent=NX.i18n.t('Loading review details…');body.setAttribute('aria-busy','true');
        dialog.showModal();document.body.classList.add('am-modal-open');
        try{
            url.searchParams.set('partial','true');
            const response=await fetch(url,{credentials:'same-origin',cache:'no-store',signal:active.signal});
            if(!response.ok)throw new Error('Review unavailable');
            const html=new DOMParser().parseFromString(await response.text(),'text/html'),record=html.querySelector('[data-ar-record]');
            if(!record)throw new Error('Review unavailable');
            if(dialog.open&&request===active){body.replaceChildren(record);enhance(body);const heading=body.querySelector('h3,h2');heading?.setAttribute('tabindex','-1');heading?.focus({preventScroll:true});}
        }catch{
            if(dialog.open&&request===active){const message=document.createElement('p');message.setAttribute('role','alert');message.textContent=NX.i18n.t('Review details could not be loaded. Close this window and refresh before trying again.');const fallback=document.createElement('a');fallback.href=link.href;fallback.className='btn btn-ghost';fallback.textContent=NX.i18n.t('Open review page');body.replaceChildren(message,fallback);}
        }finally{clearTimeout(timer);if(request===active)body.removeAttribute('aria-busy');}
    });
});
