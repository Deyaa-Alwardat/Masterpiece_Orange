/* SQL renders reservations. JavaScript only enhances the shared shell, dates and forms. */
document.addEventListener('DOMContentLoaded', () => {
  const NX = window.NX, user = NX.Auth?.session();
  if (!user) { location.replace('/Users/Account/Login'); return; }
  try { sessionStorage.setItem('nx_store_session', JSON.stringify(user)); } catch (_) {}
  const page = NX.Portal.init({ role: 'user', page: 'user-bookings', title: document.body.dataset.pageTitle, sub: document.body.dataset.pageSubtitle,
    actions: '<a class="btn btn-primary" href="/Spaces/Spaces">' + NX.ic('plus') + '<span>New booking</span></a>' });
  if (!page) return;
  const content = document.getElementById('bookingsContent');
  page.replaceChildren(...Array.from(content.childNodes)); content.remove(); document.body.classList.add('bookings-mounted');
  // Booking details: keep the action bar, progress and deadlines together; all transactional forms stay unchanged.
  const detailGrid=page.querySelector('.mb-detail-grid');
  if(detailGrid){
    document.body.classList.add('mb-detail-mounted');
    const ar=NX.i18n.rtl,tr=(e,a)=>ar?a:e;
    const heading=document.querySelector('.pg-head');heading?.querySelector('a[href="/Spaces/Spaces"]')?.remove();
    const top=page.querySelector('.mb-detail-top');
    if(top){
      const print=top.querySelector('.mb-print');
      // Global portal print rules intentionally hide the portal; provide a standalone reservation document.
      function preparePrint(){
        document.getElementById('mbPrintDocument')?.remove();
        const paper=document.createElement('section');paper.id='mbPrintDocument';paper.setAttribute('aria-label',tr('Reservation details','\u062a\u0641\u0627\u0635\u064a\u0644 \u0627\u0644\u062d\u062c\u0632'));
        const norm=e=>(e?.textContent||'').replace(/\s+/g,' ').trim();
        const add=(parent,tag,value,cls)=>{const el=document.createElement(tag);el.textContent=value;if(cls)el.className=cls;parent.append(el);return el};
        const card=detailGrid.querySelector('.mb-detail-main>.mb-card');
        const identity=document.createElement('header');identity.className='mb-print-header';
        add(identity,'div','NEXUS','mb-print-brand');add(identity,'h1',tr('Reservation details','\u062a\u0641\u0627\u0635\u064a\u0644 \u0627\u0644\u062d\u062c\u0632'));add(identity,'p',norm(card?.querySelector('.mb-reference'))+'  |  '+norm(card?.querySelector('.mb-card-top .mb-badge')));paper.append(identity);
        add(paper,'h2',norm(card?.querySelector('.mb-card-title h2')));add(paper,'p',norm(card?.querySelector('.mb-card-title p')));
        const meta=[...(card?.querySelectorAll('.mb-card-meta>div')||[])].map(norm).filter(Boolean);
        if(meta.length)add(paper,'p',meta.join('  ·  '),'mb-print-meta');
        const status=[...page.querySelectorAll('.mb-detail-notice-group .mb-notice, :scope > .mb-notice:not(.error)')].map(norm).filter(Boolean);
        if(status.length){const box=document.createElement('div');box.className='mb-print-status';status.forEach(line=>add(box,'p',line));paper.append(box);}
        const facts=detailGrid.querySelector('.mb-facts');
        function lines(source,title){if(!source)return;add(paper,'h3',title);const dl=document.createElement('dl');dl.className='mb-print-lines';for(const row of source.children){const dt=norm(row.querySelector('dt')),dd=norm(row.querySelector('dd'));if(!dt||!dd)continue;const div=document.createElement('div');add(div,'dt',dt);add(div,'dd',dd);dl.append(div);}paper.append(dl);}
        lines(facts,tr('Booking information','\u0645\u0639\u0644\u0648\u0645\u0627\u062a \u0627\u0644\u062d\u062c\u0632'));
        const price=detailGrid.querySelector('.mb-price-panel');lines(price?.querySelector('.mb-price-lines'),tr('Payment summary','\u0645\u0644\u062e\u0635 \u0627\u0644\u062f\u0641\u0639'));
        const payment=norm(price?.querySelector('.mb-badge'));if(payment)add(paper,'p',tr('Payment status: ','\u062d\u0627\u0644\u0629 \u0627\u0644\u062f\u0641\u0639: ')+payment,'mb-print-status-label');
        add(paper,'p',tr('Reservation details reflect the saved NEXUS record and are not independent proof of a bank transfer.','\u062a\u0639\u0643\u0633 \u0627\u0644\u062a\u0641\u0627\u0635\u064a\u0644 \u0633\u062c\u0644 NEXUS \u0627\u0644\u0645\u062d\u0641\u0648\u0638 \u0648\u0644\u064a\u0633\u062a \u0625\u062b\u0628\u0627\u062a\u0627 \u0645\u0633\u062a\u0642\u0644\u0627 \u0644\u0644\u062a\u062d\u0648\u064a\u0644 \u0627\u0644\u0628\u0646\u0643\u064a.'),'mb-print-footnote');
        document.body.append(paper);
      }
      window.addEventListener('beforeprint',preparePrint);
      if(print){print.addEventListener('click',event=>{event.preventDefault();preparePrint();window.focus();window.print();});}

      // Make PDF and print actions adjacent when both are rendered by the server.
      const controls=[...top.querySelectorAll('.nx-invoice-file,.mb-print')];
      if(controls.length){const group=document.createElement('div');group.className='mb-detail-documents';top.append(group);group.append(...controls);}
    }
    const notices=[...page.querySelectorAll(':scope > .mb-notice:not(.error)')];
    if(notices.length>1){
      const status=document.createElement('section');status.className='mb-detail-notice-group';
      notices[0].before(status);status.append(...notices);
    }
    const price=detailGrid.querySelector('.mb-price-panel header h2');
    if(price){price.textContent=tr('Payment summary','\u0645\u0644\u062e\u0635 \u0627\u0644\u062f\u0641\u0639');}
    const current=detailGrid.querySelector('.mb-detail-main>.mb-card');
    if(current){
      current.classList.add('mb-detail-identity');
      const view=current.querySelector('.mb-card-actions a[href*="/Details"]');
      // The card already is the detail destination. Leave Pay now and Cancel untouched.
      if(view&&NX.i18n.t('View')===view.textContent.trim()||view&&view.textContent.trim()==='View')view.remove();
      // One reservation card, with the actual booking facts as an integrated section.
      const left=detailGrid.querySelector('.mb-detail-main'),right=detailGrid.querySelector('.mb-detail-side');
      const facts=left?.querySelector(':scope > .mb-panel:has(.mb-facts)'),footer=current.querySelector('.mb-card-footer');
      if(facts&&footer){facts.classList.add('mb-detail-facts-integrated');const factsList=facts.querySelector('.mb-facts');
        // Reference and status are already shown in the identity header; keep them for print and screen readers.
        [...factsList.children].slice(0,2).forEach(row=>row.classList.add('mb-fact-repeat'));
        current.append(facts,footer);
      }
      if(footer&&notices.length>0){
        const footnote=footer.querySelector('p');
        if(footnote && (notices.length>1||footnote.textContent.trim()==='See the details for your reservation and payment history.'))footnote.classList.add('mb-detail-note-repeated');
      }
      const cancellation=[...(left?.querySelectorAll(':scope > .mb-panel')||[])].find(panel=>panel.querySelector('.mb-policy')&&panel.querySelector('.mb-text-link'));
      if(cancellation&&right){cancellation.classList.add('mb-detail-policy-side');right.append(cancellation);}

    }
  }
  // Two explicitly labeled pairs: status counts and selectable reservation types.
  const toolbar=page.querySelector('.mb-booking-toolbar');
  if(toolbar){
    const status=toolbar.querySelector('.mb-studio-metrics');
    if(status&&!status.querySelector('.mb-status-group-label')){
      const label=document.createElement('span');label.className='mb-status-group-label';
      label.textContent=NX.i18n.rtl?'\u062d\u0627\u0644\u0629 \u0627\u0644\u062d\u062c\u0632 \u0644\u0644\u0646\u0648\u0639 \u0627\u0644\u0645\u062d\u062f\u062f':'Status for selected type';
      status.prepend(label);
    }
  }
  // Keep the Company directory pattern. Move existing server-rendered contents and links intact.
  const list=page.querySelector('.mb-studio-cards');
  const rows=list?[...list.querySelectorAll(':scope > .mb-card')]:[];
  if(rows.length && !list.classList.contains('mb-reservation-table')){
    const ar=NX.i18n.rtl,tr=(en,a)=>ar?a:en;
    list.classList.add('mb-reservation-table');list.setAttribute('role','table');list.setAttribute('aria-label',tr('Your reservations','\u062d\u062c\u0648\u0632\u0627\u062a\u0643'));
    const heading=document.createElement('div');heading.className='mb-table-head';heading.setAttribute('role','row');
    for(const label of [tr('Reservation','\u0627\u0644\u062d\u062c\u0632'),tr('Date & time','\u0627\u0644\u062a\u0627\u0631\u064a\u062e \u0648\u0627\u0644\u0648\u0642\u062a'),tr('Status','\u0627\u0644\u062d\u0627\u0644\u0629'),tr('Total','\u0627\u0644\u0645\u062c\u0645\u0648\u0639'),tr('Actions','\u0627\u0644\u0625\u062c\u0631\u0627\u0621\u0627\u062a')]){
      const c=document.createElement('span');c.setAttribute('role','columnheader');c.textContent=label;heading.append(c);
    }
    list.prepend(heading);
    const cell=(cls)=>{const el=document.createElement('div');el.className=cls;el.setAttribute('role','cell');return el;};
    for(const row of rows){
      const top=row.querySelector('.mb-card-top'),body=row.querySelector('.mb-card-body'),meta=row.querySelector('.mb-card-meta'),footer=row.querySelector('.mb-card-footer');
      const title=body?.querySelector('.mb-card-title'),total=body?.querySelector('.mb-total'),actions=footer?.querySelector('.mb-card-actions'),reference=top?.querySelector('.mb-reference');
      if(!title||!total||!actions||!reference||!meta||!top)continue;
      const titleCell=cell('mb-table-title'),timeCell=cell('mb-table-time'),statusCell=cell('mb-table-status'),totalCell=cell('mb-table-total'),actionCell=cell('mb-table-action');
      const badges=[...top.querySelectorAll('.mb-badge')],payment=meta.children[2],note=footer?.querySelector('p');
      const icon=body.querySelector('.mb-place-icon'),name=title.querySelector('h2');
      const identity=document.createElement('div');identity.className='mb-table-identity';
      const nameRow=document.createElement('div');nameRow.className='mb-table-name-row';
      if(name)nameRow.append(name);nameRow.append(reference);
      identity.append(nameRow,...Array.from(title.childNodes));identity.classList.add('mb-card-title');
      if(icon){icon.setAttribute('aria-hidden','true');titleCell.append(icon);}titleCell.append(identity);
      timeCell.append(meta);statusCell.append(...badges);
      if(payment){payment.classList.add('mb-payment-label');statusCell.append(payment);}
      if(note&&note.textContent.trim()!=='See the details for your reservation and payment history.'){
        const deadline=note.querySelector('time');
        if(deadline){
          const preceding=deadline.previousElementSibling;
          if(preceding){const compact=document.createElement('p');compact.className='mb-table-note mb-deadline';compact.append(preceding,document.createTextNode(' '),deadline);statusCell.append(compact);}
          else{note.classList.add('mb-table-note','mb-deadline');statusCell.append(note);}
        }else if(!note.textContent.trim().startsWith("We'll notify you when your request is reviewed.")){note.classList.add('mb-table-note');statusCell.append(note);}
      }
      totalCell.append(total);actionCell.append(actions);
      row.classList.add('mb-table-row');row.setAttribute('role','row');row.replaceChildren(titleCell,timeCell,statusCell,totalCell,actionCell);
    }
  }

  const locale = NX.i18n.rtl ? 'ar-JO-u-nu-latn' : 'en-GB';
  document.querySelectorAll('.mb-date').forEach(e => { e.textContent = new Intl.DateTimeFormat(locale, { dateStyle: 'medium' }).format(new Date(e.dateTime + 'T12:00:00')); });
  document.querySelectorAll('.mb-timestamp').forEach(e => {
    const dt=new Date(e.dateTime), opts={timeZone:'Asia/Amman',dateStyle:'short',timeStyle:'short',hour12:false};
    if(e.closest('.mb-deadline')){e.title=new Intl.DateTimeFormat(locale,opts).format(dt);e.textContent=new Intl.DateTimeFormat(locale,{timeZone:'Asia/Amman',day:'numeric',month:'short',year:'2-digit',hour:'2-digit',minute:'2-digit',hour12:false}).format(dt);}
    else e.textContent=new Intl.DateTimeFormat(locale,opts).format(dt);
  });
  document.getElementById('bookingNotice')?.focus({ preventScroll: true });
  const confirmation = document.getElementById('confirm-action');
  if (confirmation) { confirmation.setAttribute('tabindex', '-1'); confirmation.focus({ preventScroll: true }); confirmation.scrollIntoView({ block: 'center', behavior: 'instant' }); }
  if(!detailGrid)document.querySelector('.mb-print')?.addEventListener('click', () => window.print());
  document.querySelectorAll('.mb-action-form').forEach(form => {
    let submitting = false;
    form.addEventListener('submit', event => {
      if (submitting) { event.preventDefault(); return; }
      submitting = true; const button = form.querySelector('button[type="submit"]'); button.disabled = true;
      button.querySelector('span').textContent = NX.i18n.t('Processing…'); form.setAttribute('aria-busy', 'true');
    });
  });
  window.addEventListener('pageshow', event => { if (event.persisted) location.reload(); });
});
