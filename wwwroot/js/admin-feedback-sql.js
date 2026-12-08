// Reviews stay server-rendered and read-only; this script provides the details dialog.
document.addEventListener('DOMContentLoaded', () => {
    const NX=window.NX;
    const page=NX.Portal.init({role:'admin',page:'admin-feedback',title:'Reviews',sub:'Customer feedback, provider ratings and the reservation behind each review.'});
    const content=document.getElementById('adminReviewsContent');
    if(!page||!content)return;
    page.replaceChildren(...Array.from(content.childNodes));content.remove();
    const filters=document.getElementById('reviewFilters');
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
