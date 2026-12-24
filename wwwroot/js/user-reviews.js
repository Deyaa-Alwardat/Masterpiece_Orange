document.addEventListener('DOMContentLoaded',()=>{
 const NX=window.NX,pg=NX.Portal.init({role:'user',page:'user-feedback',title:'My reviews',sub:'Share your experience after a completed booking or expert session.'});if(!pg)return;
 const content=document.getElementById('reviewsContent');pg.replaceChildren(...Array.from(content.childNodes));content.remove();
 const tr=(en,a)=>NX.i18n.rtl?a:en,make=(tag,t,cls)=>{const e=document.createElement(tag);if(t!=null)e.textContent=t;if(cls)e.className=cls;return e;};
 const ready=pg.querySelector('.mr-ready'),heading=pg.querySelector('.mr-heading'),published=pg.querySelector('.mr-grid'),intro=pg.querySelector('.mr-intro');
 if(ready&&heading&&published){
  const pendingNote=ready.nextElementSibling?.matches('.mr-note')?ready.nextElementSibling:null;
  const reviewCount=published.querySelectorAll('.mr-card').length;
  const targetCount=[...pg.querySelectorAll('#reviewTarget option')].filter(o=>o.value).length;
  const pager=published.nextElementSibling?.matches('.mb-pagination')?published.nextElementSibling:null;
  const empty=heading.nextElementSibling?.matches('.mb-empty')?heading.nextElementSibling:null;
  if(intro){intro.querySelector('h2').textContent=tr('Share your experience','شارك تجربتك');intro.querySelector('p').textContent=tr('Review your completed reservations and help others choose confidently.','قيّم حجوزاتك المكتملة وساعد الآخرين على الاختيار.');}
  const tabs=make('nav',null,'mr-control-tabs');tabs.setAttribute('role','tablist');tabs.setAttribute('aria-label',tr('Review sections','أقسام التقييمات'));
  const readyPanel=make('div',null,'mr-tab-panel'),givenPanel=make('div',null,'mr-tab-panel');
  ready.before(tabs,readyPanel,givenPanel);readyPanel.append(ready);if(pendingNote){const box=make('div',null,'mr-ready-empty');box.append(pendingNote);readyPanel.append(box);}
  givenPanel.append(heading);if(empty)givenPanel.append(empty);givenPanel.append(published);if(pager)givenPanel.append(pager);
  const panels=[readyPanel,givenPanel],labels=[tr('Ready to review','جاهز للتقييم'),tr('Published reviews','التقييمات المنشورة')];
  const buttons=labels.map((label,i)=>{const b=make('button',null);b.type='button';b.id='mr-tab-'+i;b.setAttribute('role','tab');panels[i].id='mr-panel-'+i;panels[i].setAttribute('role','tabpanel');panels[i].setAttribute('aria-labelledby',b.id);b.setAttribute('aria-controls',panels[i].id);b.innerHTML=NX.ic(i?'star':'edit');b.append(make('span',label));if(i===0||!pager)b.append(make('b',String(i?reviewCount:targetCount)));tabs.append(b);b.addEventListener('click',()=>activate(i));return b});
  function activate(i){buttons.forEach((b,n)=>{b.setAttribute('aria-selected',String(n===i));b.tabIndex=n===i?0:-1;panels[n].hidden=n!==i;});}
  buttons.forEach((b,i)=>b.addEventListener('keydown',e=>{if(!['ArrowLeft','ArrowRight','Home','End'].includes(e.key))return;e.preventDefault();const n=e.key==='Home'?0:e.key==='End'?1:1-i;activate(n);buttons[n].focus()}));
  activate(Number(new URLSearchParams(location.search).get("page")||"1")>1?1:targetCount?0:1);
  if(empty){const h=empty.querySelector('h2'),p=empty.querySelector('p');if(h)h.textContent=tr('No published reviews yet','لا توجد تقييمات منشورة بعد');if(p)p.textContent=tr('Your reviews will appear here after you publish them.','ستظهر تقييماتك هنا بعد نشرها.');}
  for(const rating of published.querySelectorAll('.mr-rating')){const num=Number(rating.querySelector('span')?.textContent.match(/\d+/)?.[0]);if(!Number.isInteger(num)||num<1||num>5)continue;const text=make('span',num+' / 5','mr-rating-number'),stars=make('span',null,'mr-rating-stars');for(let i=1;i<=5;i++){const star=make('span');star.innerHTML=NX.ic('star');star.dataset.filled=String(i<=num);stars.append(star);}stars.setAttribute('aria-hidden','true');rating.replaceChildren(stars,text);}
 }
 const host=document.getElementById('reviewFormHost'),open=document.getElementById('reviewOpen');if(!host||!open)return;
 const dialog=document.createElement('dialog');dialog.className='mr-dialog';dialog.setAttribute('aria-labelledby','reviewFormTitle');dialog.append(...Array.from(host.childNodes));host.remove();document.body.append(dialog);
 open.hidden=false;if(open.disabled)open.hidden=true;const close=document.getElementById('reviewClose');close.hidden=false;close.textContent='\u00d7';open.addEventListener('click',()=>{dialog.showModal();document.body.classList.add('mr-open');});close.addEventListener('click',()=>dialog.close());dialog.addEventListener('close',()=>{document.body.classList.remove('mr-open');open.focus({preventScroll:true});});
 const select=document.getElementById('reviewTarget');function target(){document.getElementById('reviewBooking').disabled=false;document.getElementById('reviewSession').disabled=false;const[k,id]=(select?.value||'').split(':');document.getElementById('reviewBooking').value=k==='spaces'?id:'';document.getElementById('reviewSession').value=k==='sessions'?id:'';}select?.addEventListener('change',target);if(select)target();
 document.getElementById('reviewForm')?.addEventListener('submit',e=>{target();const b=e.target.querySelector('button[type=submit]');if(b.disabled){e.preventDefault();return;}b.disabled=true;b.querySelector('span').textContent=NX.i18n.t('Publishing…');});
 document.querySelectorAll('.mr-time').forEach(t=>{t.textContent=new Intl.DateTimeFormat(NX.i18n.rtl?'ar-JO-u-nu-latn':'en-GB',{timeZone:'Asia/Amman',dateStyle:'medium'}).format(new Date(t.dateTime));});
 if(document.querySelector('.mb-notice.error')){dialog.showModal();document.body.classList.add('mr-open');}
});
