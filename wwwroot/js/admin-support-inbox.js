document.addEventListener('DOMContentLoaded',()=>{
 const nx=window.NX, source=document.getElementById('adminSupportContent');
 const target=nx?.Portal?.init({role:'admin',page:'admin-support',title:'Support inbox',sub:'Review support requests and reply in NEXUS.'});
 if(!source||!target)return;
 target.replaceChildren(...Array.from(source.childNodes));source.remove();nx.i18n?.walk?.(target);
 if(location.hash==='#support-detail')document.getElementById('support-detail')?.scrollIntoView({block:'start'});
});