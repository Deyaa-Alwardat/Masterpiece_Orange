/* A single cancellable sequence keeps the fixed concierge calm and predictable. */
(()=>{
  'use strict';
  const launcher=document.getElementById('nxChatOpen'),panel=document.getElementById('nxChatPanel'),widget=document.getElementById('nxChatWidget');
  if(!launcher||!panel||!widget||widget.dataset.companion)return;
  const image=new Image();image.onload=mount;image.src='/assets/assistant/nexus-concierge-modest-v1.png';
  function mount(){
    widget.dataset.companion='ready';widget.classList.add('pa-companion-smooth');
    const ar=document.documentElement.lang==='ar',text=(en,arabic)=>ar?arabic:en,motion=matchMedia('(prefers-reduced-motion: reduce)');
    launcher.classList.remove('pa-network-launcher');launcher.classList.add('pa-companion-launcher');
    launcher.innerHTML='<span class="pa-companion-figure" aria-hidden="true"><span class="pa-companion-actor"><span class="pa-companion-sprite" data-frame="7"></span><span class="pa-companion-wave"></span></span></span><span class="pa-companion-name">NEXUS AI</span>';
    launcher.setAttribute('aria-label',text('Ask the NEXUS concierge for help','اسأل مساعدة NEXUS'));
    const actor=launcher.querySelector('.pa-companion-actor'),avatar=panel.querySelector('.nx-chat-head-icon');
    // Isolate the raised hand from the existing wave pose; all other poses stay intact.
    const armPath='M .19 .115 L .372 .115 L .372 .23 L .35 .275 L .322 .30 L .275 .30 L .245 .27 L .20 .23 Z';
    const handOpening='M .19 .115 L .372 .115 L .372 .23 L .35 .275 L .322 .28 L .275 .28 L .245 .27 L .20 .23 Z';
    widget.insertAdjacentHTML('beforeend','<svg width="0" height="0" aria-hidden="true" focusable="false" style="position:absolute;pointer-events:none"><defs><clipPath id="nexus-wave-body" clipPathUnits="objectBoundingBox"><path clip-rule="evenodd" fill-rule="evenodd" d="M0 0H1V1H0Z '+handOpening+'"/></clipPath><clipPath id="nexus-wave-arm" clipPathUnits="objectBoundingBox"><path d="'+armPath+'"/></clipPath></defs></svg>');
    const wave=launcher.querySelector('.pa-companion-wave');
    wave.innerHTML='<span class="pa-wave-body"></span><span class="pa-wave-arm"></span>';
    wave.querySelector('.pa-wave-body').style.clipPath='url(#nexus-wave-body)';
    wave.querySelector('.pa-wave-arm').style.clipPath='url(#nexus-wave-arm)';
    avatar.innerHTML='';avatar.classList.add('pa-concierge-avatar');
    const bubble=document.createElement('div');bubble.className='pa-companion-bubble';bubble.hidden=true;
    const invite=document.createElement('button');invite.type='button';invite.className='pa-companion-invite';
    invite.innerHTML='<strong data-no-i18n>'+text('I can help','بقدر أساعدك')+'</strong><span>'+text('Your AI assistant · Spaces & experts','مساعدة بالذكاء الاصطناعي · المساحات والخبراء')+'</span>';
    const dismiss=document.createElement('button');dismiss.type='button';dismiss.className='pa-companion-dismiss';dismiss.textContent='×';dismiss.setAttribute('aria-label',text('Hide this invitation','إخفاء رسالة الترحيب'));
    bubble.append(invite,dismiss);widget.append(bubble);
    let nextTimer,bubbleTimer,animation=null,run=0,busy=false,stopped=false,lastInteraction=0,quietUntil=0,ignoreHoverUntil=0;
    const quietKey='nexus_companion_quiet_until_v2';try{quietUntil=Number(sessionStorage.getItem(quietKey))||0;}catch{}
    function state(value){launcher.dataset.pose=value;}
    function hideBubble(){clearTimeout(bubbleTimer);bubble.hidden=true;}
    function greeting(){if(document.body.dataset.portal==='owner')return;if(matchMedia('(max-width: 600px)').matches||!panel.hidden||Date.now()<quietUntil)return;bubble.hidden=false;clearTimeout(bubbleTimer);bubbleTimer=setTimeout(hideBubble,3500);}
    function eligible(){return !stopped&&!document.hidden&&panel.hidden&&!motion.matches&&Date.now()-lastInteraction>2500&&!document.querySelector('dialog[open]');}
    function schedule(delay=8000){if(document.body.dataset.portal==='owner')return;if(['home','spaces','login','register'].includes(document.body.dataset.page))return;clearTimeout(nextTimer);if(!stopped&&!document.hidden&&panel.hidden&&!motion.matches)nextTimer=setTimeout(cycle,delay);}
    function stop(){
      ++run;clearTimeout(nextTimer);if(animation){animation.cancel();animation=null;}
      busy=false;actor.style.transform='translateX(0px)';launcher.classList.remove('is-soft-waving');state('idle');hideBubble();
    }
    async function wait(ms,id){await new Promise(resolve=>setTimeout(resolve,ms));if(id!==run)throw new DOMException('Interrupted','AbortError');}
    async function slide(from,to,duration,id){
      animation=actor.animate([{transform:'translateX('+from+'px)'},{transform:'translateX('+to+'px)'}],{duration,easing:'cubic-bezier(.4,0,.2,1)',fill:'forwards'});
      await animation.finished;if(id!==run)throw new DOMException('Interrupted','AbortError');
      actor.style.transform='translateX('+to+'px)';animation.cancel();animation=null;
    }
    async function welcome(id){
      state('waving');launcher.classList.add('is-soft-waving');greeting();await wait(1900,id);
      launcher.classList.remove('is-soft-waving');state('settling');await wait(320,id);state('idle');
    }
    async function cycle(){
      if(busy)return;if(!eligible()){schedule(2500);return;}
      const id=++run;busy=true;hideBubble();
      try{
        const edge=launcher.clientWidth*1.15;
        state('hiding');await slide(0,edge,650,id);
        state('hidden');await wait(850,id);
        state('returning');await slide(edge,0,800,id);
        await welcome(id);
      }catch(error){if(error.name!=='AbortError')console.warn('Concierge motion paused.');}
      finally{if(id===run){busy=false;actor.style.transform='translateX(0px)';launcher.classList.remove('is-soft-waving');state('idle');schedule();}}
    }
    async function hoverWelcome(){
      if(busy||!panel.hidden||document.hidden||Date.now()<ignoreHoverUntil||Date.now()-lastInteraction<1000)return;
      greeting();if(motion.matches)return;
      clearTimeout(nextTimer);const id=++run;busy=true;
      try{await welcome(id);}catch{}finally{if(id===run){busy=false;launcher.classList.remove('is-soft-waving');state('idle');schedule();}}
    }
    invite.addEventListener('click',()=>launcher.click());
    dismiss.addEventListener('click',()=>{quietUntil=Date.now()+15*60000;try{sessionStorage.setItem(quietKey,String(quietUntil));}catch{}hideBubble();});
    launcher.addEventListener('pointerenter',hoverWelcome);
    new MutationObserver(()=>{ignoreHoverUntil=Date.now()+2000;stop();if(panel.hidden)schedule(5000);}).observe(panel,{attributes:true,attributeFilter:['hidden']});
    const form=document.getElementById('paForm');if(form)new MutationObserver(()=>avatar.classList.toggle('is-listening',form.getAttribute('aria-busy')==='true')).observe(form,{attributes:true,attributeFilter:['aria-busy']});
    // Interaction delays the next sequence; it never snaps a visible pose mid-animation.
    function interaction(){lastInteraction=Date.now();hideBubble();}
    document.addEventListener('focusin',event=>{if(event.target.matches('input,textarea,select,[contenteditable=true]'))interaction();});
    document.addEventListener('input',event=>{if(event.target.matches('input,textarea,select,[contenteditable=true]'))interaction();});
    addEventListener('scroll',interaction,{passive:true});
    document.addEventListener('visibilitychange',()=>{stop();if(!document.hidden)schedule(2500);});
    motion.addEventListener('change',()=>{stop();if(!motion.matches)schedule(2500);});
    addEventListener('resize',()=>{lastInteraction=Date.now();if(!busy)schedule(3000);},{passive:true});
    addEventListener('pagehide',()=>{stopped=true;stop();});
    state('idle');if(!['home','spaces','login','register'].includes(document.body.dataset.page))greeting();schedule(3000);
  }
})();