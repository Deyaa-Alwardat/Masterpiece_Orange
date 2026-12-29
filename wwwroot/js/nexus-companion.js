/* Event-driven concierge presence. The original portrait stays unchanged. */
(()=>{
'use strict';
const launcher=document.getElementById('nxChatOpen'),panel=document.getElementById('nxChatPanel'),widget=document.getElementById('nxChatWidget');
if(!launcher||!panel||!widget||widget.dataset.companion)return;
const ar=document.documentElement.lang.startsWith('ar'),L=(en,arabic)=>ar?arabic:en,reduced=matchMedia('(prefers-reduced-motion: reduce)');
const css=document.createElement('link');css.rel='stylesheet';css.href=window.NX.versionedAsset('/css/assistant-presence.css?v=20261229-compact3');document.head.append(css);
widget.dataset.companion='ready';launcher.classList.add('pa-companion-launcher','pa-presence-arrive');
launcher.innerHTML='<span class="pa-presence-face" aria-hidden="true"></span><span class="pa-presence-label" aria-hidden="true">NEXUS AI</span><span class="pa-presence-unread" hidden aria-hidden="true"></span>';
launcher.setAttribute('aria-label',L('Open NEXUS AI assistant','افتح مساعد NEXUS AI'));
const unread=launcher.querySelector('.pa-presence-unread');
const bubble=document.createElement('div');bubble.className='pa-presence-greeting';bubble.hidden=true;bubble.dir=ar?'rtl':'ltr';
const invite=document.createElement('button');invite.type='button';invite.className='pa-presence-invite';invite.textContent=L('Hi! How can I help you today?','أهلًا! كيف بقدر أساعدك اليوم؟');
const dismiss=document.createElement('button');dismiss.type='button';dismiss.className='pa-presence-dismiss';dismiss.textContent='×';dismiss.setAttribute('aria-label',L('Dismiss greeting','إخفاء الترحيب'));
bubble.append(invite,dismiss);widget.append(bubble);
const key='nexus.assistant.greeted.v1';let greetingTimer,hideTimer;
function hide(){clearTimeout(greetingTimer);clearTimeout(hideTimer);bubble.hidden=true;}
function acknowledge(){unread.hidden=true;launcher.setAttribute('aria-label',L('Open NEXUS AI assistant','افتح مساعد NEXUS AI'));}
function showGreeting(){let seen=false;try{seen=sessionStorage.getItem(key)==='1';}catch{}
if(seen||!panel.hidden||document.hidden||widget.inert||document.querySelector('dialog[open]')||document.activeElement?.matches('input,textarea,select'))return;
try{sessionStorage.setItem(key,'1');}catch{}bubble.hidden=false;hideTimer=setTimeout(hide,4800);}
invite.onclick=()=>{hide();launcher.click();};dismiss.onclick=hide;
launcher.addEventListener('click',()=>{hide();acknowledge();});
new MutationObserver(()=>{hide();if(!panel.hidden)acknowledge();}).observe(panel,{attributes:true,attributeFilter:['hidden']});
const form=document.getElementById('paForm');
if(form)new MutationObserver(()=>{
const thinking=form.getAttribute('aria-busy')==='true';launcher.classList.toggle('pa-presence-thinking',thinking);
const avatar=panel.querySelector('.nx-chat-head-icon');avatar?.classList.toggle('is-listening',thinking);
const pending=panel.querySelector('.pa-typing');if(thinking&&pending&&!pending.querySelector('.pa-presence-dots')){
const dots=document.createElement('span');dots.className='pa-presence-dots';dots.setAttribute('aria-hidden','true');dots.innerHTML='<i></i><i></i><i></i>';pending.append(dots);}
}).observe(form,{attributes:true,attributeFilter:['aria-busy']});
window.addEventListener('nx:assistant-reply',()=>{if(!panel.hidden)return;unread.hidden=false;launcher.setAttribute('aria-label',L('NEXUS AI — a new reply is ready','NEXUS AI — وصلك رد جديد'));});
document.addEventListener('focusin',e=>{if(e.target.matches('input,textarea,select,[contenteditable=true]'))hide();});
addEventListener('scroll',hide,{passive:true});document.addEventListener('visibilitychange',()=>{if(document.hidden)hide();});
new MutationObserver(()=>{if(widget.inert)hide();}).observe(widget,{attributes:true,attributeFilter:['inert']});
reduced.addEventListener('change',()=>{launcher.classList.remove('pa-presence-arrive');});
addEventListener('pagehide',hide);greetingTimer=setTimeout(showGreeting,2200);
})();

