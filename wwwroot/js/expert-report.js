document.addEventListener('DOMContentLoaded', () => {
  const report = window.NX?.Portal?.init({role:'expert',page:'expert-reports',title:'Reports',sub:'Your session payments and earnings, in one place.'});
  const content = document.querySelector('#expertReportContent');
  if (report && content) report.replaceChildren(content);
});
