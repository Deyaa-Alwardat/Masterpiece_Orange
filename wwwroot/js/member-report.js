document.addEventListener('DOMContentLoaded',()=>{
  const content=document.getElementById('memberReportContent');
  const page=window.NX?.Portal?.init({role:'user',page:'user-reports',title:'Reports',sub:'Your personal reservation activity and payments.'});
  if(page&&content)page.replaceChildren(content);
});
