/* SQL renders the catalogue and availability. These enhancements never store reservations. */
document.addEventListener('DOMContentLoaded', () => {
  const NX = window.NX, t = text => NX.i18n.t(text);
  document.getElementById('workspaceNotice')?.focus({ preventScroll: true });
  const map = document.getElementById('workspaceMap');
  if (map) (async () => {
    try {
      const response = await fetch('/assets/maps/jordan-governorates.svg', { cache: 'no-cache' });
      if (!response.ok) return;
      const parsed = new DOMParser().parseFromString(await response.text(), 'image/svg+xml');
      if (parsed.querySelector('parsererror') || parsed.documentElement.localName !== 'svg') return;
      const svg = document.importNode(parsed.documentElement, true); svg.style.background = 'transparent';
      const theme = () => svg.classList.toggle('theme-dark', document.documentElement.dataset.theme !== 'light');
      theme(); new MutationObserver(theme).observe(document.documentElement, { attributes: true, attributeFilter: ['data-theme'] });
      const figure=map.closest('.gov-map'),links=[...document.querySelectorAll('.wx-map-label')];

      const items=JSON.parse(document.getElementById('workspaceMapData')?.textContent||'[]');
      const preview=document.createElement('div');preview.className='wd-map-preview wd-map-space';preview.hidden=true;preview.id='governoratePreview';preview.setAttribute('role','region');preview.setAttribute('aria-label',t('Workspace details'));
      const copy=document.createElement('div'),name=document.createElement('strong'),status=document.createElement('span'),rate=document.createElement('p'),action=document.createElement('a'),close=document.createElement('button'),pager=document.createElement('div'),previous=document.createElement('button'),next=document.createElement('button'),pageNumber=document.createElement('span');
      name.tabIndex=-1;copy.append(name,status,rate);action.className='btn btn-primary';action.textContent=t('View details');close.type='button';close.className='wd-map-dismiss';close.setAttribute('aria-label',t('Close'));close.innerHTML='<svg class="i" aria-hidden="true"><use href="#i-close" /></svg>';
      previous.type=next.type='button';previous.setAttribute('aria-label',t('Previous workspace'));next.setAttribute('aria-label',t('Next workspace'));previous.innerHTML='<svg class="i" aria-hidden="true"><use href="#i-arrow-back" /></svg>';next.innerHTML='<svg class="i" aria-hidden="true"><use href="#i-arrow-go" /></svg>';pager.className='wd-map-pager';pager.append(previous,pageNumber,next);preview.append(copy,pager,action,close);const tip=document.createElement('span');tip.className='wd-map-tip';tip.setAttribute('aria-hidden','true');tip.style.right='auto';tip.style.transform='translateX(-50%) rotate(45deg)';preview.append(tip);figure.append(preview);
      let anchor=null,regionItems=[],index=0;
      function position(){
        if(preview.hidden||!anchor)return;
        const f=figure.getBoundingClientRect(),link=anchor.getBoundingClientRect();
        const shape=svg.querySelector('#'+anchor.dataset.shape);
        const pin=link.width&&link.height?link:shape?.getBoundingClientRect();
        if(!pin||!pin.width||!pin.height)return;
        const nav=document.querySelector('header.mbar.member-navbar, header.member-navbar, #nx-navbar header.nav, header.nav, #nx-navbar');
        const topLimit=Math.max(12,nav?.getBoundingClientRect().bottom+12||12);
        const bottomLimit=window.innerHeight-12,height=preview.offsetHeight,width=preview.offsetWidth;
        const center=pin.left+pin.width/2-f.left;
        const left=Math.max(8,Math.min(f.width-width-8,center-width/2));
        preview.style.left=left+'px';
        const above=pin.top-height-12,below=pin.bottom+12;
        const aboveFits=above>=topLimit&&above+height<=bottomLimit;
        const belowFits=below>=topLimit&&below+height<=bottomLimit;
        const place=belowFits?'below':aboveFits?'above':pin.top-topLimit>bottomLimit-pin.bottom?'above':'below';
        const preferred=place==='above'?above:below;
        const top=Math.max(topLimit,Math.min(bottomLimit-height,preferred));
        preview.dataset.placement=place;
        preview.style.top=(top-f.top-figure.clientTop)+'px';
        tip.hidden=Math.abs(top-preferred)>2;
        tip.style.left=Math.max(18,Math.min(width-18,center-left))+'px';
      }
      function dismiss(){preview.hidden=true;links.forEach(link=>link.setAttribute('aria-expanded','false'));svg.querySelectorAll('.gov-area').forEach(shape=>shape.setAttribute('aria-expanded','false'));}
      close.addEventListener('click',dismiss);figure.addEventListener('keydown',event=>{if(event.key==='Escape'){dismiss();map.focus();}});window.addEventListener('resize',position);window.addEventListener('scroll',()=>{if(preview.hidden||!anchor)return;const f=figure.getBoundingClientRect();if(f.bottom<=0||f.top>=window.innerHeight)dismiss();else position();},{passive:true});new ResizeObserver(position).observe(figure);
      document.addEventListener('pointerdown',event=>{if(!figure.contains(event.target))dismiss();});map.tabIndex=-1;
      function render(){const item=regionItems[index];name.textContent=item?item.name:t(anchor.dataset.name);status.textContent=item?item.area+' · '+t(item.city):t('No published workspaces here yet.');rate.textContent=item?t('From')+' '+Number(item.price).toFixed(2)+' '+t('JOD / day'):'';rate.hidden=!item;action.hidden=!item;if(item)action.href=item.url;pager.hidden=regionItems.length<2;pageNumber.textContent=(index+1)+' / '+regionItems.length;preview.hidden=false;position();}
      previous.addEventListener('click',()=>{index=(index-1+regionItems.length)%regionItems.length;render();});next.addEventListener('click',()=>{index=(index+1)%regionItems.length;render();});
      function select(link){anchor=link;regionItems=items.filter(item=>item.governorate===new URL(link.href).searchParams.get('city'));index=0;
        links.forEach(item=>{const selected=item===link;item.classList.toggle('active',selected);item.setAttribute('aria-expanded',String(selected));const shape=svg.querySelector('#'+item.dataset.shape);shape?.classList.toggle('gov-selected',selected);shape?.setAttribute('aria-expanded',String(selected));});
        render();name.focus({preventScroll:true});
      }
      links.forEach(link => {
        const shape = svg.querySelector('#' + link.dataset.shape); if (!shape) return;
        shape.classList.add('gov-area'); shape.classList.toggle('gov-selected', link.classList.contains('active'));
        const label=t(link.dataset.name)+', '+link.dataset.workspaceCount+' '+t('published workspaces');
        shape.setAttribute('tabindex', '0'); shape.setAttribute('role', 'button'); shape.setAttribute('aria-label', label);shape.setAttribute('aria-controls',preview.id);shape.setAttribute('aria-expanded','false');
        link.setAttribute('aria-label',label);link.setAttribute('aria-controls',preview.id);link.setAttribute('aria-expanded','false');
        shape.addEventListener('click', () => select(link));
        shape.addEventListener('keydown', event => { if (event.key === 'Enter' || event.key === ' ') { event.preventDefault(); select(link); } });
        link.addEventListener('click',event=>{event.preventDefault();select(link);});
        const pin=document.createElementNS('http://www.w3.org/2000/svg','svg'),use=document.createElementNS('http://www.w3.org/2000/svg','use');pin.setAttribute('class','i wd-region-pin');pin.setAttribute('aria-hidden','true');use.setAttribute('href','#i-pin');pin.append(use);link.append(pin);
      });
      map.replaceChildren(svg);
      figure.classList.add('wd-map-ready');
      // Project each marker from the actual SVG region, not hardcoded screen percentages.
      const overlay=figure.querySelector('.gov-map-regions');
      const pinPoints=links.map(link=>{
        const shape=svg.querySelector('#'+link.dataset.shape);
        if(!shape||typeof shape.isPointInFill!=='function')return null;
        const box=shape.getBBox(), stepX=box.width/20, stepY=box.height/20;
        const inside=[],outside=[];
        for(let y=0;y<=20;y++)for(let x=0;x<=20;x++){
          const point=new DOMPoint(box.x+stepX*x,box.y+stepY*y);
          (shape.isPointInFill(point)?inside:outside).push(point);
        }
        if(!inside.length)return null;
        const score=point=>outside.length?Math.min(...outside.map(other=>(other.x-point.x)**2+(other.y-point.y)**2)):0;
        const point=inside.reduce((best,current)=>score(current)>score(best)?current:best);
        return {link,shape,point};
      }).filter(Boolean);
      function placeMapPins(){
        const bounds=overlay?.getBoundingClientRect();
        if(!bounds?.width||!bounds.height)return;
        for(const {link,shape,point} of pinPoints){
          const transform=shape.getScreenCTM();if(!transform)continue;
          const p=point.matrixTransform(transform);
          link.style.left=(p.x-bounds.left)+'px';
          link.style.right='auto';
          link.style.top=(p.y-bounds.top)+'px';
        }
        position();
      }
      placeMapPins();
      new ResizeObserver(placeMapPins).observe(map);
      if(overlay)new ResizeObserver(placeMapPins).observe(overlay);
      window.addEventListener('resize',placeMapPins);
    } catch (_) { /* The governorate links and search remain usable if the map cannot load. */ }
  })();

  // Native GET forms remain functional without JavaScript; enhance the catalogue only.
  const filterPanel=document.getElementById('workspaceFilterPanel');
  if(filterPanel){
    const mobile=matchMedia('(max-width:850px)');
    const arrange=()=>{filterPanel.open=!mobile.matches;};arrange();mobile.addEventListener('change',arrange);
    const budget=document.getElementById('maxPrice'),range=document.getElementById('budgetRange');
    const rangeMax = document.getElementById('budgetRangeMax'), clearBudget=document.getElementById('clearBudget');
    const baseMax = Math.max(50, Number(range?.max || 0));
    const syncBudget = () => {
      if(!budget || !range) return;
      const amount = Number(budget.value);
      if(budget.value!=='' && !budget.validity.valid)return;
      const max = Math.max(baseMax, Math.ceil(amount/10)*10);
      range.max = String(max);
      range.value = budget.value === '' ? String(max) : String(Math.min(max, amount));
      if(rangeMax)rangeMax.textContent = String(max)+' JOD';
    };
    range?.addEventListener('input',()=>{if(budget)budget.value=range.value;});
    budget?.addEventListener('input',syncBudget);
    clearBudget?.addEventListener('click',()=>{if(budget){budget.value='';syncBudget();budget.focus();}});
    syncBudget();
    document.querySelectorAll('[data-visit-date]').forEach(time=>{const date=new Date(time.dateTime+'T12:00:00');if(!Number.isNaN(date.getTime()))time.textContent=new Intl.DateTimeFormat(NX.i18n.rtl?'ar-JO-u-nu-latn':'en-GB',{dateStyle:'medium',timeZone:'Asia/Amman'}).format(date);});
    document.querySelectorAll('.wd-cover').forEach(image=>{
      const fallback=()=>{const card=image.closest('.wd-card');card?.classList.remove('has-cover');const caption=card?.querySelector('.wd-plan-caption');if(caption)caption.textContent=t('Desk availability preview');image.remove();};
      image.addEventListener('error',fallback,{once:true});if(image.complete&&!image.naturalWidth)fallback();
    });
  }

  const schedule = document.getElementById('workspaceSchedule'), selection = document.getElementById('workspaceSelection');
  if (schedule && selection) {
    const duration = document.getElementById('slotDuration'), people = document.getElementById('bookingPeople');
    const button = document.getElementById('reviewWorkspace'), feedback = document.getElementById('selectionFeedback');
    const fieldsets = [...selection.querySelectorAll('fieldset')].map(element => ({ element, disabled: element.disabled }));
    const originalButtonDisabled = !!button?.disabled;
    const snapshot = () => JSON.stringify([...new FormData(schedule)]);
    let dirty = false, sending = false;
    function hoursVisibility() {
      document.querySelectorAll('.wx-hourly').forEach(field => {
        field.hidden = duration.value !== 'hourly'; const input = field.querySelector('input');
        input.disabled = field.hidden; input.required = !field.hidden;
      });
    }
    hoursVisibility(); const original = snapshot();
    const round = value => Math.round((value + Number.EPSILON) * 100) / 100;
    const money = value => new Intl.NumberFormat(NX.i18n.rtl ? 'ar-JO-u-nu-latn' : 'en-GB', { minimumFractionDigits: 2, maximumFractionDigits: 2 }).format(value) + ' JOD';
    function update() {
      const units = [...selection.querySelectorAll('[name="Selection.UnitIds"]:checked')];
      const extras = [...selection.querySelectorAll('[name="Selection.ServiceIds"]:checked')];
      const count = Number(people.value), capacity = units.reduce((sum, unit) => sum + Number(unit.dataset.capacity), 0);
      const base = round(units.reduce((sum, unit) => sum + Number(unit.dataset.price), 0) * Number(selection.dataset.hours));
      const addons = round(extras.reduce((sum, extra) => sum + Number(extra.dataset.price), 0));
      const fee = round((base + addons) * Number(selection.dataset.fee) / 100);
      document.getElementById('selectedUnitCount').textContent = units.length;
      document.getElementById('estimatedBase').textContent = money(base); document.getElementById('estimatedFee').textContent = money(fee);
      document.getElementById('estimatedAddons').textContent = money(addons); document.getElementById('estimatedTotal').textContent = money(round(base + fee + addons));
      let error = units.length === 0 ? 'Choose your units to review the exact price.' : units.length > 20 || extras.length > 20 ? 'Choose at most 20 units and 20 extras per reservation.'
        : !Number.isInteger(count) || count < 1 || count > 100 ? 'Enter a group size from 1 to 100.'
        : count > capacity ? 'Your selected units do not have enough capacity for this group.' : 'Your selection is ready. Review the exact price before reserving.';
      feedback.textContent = t(error);
      if (button) button.disabled = originalButtonDisabled || dirty || sending || units.length === 0 || units.length > 20 || extras.length > 20 || !Number.isInteger(count) || count < 1 || count > 100 || count > capacity;
    }
    schedule.addEventListener('input', () => {
      hoursVisibility(); dirty = snapshot() !== original;
      document.getElementById('scheduleChanged').hidden = !dirty;
      fieldsets.forEach(({ element, disabled }) => { element.disabled = dirty || disabled; });
      update();
    });
    selection.addEventListener('input', update);
    selection.addEventListener('submit', event => {
      if (sending || dirty || button?.disabled) { event.preventDefault(); return; }
      sending = true; if (button) { button.disabled = true; button.querySelector('span').textContent = t('Preparing your review…'); }
    });
    update();
  }
  const review=document.querySelector('.wx-review-page');
  if(review){
    const ar=document.documentElement.lang==='ar';
    const topBack=review.querySelector('.wx-back'),panel=review.querySelector('.wx-confirm-panel'),form=panel?.querySelector('#confirmWorkspace'),bottomBack=panel?.querySelector('a.btn-ghost');
    if(topBack){
      const label=topBack.querySelector('span:last-child');
      if(label)label.textContent=ar?'\u0631\u062c\u0648\u0639 \u0644\u0644\u0627\u062e\u062a\u064a\u0627\u0631':'Back to selection';
      const extras=review.querySelector('.wx-review-extras .wx-extra:last-child dd');
      if(extras){
        const edit=document.createElement('a');edit.className='wx-edit-addons';edit.href=topBack.href.split('#')[0]+'#workspaceServicesTitle';edit.textContent=ar?'\u062a\u0639\u062f\u064a\u0644 \u0627\u0644\u062e\u062f\u0645\u0627\u062a':'Edit add-ons';extras.append(edit);
      }
    }
    if(form&&bottomBack){
      const actions=document.createElement('div');actions.className='wx-review-actions';
      bottomBack.textContent=ar?'\u0631\u062c\u0648\u0639':'Back';
      form.before(actions);actions.append(bottomBack,form);
    }
    const prices=review.querySelector('.wx-price-lines');
    const rows=prices?.querySelectorAll(':scope > div');
    if(rows?.length===4)prices.insertBefore(rows[2],rows[1]);
  }
  const confirmation = document.getElementById('confirmWorkspace');
  if (confirmation) {
    let sending = false;
    confirmation.addEventListener('submit', event => {
      if (sending) { event.preventDefault(); return; }
      sending = true; const button = confirmation.querySelector('button'); button.disabled = true; button.querySelector('span').textContent = t('Reserving your spot…');
    });
  }
  window.addEventListener('pageshow', event => { if (event.persisted) location.reload(); });
});

