/* NEXUS — home2.js (v10): counters, platform accordion, live space/expert cards, rail, voices, key-card */
document.addEventListener("DOMContentLoaded", () => {
  const NX = window.NX, $ = (s, r = document) => r.querySelector(s), $$ = (s, r = document) => [...r.querySelectorAll(s)];
  const reduced = NX && NX.reduced;
  const T = (s) => (NX.i18n && NX.i18n.t ? NX.i18n.t(s) : s);
  if (NX.i18n?.rtl) {
    const description = $('.hero-v2-description');
    if (description) description.textContent = 'احجز مساحة عمل، اطلب خدمات لمكتبك، أو ابحث عن خبير في الأردن.';
  }
  const demo=NX.HomeDemo;
  const esc = NX.esc || ((s) => String(s));

  const seen = (els, cb, th = 0.4) => {
    if (!("IntersectionObserver" in window)) return els.forEach(cb);
    const io = new IntersectionObserver((es) => es.forEach((e) => { if (e.isIntersecting) { io.unobserve(e.target); cb(e.target); } }), { threshold: th });
    els.forEach((el) => io.observe(el));
  };


  /* platform accordion: one open at a time */
  const pls = $$("#plList .pl");
  const open = (p) => pls.forEach((x) => { const on = x === p; x.classList.toggle("on", on); $(".pl-head", x).setAttribute("aria-expanded", on); });
  pls.forEach((p) => $(".pl-head", p).addEventListener("click", () => open(p)));

  const stepsToggle = $('.expert-steps-toggle');
  stepsToggle.addEventListener('click', () => {
    stepsToggle.setAttribute('aria-expanded', String(stepsToggle.getAttribute('aria-expanded') !== 'true'));
  });
  let expertAvailability='loading', expertExampleIndex=0;
  function renderExpertExample(index){
    const sample=demo?.expertExamples[index];
    if(!sample)return;
    $('#expertStateTitle').textContent=demo.label('Example match: ','مثال على المطابقة: ')+demo.label(sample[0],sample[2]);
    $('#expertStateCopy').textContent=demo.label(sample[1],sample[3]);
    $('#expertStateCopy').hidden=false;
  }
  function setExpertAvailability(state){
    expertAvailability=state;
    homeExpertInput?.dispatchEvent(new Event('expertavailability'));
    const ready=state==='ready', panel=$('#expertState');
    $('#expertRequestPanel').hidden = false;
    homeExpertInput.disabled = false;
    const submit = $('#homeExpertForm button[type="submit"]');
    submit.disabled = !ready;
    submit.hidden = !ready;
    $('#expertNextStep').hidden = !ready;
    $('#expertPracticeHint').hidden = ready;
    if(!panel)return;
    panel.hidden=ready;
    panel.dataset.state=state;
    const copy={
      loading:['Loading experts…','Checking published expert profiles.'],
      empty:['No experts listed yet',NX.i18n?.rtl?'تتوفر المطابقة عند نشر ملفات الخبراء.':'Matching opens when experts publish their profiles.'],
      error:['Could not load experts','We could not check expert availability. Please try again.']
    }[state];
    if(copy){$('#expertStateTitle').textContent=T(copy[0]);$('#expertStateCopy').textContent=T(copy[1]);}
    $('#expertStateRetry').hidden=state!=='error';
    $('#expertStateCopy').hidden = state === 'empty';
    if(state==='empty')renderExpertExample(expertExampleIndex);
  }
  const homeExpertInput=$('#homeExpertPrompt');
  if(homeExpertInput){
    // Animate a hint only. A visitor's request always stays in the real input value.
    const examples=[
      'My SQL queries are slow. I need help improving database performance.',
      'I want to plan my next career step and review my CV with an expert.',
      'I need an expert to review my project and help me decide what to improve.'
    ];
    const fallback=T('Describe your goal, question or challenge.');
    const motion=matchMedia('(prefers-reduced-motion: reduce)');
    let timer, visible=false, exampleIndex=0, character=0, disposed=false;
    const eligible=()=>!disposed&&visible&&!document.hidden&&!motion.matches&&expertAvailability==='ready'&&!homeExpertInput.value&&document.activeElement!==homeExpertInput;
    const stop=()=>{clearTimeout(timer);timer=null;};
    const tick=()=>{
      stop();if(!eligible())return;
      const text=T('Example:')+' '+T(examples[exampleIndex]);
      character++;homeExpertInput.placeholder=text.slice(0,character);
      if(character>=text.length){exampleIndex=(exampleIndex+1)%examples.length;character=0;timer=setTimeout(tick,3200);}
      else timer=setTimeout(tick,65);
    };
    const stepBadge = document.getElementById("expertDescriptionStep");
    const sync=()=>{
      stop();
      const count=$('#homeExpertCount');if(count)count.textContent=homeExpertInput.value.length+' / 1200';
      const length = homeExpertInput.value.trim().length;
      const complete = length >= homeExpertInput.minLength && length <= homeExpertInput.maxLength;
      if (stepBadge) {
        stepBadge.classList.toggle('is-complete', complete);
        stepBadge.setAttribute('role', 'img');
        stepBadge.setAttribute('aria-label', NX.i18n?.rtl
          ? (complete ? 'الخطوة الأولى مكتملة' : 'الخطوة الأولى')
          : (complete ? 'Step one complete' : 'Step one'));
      }
      homeExpertInput.placeholder=fallback;
      if(eligible()){character=0;timer=setTimeout(tick,650);}
    };
    homeExpertInput.addEventListener('focus',sync);
    homeExpertInput.addEventListener('blur',sync);
    homeExpertInput.addEventListener('input',sync);
    homeExpertInput.addEventListener('expertavailability',sync);
    document.addEventListener('visibilitychange',sync);
    motion.addEventListener('change',sync);
    const observer='IntersectionObserver' in window?new IntersectionObserver(entries=>{visible=entries[0].isIntersecting;sync();},{threshold:.25}):null;
    if(observer)observer.observe(homeExpertInput);else visible=true;
    $$('[data-expert-example]').forEach(button=>button.addEventListener('click',()=>{
      expertExampleIndex=Number(button.dataset.expertExample);
      homeExpertInput.value=T(examples[expertExampleIndex]);
      if(expertAvailability==='empty')renderExpertExample(expertExampleIndex);
      homeExpertInput.dispatchEvent(new Event('input',{bubbles:true}));
      homeExpertInput.focus();
    }));
    window.addEventListener('pagehide',()=>{disposed=true;stop();observer?.disconnect();motion.removeEventListener('change',sync);document.removeEventListener('visibilitychange',sync);},{once:true});
    window.addEventListener('pageshow',event=>{
      if(!event.persisted)return;
      disposed=false;motion.addEventListener('change',sync);document.addEventListener('visibilitychange',sync);observer?.observe(homeExpertInput);sync();
    });
    sync();
  }
  // Carry only the visitor's own short-lived draft, never the prompt in the URL.
  $('#homeExpertForm')?.addEventListener('submit',event=>{
    event.preventDefault();
    const form=event.currentTarget,input=$('#homeExpertPrompt'),hint=$('#homeExpertHint');
    if(expertAvailability!=='ready'||!form.reportValidity())return;
    const prompt=input.value.trim();
    if(prompt.length<12||prompt.length>1200){input.setCustomValidity(T('Describe your request in 12–1,200 characters.'));input.reportValidity();return;}
    const user=NX.Auth?.user();
    try {
      sessionStorage.setItem('nx_expert_home_draft',JSON.stringify({prompt,scope:user?String(user.id)+':'+user.role:'guest',createdAt:Date.now()}));
      location.assign(NX.page('experts',{from:'home'}));
    } catch(_){if(hint){hint.hidden=false;hint.textContent=T('Could not carry your request. Open the expert directory and enter it there.');}}
  });
  $('#homeExpertPrompt')?.addEventListener('input',event=>event.target.setCustomValidity(''));

  /* Published workspace tickets: one dated availability snapshot and real owner photos. */
  const grid = $('#spGrid'), featuredStatus = $('#featuredStatus'), featuredRetry = $('#featuredRetry');
  const spacePosition = $('#spacePosition'), spaceDots = $('#spaceDots');
  const dotButtons = Array.from({length:5},()=>{const button=document.createElement('button');button.type='button';button.hidden=true;button.setAttribute('aria-controls','spGrid');spaceDots?.append(button);button.addEventListener('click',()=>focusSpace(Number(button.dataset.index)));return button;});
  let activeSpace = 0, focusTimer;
  let loadingSpaces = false, nextPage = 1, availabilityDate = '', totalSpaces = 0, failedSpaces = false;
  const loadedIds = new Set();
  // Pages are fetched when navigation reaches the last loaded card, rather than observing stacked cards.
  const spaceObserver=null;
  const previousSpace=$('#spacePrev'),nextSpace=$('#spaceNext');
  function markActiveSpace(index) {
    if(!grid)return;
    const cards=[...grid.children],count=cards.length;
    activeSpace=Math.max(0,Math.min(count-1,index));grid.dataset.count=String(count);
    grid.closest('.workspace-deck')?.classList.toggle('is-empty',!count);
    const width=grid.clientWidth,cardWidth=Math.min(380,Math.max(250,width*.8));
    grid.style.setProperty('--featured-width',cardWidth+'px');
    const spacing=Math.min(245,Math.max(96,(width-cardWidth)*.4)),direction=NX.i18n?.rtl?-1:1;
    cards.forEach((card,i)=>{
      let slot=i-activeSpace;
      if(!nextPage&&count>2){if(slot>count/2)slot-=count;if(slot<-count/2)slot+=count;}
      const distance=Math.abs(slot),selected=slot===0,visible=distance<=(width<600?1:2),side=Math.sign(slot)*direction;
      card.hidden=!visible;card.inert=!visible;card.classList.toggle('is-active',selected);
      card.setAttribute('aria-hidden',String(!selected));
      card.style.setProperty('--deck-x',(side*spacing*(distance===2?1.75:distance))+'px');
      card.style.setProperty('--deck-y',(selected?0:distance===1?24:44)+'px');
      card.style.setProperty('--deck-scale',selected?'1':distance===1?'.84':'.7');
      card.style.setProperty('--deck-turn',(selected?0:-side*(distance===1?6:10))+'deg');
      card.style.setProperty('--deck-opacity',selected?'1':distance===1?'.72':'.4');
      card.style.zIndex=String(10-Math.min(distance,5));
      const select=card.querySelector('.featured-select');select?.setAttribute('aria-pressed',String(selected));if(select)select.tabIndex=selected?0:-1;
      card.querySelectorAll('a').forEach(link=>link.tabIndex=selected?0:-1);
    });
    if(previousSpace){previousSpace.disabled=count<2||loadingSpaces||(activeSpace===0&&Boolean(nextPage));previousSpace.hidden=count<2&&!nextPage;}
    if(nextSpace){nextSpace.disabled=count<2&&!nextPage||loadingSpaces;nextSpace.hidden=count<2&&!nextPage;}
    if(spacePosition)spacePosition.textContent=count?(activeSpace+1)+' / '+totalSpaces:'';
    if(spaceDots)spaceDots.hidden=count<2&&!nextPage;
    const start=Math.max(0,Math.min(activeSpace-2,count-5));
    dotButtons.forEach((button,offset)=>{
      const index=start+offset,card=cards[index];button.hidden=!card;if(!card)return;
      button.dataset.index=String(index);button.setAttribute('aria-label',T('Show workspace')+' '+(index+1)+': '+card.querySelector('h3').textContent);button.setAttribute('aria-pressed',String(index===activeSpace));
    });
  }
  function updateSpaceControls(){markActiveSpace(activeSpace);}
  function focusSpace(index,animate=true){
    if(!grid?.children.length)return;
    const focused=document.activeElement,oldCard=focused?.closest?.('.featured-ticket');
    if(!animate)grid.classList.add('deck-no-motion');
    markActiveSpace(index);
    if(oldCard&&!oldCard.classList.contains('is-active'))grid.children[activeSpace]?.querySelector('.featured-select')?.focus({preventScroll:true});
    if(!animate)requestAnimationFrame(()=>grid.classList.remove('deck-no-motion'));
  }
  async function moveSpaces(direction){
    if(!grid||loadingSpaces)return;
    let target=activeSpace+direction;
    if(target>=grid.children.length&&nextPage)await loadSpaces();
    const count=grid.children.length;if(!count)return;
    if(!nextPage)target=(target+count)%count;
    focusSpace(target);
  }
  previousSpace?.addEventListener('click',()=>moveSpaces(-1));
  nextSpace?.addEventListener('click',()=>moveSpaces(1));
  grid?.addEventListener('click',event=>{
    if(performance.now()<suppressDeckClickUntil){event.preventDefault();return;}
    const card=event.target.closest('.featured-ticket');if(!card)return;
    if(!card.classList.contains('is-active')){event.preventDefault();focusSpace([...grid.children].indexOf(card));return;}
    if(!event.target.closest('a'))focusSpace([...grid.children].indexOf(card));
  });
  let deckPointer=null,suppressDeckClickUntil=0;
  grid?.addEventListener('pointerdown',event=>{deckPointer={x:event.clientX,y:event.clientY};},{passive:true});
  grid?.addEventListener('pointerup',event=>{if(!deckPointer)return;const dx=event.clientX-deckPointer.x,dy=event.clientY-deckPointer.y;deckPointer=null;if(Math.abs(dx)>55&&Math.abs(dx)>Math.abs(dy)*1.5){suppressDeckClickUntil=performance.now()+450;moveSpaces((dx<0?1:-1)*(NX.i18n?.rtl?-1:1));}},{passive:true});
  grid?.addEventListener('pointercancel',()=>deckPointer=null);
  grid?.addEventListener('keydown',event=>{if(['ArrowLeft','ArrowRight'].includes(event.key) && !event.target.matches('input,textarea,select')){event.preventDefault();moveSpaces((event.key==='ArrowRight'?1:-1)*(NX.i18n?.rtl?-1:1));}});
  if(grid && 'ResizeObserver' in window)new ResizeObserver(()=>focusSpace(activeSpace,false)).observe(grid);
  addEventListener('pagehide',()=>spaceObserver?.disconnect(),{once:true});
  // A calm horizontal gallery pauses while visitors read or interact.
  const rotationButton=$('#spaceRotation'), carouselSection=$('#spaces');
  const rotationMotion=matchMedia('(prefers-reduced-motion: reduce)');
  const carouselChat=$('#nxChatPanel');
  let rotationTimer, rotationVisible=false, rotationPaused=false, rotationEnded=false, quietUntil=0;
  function rotationAllowed() {
    return !rotationEnded && !rotationPaused && !rotationMotion.matches && rotationVisible && !document.hidden &&
      !loadingSpaces && !failedSpaces && grid?.children.length>1 && !grid?.querySelector('.featured-ticket:hover') &&
      !grid?.querySelector('.featured-ticket:focus-within') && (!carouselChat || carouselChat.hidden) &&
      !document.querySelector('dialog[open]') && Date.now()>=quietUntil;
  }
  function scheduleRotation() {
    clearTimeout(rotationTimer);
    if(!grid)return;
    grid.dataset.rotation=rotationAllowed()?'playing':'paused';
    if(rotationButton){
      rotationButton.disabled=rotationMotion.matches;
      const playing=!rotationPaused&&!rotationMotion.matches;
      rotationButton.setAttribute('role','switch');
      rotationButton.setAttribute('aria-checked',String(playing));
      rotationButton.setAttribute('aria-pressed',String(rotationPaused));
      const label=T(rotationMotion.matches?'Motion reduced':rotationPaused?'Resume motion':'Pause motion');
      rotationButton.setAttribute('aria-label',T('Automatic workspace rotation'));
      rotationButton.title=label;
      if(!rotationButton.querySelector('.nx-motion-track'))rotationButton.innerHTML='<span class="nx-motion-track" aria-hidden="true"><span class="nx-motion-thumb"><span class="nx-motion-symbol"></span></span></span><span class="nx-motion-label"></span>';
      const caption=rotationButton.querySelector('.nx-motion-label');if(caption.textContent!==label)caption.textContent=label;
    }
    if(rotationEnded || rotationPaused || rotationMotion.matches || !rotationVisible || document.hidden)return;
    rotationTimer=setTimeout(async()=>{
      if(rotationAllowed()){
        await moveSpaces(1);
      }
      scheduleRotation();
    },5000);
  }
  rotationButton?.addEventListener('click',()=>{rotationPaused=!rotationPaused;scheduleRotation();});
  carouselSection?.addEventListener('pointerenter',scheduleRotation);
  carouselSection?.addEventListener('pointerleave',scheduleRotation);
  carouselSection?.addEventListener('focusin',scheduleRotation);
  carouselSection?.addEventListener('focusout',()=>setTimeout(scheduleRotation,0));
  carouselSection?.addEventListener('pointerdown',()=>{quietUntil=Date.now()+3500;scheduleRotation();},{passive:true});
  document.addEventListener('visibilitychange',scheduleRotation);
  rotationMotion.addEventListener('change',scheduleRotation);
  const rotationObserver='IntersectionObserver' in window ? new IntersectionObserver(entries=>{rotationVisible=entries.some(entry=>entry.isIntersecting);scheduleRotation();},{threshold:.3}) : null;
  if(grid)rotationObserver?.observe(grid);
  const rotationChatObserver=carouselChat?new MutationObserver(scheduleRotation):null;
  rotationChatObserver?.observe(carouselChat,{attributes:true,attributeFilter:['hidden']});
  addEventListener('pagehide',()=>{rotationEnded=true;clearTimeout(rotationTimer);rotationObserver?.disconnect();rotationChatObserver?.disconnect();},{once:true});
  addEventListener('pageshow',event=>{if(event.persisted){rotationEnded=false;if(grid)rotationObserver?.observe(grid);rotationChatObserver?.observe(carouselChat,{attributes:true,attributeFilter:['hidden']});scheduleRotation();}});
  async function loadSpaces() {
    if (!grid || loadingSpaces || !nextPage) return;
    loadingSpaces = true; failedSpaces = false; grid.setAttribute('aria-busy','true'); updateSpaceControls();
    if (featuredRetry) featuredRetry.hidden = true;
    if (featuredStatus && !availabilityDate) featuredStatus.textContent = T('Loading workspaces…');
    try {
      const response = await fetch('/Home/FeaturedWorkspaces?page='+nextPage+(availabilityDate?'&date='+encodeURIComponent(availabilityDate):''), { credentials:'same-origin', cache:'no-store', signal:AbortSignal.timeout(10000) });
      if (!response.ok) throw Error('Workspaces unavailable');
      let cards = await response.json();
      const sample = !cards.length && !loadedIds.size && nextPage === 1;
      demo?.mark('spaces',sample);
      if(sample) cards=demo.spaces;
      totalSpaces = Number(response.headers.get('X-Total-Count')) || cards.length;
      const page = Number(response.headers.get('X-Page')) || nextPage, pages = Number(response.headers.get('X-Total-Pages')) || 1;
      nextPage = page < pages ? page+1 : null;
      availabilityDate ||= cards[0]?.date || '';
      const newCards = cards.filter(card=>{if(loadedIds.has(card.id))return false;loadedIds.add(card.id);return true;});
      grid.insertAdjacentHTML('beforeend',newCards.map(card => {
        const hasDesks=card.desks>0,total=hasDesks?card.desks:card.rooms;
        const free=hasDesks?Math.max(0,card.desks-card.busyCount):card.freeRooms;
        const visible=Math.min(18,total),busyDots=total?Math.round((total-free)/total*visible):0;
        const dots=Array.from({length:visible},(_,i)=>'<i class="'+(i<busyDots?'bz':'')+'" style="--k:'+i+'"></i>').join('');
        const amenities=(card.am||[]).slice(0,2).map(item=>'<span>'+esc(T(NX.AMENITIES[item]||item))+'</span>').join('');
        // Keep booking-policy suffixes in their badge instead of repeating them in the display title.
        const displayName=String(card.name).replace(/\s*[-–—]\s*(?:Instant Booking|Owner Approval|Pending Approval)\s*$/i,'').trim()||String(card.name);
        const hasDetails = !card.demo && Number.isSafeInteger(card.id) && card.id > 0;
        const details = hasDetails ? NX.page('space',{id:card.id,date:card.date}) : NX.page('spaces');
        const available=free===1 && !NX.i18n?.rtl ? (hasDesks?'1 desk available':'1 room available') : free+' '+T(hasDesks?'desks available':'rooms available');
        const cover=card.coverUrl?'<span class="featured-cover" aria-hidden="true"><img class="featured-cover-image" src="'+esc(card.coverUrl)+'" alt="" loading="lazy" decoding="async" /></span>':'';
        return '<article class="sp-card featured-ticket rv in '+(card.coverUrl?'has-cover':'availability-only')+'" style="--h:'+Number(card.hue)+'"><div class="tk">'+
          '<button class="sp-plan featured-select" type="button" aria-pressed="false" aria-label="'+esc(T('Select workspace')+' '+card.name)+'">'+cover+'<span class="featured-availability"><span class="sp-no">'+esc(T(card.demo ? 'Workspace example' : 'Day pass'))+'</span><span class="sp-tag">'+esc(available)+'</span></span><span class="sp-dots" style="--cols:'+Math.max(6,Math.min(9,Math.ceil(visible/2)))+'" aria-hidden="true">'+dots+'</span><span class="featured-diagram-note">'+esc(T(card.coverUrl?'Availability preview':'Desk and room availability'))+'</span></button>'+
          '<div class="sp-info"><span class="featured-policy '+(card.instant?'instant':'approval')+'">'+NX.ic(card.instant?'zap':'clock')+esc(T(card.demo ? 'Booking preview' : card.instant ? 'Instant confirmation' : 'Owner approval'))+'</span><h3 data-no-i18n title="'+esc(card.name)+'">'+esc(displayName)+'</h3><span class="loc">'+esc(card.area)+' · '+esc(T(card.city))+'</span><div class="sp-am">'+amenities+'</div><div class="sp-meta"><span><small>'+esc(T('From'))+'</small> <b>'+Number(card.price).toFixed(2)+'</b> <small>JOD / '+esc(T('day'))+'</small></span><span class="stars '+(card.rating?'':'is-new')+'">'+esc(card.rating?'★ '+card.rating:T('Not rated yet'))+'</span></div><a class="sp-cta" href="'+esc(details)+'">'+esc(T(hasDetails ? 'View space' : 'Browse all spaces'))+NX.ic('arrow-go')+'</a></div></div></article>';
      }).join(''));
      grid.classList.add('in');
      if(!grid.dataset.selected){
        grid.dataset.selected='true';
        const firstPhoto=nextPage?-1:[...grid.children].findIndex(card=>card.classList.contains('has-cover'));
        const initial=firstPhoto>=0?firstPhoto:grid.children.length>=5?2:grid.children.length>=3?1:0;
        requestAnimationFrame(()=>focusSpace(initial,false));
      }
      spaceObserver?.disconnect(); if(nextPage && grid.lastElementChild)spaceObserver?.observe(grid.lastElementChild);
      grid.querySelectorAll('.featured-cover-image:not([data-ready])').forEach(image=>{ image.dataset.ready='true'; image.addEventListener('error',()=>{const card=image.closest('.featured-ticket');card?.classList.remove('has-cover');card?.classList.add('availability-only');image.closest('.featured-cover')?.remove();},{once:true}); });
      if (featuredStatus) {
        const date = availabilityDate;
        featuredStatus.textContent = sample ? demo.label('Example spaces for preview only.','أمثلة على المساحات للمعاينة فقط.') : date ? T('Full day')+' · '+new Intl.DateTimeFormat(NX.i18n?.rtl?'ar-JO-u-nu-latn':'en-GB',{day:'numeric',month:'short',year:'numeric',timeZone:'Asia/Amman'}).format(new Date(date+'T12:00:00+03:00')) : T('No published workspaces yet.');
      }
    } catch (_) {
      failedSpaces = true;
      if (featuredStatus) featuredStatus.textContent = T('Workspaces are temporarily unavailable. Please try again.');
      if (featuredRetry) featuredRetry.hidden = false;
    } finally {
      $('#spaces').classList.toggle('no-listings', !grid.children.length);
      loadingSpaces = false; grid.setAttribute('aria-busy','false'); if(featuredStatus)featuredStatus.classList.toggle('sr',grid.children.length>0&&!failedSpaces&&$('#spaces').dataset.demo!=='true'); updateSpaceControls(); scheduleRotation();
    }
  }
  featuredRetry?.addEventListener('click',loadSpaces);
  loadSpaces();

  // Public counts come from SQL. A zero can show an explicitly labeled home-only example.
  const overview = $('#homeOverview'), status = $('#overviewStatus'), retry = $('#overviewRetry');
  let statValues=null,statsSeen=false,statsAnimated=false;
  const statFrames=new Map();
  const statFormat=value=>value.toLocaleString(NX.i18n?.rtl?'ar-JO-u-nu-latn':'en-GB');
  function showStats(){
    if(!statValues)return;
    const animate=statsSeen&&!statsAnimated&&!reduced;
    if(statsSeen){statsAnimated=true;overview?.classList.add('stats-entered');}
    $$('[data-stat]').forEach(el=>{
      const total=statValues[el.dataset.stat];
      cancelAnimationFrame(statFrames.get(el));el.setAttribute('data-no-i18n','');el.setAttribute('aria-label',statFormat(total));
      if(!animate){el.textContent=statFormat(total);return;}
      const start=performance.now();
      const frame=now=>{const progress=Math.min(1,(now-start)/1400),value=Math.round(total*(1-Math.pow(1-progress,3)));el.textContent=statFormat(value);if(progress<1)statFrames.set(el,requestAnimationFrame(frame));else statFrames.delete(el);};
      statFrames.set(el,requestAnimationFrame(frame));
    });
  }
  if(overview&&'IntersectionObserver' in window){const statsObserver=new IntersectionObserver(entries=>{if(entries.some(entry=>entry.isIntersecting)){statsSeen=true;showStats();statsObserver.disconnect();}},{threshold:.35});statsObserver.observe(overview);addEventListener('pagehide',()=>statsObserver.disconnect(),{once:true});}
  addEventListener('pagehide',()=>statFrames.forEach(cancelAnimationFrame),{once:true});
  let loading = false;
  async function loadOverview() {
    if (loading) return;
    loading = true;
    setExpertAvailability('loading');
    overview?.setAttribute('aria-busy', 'true');
    if (retry) retry.hidden = true;
    if (status) status.textContent = T('Loading platform totals…');
    try {
      const response = await fetch('/Home/Overview', { credentials:'same-origin', cache:'no-store', signal:AbortSignal.timeout(10000) });
      if (!response.ok) throw Error('Overview unavailable');
      const data = await response.json();
      for (const key of ['spaces','desks','experts','services']) {
        if (!Number.isSafeInteger(data[key]) || data[key] < 0) throw Error('Invalid overview');
      }
      const sampleKeys=demo ? ['spaces','desks','experts','services'].filter(key=>data[key]===0) : [];
      statValues={...data,previewDemo:data.desks===0};
      $$('[data-stat]').forEach(el=>{
        const key=el.dataset.stat, sample=sampleKeys.includes(key);
        if(sample) statValues[key]=demo.overview[key];
        const card=el.closest('.overview-card'), title=card?.querySelector('h3');
        if(title){
          title.querySelector('[data-sample-label]')?.remove();
          if(sample){
            const label=document.createElement('small');
            label.dataset.sampleLabel='';
            label.dataset.noI18n='';
            label.textContent=demo.label(' (example)',' (مثال)');
            title.append(label);
          }
        }
      });
      $('#about').hidden = false;
      $('#preview').hidden = false;

      showStats();
      const avg = $('[data-avg]');
      if (avg) avg.textContent = data.averageRating == null ? '—' : Number(data.averageRating).toFixed(1);
      setExpertAvailability(data.experts > 0 ? 'ready' : 'empty');
      if (status) status.textContent = sampleKeys.length
        ? demo.label('Example figures are for preview only.','الأرقام المعلّمة كمثال للمعاينة فقط.')
        : T('Based on published listings. Availability depends on your date and time.');
    } catch (_) {
      setExpertAvailability('error');
      statValues=null;statFrames.forEach(cancelAnimationFrame);statFrames.clear();
      $$('[data-sample-label]').forEach(el=>el.remove());
      $$('[data-stat]').forEach(el=>{el.textContent='—';el.removeAttribute('aria-label');});
      const avg = $('[data-avg]'); if (avg) avg.textContent = '—';
      if (status) status.textContent = T('Platform totals are temporarily unavailable. Please try again.');
      if (retry) retry.hidden = false;
    } finally {
      document.dispatchEvent(new CustomEvent('nx:inventory',{detail:statValues}));
      loading = false;
      overview?.setAttribute('aria-busy', 'false');
    }
  }
  retry?.addEventListener('click', loadOverview);
  $('#expertStateRetry')?.addEventListener('click',loadOverview);
  loadOverview();

  /* how it works: draw the line once */
  const hw = $("#hwList");
  if (hw) seen([hw], (el) => el.classList.add("in"), 0.3);

  /* section rail */
  const rail = $("#rail");
  if (rail && "IntersectionObserver" in window) {
    const links = $$("a", rail), map = {};
    links.forEach((a) => (map[a.dataset.s] = a));
    const io = new IntersectionObserver((es) => es.forEach((e) => { if (e.isIntersecting) links.forEach((a) => a.classList.toggle("on", a === map[e.target.id])); }), { rootMargin: "-45% 0px -50% 0px" });
    links.forEach((a) => { const t = document.getElementById(a.dataset.s); if (t) io.observe(t); });
  }
  // Fine-pointer enhancement only; native text selection, 3D dragging and touch remain available.
  const pointerMedia=matchMedia('(hover:hover) and (pointer:fine)'),pointerMotion=matchMedia('(prefers-reduced-motion: reduce)');
  if(pointerMedia.matches&&!reduced){
    const pointer=document.createElement('div');pointer.className='nx-home-pointer';pointer.setAttribute('aria-hidden','true');pointer.hidden=true;document.body.append(pointer);
    let pointerFrame=0,x=0,y=0,travel=0,lastPoint=null;
    const hidePointer=()=>{pointer.hidden=true;lastPoint=null;document.body.classList.remove('nx-pointer-on');};
    const move=event=>{
      if(event.pointerType!=='mouse'||!pointerMedia.matches||pointerMotion.matches){hidePointer();return;}
      const target=event.target instanceof Element?event.target:null;
      if(!target||target.closest('input,textarea,select,[contenteditable],canvas,dialog,.pa-chat,h1,h2,h3,p:not(:has(a))')){hidePointer();return;}
      x=event.clientX;y=event.clientY;
      if(lastPoint)travel+=Math.min(60,Math.hypot(x-lastPoint.x,y-lastPoint.y));
      lastPoint={x,y};pointer.hidden=false;document.body.classList.add('nx-pointer-on');
      pointer.classList.toggle('is-interactive',Boolean(target.closest('a,button,summary,label')));
      if(!pointerFrame)pointerFrame=requestAnimationFrame(()=>{pointer.style.transform='translate3d('+x+'px,'+y+'px,0) translate(-50%,-50%)';
        const palette=['#7c5cff','#29d6f0','#ff5e9c'],phase=Math.floor(travel/110)%palette.length;
        pointer.style.setProperty('--nx-pointer-a',palette[phase]);
        pointer.style.setProperty('--nx-pointer-b',palette[(phase+1)%palette.length]);
        pointer.style.setProperty('--nx-pointer-angle',(travel*1.2%360)+'deg');pointerFrame=0;});
    };
    document.addEventListener('pointermove',move,{passive:true});
    document.addEventListener('pointerdown',()=>pointer.classList.add('is-pressed'));
    addEventListener('pointerup',()=>pointer.classList.remove('is-pressed'));
    document.documentElement.addEventListener('pointerleave',hidePointer);
    addEventListener('blur',hidePointer);document.addEventListener('visibilitychange',hidePointer);
    document.addEventListener('keydown',hidePointer);pointerMedia.addEventListener('change',hidePointer);pointerMotion.addEventListener('change',hidePointer);
    addEventListener('pagehide',()=>{cancelAnimationFrame(pointerFrame);document.removeEventListener('pointermove',move);pointer.remove();},{once:true});
  }

});
