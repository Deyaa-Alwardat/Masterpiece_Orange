document.addEventListener('DOMContentLoaded',()=>{
 const NX=window.NX,pg=NX.Portal.init({role:'user',page:'user-hub',title:'All pages',sub:'Everything in your account, clearly organised.'});if(!pg)return;
 const content=document.getElementById('hubContent');pg.replaceChildren(...Array.from(content.childNodes));content.remove();
 const input=document.getElementById('hubSearch'),groupInput=document.getElementById('hubGroup'),reset=document.getElementById('hubReset');reset.hidden=false;
 // A server-filtered response has only part of the directory: keep real links/forms in that case.
 const complete=!input.value&&groupInput.value==='all';
 const update=()=>{const query=input.value.trim().toLocaleLowerCase(),group=groupInput.value;let count=0;
 document.querySelectorAll('[data-hub-card]').forEach(card=>{const text=(card.dataset.search+' '+card.textContent).toLocaleLowerCase();card.hidden=!(group==='all'||card.dataset.group===group)||!text.includes(query);if(!card.hidden)count++;});
 document.querySelectorAll('[data-hub-section]').forEach(section=>{section.hidden=!section.querySelector('[data-hub-card]:not([hidden])');});
 document.getElementById('hubEmpty').hidden=count>0;document.getElementById('hubResultCount').textContent=count+' '+NX.i18n.t('pages found');
 document.querySelectorAll('[data-hub-group]').forEach(a=>{if(a.dataset.hubGroup===group)a.setAttribute('aria-current','page');else a.removeAttribute('aria-current');});};
 if(complete){input.addEventListener('input',update);document.getElementById('hubSearchForm').addEventListener('submit',e=>{e.preventDefault();update();});document.querySelectorAll('[data-hub-group]').forEach(a=>a.addEventListener('click',e=>{if(e.ctrlKey||e.metaKey||e.shiftKey)return;e.preventDefault();groupInput.value=a.dataset.hubGroup;update();}));}
 reset.addEventListener('click',()=>{if(!complete){location.href='/Users/Hub';return;}input.value='';groupInput.value='all';update();input.focus();});
});
