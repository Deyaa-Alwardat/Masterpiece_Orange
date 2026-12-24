document.addEventListener('DOMContentLoaded',()=>{
  const content=document.getElementById('memberReportContent');
  const page=window.NX?.Portal?.init({role:'user',page:'user-reports',title:'Reports',sub:'Your personal reservation activity and payments.'});
  if(page&&content)page.replaceChildren(content);
});
document.addEventListener('DOMContentLoaded',()=>{
 const report=document.getElementById('memberReportContent'),hero=report?.querySelector('.afr-hero'),type=report?.querySelector(':scope>.afr-summary');
 if(!report||!hero||!type)return;
 const ar=window.NX?.i18n?.rtl,tr=(en,a)=>ar?a:en;
 const make=(tag,text,cls)=>{const e=document.createElement(tag);if(text!=null)e.textContent=text;if(cls)e.className=cls;return e;};
 const chart=hero.querySelector('.br-payment-bar')||make('section',null,'br-payment-bar br-payment-empty');
 chart.classList.add('br-report-chart');
 if(!chart.querySelector('h3'))chart.append(make('h3',tr('Payment breakdown','\u062a\u0648\u0632\u064a\u0639 \u0627\u0644\u0645\u062f\u0641\u0648\u0639\u0627\u062a')));
 const bar=chart.querySelector('.afr-bar');
 const legend=make('div',null,'br-chart-legend');
 for(const [name,cls] of [[tr('Paid','\u0645\u062f\u0641\u0648\u0639'),'paid'],[tr('Not paid','\u063a\u064a\u0631 \u0645\u062f\u0641\u0648\u0639'),'unpaid']]){
  const item=make('span',null,'br-chart-key');item.dataset.state=cls;item.append(make('i'),document.createTextNode(name));legend.append(item);
 }
 if(!bar){const track=make('div',null,'br-empty-track');track.setAttribute('aria-hidden','true');chart.append(track,legend,make('p',tr('No payment values in this period. Try another date range or view your bookings.','\u0644\u0627 \u062a\u0648\u062c\u062f \u0645\u062f\u0641\u0648\u0639\u0627\u062a \u0641\u064a \u0647\u0630\u0647 \u0627\u0644\u0641\u062a\u0631\u0629. \u062c\u0631\u0651\u0628 \u0641\u062a\u0631\u0629 \u0623\u062e\u0631\u0649 \u0623\u0648 \u0627\u0641\u062a\u062d \u062d\u062c\u0648\u0632\u0627\u062a\u0643.'),'br-chart-message'));}
 else{bar.after(legend);const amountList=chart.querySelector('.afr-split-values');if(amountList)amountList.classList.add('br-chart-amounts');}
 const grid=make('div',null,'br-report-insights');type.before(grid);grid.append(chart,type);
 const foot=type.querySelector('.afr-footnote');if(foot){const details=make('details',null,'br-report-method');details.append(make('summary',tr('How these figures are calculated','\u0643\u064a\u0641 \u062a\u064f\u062d\u0633\u0628 \u0647\u0630\u0647 \u0627\u0644\u0623\u0631\u0642\u0627\u0645')),foot);grid.after(details);}
 for(const row of report.querySelectorAll('.afr-table-wrap[aria-label="Recent reservations"] tbody tr')){
  const status=row.querySelector('td:nth-child(3)>span');if(!status)continue;
  status.classList.add('br-payment-badge');const val=status.textContent.trim().toLowerCase();status.dataset.state=(val==='paid'||val===String(window.NX?.i18n?.t('Paid')).toLowerCase())?'paid':'unpaid';
 }
});
