document.addEventListener('DOMContentLoaded',()=>{
 const NX=window.NX;const pg=NX.Portal.init({role:'user',page:'user-dashboard',title:'Dashboard',sub:'Your next booking, account activity and useful shortcuts.'});if(!pg)return;
 const content=document.getElementById('dashboardContent');if(!content)return;pg.replaceChildren(...Array.from(content.childNodes));content.remove();
 if(pg.querySelector("[data-nxm-dashboard]"))return;
 // Use the approved Company two-column dashboard composition. Move existing nodes, never clone actions or data.
 const workday=pg.querySelector('.md-workday-card'),task=workday?.querySelector('.md-task-panel'),wallet=pg.querySelector('.md-wallet-only');
 if(workday&&task&&wallet&&!workday.querySelector('.md-dashboard-aside')){
  const aside=document.createElement('div');aside.className='md-dashboard-aside';workday.append(aside);aside.append(task,wallet);
 }
 // Real monthly statistics from the authenticated, personal-only SQL endpoint.
 const workdaySection=pg.querySelector('.md-workday');
 if(workdaySection){
  const ar=NX.i18n.rtl, tr=(e,a)=>ar?a:e;
  const section=document.createElement('section');section.className='md-panel md-monthly-activity';
  section.setAttribute('aria-labelledby','mdMonthlyTitle');
  section.innerHTML='<header><div><h2 id="mdMonthlyTitle">'+tr('Monthly activity','\u0627\u0644\u0646\u0634\u0627\u0637 \u0627\u0644\u0634\u0647\u0631\u064a')+'</h2><p>'+tr('Personal reservations by scheduled month','\u0627\u0644\u062d\u062c\u0648\u0632\u0627\u062a \u0627\u0644\u0634\u062e\u0635\u064a\u0629 \u062d\u0633\u0628 \u0634\u0647\u0631 \u0627\u0644\u062d\u062c\u0632')+'</p></div><a href="/Users/Reports">'+tr('View reports','\u0639\u0631\u0636 ا\u0644\u062a\u0642\u0627\u0631\u064a\u0631')+'</a></header><div class="md-monthly-content" role="status">'+tr('Loading monthly activity...','\u062c\u0627\u0631\u064d \u062a\u062d\u0645\u064a\u0644 \u0627\u0644\u0646\u0634\u0627\u0637 \u0627\u0644\u0634\u0647\u0631\u064a...')+'</div>';
  workdaySection.before(section);const content=section.querySelector('.md-monthly-content');
  fetch('/Users/Dashboard/MonthlyActivity',{credentials:'same-origin',cache:'no-store',headers:{Accept:'application/json'}})
   .then(async r=>{if(!r.ok||!r.headers.get('content-type')?.includes('application/json'))throw Error('unavailable');return r.json()})
   .then(data=>{
    const months=data.months??data.Months;
    if(!Array.isArray(months)||months.length!==6)throw Error('invalid activity');
    const normalized=months.map(m=>({month:m.month??m.Month,spaces:m.spaces??m.Spaces,sessions:m.sessions??m.Sessions}));
    if(normalized.some(m=>!/^\d{4}-\d{2}$/.test(m.month)||![m.spaces,m.sessions].every(n=>Number.isSafeInteger(n)&&n>=0)))throw Error('invalid activity');
    content.replaceChildren();content.removeAttribute('role');
    const current=normalized.at(-1), total=current.spaces+current.sessions;
    const monthFormat=new Intl.DateTimeFormat(ar?'ar-JO-u-nu-latn':'en-GB',{month:'short',year:'numeric',timeZone:'UTC'});
    const monthName=m=>monthFormat.format(new Date(m+'-01T12:00:00Z'));
    const top=document.createElement('div');top.className='md-monthly-top';
    const value=document.createElement('div');value.className='md-monthly-current';const amount=document.createElement('strong');amount.textContent=total;const caption=document.createElement('span');caption.textContent=monthName(current.month)+' · '+tr('reservations','\u062d\u062c\u0648\u0632\u0627\u062a');value.append(amount,caption);
    const legend=document.createElement('div');legend.className='md-monthly-legend';
    for(const [tone,label] of [['space',tr('Workspace bookings','\u062d\u062c\u0648\u0632\u0627\u062a \u0627\u0644\u0645\u0633\u0627\u062d\u0627\u062a')],['expert',tr('Expert sessions','\u062c\u0644\u0633\u0627\u062a \u0627\u0644\u062e\u0628\u0631\u0627\u0621')]]){const l=document.createElement('span');const dot=document.createElement('i');dot.dataset.tone=tone;l.append(dot,document.createTextNode(label));legend.append(l)}
    top.append(value,legend);
    const peak=Math.max(1,...normalized.flatMap(m=>[m.spaces,m.sessions]));
    const step=Math.max(1,Math.ceil(peak/4)),axisMax=step*4;
    const chart=document.createElement('div');chart.className='md-monthly-chart';chart.setAttribute('role','group');chart.setAttribute('aria-label',tr('Monthly workspace and expert reservations','\u062d\u062c\u0648\u0632\u0627\u062a \u0627\u0644\u0645\u0633\u0627\u062d\u0627\u062a \u0648\u0627\u0644\u062e\u0628\u0631\u0627\u0621 \u0634\u0647\u0631\u064a\u0627'));
    const axis=document.createElement('div');axis.className='md-monthly-axis';axis.setAttribute('aria-hidden','true');for(let i=4;i>=0;i--){const tick=document.createElement('span');tick.textContent=i*step;axis.append(tick)}
    const plot=document.createElement('div');plot.className='md-monthly-plot';
    normalized.forEach((m,i)=>{
     const group=document.createElement('div');group.className='md-monthly-group';if(i===5)group.classList.add('md-current-month');
     const cols=document.createElement('div');cols.className='md-monthly-columns';
     for(const [type,count,label] of [['space',m.spaces,tr('Workspace bookings','\u0627\u0644\u0645\u0633\u0627\u062d\u0627\u062a')],['expert',m.sessions,tr('Expert sessions','\u0627\u0644\u062e\u0628\u0631\u0627\u0621')]]){
      const col=document.createElement('div');col.className='md-monthly-column';col.dataset.tone=type;col.setAttribute('aria-label',label+': '+count);
      const bar=document.createElement('span');bar.className='md-monthly-bar';bar.style.setProperty('--bar-height',(count/axisMax*100)+'%');const number=document.createElement('b');number.textContent=count;bar.append(number);col.append(bar);cols.append(col);
     }
     const label=document.createElement('span');label.className='md-monthly-label';label.textContent=monthName(m.month);group.append(cols,label);plot.append(group);
    });
    chart.append(axis,plot);const foot=document.createElement('p');foot.className='md-monthly-caption';foot.textContent=tr('Last six months including the current scheduled month. Excludes cancelled, refunded and company bookings.','\u0622\u062e\u0631 \u0633\u062a\u0629 \u0623\u0634\u0647\u0631 \u0628\u0645\u0627 \u0641\u064a\u0647\u0627 \u0627\u0644\u0634\u0647\u0631 \u0627\u0644\u062d\u0627\u0644\u064a. \u0644\u0627 \u062a\u0634\u0645\u0644 \u0627\u0644\u062d\u062c\u0648\u0632\u0627\u062a \u0627\u0644\u0645\u0644\u063a\u0627\u0629 \u0623\u0648 \u0627\u0644\u0645\u0633\u062a\u0631\u062f\u0629 \u0623\u0648 \u062d\u062c\u0648\u0632\u0627\u062a \u0627\u0644\u0634\u0631\u0643\u0629.');
    content.append(top,chart,foot);
   }).catch(()=>{content.classList.add('md-monthly-unavailable');content.textContent=tr('Monthly activity is temporarily unavailable. Open Reports to review your reservations.','\u0627\u0644\u0646\u0634\u0627\u0637 \u0627\u0644\u0634\u0647\u0631\u064a \u063a\u064a\u0631 \u0645\u062a\u0627\u062d \u0645\u0624\u0642\u062a\u0627. \u0627\u0641\u062a\u062d \u0627\u0644\u062a\u0642\u0627\u0631\u064a\u0631 \u0644\u0645\u0631\u0627\u062c\u0639\u0629 \u062d\u062c\u0648\u0632\u0627\u062a\u0643.');});
 }
 // Turn the reservation preview into a date-grouped agenda using existing SQL-rendered rows.
 const next=pg.querySelector('.md-next-card'), reservations=[...pg.querySelectorAll('.md-next-card .md-reservation')];
 const locale=NX.i18n.rtl?'ar-JO-u-nu-latn':'en-GB', ar=NX.i18n.rtl, tr=(en,a)=>ar?a:en;
 if(next&&reservations.length&&!next.querySelector('.md-agenda')){
  const head=next.querySelector('header'), title=head?.querySelector('h2');
  if(title)title.textContent=tr('Upcoming schedule','\u062c\u062f\u0648\u0644 \u0627\u0644\u062d\u062c\u0648\u0632\u0627\u062a \u0627\u0644\u0642\u0627\u062f\u0645\u0629');
  const summary=document.createElement('div');summary.className='md-agenda-summary';
  const count=document.createElement('span');count.textContent=tr('Next reservations','\u0627\u0644\u062d\u062c\u0648\u0632\u0627\u062a \u0627\u0644\u0642\u0627\u062f\u0645\u0629')+' ('+reservations.length+')';
  const zone=document.createElement('span');zone.textContent=tr('Amman time','\u062a\u0648\u0642\u064a\u062a \u0639\u0645\u0627\u0646');summary.append(count,zone);
  const agenda=document.createElement('div');agenda.className='md-agenda';head.after(summary,agenda);
  const dateKey=new Intl.DateTimeFormat('en-CA',{timeZone:'Asia/Amman',year:'numeric',month:'2-digit',day:'2-digit'});
  const dayText=new Intl.DateTimeFormat(locale,{timeZone:'Asia/Amman',weekday:'long',day:'numeric',month:'short',year:'numeric'});
  const timeText=new Intl.DateTimeFormat(locale,{timeZone:'Asia/Amman',hour:'2-digit',minute:'2-digit',hour12:false});
  const fullText=new Intl.DateTimeFormat(locale,{timeZone:'Asia/Amman',dateStyle:'medium',timeStyle:'short',hour12:false});
  const groups=new Map();
  const ordered=reservations.map((row,i)=>({row,i,stamp:new Date(row.querySelector('time')?.dateTime||'')})).sort((a,b)=>(Number.isFinite(+a.stamp)?+a.stamp:Infinity)-(Number.isFinite(+b.stamp)?+b.stamp:Infinity)||a.i-b.i);
  ordered.forEach(({row,stamp})=>{
   const valid=Number.isFinite(+stamp), key=valid?dateKey.format(stamp):'unknown';
   let group=groups.get(key);
   if(!group){
    group=document.createElement('section');group.className='md-agenda-day';
    const label=document.createElement('h3');label.className='md-agenda-date';
    label.textContent=valid?dayText.format(stamp):tr('Date unavailable','\u0627\u0644\u062a\u0627\u0631\u064a\u062e \u063a\u064a\u0631 \u0645\u062a\u0627\u062d');
    group.append(label);agenda.append(group);groups.set(key,group);
   }
   const time=row.querySelector('time');
   if(time&&valid){time.classList.add('md-agenda-time');time.textContent=timeText.format(stamp);time.setAttribute('aria-label',fullText.format(stamp));row.prepend(time);}
   row.classList.add('md-agenda-event');group.append(row);
  });
  const plan=document.createElement('a');plan.className='md-agenda-plan';plan.href='/Users/Planner';
  const icon=document.createElement('span');icon.className='md-agenda-plan-icon';icon.innerHTML=NX.ic('spark');
  const copy=document.createElement('span');const b=document.createElement('strong');b.textContent=tr('Plan your next workday','\u062e\u0637\u0637 \u0644\u064a\u0648\u0645 \u0639\u0645\u0644\u0643 \u0627\u0644\u0642\u0627\u062f\u0645');const sm=document.createElement('small');sm.textContent=tr('Find a workspace and an expert with NEXUS AI.','\u0627\u0639\u062b\u0631 \u0639\u0644\u0649 \u0645\u0633\u0627\u062d\u0629 \u0639\u0645\u0644 \u0648\u062e\u0628\u064a\u0631 \u0628\u0645\u0633\u0627\u0639\u062f\u0629 NEXUS AI.');copy.append(b,sm);
  const arrow=document.createElement('span');arrow.className='md-agenda-plan-arrow';arrow.innerHTML=NX.ic('arrow-r');plan.append(icon,copy,arrow);next.append(plan);
 }
 document.querySelectorAll('.md-time:not(.md-agenda-time)').forEach(t=>{t.textContent=new Intl.DateTimeFormat(NX.i18n.rtl?'ar-JO-u-nu-latn':'en-GB',{timeZone:'Asia/Amman',dateStyle:'medium',timeStyle:'short',hour12:false}).format(new Date(t.dateTime));});
});
