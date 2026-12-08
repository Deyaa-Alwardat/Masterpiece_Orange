document.addEventListener('DOMContentLoaded',()=>{
 const NX=window.NX;const pg=NX.Portal.init({role:'user',page:'user-dashboard',title:'Dashboard',sub:'Your next booking, account activity and useful shortcuts.'});if(!pg)return;
 const content=document.getElementById('dashboardContent');if(!content)return;pg.replaceChildren(...Array.from(content.childNodes));content.remove();
 document.querySelectorAll('.md-time').forEach(t=>{t.textContent=new Intl.DateTimeFormat(NX.i18n.rtl?'ar-JO-u-nu-latn':'en-GB',{timeZone:'Asia/Amman',dateStyle:'medium',timeStyle:'short',hour12:false}).format(new Date(t.dateTime));});
});
