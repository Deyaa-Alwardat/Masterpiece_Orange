// The browser arranges MVC markup. SQL and protected native forms make every decision.
document.addEventListener('DOMContentLoaded', () => {
    const NX = window.NX;
    const page = NX.Portal.init({role:'admin', page:'admin-approvals', title:'Approvals', sub:'Review applications, verify documents and keep a clear decision history.'});
    const content = document.getElementById('adminApprovalsContent');
    if (!page || !content) return;
    page.replaceChildren(...Array.from(content.childNodes)); content.remove();

    const t=v=>NX.i18n.t(v), make=(tag,cls,value)=>{const el=document.createElement(tag);if(cls)el.className=cls;if(value!==undefined)el.textContent=value;return el;};
    page.querySelectorAll('.am-tabs a').forEach((link,i)=>{const label=link.querySelector('span'),count=link.querySelector('b');if(!label||!count)return;const icon=make('span','aa-queue-icon');icon.innerHTML='<svg class="i" aria-hidden="true"><use href="#'+(i===0?'i-clock':'i-check-c')+'"></use></svg>';const text=make('span','aa-queue-label');text.append(label,make('small','',t(i===0?'Waiting for a decision':'Decisions already recorded')));link.replaceChildren(icon,text,count);});
    const filters=page.querySelector('.am-filters');
    if(filters){document.body.dataset.themedControls='';filters.querySelectorAll('select').forEach(el=>el.dataset.nxSelect='');const search=filters.querySelector('#approvalSearch');if(search){const wrap=make('span','aa-searchwrap');wrap.innerHTML='<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" aria-hidden="true"><circle cx="10.5" cy="10.5" r="6.5"/><path d="m16 16 4 4"/></svg>';search.before(wrap);wrap.append(search);search.placeholder=t('Search applications');}
      if(!document.getElementById('nx-aa-controls-style')){const css=document.createElement('link');css.id='nx-aa-controls-style';css.rel='stylesheet';css.href='/shared/components/form-controls.css?v=20261224-approvals';document.head.append(css);}
      if(NX.FormControls)NX.FormControls.enhance(page);else if(!document.getElementById('nx-aa-controls-script')){const script=document.createElement('script');script.id='nx-aa-controls-script';script.src='/js/workspace-controls.js?v=20261224-approvals';document.head.append(script);}
    }
    page.querySelectorAll('.am-records>.am-card').forEach(row=>{const head=row.querySelector('header'),reference=head?.querySelector('.am-reference'),badge=head?.querySelector('.am-badge'),title=row.querySelector('h3'),email=row.querySelector('.am-email'),time=row.querySelector('time'),footer=row.querySelector('footer'),paras=[...row.querySelectorAll(':scope>p:not(.am-email)')];if(!reference||!badge||!title||!email||!footer)return;
      const identity=make('div','aa-identity'),type=make('div','aa-type');identity.append(title);if(paras[1]&&paras[1].textContent.trim()!==title.textContent.trim())identity.append(paras[1]);identity.append(email);if(paras[0])type.append(paras[0]);if(time)type.append(time);row.classList.add('aa-row');row.replaceChildren(reference,identity,type,badge,footer);
    });
    window.addEventListener('pageshow', event => { if (event.persisted) location.reload(); });
    const dialog = document.getElementById('adminApprovalsDialog'), body = document.getElementById('aaDialogBody');
    let request = null, opener = null;
    const layouts = new Map();
    function disposeLayouts(root) {
        for (const [host, layout] of layouts) if (!root || root.contains(host)) { layout.destroy(); layouts.delete(host); }
    }
    const enhance = () => {
        document.querySelectorAll('.aa-time').forEach(element => {
            const date = new Date(element.dateTime);
            if (!Number.isNaN(date.getTime())) element.textContent = new Intl.DateTimeFormat(NX.i18n.rtl?'ar-JO-u-nu-latn':'en-GB',{timeZone:'Asia/Amman',dateStyle:'medium',timeStyle:'short'}).format(date);
        });

        document.querySelectorAll('[data-aa-record] .am-confirm').forEach(confirm=>{const h=confirm.querySelector('h3'),btn=confirm.querySelector('button[type=submit]');if(h&&btn){const key=h.textContent.trim().toLowerCase();if(key.includes('approval')||key.includes('الموافقة'))btn.classList.add('aa-confirm-approve');else if(key.includes('rejection')||key.includes('الرفض'))btn.classList.add('aa-confirm-decline');}});
        NX.i18n.walk?.(page);
        document.querySelectorAll('[data-aa-layout]').forEach(host => {
            if (layouts.has(host) || !NX.Room3D) return;
            if (host.closest('details:not([open])')) return;
            const state = host.previousElementSibling;
            if (!state?.matches('[data-aa-visual]')) return;
            const data = JSON.parse(state.textContent);
            layouts.set(host, NX.Room3D.mount(host, {...data, manage:true, readOnly:true, label:NX.i18n.t('Read-only workspace layout')}));
        });
    };
    enhance();
    document.addEventListener('toggle', event => {
        if (event.target.matches('details[open]')) requestAnimationFrame(enhance);
    }, true);
    if (dialog?.showModal) {
        dialog.querySelector('[data-aa-close]').addEventListener('click', () => dialog.close());
        dialog.addEventListener('close', () => {
            dialog.classList.remove('aa-decision-mode','aa-decline-mode');
            disposeLayouts(body);
            request?.abort(); request = null; body.replaceChildren(); body.removeAttribute('aria-busy');
            document.body.classList.remove('am-modal-open'); opener?.focus({preventScroll:true});
        });
        document.addEventListener('click', event => {
            const link = event.target.closest('[data-aa-detail]');
            if (!link || event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
            const url = new URL(link.href);
            if (url.origin !== location.origin || !/^\/Admin\/Approvals\/Details(?:\/[1-9]\d*)?$/.test(url.pathname)) return;
            event.preventDefault();
            if (!dialog.open) { opener = link; dialog.showModal(); document.body.classList.add('am-modal-open'); }
            load(url);
        });
    }
    async function load(url, form) {
        request?.abort(); request = new AbortController();
        const active = request, timer = setTimeout(() => active.abort(), 15000);
        url.searchParams.set('partial','true');
        disposeLayouts(body);
        dialog.classList.remove('aa-decision-mode','aa-decline-mode');
        body.textContent = NX.i18n.t('Loading record…'); body.setAttribute('aria-busy','true');
        try {
            const response = await fetch(url, {method:form?'POST':'GET', body:form, credentials:'same-origin', cache:'no-store', signal:active.signal});
            const html = new DOMParser().parseFromString(await response.text(), 'text/html');
            const record = html.querySelector('[data-aa-record]');
            if (!record) throw new Error('Record unavailable');
            if (dialog.open && request === active) { disposeLayouts(body); body.replaceChildren(record); enhance(); NX.i18n.walk?.(body); const confirmation=body.querySelector('.am-confirm');
                if(confirmation){dialog.classList.add('aa-decision-mode');dialog.scrollTop=0;confirmation.querySelector('button[type=submit]')?.focus({preventScroll:true});}
                else{
                    const intent=url.searchParams.get('intent');
                    const decision=body.querySelector('#approvalReview');
                    if(decision && ['approved','rejected'].includes(intent)){
                        const details=body.querySelector('.aa-application-content');if(details)details.open=false;
                        const button=decision.querySelector(`button[value="${intent}"]`);
                        const note=decision.querySelector('textarea');
                        if(intent==='approved'&&button){
                            // Prepare the existing protected review; saving still requires Confirm.
                            const form=button.form,data=new FormData(form);data.set('Decision','approved');
                            await load(new URL(form.action),data);return;
                        }
                        if(intent==='rejected'&&note){
                            note.required=true;note.minLength=3;
                            dialog.classList.add('aa-decision-mode','aa-decline-mode');
                            decision.querySelector('h3').textContent=NX.i18n.t('Decline application');
                            dialog.scrollTop=0;
                        }
                        decision.scrollIntoView({block:'nearest',behavior:'auto'});
                        (intent==='rejected'?note:button)?.focus({preventScroll:true});
                    }else{const heading=body.querySelector('h3,h2');heading?.setAttribute('tabindex','-1');heading?.focus({preventScroll:true});}
                } }
        } catch {
            if (dialog.open && request === active) body.textContent = NX.i18n.t('This record could not be loaded. Close the window and refresh before trying again.');
        } finally {
            clearTimeout(timer); if (request === active) body.removeAttribute('aria-busy');
        }
    }
    const imageDialog = document.getElementById('aaImageDialog');
    document.addEventListener('click', event => {
        const button = event.target.closest('[data-aa-image]');
        if (!button || !imageDialog) return;
        const url = new URL(button.dataset.aaImage, location.origin);
        if (url.origin !== location.origin || !url.pathname.startsWith('/Admin/Approvals/WorkspaceImage')) return;
        const img = document.getElementById('aaImagePreview'); img.src = url.href; img.alt = button.dataset.aaImageLabel || NX.i18n.t('Application image');
        document.getElementById('aaImageTitle').textContent = button.dataset.aaImageLabel || NX.i18n.t('Application image');
        imageDialog.showModal();
    });
    imageDialog?.querySelector('[data-aa-image-close]').addEventListener('click', () => imageDialog.close());
    imageDialog?.addEventListener('close', () => document.getElementById('aaImagePreview').removeAttribute('src'));
    window.addEventListener('pagehide', () => disposeLayouts());
    document.addEventListener('click',event=>{
        const jump=event.target.closest('[data-aa-jump]');
        if(jump){event.preventDefault();const target=document.getElementById('approvalReview');target?.scrollIntoView({block:'center',behavior:'auto'});target?.focus({preventScroll:true});return;}
        const decision=event.target.closest('[data-aa-review] button[name="Decision"]');
        if(!decision)return;
        const note=document.getElementById('approvalNote');
        if(note){note.required=decision.value==='rejected';note.minLength=note.required?3:0;note.setCustomValidity(note.required&&note.value.trim().length<3?NX.i18n.t('Enter a reason for declining (at least 3 characters).'):'');note.oninput=()=>note.setCustomValidity(note.required&&note.value.trim().length<3?NX.i18n.t('Enter a reason for declining (at least 3 characters).'):'');}
    });
    document.addEventListener('submit', event => {
        const form = event.target;
        if (form.method.toLowerCase() !== 'post') return;
        if (form.dataset.busy) { event.preventDefault(); return; }
        if (form.matches('[data-aa-review]') && dialog?.open) {
            event.preventDefault(); const data = new FormData(form, event.submitter);
            load(new URL(form.action), data); return;
        }
        form.dataset.busy = 'true';
        form.querySelectorAll('button[type=submit]').forEach(button => { button.disabled = true; });
    });
});
