/* Workspace setup: server saves each step; this script only controls navigation and preview. */
document.addEventListener('DOMContentLoaded', () => {
  const root = document.querySelector('.os-workspace');
  if (!root) return;
  const t = text => window.NX.i18n.t(text);
  const tabs = [...root.querySelectorAll('[data-setup-step]')];
  const panels = [...root.querySelectorAll('[data-step-panel]')];
  const back = root.querySelector('[data-step-back]');
  const next = root.querySelector('[data-step-next]');
  const nextLabels = ['Next: desks & rooms →', 'Next: cover & photos →', 'Next: review & submit →'];
  let current = Number(document.body.dataset.setupStep) || 2;
  const maxStep = Number(root.dataset.maxStep || 4);
  const hasCover = root.dataset.hasCover === 'true';
  const navigation=next?.closest(".os-navigation");
  const useArabic=document.documentElement.dir==="rtl", short=(en,ar)=>useArabic?ar:en;
  const numbers=[];
  if(navigation){
    navigation.classList.add("os-simple-pagination");
    const group=document.createElement("nav");group.className="os-page-numbers";group.setAttribute("aria-label",short("Setup pages","خطوات الإعداد"));
    for(let step=1;step<=4;step++){const b=document.createElement("button");b.type="button";b.className="os-page-number";b.dataset.noI18n="";b.textContent=String(step);b.setAttribute("aria-label",short("Go to step ","الانتقال إلى الخطوة ")+step);b.disabled=step>maxStep;b.addEventListener("click",()=>navigate(step));numbers.push(b);group.append(b)}
    navigation.insertBefore(group,next);
    back.dataset.noI18n="";back.textContent=short("Prev","السابق");back.setAttribute("aria-label",short("Previous step","الخطوة السابقة"));
    next.dataset.noI18n="";
  }
  let map;
  function show(step, updateUrl = true) {
    current = Math.max(1, Math.min(maxStep, step));
    panels.forEach(panel => { panel.hidden = Number(panel.dataset.stepPanel) !== current; });
    const gate = root.querySelector('#setupGate'); if (gate) gate.hidden = current < maxStep;
    tabs.forEach(tab => {
      tab.classList.toggle('is-done', Number(tab.dataset.setupStep) < current);
      if (Number(tab.dataset.setupStep) === current) tab.setAttribute('aria-current', 'step');
      else tab.removeAttribute('aria-current');
    });
    back.hidden = current === 1;
    next.hidden = current === 4;
    const locked = current < 4 && current >= maxStep;
    if (current < 4) next.textContent = t(locked ? (current === 3 && !hasCover ? "Save cover to continue" : "Complete this step first") : current === 3 && root.dataset.management === "true" ? "Next: overview" : nextLabels[current - 1]);
    if(navigation){next.textContent=short("Next","التالي");next.setAttribute("aria-label",short("Next step","الخطوة التالية"));numbers.forEach((b,i)=>{b.disabled=i+1>maxStep;if(i+1===current)b.setAttribute("aria-current","step");else b.removeAttribute("aria-current");});}
    if (locked) next.setAttribute('aria-disabled', 'true');
    else next.removeAttribute('aria-disabled');
    [ [back, current - 1], [next, current + 1] ].forEach(([link, target]) => { const url = new URL(link.href); url.searchParams.set("step", Math.max(1, Math.min(maxStep, target))); link.href = url.href; });
    document.getElementById('setupProgress').textContent = t('Step') + ' \u2066' + current + ' / 4\u2069';
    if (updateUrl) {
      const url = new URL(location.href);
      url.searchParams.set('step', current);
      url.hash = '';
      history.replaceState(null, '', url);
    }
    if (current === 2) requestAnimationFrame(mountMap);
    if (updateUrl) {
      panels[current - 1].querySelector('h3')?.focus({ preventScroll: true });
      root.querySelector('.os-steps').scrollIntoView({ block: 'start', behavior: matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth' });
    }
  }
  function navigate(step) {
    if (current === 3 && step !== 3) {
      const pending = [...root.querySelectorAll('[data-media-form]')].find(form => form.querySelector('input[type=file]').files.length);
      if (pending) {
        pending.querySelector('[data-file-error]').textContent = t(pending.querySelector('#workspaceCover') ? 'Your cover is selected but not saved yet. Click Save cover image or clear your selection.' : 'Save or clear your selected images before moving to another step.');
        pending.querySelector('button[type=submit]').focus();
        return;
      }
    }
    if (current === 2 && step > 2) {
      const form = root.querySelector('.os-batch');
      const initial = JSON.parse(form.dataset.counts || '[0,0,0]');
      const changed = ['Desks', 'PrivateRooms', 'TeamRooms'].some((name, index) => Number(form.elements.namedItem(name).value) !== initial[index]);
      if (changed) {
        if (!form.reportValidity()) return;
        let target = form.querySelector('[name=nextStep]');
        if (!target) { target = document.createElement('input'); target.type = 'hidden'; target.name = 'nextStep'; form.append(target); }
        target.value = '3'; form.requestSubmit(); return;
      }
    }
    if (step > maxStep) {
      show(maxStep);
      root.querySelector('#setupGate')?.focus();
      return;
    }
    show(step);
  }
  tabs.forEach(tab => tab.addEventListener('click', event => {
    event.preventDefault(); navigate(Number(tab.dataset.setupStep));
  }));
  back.addEventListener('click', event => { event.preventDefault(); navigate(current - 1); });
  next.addEventListener('click', event => { event.preventDefault(); if(next.getAttribute('aria-disabled')==='true'){root.querySelector('#setupGate')?.focus();return;} navigate(current + 1); });
  function mountMap() {
    const host = document.getElementById('ownerUnitMap');
    if (map || !host || !window.NX.Room3D) return;
    const data = JSON.parse(document.getElementById('ownerUnitVisual').textContent);
    map = window.NX.Room3D.mount(host, {
      ...data, manage: true, label: t('Your workspace units'),
      onPick: id => {
        const button = [...root.querySelectorAll('[data-edit-unit]')].find(button => String(JSON.parse(button.dataset.editUnit).id) === String(id));
        button?.click();
      }
    });
  }
  const batch = root.querySelector('.os-batch');
  if (batch) {
    // Keep the existing MVC inputs and submission; display counts and capacities together.
    const units = batch.closest("#spaceUnits");
    const bi = document.documentElement.dir === "rtl";
    const tr = (en, ar) => bi ? ar : en;
    const plain=(tag, copy, cls)=>{const n=document.createElement(tag);n.dataset.noI18n="";n.textContent=copy;if(cls)n.className=cls;return n};
    const group= document.createElement("div");group.className="os-unit-count-editor";
    const saved=JSON.parse(batch.dataset.counts||"[0,0,0]");
    const counts=units?.querySelector(".os-current-counts");
    const types=[
      ["batchDesks",null,tr("Desks","المكاتب"),tr("Individual workstations","محطات العمل الفردية")],
      ["batchPrivate","privateCapacity",tr("Private rooms","غرف خاصة"),tr("Small private workspaces","مساحات عمل خاصة وصغيرة")],
      ["batchTeam","teamCapacity",tr("Meeting rooms","غرف الاجتماعات"),tr("Team discussions and meetings","لاجتماعات وفرق العمل")]
    ];
    types.forEach(([id,capacity,title,description],i)=>{
      const input=document.getElementById(id), field=input?.parentElement;
      if(!field)return;field.classList.add("os-unit-count-card");group.append(field);
      const label=field.querySelector("label");if(label){label.textContent=title;label.dataset.noI18n=""}
      const info=plain("p",description,"os-unit-count-copy");field.insertBefore(info,input);
      const savedText=plain("small",tr("Saved: ","المحفوظ: ")+saved[i],"os-unit-saved-badge");if(label){const cardHead=document.createElement("div");cardHead.className="os-unit-card-head";field.insertBefore(cardHead,label);cardHead.append(label,savedText)}else{field.prepend(savedText)}
      const capacityInput=capacity&&document.getElementById(capacity);
      if(capacityInput){const holder=capacityInput.parentElement;holder.classList.add("os-unit-capacity");field.append(holder)}
      else field.append(plain("p",tr("Capacity: 1 person","السعة: شخص واحد"),"os-unit-capacity-note"));
    });
    const zone=document.getElementById("batchZone")?.parentElement;
    if(zone){zone.classList.add("os-unit-zone");batch.insertBefore(group,zone)}
    const oldOptions=batch.querySelector(".os-batch-options");if(oldOptions)oldOptions.hidden=true;
    if(counts)counts.hidden=true;
    units?.classList.add("os-unit-editor-compact");
        const hall=units?.querySelector(".os-hall-card");
    if(hall){
      batch.after(hall);hall.classList.add("os-hall-secondary","os-hall-step");
      const label=hall.querySelector("strong"), copy=hall.querySelector("p"), link=hall.querySelector("a");
      if(label){label.textContent=tr("B. Event halls (optional)","ب. قاعات الفعاليات (اختياري)");label.dataset.noI18n=""}
      if(copy){copy.textContent=tr("For 31–100 guests. Add a hall only if your workspace has one.","من 31 إلى 100 شخص. أضيفي قاعة إذا كانت متوفرة بمساحتك.");copy.dataset.noI18n=""}
      if(link){link.textContent=tr("+ Add event hall","+ إضافة قاعة");link.dataset.noI18n=""}
    }
    const hint=plain("span",tr("Save your units to unlock photos.","احفظي الوحدات للمتابعة إلى الصور."),"os-units-next-hint");
    const nextLink=root.querySelector("[data-step-next]");nextLink?.before(hint);
    const empty=units?.querySelector(".os-empty");if(empty){empty.hidden=true}
    const note=plain("p",tr("Set the total number of each unit type. Existing custom prices and reservations are preserved.","حددي العدد الإجمالي لكل نوع. تبقى الأسعار المخصصة والحجوزات الحالية محفوظة."),"os-batch-note");batch.insertBefore(note,group);
    const unitHeading=plain("h4",tr("A. Desks & rooms","أ. المكاتب والغرف"),"os-unit-subheading");batch.insertBefore(unitHeading,note);
    const actions=batch.querySelector(".os-batch-actions");const submit=actions?.querySelector("button[type=submit]");if(submit){submit.textContent=tr("Save desks & rooms","حفظ المكاتب والغرف");submit.dataset.noI18n=""}
    const gate=root.querySelector("#setupGate");
    if(gate&&maxStep===2){gate.classList.add("os-compact-gate");const title=gate.querySelector("strong");const onlyMissingUnit=gate.querySelectorAll("li").length===1 && /Add at least one bookable desk or room|مكتب.*غرفة/i.test(gate.querySelector("li")?.textContent||"");if(title&&onlyMissingUnit){title.textContent=tr("Add at least one desk, room or event hall to continue.","أضيفي مكتبًا أو غرفة أو قاعة واحدة على الأقل للمتابعة.");title.dataset.noI18n=""}
      const list=gate.querySelector("ul");if(list&&onlyMissingUnit)list.hidden=true;const last=gate.querySelector("p");if(last){last.textContent=tr("Your details are saved as a draft.","تم حفظ معلوماتك كمسودة.");last.dataset.noI18n=""}}
    const fields = ['Desks', 'PrivateRooms', 'TeamRooms'].map(name => batch.elements.namedItem(name));
    const hallLink=hall?.querySelector("a");
    const unsavedHallNotice=plain("p",tr("Save your desk and room counts first. Then add your event hall.","احفظ أعداد المكاتب والغرف أولاً، ثم أضف قاعة الفعاليات."),"os-hall-unsaved");
    unsavedHallNotice.hidden=true;unsavedHallNotice.setAttribute("role","alert");hall?.querySelector("div")?.append(unsavedHallNotice);
    hallLink?.addEventListener("click",event=>{
      if(!fields.some((input,i)=>Number(input.value)!==saved[i]))return;
      event.preventDefault();unsavedHallNotice.hidden=false;
      submit?.focus();
    });
    const update = () => {
      const total = fields.reduce((n, input) => n + Math.max(0, Number(input.value) || 0), Number(batch.dataset.eventHalls) || 0);
      const preview=document.getElementById('batchPreview');preview.dataset.noI18n='';preview.textContent=total+' '+tr('units in total','وحدة بالمجموع');
            const dirty=fields.some((input,i)=>Number(input.value)!==saved[i]);
      if(!dirty)unsavedHallNotice.hidden=true;
      if(submit){submit.classList.toggle("btn-primary",dirty||maxStep<=2);submit.classList.toggle("btn-secondary",!dirty&&maxStep>2)}
      delete batch.dataset.countsApproved;
      fields[0].setCustomValidity(total < 1 || total > 200 ? t('Add between 1 and 200 desks and rooms in total.') : '');
    };
    fields.forEach(input => input.addEventListener('input', update));
    batch.addEventListener('submit', async event => {
      const saved = JSON.parse(batch.dataset.counts || '[0,0,0]');
      const reducing = fields.some((input, index) => Number(input.value) < saved[index]);
      if (!reducing || batch.dataset.countsApproved === 'true') return;
      event.preventDefault();
      const proceed = await window.NX.Inventory.ask('Reduce unit counts?', 'Only units with no booking or service history can be removed. Existing reservations and their units are protected.', 'Apply new totals');
      if (proceed) { batch.dataset.countsApproved = 'true'; batch.requestSubmit(); }
    }, true);
    update();
  }
  // Put interactive preview and the existing unit edit buttons together.
  const previewHost=document.getElementById("ownerUnitMap"), unitList=document.getElementById("ownerUnitList");
  if(previewHost&&unitList){
    const section=previewHost.closest("#spaceUnits"), mapHeading=section?.querySelector(".os-map-heading");
    if(section&&mapHeading){
      const rtl=document.documentElement.dir==="rtl",tr=(en,ar)=>rtl?ar:en;
      const noteBefore=mapHeading.nextElementSibling?.matches("p.oi-help")?mapHeading.nextElementSibling:null;
      const noteAfter=previewHost.nextElementSibling?.matches("p.oi-help")?previewHost.nextElementSibling:null;
      const manager=document.createElement("section");manager.className="os-units-management-panel";manager.setAttribute("aria-label",tr("Workspace layout and units","مخطط المساحة والوحدات"));
      const layout=document.createElement("div");layout.className="os-units-management-layout";
      const visual=document.createElement("div");visual.className="os-units-visual";
      mapHeading.before(manager);manager.append(mapHeading,layout);layout.append(visual,unitList);
      const manageAvailability=section.querySelector("[data-manage-unit-availability]");
      const unitCount=mapHeading.querySelector(".oi-help");
      if(manageAvailability){const actions=document.createElement("div");actions.className="os-saved-unit-actions";if(unitCount)actions.append(unitCount);actions.append(manageAvailability);mapHeading.append(actions);}
      const title=mapHeading.querySelector("h4");if(title){title.textContent=tr("C. Saved units & availability","ج. الوحدات المحفوظة وإتاحتها");title.dataset.noI18n=""}
      if(noteBefore){noteBefore.textContent=tr("Select a desk or room to edit it.","اختاري مكتبًا أو غرفة لتعديلها.");noteBefore.dataset.noI18n="";manager.insertBefore(noteBefore,layout)}
      visual.append(previewHost);
      if(noteAfter){noteAfter.textContent=tr("Generated from saved units. Photos do not change this layout.","مخطط مبني على الوحدات المحفوظة؛ الصور لا تغيّره.");noteAfter.dataset.noI18n="";visual.append(noteAfter)}
      unitList.open=true;
      const summary=unitList.querySelector("summary");if(summary){summary.textContent=tr("Edit individual units","تعديل الوحدات");summary.dataset.noI18n=""}
      const listHelp=unitList.querySelector("p.oi-help");if(listHelp){listHelp.textContent=tr("Select a unit to change its price, capacity or booking access.","اختاري وحدة لتعديل السعر أو السعة أو إمكانية الحجز.");listHelp.dataset.noI18n=""}
      for(const card of unitList.querySelectorAll("[data-edit-unit]")){
        const code=card.querySelector(":scope>b");if(code){const edit=document.createElement("span");edit.className="os-unit-edit-label";edit.dataset.noI18n="";edit.textContent=tr("Edit","تعديل");code.after(edit);}
      }
    }
  }
  panels.forEach(panel => panel.querySelector('h3')?.setAttribute('tabindex', '-1'));
  const initial = document.body.dataset.openDialog === 'batch' ? 2 : current;
  show(initial, false);
  if (Number(new URL(location.href).searchParams.get('step')) > maxStep) {
    const url = new URL(location.href);
    url.searchParams.set('step', current);
    history.replaceState(null, '', url);
  }
});
