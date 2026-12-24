document.addEventListener('DOMContentLoaded', () => {
  const NX = window.NX;
  const page = NX.Portal.init({role:'expert',page:'expert-calendar',title:'Calendar',sub:'View your sessions and set weekly working hours.'});
  const content = document.getElementById('expertCalendarContent');
  if (!page || !content) return;
  page.replaceChildren(...Array.from(content.childNodes)); content.remove();
  document.body.classList.add('expert-calendar-mounted');
  const icons=['calendar','check-c','inbox'];
  page.querySelectorAll('.calendar-summary>.calendar-stat').forEach((card,index)=>{
    if(card.querySelector('.ec-stat-icon'))return;
    const icon=document.createElement('span');
    icon.className='ec-stat-icon';
    icon.setAttribute('aria-hidden','true');
    icon.innerHTML=NX.ic(icons[index]||'calendar');
    card.append(icon);
  });
  if(document.documentElement.lang==='ar'){
    const month=page.querySelector('.ec-month'), selected=page.querySelector('.ec-day-panel time');
    if(month) month.textContent=new Intl.DateTimeFormat('ar-JO-u-nu-latn',{month:'long',year:'numeric',timeZone:'UTC'}).format(new Date(month.dateTime+'-01T00:00:00Z'));
    if(selected) selected.textContent=new Intl.DateTimeFormat('ar-JO-u-nu-latn',{weekday:'short',month:'short',day:'numeric',year:'numeric',timeZone:'UTC'}).format(new Date(selected.dateTime+'T00:00:00Z'));
  }
  const form = document.getElementById('expertCalendarForm');
  if (!form || !window.HTMLDialogElement?.prototype.showModal) return;
  const rows = document.getElementById('ecPeriods'), add = document.getElementById('ecAdd');
  const save = document.getElementById('ecSave'), pause = form.querySelector('.ec-pause');
  const footer = form.querySelector('.ec-actions');
  const blank = rows.querySelector('[data-ec-template="yes"]');
  const template = blank?.cloneNode(true) || rows.querySelector('.ec-period')?.cloneNode(true);
  if (!template) return;
  blank?.remove();
  const tr = text => NX.i18n?.t(text) ?? text;
  const field = (row, key) => row.querySelector('[name$=".' + key + '"]');
  const list = () => Array.from(rows.querySelectorAll('.ec-period'));
  const active = row => field(row,'Enabled').checked;
  const change = (target, text) => { target.textContent = tr(text); };
  const minute = value => {const [h,m] = value.split(':').map(Number); return h * 60 + m;};
  const openButton = document.getElementById('ecHelp');
  const notice = document.getElementById('ecDraftNotice');
  const empty = document.getElementById('ecEmptySchedule');
  let dirty = false;
  function setDirty(){ dirty = true; renderCount(); change(notice, 'Unsaved changes. Select Save working hours when you’re done.'); }
  function renderCount(){
    const amount = list().filter(active).length;
    empty.hidden = amount > 0;
    pause.hidden = amount > 0 || !dirty;
    if (amount) pause.querySelector('input').checked = false;
    footer.hidden = !dirty;
    save.disabled = !dirty;
    add.disabled = list().length >= 50;
  }
  function reindex(){
    list().forEach((row,index)=>{
      row.querySelectorAll('[name]').forEach(el=>el.name=el.name.replace(/Edit\.Periods\[\d+\]/,'Edit.Periods['+index+']'));
      row.querySelectorAll('[id]').forEach(el=>el.id=el.id.replace(/Edit_Periods_\d+__/,'Edit_Periods_'+index+'__'));
    });
    renderCount();
  }
  function enhance(row, expanded = false){
    const day=field(row,'Weekday'), from=field(row,'StartTime'), to=field(row,'EndTime');
    const mode=field(row,'Mode'), place=field(row,'SpaceId');
    const fields=row.querySelector('.ec-period-fields'), summary=row.querySelector('[data-ec-summary]');
    const edit=row.querySelector('[data-ec-edit]');
    const update=()=>{
      const online=mode.value==='online';
      if (online) place.value='';
      place.disabled=online; place.closest('label').hidden=online;
      const dayName=day.selectedOptions[0]?.textContent.trim() ?? '';
      const label = tr(online?'Online':'In person');
      const location= !online && place.value ? ' · ' + place.selectedOptions[0].textContent.trim() : '';
      summary.textContent=tr(dayName)+' · '+(from.value||'—')+'–'+(to.value||'—')+' · '+label+location+(!active(row)?' · '+tr('Inactive'):'');
      renderCount();
    };
    function expand(yes){
      fields.hidden=!yes;
      edit.setAttribute('aria-expanded',String(yes));
      change(edit,yes?'Done':'Edit');
    }
    edit.hidden=false; expand(expanded);
    edit.addEventListener('click',()=>expand(fields.hidden));
    row.addEventListener('change',()=>{update();setDirty();});
    const remove=row.querySelector('[data-ec-remove]'); remove.hidden=false;
    remove.addEventListener('click',()=>{row.remove();reindex();setDirty();add.focus();});
    update();
  }
  function dialog(id, title, body, action=''){
    const modal=document.createElement('dialog');
    modal.className='ec-dialog';
    modal.setAttribute('aria-labelledby',id+'Heading');
    modal.innerHTML='<div class="ec-dialog-content"><header><h2></h2><button class="ec-dialog-x" type="button" data-ec-close aria-label="Close">×</button></header>'+body+'<footer class="ec-dialog-actions"><button type="button" class="btn btn-secondary" data-ec-close></button>'+action+'</footer></div>';
    modal.querySelector('h2').id=id+'Heading';
    change(modal.querySelector('h2'),title);
    change(modal.querySelector('footer [data-ec-close]'),action?'Cancel':'Got it');
    modal.querySelectorAll('[data-ec-close]').forEach(btn=>btn.addEventListener('click',()=>modal.close()));
    document.body.append(modal);
    return modal;
  }
  const help=dialog('ecHoursHelp','How availability works','<ul class="ec-help"><li>Choose one or more days. Those hours repeat every week in Amman time.</li><li>Use :00 or :30. Each period must be at least one hour and end by 23:00.</li><li>For in-person sessions, choose a workspace and stay within its published hours. Online sessions do not need a workspace.</li><li>Select Save working hours to publish changes. Existing bookings are not changed.</li></ul>');
  const messageDialog=dialog('ecHoursMessage','Check your working hours','<div class="ec-dialog-message"></div>');
  const errorSummary=form.querySelector('.validation-summary-errors');
  if (errorSummary) {
    const contentBox=messageDialog.querySelector('.ec-dialog-message');
    const ul=errorSummary.querySelector('ul');
    if (ul) contentBox.append(ul.cloneNode(true)); else contentBox.textContent=errorSummary.textContent.trim();
    errorSummary.hidden=true;
    setDirty();
    messageDialog.addEventListener('close',()=>add.focus());
    messageDialog.showModal();
  }
  const modal=dialog('ecAddHours','Add weekly availability','<p class="ec-dialog-intro">The dates start from the day selected on your calendar. Choose one or more days. Your hours repeat weekly.</p><fieldset class="ec-day-picker"><legend>Days of the week</legend><div></div></fieldset><div class="ec-period-fields"><label>From<input data-ec-from type="time" step="1800" value="09:00"></label><label>To<input data-ec-to type="time" step="1800" max="23:00" value="10:00"></label><label>Session type<select data-ec-format><option value="online">Online</option><option value="space">In person</option></select></label><label class="ec-place" hidden>Workspace<select data-ec-location disabled></select></label></div><p class="ec-add-error" role="alert"></p>','<button class="btn btn-primary" type="button" data-ec-add-days>Add selected days</button>');
  const picker=modal.querySelector('.ec-day-picker div');
  const days=Array.from(field(template,'Weekday').options);
  for (const option of days) {
    const label=document.createElement('label'), input=document.createElement('input'), span=document.createElement('span');
    input.type='checkbox'; input.value=option.value; change(span,option.textContent.trim());
    const names=document.createElement('span'), date=document.createElement('time');
    names.className='ec-day-names'; date.dataset.weekday=option.value;
    names.append(span,date); label.append(input,names);picker.append(label);
  }
  const mode=modal.querySelector('[data-ec-format]'), location=modal.querySelector('[data-ec-location]');
  Array.from(field(template,'SpaceId').options).forEach(option=>{if(option.value!=='')location.append(new Option(option.textContent,option.value));});
  location.prepend(new Option(tr('Choose a workspace'),''));
  location.value='';
  function updateMode(){
    location.disabled=mode.value==='online';location.closest('label').hidden=location.disabled;
  }
  function updateDates(){
    const dateLabel = page.querySelector('.cal-cell[aria-current="date"]')?.getAttribute('aria-label');
    const todayParts = Object.fromEntries(new Intl.DateTimeFormat('en-GB',{
      timeZone:'Asia/Amman',year:'numeric',month:'numeric',day:'numeric'
    }).formatToParts(new Date()).map(part=>[part.type,part.value]));
    const iso = /^\d{4}-\d{2}-\d{2}$/.test(dateLabel ?? '') ? dateLabel : [todayParts.year,todayParts.month,todayParts.day].join('-');
    const anchor = new Date(iso+'T00:00:00Z');
    const format = new Intl.DateTimeFormat(document.documentElement.lang==='ar'?'ar-JO':'en-GB',{timeZone:'UTC',month:'short',day:'numeric'});
    const chips = new Map(Array.from(picker.querySelectorAll('time')).map(date=>[Number(date.dataset.weekday),date]));
    for (let offset=0;offset<7;offset++){
      const day = new Date(anchor);
      day.setUTCDate(day.getUTCDate()+offset);
      const label=chips.get(day.getUTCDay());
      if (!label) continue;
      label.dateTime=day.toISOString().slice(0,10); label.textContent=format.format(day);
      picker.append(label.closest('label'));
    }
  }

  mode.addEventListener('change',updateMode);


  const failure=modal.querySelector('.ec-add-error');
  modal.addEventListener('input',()=>failure.textContent='');
  add.hidden=false; openButton.hidden=false;
  openButton.addEventListener('click',()=>help.showModal());
  add.addEventListener('click',()=>{
    failure.textContent='';
    picker.querySelectorAll('input').forEach(input=>input.checked=false);
    updateMode(); updateDates(); modal.showModal();
    picker.querySelector('input')?.focus();
  });
  modal.querySelector('[data-ec-add-days]').addEventListener('click',()=>{
    const selected=Array.from(picker.querySelectorAll(':checked')).map(el=>el.value);
    const from=modal.querySelector('[data-ec-from]').value, to=modal.querySelector('[data-ec-to]').value;
    const start=minute(from), end=minute(to);
    const fail=text=>change(failure,text);
    if (!selected.length) {fail('Pick at least one day.');picker.querySelector('input')?.focus();return;}
    if (!Number.isFinite(start)||!Number.isFinite(end)||start%30||end%30||end-start<60||end>1380) {fail('Choose :00 or :30, at least one hour, ending by 23:00.');return;}
    if (mode.value==='space'&&!location.value) {fail('Choose a workspace for in-person hours.');location.focus();return;}
    if (rows.children.length+selected.length>50) {fail('You can save up to 50 weekly periods.');return;}
    const clashing=list().find(row=>active(row) && selected.includes(field(row,'Weekday').value)
      && minute(field(row,'StartTime').value)<end && minute(field(row,'EndTime').value)>start);
    if (clashing) {fail('One of the selected days overlaps an existing period. Edit that period or choose a different time.');return;}
    selected.forEach(day=>{
      const row=template.cloneNode(true);row.removeAttribute('data-ec-template');
      field(row,'Enabled').checked=true; field(row,'Weekday').value=day;
      field(row,'StartTime').value=from;field(row,'EndTime').value=to;field(row,'Mode').value=mode.value;
      field(row,'SpaceId').value=mode.value==='space'?location.value:'';
      rows.append(row);enhance(row);
    });
    reindex();setDirty();modal.close();save.focus();
  });
  list().forEach(row=>enhance(row));reindex();
  form.addEventListener('invalid',event=>{const row=event.target.closest('.ec-period'); if(row?.querySelector('.ec-period-fields').hidden)row.querySelector('[data-ec-edit]').click();},true);
  form.addEventListener('submit',()=>{dirty=false;save.disabled=true;});
  window.addEventListener('pageshow',renderCount);
  document.getElementById('ecReload')?.addEventListener('click',event=>{
    if (dirty && !window.confirm(tr('Reloading discards unsaved hours. Continue?'))) event.preventDefault();
  });
});
