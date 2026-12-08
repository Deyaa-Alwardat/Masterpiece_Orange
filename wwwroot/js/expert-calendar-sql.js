document.addEventListener('DOMContentLoaded',()=>{
 const NX=window.NX,page=NX.Portal.init({role:'expert',page:'expert-calendar',title:'Calendar',sub:'Manage your sessions and weekly availability.'});if(!page)return;
 const content=document.getElementById('expertCalendarContent');page.replaceChildren(...Array.from(content.childNodes));content.remove();document.body.classList.add('expert-calendar-mounted');
 const form=document.getElementById('expertCalendarForm');if(!form)return;
 const rows=document.getElementById('ecPeriods'),add=document.getElementById('ecAdd');add.hidden=false;
 const template=rows.querySelector('.ec-period').cloneNode(true);
 const reindex=()=>{rows.querySelectorAll('.ec-period').forEach((row,index)=>{
  row.querySelector('[data-ec-number]').textContent=index+1;
  row.querySelectorAll('[name]').forEach(field=>field.name=field.name.replace(/Edit\.Periods\[\d+\]/,'Edit.Periods['+index+']'));
  row.querySelectorAll('[id]').forEach(field=>field.id=field.id.replace(/Edit_Periods_\d+__/,'Edit_Periods_'+index+'__'));
 });add.disabled=rows.children.length>=50;};
 const enhance=row=>{
  const mode=row.querySelector('[data-ec-mode]'),place=row.querySelector('[data-ec-place]');
  const update=()=>{if(mode.value==='online')place.value='';place.disabled=mode.value==='online';};
  mode.addEventListener('change',update);update();
  const remove=row.querySelector('[data-ec-remove]');remove.hidden=false;remove.addEventListener('click',()=>{row.remove();reindex();if(!rows.children.length)add.focus();});
 };
 rows.querySelectorAll('.ec-period').forEach(enhance);reindex();
 add.addEventListener('click',()=>{
  if(rows.children.length>=50)return;
  const row=template.cloneNode(true);row.querySelectorAll('input[type=checkbox]').forEach(input=>input.checked=true);
  row.querySelector('[data-ec-mode]').value='online';row.querySelector('[data-ec-place]').value='';
  rows.append(row);enhance(row);reindex();row.querySelector('select').focus();
 });
 form.addEventListener('submit',()=>{document.getElementById('ecSave').disabled=true;});
 window.addEventListener('pageshow',()=>{document.getElementById('ecSave').disabled=false;});
 page.querySelector('.validation-summary-errors')?.focus();
});
