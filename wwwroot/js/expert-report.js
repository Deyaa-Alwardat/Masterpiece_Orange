document.addEventListener('DOMContentLoaded', () => {
  const NX=window.NX;
  const report=NX?.Portal?.init({role:'expert',page:'expert-reports',title:'Reports',sub:'Track paid sessions and your earnings by payment date.'});
  const content=document.querySelector('#expertReportContent');
  if(!report||!content)return;
  report.replaceChildren(content);
  const exportLink=content.querySelector('.er-report-export'),actions=document.getElementById('pgActions');
  if(exportLink&&actions){actions.append(exportLink);content.querySelector('.er-header')?.classList.add('sr-only');}
  const metrics=[...content.querySelectorAll('.er-metric')],breakdown=content.querySelector('.er-breakdown');
  if(metrics.length!==4||!breakdown)return;
  const number=e=>Number(e?.textContent.trim().replace(/,/g,'').split(/\s+/)[0]);
  const completed=number(metrics[1].querySelector('strong')),upcoming=number(metrics[2].querySelector('strong'));
  if(!Number.isFinite(completed)||!Number.isFinite(upcoming)||completed<0||upcoming<0)return;
  const t=v=>NX.i18n?.t(v)||v;
  const make=(tag,cls,txt)=>{const el=document.createElement(tag);if(cls)el.className=cls;if(txt!=null)el.textContent=txt;return el;};
  const mix=make('section','er-share-mix');
  mix.append(make('h3',null,t('Earnings overview')));
  const track=make('div','er-share-track');
  const total=completed+upcoming;
  if(total>0){
    const earned=make('span','er-share-complete'),waiting=make('span','er-share-upcoming');
    earned.style.width=100*completed/total+'%';waiting.style.width=100*upcoming/total+'%';
    track.append(earned,waiting);
  }else track.classList.add('is-zero');
  track.setAttribute('aria-hidden','true');mix.append(track);
  const legend=make('div','er-share-legend');
  for(const [label,val,cls] of [['Completed share',completed,'complete'],['Upcoming share',upcoming,'upcoming']]){
    const item=make('span','er-share-key '+cls),dot=make('i'),value=make('b',null,val.toFixed(2)+' JOD');
    value.dataset.noI18n='';value.dir='ltr';item.append(dot,make('span',null,t(label)),value);legend.append(item);
  }
  mix.append(legend);breakdown.querySelector('.er-section-head')?.after(mix);
});
