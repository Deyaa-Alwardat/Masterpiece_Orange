/* Shared conversation UI. All account access and action permissions are enforced by the server. */
(() => {
  'use strict';
  const NX=window.NX||{},panel=document.getElementById('nxChatPanel');
  if(!panel||panel.dataset.assistant)return;
  panel.dataset.assistant='true';panel.classList.add('pa-chat','pa-chat-v2');
  const ar=document.documentElement.lang==='ar',L=(en,arabic)=>ar?arabic:en;
  const css=document.createElement('link');css.rel='stylesheet';css.href=NX.versionedAsset('/css/platform-assistant'+(ar?'.rtl':'')+'.css?v=20261221-finance-card');document.head.append(css);
  const body=panel.querySelector('.nx-chat-body'),head=panel.querySelector('.nx-chat-head'),close=document.getElementById('nxChatClose'),launcher=document.getElementById('nxChatOpen');
  panel.setAttribute('role','dialog');
  const human=body.querySelector('#nxChatForm')||body.querySelector('a[href*="contact"]');
  head.querySelector('h2').textContent='NEXUS AI';head.querySelector('p').textContent=L('A clear answer. A helpful next step.','جواب واضح، وخطوة بتفيدك.');
  const controls=document.createElement('div');controls.className='pa-head-actions';
  function button(label,icon,cls){const b=document.createElement('button');b.type='button';b.className=cls||'pa-head-button';b.textContent=icon;b.title=label;b.setAttribute('aria-label',label);return b;}
  const reset=button(L('New conversation','محادثة جديدة'),'＋','pa-head-button pa-new-chat');
  const expand=button(L('Expand chat','تكبير المحادثة'),'⤢','pa-head-button pa-expand');expand.setAttribute('aria-pressed','false');
  controls.append(reset,expand,close);head.append(controls);
  body.innerHTML='<div class="pa-welcome"><span class="pa-welcome-symbol" aria-hidden="true">'+NX.ic('chat')+'</span><h3>'+L('What would you like to know?','شو حاب تعرف؟')+'</h3><p>'+L('Ask about NEXUS services, your account, workspaces or experts.','اسأل عن خدمات NEXUS وحسابك والمساحات والخبراء.')+'</p><div class="pa-chips" id="paChips"></div></div><div class="pa-thread" id="paThread" role="log" aria-live="polite" aria-relevant="additions"></div>';
  const form=document.createElement('form');form.id='paForm';form.className='pa-composer';
  form.innerHTML='<label class="sr" for="paPrompt">'+L('Your question','سؤالك')+'</label><p class="pa-state" id="paState" role="status"></p><div class="pa-compose-row"><textarea id="paPrompt" rows="1" maxlength="1200" minlength="1" required dir="auto" placeholder="'+L('Ask me a question…','اكتب سؤالك…')+'"></textarea><button type="submit" aria-label="'+L('Send message','إرسال السؤال')+'">↑</button></div><div class="pa-composer-meta"><small>'+L('AI can make mistakes. Check important details.','راجع المعلومات المهمة؛ AI ممكن يخطئ.')+'</small><button type="button" class="pa-tools-toggle" aria-expanded="false">'+L('Useful links','روابط مفيدة')+'</button></div><div class="pa-tools" hidden><nav class="pa-shortcuts" id="paShortcuts"></nav></div>';
  panel.append(form);
  const tools=form.querySelector('.pa-tools'),toolsToggle=form.querySelector('.pa-tools-toggle');
  if(human){const details=document.createElement('details');details.className='pa-support';const summary=document.createElement('summary');summary.textContent=L('Contact support','تواصل مع الدعم');details.append(summary,human);tools.append(details);}
  toolsToggle.addEventListener('click',()=>{tools.hidden=!tools.hidden;toolsToggle.setAttribute('aria-expanded',String(!tools.hidden));});
  const field=form.querySelector('textarea'),send=form.querySelector('[type=submit]'),state=form.querySelector('#paState'),thread=body.querySelector('#paThread'),chips=body.querySelector('#paChips'),welcome=body.querySelector('.pa-welcome'),shortcuts=form.querySelector('#paShortcuts');
  const backdrop=document.createElement('div');backdrop.className='pa-chat-backdrop';backdrop.hidden=true;document.getElementById('nxChatWidget').append(backdrop);
  let context=null,conversation=null,busy=false,expanded=false,previousOverflow='',requestController=null;
  const page=String(document.body.dataset.serverPage||document.body.dataset.page||'general').slice(0,40);
  function node(tag,cls,text){const n=document.createElement(tag);if(cls)n.className=cls;if(text!==undefined){n.textContent=text;n.dataset.noI18n='';}return n;}
  function scroll(){requestAnimationFrame(()=>{body.scrollTop=body.scrollHeight;});}
  function resizeField(){field.style.height='auto';field.style.height=Math.min(132,field.scrollHeight)+'px';}
  function setExpanded(on){if(on===expanded)return;expanded=on;panel.classList.toggle('pa-expanded',on);backdrop.hidden=!on;expand.setAttribute('aria-pressed',String(on));expand.title=L(on?'Restore chat size':'Expand chat',on?'تصغير المحادثة':'تكبير المحادثة');expand.setAttribute('aria-label',expand.title);expand.textContent=on?'⤡':'⤢';if(on){previousOverflow=document.body.style.overflow;document.body.style.overflow='hidden';panel.setAttribute('aria-modal','true');}else{document.body.style.overflow=previousOverflow;panel.removeAttribute('aria-modal');}scroll();}
  expand.addEventListener('click',()=>setExpanded(!expanded));backdrop.addEventListener('click',()=>{setExpanded(false);expand.focus();});
  document.addEventListener('keydown',event=>{if(!expanded)return;if(event.key==='Escape'){event.preventDefault();event.stopImmediatePropagation();setExpanded(false);expand.focus();}else if(event.key==='Tab'){const focusable=[...panel.querySelectorAll('button:not(:disabled),a[href],textarea:not(:disabled),summary')].filter(n=>n.getClientRects().length);const first=focusable[0],last=focusable.at(-1);if(event.shiftKey&&document.activeElement===first){event.preventDefault();last.focus();}else if(!event.shiftKey&&document.activeElement===last){event.preventDefault();first.focus();}}},true);
  new MutationObserver(()=>{if(panel.hidden)setExpanded(false);}).observe(panel,{attributes:true,attributeFilter:['hidden']});
  // Keep the assistant behind task dialogs, and fit the composer above a phone keyboard.
  const widget=document.getElementById('nxChatWidget');
  // Keep the launcher out of controls, including when a page scrolls under it.
  let collisionFrame=0;
  function checkControls(){
    collisionFrame=0;
    if(!panel.hidden)return;
    const box=launcher.getBoundingClientRect();
    const targets='input,textarea,select,button,a[href],[role=combobox],summary';
    const overlaps=[.2,.5,.8].some(x=>[.2,.5,.8].some(y=>
      document.elementsFromPoint(box.left+box.width*x,box.top+box.height*y)
        .some(el=>!widget.contains(el)&&el.closest(targets))));
    widget.toggleAttribute('data-control-overlap',overlaps);
  }
  function scheduleCheck(){if(!collisionFrame)collisionFrame=requestAnimationFrame(checkControls);}
  addEventListener('scroll',scheduleCheck,{passive:true,capture:true});
  addEventListener('resize',scheduleCheck,{passive:true});
  new ResizeObserver(scheduleCheck).observe(launcher);
  new ResizeObserver(scheduleCheck).observe(document.body);
  new MutationObserver(scheduleCheck).observe(panel,{attributes:true,attributeFilter:['hidden']});
  scheduleCheck();
  let viewportFrame=0;
  function fitViewport(){
    viewportFrame=0;
    const viewport=window.visualViewport;
    if(!viewport)return;
    panel.style.setProperty('--pa-visible-height',Math.floor(viewport.height)+'px');
    panel.style.setProperty('--pa-keyboard-inset',Math.max(0,window.innerHeight-viewport.height-viewport.offsetTop)+'px');
  }
  function scheduleViewport(){if(!viewportFrame)viewportFrame=requestAnimationFrame(fitViewport);}
  window.visualViewport?.addEventListener('resize',scheduleViewport,{passive:true});
  window.visualViewport?.addEventListener('scroll',scheduleViewport,{passive:true});
  fitViewport();
  function syncTaskDialog(){
    const blocked=!!document.querySelector('dialog[open]');
    if(widget.inert===blocked)return;
    widget.inert=blocked;
    if(blocked){panel.hidden=true;launcher.setAttribute('aria-expanded','false');setExpanded(false);}
  }
  new MutationObserver(records=>{
    const dialog=node=>node.nodeType===1&&(node.matches("dialog")||node.querySelector("dialog"));
    if(records.some(r=>r.type==="attributes"?r.target.matches("dialog"):[...r.addedNodes,...r.removedNodes].some(dialog)))syncTaskDialog();
  }).observe(document.body,{subtree:true,attributes:true,attributeFilter:['open'],childList:true});
  syncTaskDialog();
  function safeLink(action){if(!action?.url)return null;try{const url=new URL(action.url,location.origin);if(url.origin!==location.origin||!url.pathname.startsWith('/'))return null;const a=node('a','pa-action',NX.i18n?.t(action.label)||action.label);a.href=url.pathname+url.search+url.hash;return a;}catch{return null;}}
  function quick(text,parent=chips){const b=node('button','pa-prompt',text);b.type='button';b.addEventListener('click',()=>{field.value=text;resizeField();form.requestSubmit();});parent.append(b);}
  function hints(role){return role==='guest'?[L('What does NEXUS offer?','شو بتقدّم هاي المنصة؟'),L('Find a space in Irbid','بدي مساحة بإربد'),L('Find an SQL expert','خبير SQL')]:role==='expert'?[L('When is my next session?','متى أقرب جلسة عندي؟'),L('What requests need review?','شو الطلبات اللي بدها موافقتي؟'),L('How much can I withdraw?','قديش المتاح للسحب؟'),L('How much does NEXUS take?','كم عمولة المنصة؟')]:role==='owner'?[L('My workspace summary today','اعطيني ملخص اليوم'),L('Bookings this week','كم حجز عندي هالأسبوع؟'),L('Available earnings','قديش متاح أسحب؟'),L('Add a meeting room','كيف أضيف غرفة اجتماع؟')]:role==='company'?[L('Company assistant','مساعد الشركة'),L('Payments due','دفعات مستحقة'),L('Next team booking','متى أقرب حجز للفريق؟'),L('Monthly spending','كم تكاليف حجوزات الشهر؟'),L('Recommend an SQL expert','مين أفضل خبير SQL؟')]:role==='admin'?[L('What needs attention now?','شو بده متابعة هسا؟'),L('Review company transfers','راجع حوالات الشركات'),L('Check booking B-1','وين وصل الحجز B-1؟'),L('Where did NEXUS revenue come from this week?','من وين إجت حصة NEXUS هالأسبوع؟'),L('Pending applications','كم طلب بانتظار الموافقة؟'),L('Platform overview','اعطيني ملخص المنصة'),L('Explain the review process','كيف أراجع طلب مساحة؟')]:role==='user'?[L('What does NEXUS offer?','شو بتقدّم هاي المنصة؟'),L('Plan my day','خطط يومي'),L('My next booking','أقرب حجز إلي'),L('Find a nearby space','دلّني على مساحة قريبة')]:[L('My next booking','بدي أقرب حجز'),L('Find a nearby space','شو أقرب مساحة مني؟'),L('How do I pay?','كيف أدفع؟')];}
  function open(){if(panel.hidden)launcher.click();field.focus({preventScroll:true});}

  async function load(){try{const response=await fetch('/AI/Assistant/Context',{credentials:'same-origin',cache:'no-store'});if(!response.ok)throw Error();context=await response.json();chips.replaceChildren();hints(context.role).forEach(t=>quick(t));shortcuts.replaceChildren();for(const action of context.actions||[]){const a=safeLink(action);if(a)shortcuts.append(a);}field.disabled=false;send.disabled=false;field.maxLength=context.role==='guest'?400:1200;if(context.role==='guest'){welcome.querySelector('p').textContent=L('Ask about public spaces, prices or experts. No account needed.','اسأل عن المساحات والأسعار أو الخبراء المنشورين. ما بدك حساب.');}}catch{context=null;state.textContent=L('Could not load your account. Reload the page to reconnect.','ما قدرت أحمّل حسابك. حدّث الصفحة وبنكمل.');field.disabled=true;send.disabled=true;}}
  function paragraph(parent,text){const p=node('p');p.dir='auto';p.dataset.noI18n='';let cursor=0;for(const match of text.matchAll(/\*\*([^*\n]+)\*\*|`([^`\n]+)`/g)){p.append(document.createTextNode(text.slice(cursor,match.index)));p.append(node(match[1]?'strong':'code','',match[1]||match[2]));cursor=match.index+match[0].length;}p.append(document.createTextNode(text.slice(cursor)));parent.append(p);}
  function answerText(parent,text){const fence=/```([^\n`]*)\n([\s\S]*?)```/g;let cursor=0;for(const match of text.matchAll(fence)){if(match.index>cursor)paragraph(parent,text.slice(cursor,match.index).trim());const box=node('div','pa-code'),bar=node('div','pa-code-bar'),copy=node('button','',L('Copy','نسخ')),pre=node('pre'),code=node('code','',match[2].trim());bar.append(node('span','',match[1].trim()),copy);copy.type='button';copy.addEventListener('click',async()=>{try{await navigator.clipboard.writeText(code.textContent);copy.textContent=L('Copied','تم النسخ');}catch{copy.textContent=L('Select to copy','حدّد النص للنسخ');}});pre.append(code);box.append(bar,pre);parent.append(box);cursor=match.index+match[0].length;}if(cursor<text.length)paragraph(parent,text.slice(cursor).trim());}
  function financeCard(card){
    const item=node('section','pa-record pa-finance-card'),head=node('div','pa-finance-head');
    head.append(node('h4','',card.title));
    if(card.value)head.append(node('span','pa-finance-status',card.value));
    item.append(head);
    if(Array.isArray(card.facts)&&card.facts.length){
      const facts=node('dl','pa-finance-facts');
      card.facts.forEach(fact=>{const row=node('div','');const value=node('dd','',fact.value);value.dir='auto';row.append(node('dt','',fact.label),value);facts.append(row);});
      item.append(facts);
    }
    if(card.detail)paragraph(item,card.detail);
    const link=safeLink(card.action);if(link)item.append(link);
    return item;
  }
  function render(result,answer){result.replaceChildren();result.dir=answer.language==='ar'?'rtl':answer.language==='en'?'ltr':'auto';answerText(result,answer.message||'');const cards=answer.cards||[];for(const card of cards){if(answer.kind==='finance-review'||Array.isArray(card.facts)&&card.facts.length){result.append(financeCard(card));continue;}if(cards.length===1&&answer.kind==='account'&&answer.message?.includes(card.title)){const a=safeLink(card.action);if(a)result.append(a);continue;}const item=node('section','pa-record');item.append(node('h4','',card.title));if(card.value)item.append(node('strong','',card.value));if(card.detail){if(answer.kind==='recommendations'){const details=node('details','pa-record-more');details.append(node('summary','',L('Why this expert?','ليش هذا الخبير؟')),node('p','',card.detail));item.append(details);}else paragraph(item,card.detail);}const a=safeLink(card.action);if(a)item.append(a);result.append(item);}for(const action of answer.actions||[]){const a=safeLink(action);if(a)result.append(a);}if(answer.steps?.length){const nav=node('section','pa-navigation');nav.dir=answer.language==='ar'?'rtl':'ltr';nav.append(node('h4','',answer.language==='ar'?'كيف توصل؟':'How to get there'));const list=node('ol');answer.steps.slice(0,4).forEach(text=>list.append(node('li','',text)));nav.append(list);result.append(nav);}if(answer.suggestions?.length){const follow=node('div','pa-followups');answer.suggestions.slice(0,(answer.intent==='guest_registration'||answer.intent==='company_help_menu')?4:3).forEach(t=>quick(t,follow));result.append(follow);}scroll();}
  function problem(result,status){result.replaceChildren();const text=status===401||status===403?L('Please sign in again so we can continue.','سجّل دخولك مجددًا وبنكمل.'):status===429?L('Give me a moment, then try again.','خلّينا ننتظر شوي، وبعدها جرّب مرة ثانية.'):L('I could not complete the reply right now. Your question is still here; try again in a moment.','ما قدرت أكمل الجواب هسا. سؤالك محفوظ هون؛ جرّب كمان مرة بعد شوي.');paragraph(result,text);const retry=node('button','pa-retry',L('Try again','جرّب مرة ثانية'));retry.type='button';retry.addEventListener('click',()=>form.requestSubmit());result.append(retry);scroll();}
  form.addEventListener('submit',async event=>{event.preventDefault();if(busy||!context)return;const prompt=field.value.trim();if(!prompt)return;welcome.hidden=true;tools.hidden=true;toolsToggle.setAttribute('aria-expanded','false');const q=node('div','pa-question',prompt);q.dir='auto';const result=node('article','pa-answer pa-pending');result.setAttribute('role','status');result.append(node('span','pa-typing',L('Thinking…','عم بجهّز جوابك…')));thread.append(q,result);while(thread.children.length>20)thread.firstElementChild.remove();field.value='';resizeField();busy=true;reset.disabled=true;send.disabled=true;form.setAttribute('aria-busy','true');state.textContent='';scroll();requestController=new AbortController();const timeout=setTimeout(()=>requestController.abort(),145000);try{const response=await fetch(context.role==='guest'?'/AI/Assistant/AskGuest':'/AI/Assistant/Ask',{method:'POST',credentials:'same-origin',signal:requestController.signal,headers:{'Content-Type':'application/json',[context.header||'RequestVerificationToken']:context.token},body:JSON.stringify({prompt,language:ar?'ar':'en',page,conversation})});if(!response.ok){if(!field.value)field.value=prompt;problem(result,response.status);return;}const answer=await response.json();if(!answer.message||!Array.isArray(answer.cards))throw Error();conversation=answer.conversation||null;render(result,answer);}catch{if(!field.value)field.value=prompt;problem(result,0);}finally{clearTimeout(timeout);result.classList.remove('pa-pending');result.removeAttribute('role');busy=false;reset.disabled=false;send.disabled=false;form.removeAttribute('aria-busy');resizeField();}});
  reset.addEventListener('click',()=>{if(busy)return;conversation=null;thread.replaceChildren();welcome.hidden=false;field.value='';state.textContent='';resizeField();field.focus();body.scrollTop=0;});
  field.addEventListener('input',resizeField);field.addEventListener('keydown',event=>{if(event.key==='Enter'&&!event.shiftKey&&!event.isComposing){event.preventDefault();form.requestSubmit();}});

  load();const companion=document.createElement('script');companion.src=NX.versionedAsset('/js/nexus-companion.js?v=20261214-home-polish1');document.head.append(companion);
})();
