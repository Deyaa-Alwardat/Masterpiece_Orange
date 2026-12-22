/* Server-rendered, read-only workspace reports. */
document.addEventListener('DOMContentLoaded', () => {
  const page = window.NX?.Portal?.init({role:'owner',page:'owner-reports',title:'Reports',sub:'Payments and earnings for your own workspaces.'});
  const content = document.querySelector('#ownerReportContent');
  if (page && content) page.replaceChildren(content);
});

