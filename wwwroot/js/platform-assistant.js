/* Shared conversation UI. All account access and action permissions are enforced by the server. */
(() => {
  'use strict';
  const NX=window.NX||{},panel=document.getElementById('nxChatPanel');
  if(!panel||panel.dataset.assistant)return;
  panel.dataset.assistant='true';panel.classList.add('pa-chat','pa-chat-v2');
  const ar=document.documentElement.lang==='ar',L=(en,arabic)=>ar?arabic:en;
  const css=document.createElement('link');css.rel='stylesheet';css.href=NX.versionedAsset('/css/platform-assistant'+(ar?'.rtl':'')+'.css?v=20261230-session-long-notes');document.head.append(css);
  const body=panel.querySelector('.nx-chat-body'),head=panel.querySelector('.nx-chat-head'),close=document.getElementById('nxChatClose'),launcher=document.getElementById('nxChatOpen');
  panel.setAttribute('role','dialog');
  // Keep the original NEXUS concierge character, including the established listening animation.
  const headerIcon=head.querySelector('.nx-chat-head-icon');
  if(headerIcon){headerIcon.replaceChildren();headerIcon.classList.add('pa-concierge-avatar');}
  const human=body.querySelector('#nxChatForm')||body.querySelector('a[href*="contact"]');
  head.querySelector('h2').textContent='NEXUS AI';head.querySelector('p').textContent=L('A clear answer. A helpful next step.','جواب واضح، وخطوة بتفيدك.');
  const controls=document.createElement('div');controls.className='pa-head-actions';
  function button(label,icon,cls){const b=document.createElement('button');b.type='button';b.className=cls||'pa-head-button';b.textContent=icon;b.title=label;b.setAttribute('aria-label',label);return b;}
  const reset=button(L('New conversation','محادثة جديدة'),'＋','pa-head-button pa-new-chat');
  const expand=button(L('Expand chat','تكبير المحادثة'),'⤢','pa-head-button pa-expand');expand.setAttribute('aria-pressed','false');
  controls.append(reset,expand,close);head.append(controls);
  body.innerHTML='<div class="pa-welcome"><span class="pa-welcome-symbol" aria-hidden="true"></span><h3>'+L('What would you like to know?','شو حاب تعرف؟')+'</h3><p>'+L('Ask about NEXUS services, your account, workspaces or experts.','اسأل عن خدمات NEXUS وحسابك والمساحات والخبراء.')+'</p><div class="pa-chips" id="paChips"></div></div><div class="pa-thread" id="paThread" role="log" aria-live="polite" aria-relevant="additions"></div>';
  body.querySelector('.pa-welcome-symbol').classList.add('pa-concierge-welcome');
  const form=document.createElement('form');form.id='paForm';form.className='pa-composer';
  form.innerHTML='<label class="sr" for="paPrompt">'+L('Your question','سؤالك')+'</label><p class="pa-state" id="paState" role="status"></p><div class="pa-compose-row"><textarea id="paPrompt" rows="1" maxlength="1200" minlength="1" required dir="auto" placeholder="'+L('Ask me a question…','اكتب سؤالك…')+'"></textarea><button type="submit" aria-label="'+L('Send message','إرسال السؤال')+'">↑</button></div><div class="pa-composer-meta"><small>'+L('AI can make mistakes. Check important details.','راجع المعلومات المهمة؛ AI ممكن يخطئ.')+'</small><button type="button" class="pa-tools-toggle" aria-expanded="false">'+L('Useful links','روابط مفيدة')+'</button></div><div class="pa-tools" hidden><nav class="pa-shortcuts" id="paShortcuts"></nav></div>';
  panel.append(form);
  const tools=form.querySelector('.pa-tools'),toolsToggle=form.querySelector('.pa-tools-toggle');
  if(human){const details=document.createElement('details');details.className='pa-support';const summary=document.createElement('summary');summary.textContent=L('Contact support','تواصل مع الدعم');details.append(summary,human);tools.append(details);}
  toolsToggle.addEventListener('click',()=>{tools.hidden=!tools.hidden;toolsToggle.setAttribute('aria-expanded',String(!tools.hidden));});
  const field=form.querySelector('textarea'),send=form.querySelector('[type=submit]'),state=form.querySelector('#paState'),thread=body.querySelector('#paThread'),chips=body.querySelector('#paChips'),welcome=body.querySelector('.pa-welcome'),shortcuts=form.querySelector('#paShortcuts');
  const backdrop=document.createElement('div');backdrop.className='pa-chat-backdrop';backdrop.hidden=true;document.getElementById('nxChatWidget').append(backdrop);
  let context=null,conversation=null,busy=false,expanded=false,previousOverflow='',requestController=null;
  const historyKey='nexus.assistant.history.v2';
  try{sessionStorage.removeItem('nexus.assistant.history.v1');}catch{}
  let expiryTimer=0,loadVersion=0;
  const sessionChannel=typeof BroadcastChannel==='function'?new BroadcastChannel('nexus.assistant.session'):null;
  let turns=[];

  function clearHistory(){
    try{sessionStorage.removeItem(historyKey);}catch{}
  }

  function saveHistory(prompt,answer){
    const {conversation:unusedToken, ...displayAnswer}=answer;
    turns=[...turns,{prompt,answer:displayAnswer}];
    if(!context?.chatScope)return;
    try{
      sessionStorage.setItem(historyKey,JSON.stringify({
        scope:context.chatScope,conversation,turns
      }));
    }catch{
      state.textContent=L('This tab could not save the latest messages. Keep it open to continue.','تعذّر حفظ آخر الرسائل بهالتبويب. خليه مفتوح حتى تكمل.');
    }
  }

  function restoreHistory(){
    turns=[];
    conversation=null;
    thread.replaceChildren();
    welcome.hidden=false;
    try{
      const saved=JSON.parse(sessionStorage.getItem(historyKey));
      if(!saved)return;
      if(!context?.chatScope||saved.scope!==context.chatScope||!Array.isArray(saved.turns)){
        clearHistory();
        return;
      }
      turns=saved.turns.filter(turn=>
        typeof turn?.prompt==='string'&&typeof turn.answer?.message==='string'&&Array.isArray(turn.answer.cards));
      if(!turns.length)return;
      conversation=typeof saved.conversation==='string'?saved.conversation:null;
      welcome.hidden=true;
      turns.forEach(({prompt,answer},index)=>{
        const question=node('div','pa-question',prompt);
        question.dir='auto';
        const reply=node('article','pa-answer');
        thread.append(question,reply);
        // Keep suggestions actionable only for the last reply, subject to server validation.
        const latest=index===turns.length-1;
        render(reply,{...answer,suggestions:latest?answer.suggestions:[],conversation:latest?conversation:null});
      });
    }catch{
      clearHistory();
      turns=[];
      conversation=null;
      thread.replaceChildren();
      welcome.hidden=false;
    }
  }
  function lockConversation(erase=false){
    ++loadVersion;
    requestController?.abort();
    clearTimeout(expiryTimer);
    context=null;conversation=null;turns=[];
    thread.replaceChildren();welcome.hidden=false;
    field.value='';field.disabled=true;send.disabled=true;
    if(erase)clearHistory();
  }
  function watchExpiry(){
    clearTimeout(expiryTimer);
    const expiry=Date.parse(context?.sessionExpiresAt);
    if(Number.isFinite(expiry))expiryTimer=setTimeout(()=>{
      lockConversation();load();
    },Math.max(1000,Math.min(2147483647,expiry-Date.now()+250)));
  }
  if(sessionChannel)sessionChannel.onmessage=event=>{
    let scope=context?.chatScope;
    try{scope??=JSON.parse(sessionStorage.getItem(historyKey))?.scope;}catch{}
    if(typeof event.data?.scope==='string'&&scope&&event.data.scope!==scope){
      lockConversation(true);
      if(!document.hidden)load();
    }
  };
  document.addEventListener('visibilitychange',()=>{
    if(document.hidden)lockConversation();else load();
  });
  const page=String(document.body.dataset.serverPage||document.body.dataset.page||'general').slice(0,40);
  function node(tag,cls,text){const n=document.createElement(tag);if(cls)n.className=cls;if(text!==undefined){n.textContent=text;n.dataset.noI18n='';}return n;}
  function scroll(){requestAnimationFrame(()=>{body.scrollTop=body.scrollHeight;});}
  // A long result opens at its beginning rather than jumping past the first recommendation.
  function scrollAnswer(result){requestAnimationFrame(()=>{const view=body.getBoundingClientRect(),box=result.getBoundingClientRect();body.scrollTop=box.height>body.clientHeight-24?Math.max(0,body.scrollTop+box.top-view.top-10):body.scrollHeight;});}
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
    const dashboard = document.querySelector("[data-nxm-dashboard]");
    const hitsDashboardControl = dashboard && [...dashboard.querySelectorAll("a[href],button,summary")].some(control => {
      const bounds = control.getBoundingClientRect();
      const gap = 6;
      return bounds.width > 0 && bounds.height > 0 &&
        bounds.left < box.right + gap && bounds.right > box.left - gap &&
        bounds.top < box.bottom + gap && bounds.bottom > box.top - gap;
    });
    widget.toggleAttribute('data-control-overlap', overlaps || hitsDashboardControl);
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
  // Polish visible Arabic labels while preserving action URLs and underlying protected commands.
  function actionLabel(text){return typeof text==='string'?text.replace(/^(?:شوفي|شوف)\s+/u,'عرض '):text;}
  function questionLabel(text){return typeof text==='string'?text.replace(/قديش(?=\s|[؟?]|$)/gu,'كم'):text;}
  function safeLink(action){if(!action?.url)return null;try{const url=new URL(action.url,location.origin);if(url.origin!==location.origin||!url.pathname.startsWith('/'))return null;const a=node('a','pa-action',actionLabel(NX.i18n?.t(action.label)||action.label));a.href=url.pathname+url.search+url.hash;return a;}catch{return null;}}
  function quick(text,parent=chips,replyConversation=undefined,label=text){const shown=questionLabel(actionLabel(label));const b=node('button','pa-prompt',shown);if(label!==text)b.title=questionLabel(text);b.type='button';if(replyConversation!==undefined)b.dataset.paReplyChoice='';if(/^(confirm action|confirm|تأكيد التنفيذ|تأكيد)$/iu.test(text))b.classList.add('pa-confirm-choice');b.addEventListener('click',()=>{if(busy||replyConversation!==undefined&&conversation!==replyConversation){if(replyConversation!==undefined)b.disabled=true;return;}field.value=context?.role==='guest'?questionLabel(text):text;resizeField();form.requestSubmit();});parent.append(b);}
  function hints(role){return role==='guest'?[L('What does NEXUS offer?','شو بتقدّم هاي المنصة؟'),L('Find a space in Irbid','بدي مساحة بإربد'),L('Find an SQL expert','خبير SQL')]:role==='expert'?[L('Add weekly availability','ضيفلي توفر أسبوعي'),L('When is my next session?','متى أقرب جلسة عندي؟'),L('What requests need review?','شو الطلبات اللي بدها موافقتي؟'),L('How much can I withdraw?','قديش المتاح للسحب؟'),L('How much does NEXUS take?','كم عمولة المنصة؟')]:role==='owner'?[L('Show pending booking requests','جيبلي طلبات الحجوزات المعلقة'),L('My workspace summary today','اعطيني ملخص اليوم'),L('Bookings this week','كم حجز عندي هالأسبوع؟'),L('Available earnings','قديش متاح أسحب؟'),L('Add a meeting room','كيف أضيف غرفة اجتماع؟')]:role==='company'?[L('Create an event','انشئلي ايفنت'),L('Company assistant','مساعد الشركة'),L('Payments due','دفعات مستحقة'),L('Next team booking','متى أقرب حجز للفريق؟'),L('Monthly spending','كم تكاليف حجوزات الشهر؟'),L('Recommend an SQL expert','مين أفضل خبير SQL؟')]:role==='admin'?[L('What needs attention now?','شو بده متابعة هسا؟'),L('Review company transfers','راجع حوالات الشركات'),L('Check booking B-1','وين وصل الحجز B-1؟'),L('Where did NEXUS revenue come from this week?','من وين إجت حصة NEXUS هالأسبوع؟'),L('Pending applications','كم طلب بانتظار الموافقة؟'),L('Platform overview','اعطيني ملخص المنصة'),L('Explain the review process','كيف أراجع طلب مساحة؟')]:role==='user'?memberHints():[L('My next booking','بدي أقرب حجز'),L('Find a nearby space','شو أقرب مساحة مني؟'),L('How do I pay?','كيف أدفع؟')];}
  function memberHints(){return [
    L('Find a space in Irbid within 20 JOD','\u0628\u062f\u064a \u0645\u0633\u0627\u062d\u0629 \u0628\u0625\u0631\u0628\u062f \u0628\u062d\u062f\u0648\u062f 20 \u062f\u064a\u0646\u0627\u0631'),
    L('Find an SQL expert','\u0628\u062f\u064a \u062e\u0628\u064a\u0631 SQL'),
    L('My upcoming bookings','\u062d\u062c\u0648\u0632\u0627\u062a\u064a \u0627\u0644\u0642\u0627\u062f\u0645\u0629'),
    L('What payments are due?','\u0634\u0648 \u0627\u0644\u062f\u0641\u0639\u0627\u062a \u0627\u0644\u0645\u0637\u0644\u0648\u0628\u0629 \u0645\u0646\u064a\u061f'),
    L('Current offers','\u0627\u0644\u0639\u0631\u0648\u0636 \u0627\u0644\u062d\u0627\u0644\u064a\u0629'),
    L('Plan my day','\u062e\u0637\u0637 \u064a\u0648\u0645\u064a'),
    L('My reward points','\u0646\u0642\u0627\u0637\u064a'),
    L('My service requests','\u0637\u0644\u0628\u0627\u062a \u0627\u0644\u062e\u062f\u0645\u0627\u062a \u0639\u0646\u062f\u064a'),
    L('Prepare a space booking','\u062c\u0647\u0632\u0644\u064a \u062d\u062c\u0632 \u0645\u0633\u0627\u062d\u0629'),
    L('Prepare an expert session','\u062c\u0647\u0632\u0644\u064a \u062c\u0644\u0633\u0629 \u0645\u0639 \u062e\u0628\u064a\u0631'),
    L('Cancel my booking','\u0627\u0644\u063a\u064a \u062d\u062c\u0632\u064a'),
    L('Save a workspace','\u0627\u062d\u0641\u0638\u0644\u064a \u0645\u0633\u0627\u062d\u0629')];}
  function renderHints(role){
    chips.replaceChildren();chips.classList.toggle('pa-member-chips',role==='user');
    const items=hints(role);
    if(role!=='user'){items.forEach(text=>quick(text));return;}
    const labels=[
      L('Irbid space, up to 20 JOD','\u0645\u0633\u0627\u062d\u0629 \u0628\u0625\u0631\u0628\u062f \u00b7 \u062d\u062a\u0649 20 \u062f.\u0623'),
      L('SQL expert','\u062e\u0628\u064a\u0631 SQL'),
      L('Upcoming bookings','\u062d\u062c\u0648\u0632\u0627\u062a\u064a \u0627\u0644\u0642\u0627\u062f\u0645\u0629'),
      L('Payments due','\u0627\u0644\u062f\u0641\u0639\u0627\u062a \u0627\u0644\u0645\u0637\u0644\u0648\u0628\u0629'),
      L('Current offers','\u0627\u0644\u0639\u0631\u0648\u0636 \u0627\u0644\u062d\u0627\u0644\u064a\u0629'),
      L('Plan my day','\u062e\u0637\u0637 \u064a\u0648\u0645\u064a')
    ];
    items.slice(0,6).forEach((text,i)=>quick(text,chips,undefined,labels[i]));
    const more=node('details','pa-more-prompts'),summary=node('summary','',L('More options','\u062e\u064a\u0627\u0631\u0627\u062a \u0623\u062e\u0631\u0649')),list=node('div','pa-more-prompt-list');
    items.slice(6).forEach(text=>quick(text,list));more.append(summary,list);chips.append(more);
  }
  function open(){if(panel.hidden)launcher.click();field.focus({preventScroll:true});}

  async function load(){const version=++loadVersion;field.disabled=true;send.disabled=true;try{const response=await fetch('/AI/Assistant/Context',{credentials:'same-origin',cache:'no-store'});if(!response.ok){if(response.status===401||response.status===403)clearHistory();throw Error();}const next=await response.json();if(version!==loadVersion)return;context=next;restoreHistory();watchExpiry();sessionChannel?.postMessage({scope:context.chatScope});renderHints(context.role);shortcuts.replaceChildren();for(const action of context.actions||[]){const a=safeLink(action);if(a)shortcuts.append(a);}field.disabled=false;send.disabled=false;field.maxLength=context.role==='guest'?400:1200;if(context.role==='guest'){welcome.querySelector('p').textContent=L('Ask about public spaces, prices or experts. No account needed.','اسأل عن المساحات والأسعار أو الخبراء المنشورين. ما بدك حساب.');}}catch{if(version!==loadVersion)return;context=null;thread.replaceChildren();state.textContent=L('Could not load your account. Reload the page to reconnect.','ما قدرت أحمّل حسابك. حدّث الصفحة وبنكمل.');field.disabled=true;send.disabled=true;}}
  function paragraph(parent,text){const p=node('p');p.dir='auto';p.dataset.noI18n='';let cursor=0;for(const match of text.matchAll(/\*\*([^*\n]+)\*\*|`([^`\n]+)`/g)){p.append(document.createTextNode(text.slice(cursor,match.index)));p.append(node(match[1]?'strong':'code','',match[1]||match[2]));cursor=match.index+match[0].length;}p.append(document.createTextNode(text.slice(cursor)));parent.append(p);}
  function answerText(parent,text){const fence=/```([^\n`]*)\n([\s\S]*?)```/g;let cursor=0;for(const match of text.matchAll(fence)){if(match.index>cursor)paragraph(parent,text.slice(cursor,match.index).trim());const box=node('div','pa-code'),bar=node('div','pa-code-bar'),copy=node('button','',L('Copy','نسخ')),pre=node('pre'),code=node('code','',match[2].trim());bar.append(node('span','',match[1].trim()),copy);copy.type='button';copy.addEventListener('click',async()=>{try{await navigator.clipboard.writeText(code.textContent);copy.textContent=L('Copied','تم النسخ');}catch{copy.textContent=L('Select to copy','حدّد النص للنسخ');}});pre.append(code);box.append(bar,pre);parent.append(box);cursor=match.index+match[0].length;}if(cursor<text.length)paragraph(parent,text.slice(cursor).trim());}
  function financeCard(card,answer){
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

    const link=safeLink(card.action);
    if(link){
      let prompt=null;
      if(context?.role==='admin'&&answer?.intent==='admin_work_queue'){
        const url=new URL(link.href,location.origin),tab=url.searchParams.get('tab'),pending=url.searchParams.get('state')==='pending',arabic=answer.language==='ar';
        if(url.pathname==='/Admin/Approvals'&&!url.search)
          prompt=arabic?'\u0645\u064a\u0646 \u0645\u062d\u0642\u0642 \u0627\u0644\u0634\u0631\u0648\u0637 \u0648\u0645\u064a\u0646 \u0644\u0627\u061f':'Which applicants meet the requirements? Check the evidence for all applications.';
        else if(url.pathname==='/Admin/Financials'&&pending&&tab==='payouts')
          prompt=arabic?'\u0627\u0639\u0631\u0636 \u0637\u0644\u0628\u0627\u062a \u0633\u062d\u0628 \u0627\u0644\u0623\u0631\u0628\u0627\u062d \u0627\u0644\u0645\u0639\u0644\u0642\u0629':'Show pending payout requests';
        else if(url.pathname==='/Admin/Financials'&&pending&&tab==='invoices')
          prompt=arabic?'\u0627\u0639\u0631\u0636 \u0637\u0644\u0628\u0627\u062a \u0645\u0631\u0627\u062c\u0639\u0629 \u062f\u0641\u0639 \u0627\u0644\u0634\u0631\u0643\u0627\u062a':'Show pending company payment references';
        else if(url.pathname==='/Admin/Settings'&&url.hash==='#support')
          prompt=arabic?'\u0627\u0639\u0631\u0636 \u0637\u0644\u0628\u0627\u062a \u0627\u0644\u062f\u0639\u0645 \u0627\u0644\u0645\u0641\u062a\u0648\u062d\u0629':'Show open support tickets';
        else if(url.pathname==='/Admin/Financials/Report'&&!url.search)
          prompt=arabic?'\u0627\u0639\u0631\u0636 \u0645\u0647\u0644 \u0627\u0644\u062f\u0641\u0639 \u062e\u0644\u0627\u0644 24 \u0633\u0627\u0639\u0629':'Show payment deadlines in the next 24 hours';
      }
      if(prompt){quick(prompt,item,undefined,answer.language==='ar'?'\u0639\u0631\u0636 \u0627\u0644\u0645\u0644\u062e\u0635':'Show summary');item.lastElementChild.classList.add('pa-action');}
      else item.append(link);
    }
    return item;
  }
  // Structured, text-only cards. Never interpret provider/model text as HTML; only
  // server-supplied links can become actionable, through the existing same-origin guard.
  function recordCard(card,kind,language,intent){
    const item=node('section','pa-record pa-record-v3'),head=node('div','pa-record-heading');
    const title=node('h4','',card.title||'');title.dir='auto';head.append(title);
    if(card.value!==null&&card.value!==undefined&&String(card.value).trim()){
      const value=node('strong','pa-record-value',String(card.value));value.dir='auto';head.append(value);
    }
    item.append(head);
    if(card.detail){
      const detail=node('div','pa-record-detail');
      if(kind==='recommendations'&&intent==='match'){
        detail.append(node('h5','pa-record-caption',language==='ar'?'\u0633\u0628\u0628 \u0627\u0644\u062a\u0631\u0634\u064a\u062d':'Why this expert?'));
      }
      const summaryCard=intent==='expert_session_action'&&['Session summary','ملخص الجلسة','Agreed tasks','المهام المتفق عليها','Follow-up points','نقاط المتابعة'].includes(card.title);
      if(summaryCard){
        item.classList.add('pa-session-result');
        if(['Session summary','ملخص الجلسة'].includes(card.title)){
          const sentences=String(card.detail).split(/(?<=[.!؟])\s+|\r?\n/).filter(v=>v.trim());
          for(let i=0;i<sentences.length;i+=2)paragraph(detail,sentences.slice(i,i+2).join(' '));
        }else{
          const lines=String(card.detail).split(/\r?\n/).filter(v=>v.trim());
          if(lines.some(v=>/^\d+\.\s/.test(v))){const list=node('ol','pa-session-point-list');for(const line of lines){const li=node('li','');paragraph(li,line.replace(/^\d+\.\s/,''));list.append(li);}detail.append(list);}
          else paragraph(detail,String(card.detail));
        }
      }else paragraph(detail,String(card.detail));item.append(detail);
    }
    if(Array.isArray(card.facts)&&card.facts.length){
      item.classList.add('pa-record-has-facts');
      const facts=node('dl','pa-record-facts');
      for(const fact of card.facts){
        const row=node('div','pa-record-fact'),label=node('dt','',fact.label),value=node('dd','',fact.value);
        label.dir='auto';value.dir='auto';row.append(label,value);facts.append(row);
      }
      item.append(facts);
    }
    const a=safeLink(card.action);

    if(a){
      if(context?.role==='company'&&intent==='company_event_offers'&&/^EVENT-\d+\b/i.test(card.title||'')){
        const url=new URL(a.href,location.origin),m=url.pathname.match(/^\/Companies\/VenueQuotes\/Index\/(\d+)$/i);
        if(m&&!url.search){
          const prompt=(language==='ar'?'\u0627\u0639\u0631\u0636 \u0639\u0631\u0648\u0636 EVENT-':'Show offers for EVENT-')+m[1];
          quick(prompt,item,undefined,language==='ar'?'\u0639\u0631\u0636 \u0627\u0644\u0639\u0631\u0648\u0636 \u0628\u0627\u0644\u0634\u0627\u062a':'Show offers in chat');item.lastElementChild.classList.add('pa-action','pa-card-action');
        }else{a.classList.add('pa-card-action');item.append(a);}
      }else{a.classList.add('pa-card-action');item.append(a);}
    }
    return item;
  }
  function workspaceInput(result,answer){
    if(!['user','owner','expert','company'].includes(context?.role)||!answer.inputKind||!answer.conversation||conversation!==answer.conversation)return false;
    const t=(en,ar)=>answer.language==='ar'?ar:en;
    const box=node('section','pa-workspace-input');box.dir=answer.language==='ar'?'rtl':'ltr';
    const submit=node('button','pa-workspace-next',t('Continue','\u0645\u062a\u0627\u0628\u0639\u0629'));submit.type='button';submit.disabled=true;submit.dataset.paReplyChoice='';
    function sendValue(v){if(!v||busy||conversation!==answer.conversation)return;field.value=v;resizeField();form.requestSubmit();}
    function choice(label,items){
      const wrap=node('div','pa-choice-wrap'),title=node('div','pa-choice-label',label);
      const selected=node('input');selected.type='hidden';selected.value='';
      const trigger=node('button','pa-choice-trigger');trigger.type='button';trigger.setAttribute('aria-expanded','false');trigger.setAttribute('aria-haspopup','listbox');
      const value=node('span','pa-choice-value',t('Choose one','\u0627\u062e\u062a\u0631 \u0645\u0646 \u0627\u0644\u0642\u0627\u0626\u0645\u0629')),chevron=node('span','pa-choice-chevron');chevron.setAttribute('aria-hidden','true');trigger.append(value,chevron);
      const popup=node('div','pa-choice-popup');popup.hidden=true;
      const id='pa-select-'+Math.random().toString(36).slice(2,10);const list=node('div','pa-choice-list');list.id=id;list.setAttribute('role','listbox');list.setAttribute('aria-label',label);trigger.setAttribute('aria-controls',id);trigger.setAttribute('aria-label',label);
      const options=[];
      function close(focus=false){popup.hidden=true;trigger.setAttribute('aria-expanded','false');if(focus)trigger.focus({preventScroll:true});}
      function open(){if(busy||conversation!==answer.conversation)return;popup.hidden=false;trigger.setAttribute('aria-expanded','true');if(search){search.value='';filter('');search.focus({preventScroll:true});}requestAnimationFrame(()=>{if(popup.getBoundingClientRect().bottom>body.getBoundingClientRect().bottom)popup.scrollIntoView({block:'nearest',behavior:'smooth'});});}
      function filter(q){const term=q.trim().toLowerCase();for(const x of options)x.button.hidden=!!term&&!x.label.toLowerCase().includes(term)&&!x.value.toLowerCase().includes(term);empty.hidden=options.some(x=>!x.button.hidden);}
      const search=(items||[]).length>8?node('input','pa-choice-search'):null;
      if(search){search.type='search';search.placeholder=t('Search options...','\u0627\u0628\u062d\u062b \u0641\u064a \u0627\u0644\u062e\u064a\u0627\u0631\u0627\u062a...');search.setAttribute('aria-label',search.placeholder);search.addEventListener('input',()=>filter(search.value));popup.append(search);}
      const empty=node('p','pa-choice-empty',t('No matching options','\u0644\u0627 \u062a\u0648\u062c\u062f \u0646\u062a\u0627\u0626\u062c'));empty.hidden=true;
      for(const item of items||[]){const option=node('button','pa-choice-option');option.type='button';option.setAttribute('role','option');option.setAttribute('aria-selected','false');option.append(node('span','',item.label),node('span','pa-choice-tick','\u2713'));options.push({button:option,label:item.label,value:item.value});option.addEventListener('click',()=>{if(busy||conversation!==answer.conversation)return;selected.value=item.value;value.textContent=item.label;trigger.classList.add('has-value');for(const x of options)x.button.setAttribute('aria-selected',String(x.value===item.value));selected.dispatchEvent(new Event('change'));close(true);});list.append(option);}
      popup.classList.toggle('pa-choice-city',answer.inputContext==='city'||options.length===12);
      popup.append(list,empty);trigger.onclick=()=>popup.hidden?open():close();
      wrap.addEventListener('keydown',e=>{if(e.key==='Escape'&&!popup.hidden){e.preventDefault();close(true);}else if(e.key==='ArrowDown'||e.key==='ArrowUp'){e.preventDefault();if(popup.hidden)open();const active=options.filter(x=>!x.button.hidden);if(!active.length)return;const idx=active.findIndex(x=>x.button===document.activeElement),next=e.key==='ArrowDown'?Math.min(active.length-1,idx+1):Math.max(0,idx-1);active[next].button.focus({preventScroll:true});active[next].button.scrollIntoView({block:'nearest'});}});
      wrap.append(title,trigger,popup,selected);box.append(wrap);return selected;
    }

    function input(label,type,min,max,step){const wrap=node('label','pa-input-field',label),el=node('input','pa-workspace-select');el.type=type;if(min!=null)el.min=min;if(max!=null)el.max=max;if(step!=null)el.step=step;wrap.append(el);box.append(wrap);return el;}
    const kind=answer.inputKind;
    if(kind==='expert-date'){
      box.classList.add('pa-expert-date');submit.hidden=true;
      const [min,max]=(answer.inputContext||'').split('|');const low=new Date(min+'T00:00:00Z'),high=new Date(max+'T00:00:00Z');
      let month=new Date(Date.UTC(low.getUTCFullYear(),low.getUTCMonth(),1));
      const bar=node('div','pa-calendar-bar'),prev=node('button','pa-calendar-nav','‹'),next=node('button','pa-calendar-nav','›'),title=node('strong','pa-calendar-title');
      prev.type=next.type='button';prev.setAttribute('aria-label',t('Previous month','الشهر السابق'));next.setAttribute('aria-label',t('Next month','الشهر التالي'));
      bar.append(prev,title,next);const grid=node('div','pa-calendar-grid');grid.setAttribute('role','group');grid.setAttribute('aria-label',t('Choose a date','اختيار التاريخ'));
      const note=node('p','pa-calendar-note',t('Tap a date to continue · Amman time','اختاري التاريخ للمتابعة · توقيت عمّان'));box.append(bar,grid,note);
      const iso=d=>d.toISOString().slice(0,10);const fmt=new Intl.DateTimeFormat(answer.language==='ar'?'ar-JO':'en-GB',{month:'long',year:'numeric',timeZone:'UTC'});
      function render(){grid.replaceChildren();title.textContent=fmt.format(month);for(const label of (answer.language==='ar'?['أحد','اثن','ثلا','أرب','خمي','جمع','سبت']:['Sun','Mon','Tue','Wed','Thu','Fri','Sat']))grid.append(node('span','pa-calendar-weekday',label));
        for(let i=0;i<month.getUTCDay();i++)grid.append(node('span','pa-calendar-blank'));
        const total=new Date(Date.UTC(month.getUTCFullYear(),month.getUTCMonth()+1,0)).getUTCDate();
        for(let i=1;i<=total;i++){const d=new Date(Date.UTC(month.getUTCFullYear(),month.getUTCMonth(),i)),v=iso(d);const day=node('button','pa-calendar-day',String(i));day.type='button';day.disabled=v<min||v>max;day.setAttribute('aria-label',v);if(v===min)day.classList.add('is-today');day.addEventListener('click',()=>sendValue(v));grid.append(day);}
        prev.disabled=month<=new Date(Date.UTC(low.getUTCFullYear(),low.getUTCMonth(),1));next.disabled=month>=new Date(Date.UTC(high.getUTCFullYear(),high.getUTCMonth(),1));}
      prev.onclick=()=>{month.setUTCMonth(month.getUTCMonth()-1);render();};next.onclick=()=>{month.setUTCMonth(month.getUTCMonth()+1);render();};render();
    }
    else if(kind==='select'){const sel=choice(t('Select an option','\u0627\u062e\u062a\u0631 \u062e\u064a\u0627\u0631\u0627\u064b'),answer.inputOptions);sel.addEventListener('change',()=>submit.disabled=!sel.value);submit.addEventListener('click',()=>sendValue(sel.value));}
    else if(kind==='session-notes'){
      if(context?.role!=='expert')return false;
      const [id,version]=(answer.inputContext||'').split('|');if(!/^\d+$/.test(id))return false;
      const wrap=node('label','pa-input-field',t('Private session notes','ملاحظات الجلسة الخاصة')),notes=node('textarea','pa-workspace-select pa-private-notes');notes.rows=8;notes.maxLength=6000;notes.dir='auto';notes.placeholder=t('Discussion, examples, decisions, agreed tasks and follow-up points…','شو ناقشتوا؟ شو الأمثلة العملية والقرارات والمهام والمتابعة اللي اتفقتوا عليها؟');wrap.append(notes);box.append(wrap);
      const hint=node('p','pa-time-note',t('Write real notes only. They do not go into the chat history or reach the member.','اكتب الملاحظات الحقيقية فقط. ما رح تنحفظ بسجل الشات أو توصل للمستخدم.'));const feedback=node('p','pa-time-note');feedback.setAttribute('role','status');box.append(hint,feedback);
      const count=node('span','pa-time-note','0 / 6000');count.dir='ltr';box.append(count);submit.textContent=t('Save private notes','حفظ الملاحظات الخاصة');notes.oninput=()=>{count.textContent=notes.value.length+' / 6000';submit.disabled=notes.value.trim().length<20;};
      submit.onclick=async()=>{if(busy||submit.disabled||conversation!==answer.conversation)return;const ctx=context;busy=true;submit.disabled=true;send.disabled=true;reset.disabled=true;
        let saved=false;try{const data=new URLSearchParams({Id:id,Version:version||'',RawNotes:notes.value,Language:answer.language});const response=await fetch('/AI/SessionAssistant/SaveNotes',{method:'POST',credentials:'same-origin',headers:{'Content-Type':'application/x-www-form-urlencoded','X-Requested-With':'XMLHttpRequest',[ctx.header||'RequestVerificationToken']:ctx.token},body:data});if(context!==ctx)return;if(!response.ok){feedback.textContent=response.status===409?t('Notes changed. Keep your text and reopen this session.','الملاحظات تغيرت. احتفظ بنصك وافتح الجلسة من جديد.'):t('Could not save. Keep your text and try again.','ما قدرنا نحفظ الملاحظات. احتفظ بالنص وحاول مرة ثانية.');return;}saved=true;notes.value='';notes.disabled=true;feedback.textContent=t('Private notes saved.','تم حفظ الملاحظات الخاصة.');}
        catch{feedback.textContent=t('Could not verify the save. Reopen the session before retrying.','تعذّر التحقق من الحفظ. افتح الجلسة قبل المحاولة.');}
        finally{busy=false;send.disabled=!context;reset.disabled=false;submit.disabled=saved||notes.value.trim().length<20;}
        if(saved&&context===ctx)sendValue('S-'+id);
      };
    }
    else if(kind==='people-number'){
      const n=input(t('Team members','عدد أفراد الفريق'),'number',1,100,1);n.inputMode='numeric';n.placeholder=t('Enter number','اكتب العدد');n.addEventListener('input',()=>submit.disabled=!(n.value!==''&&n.checkValidity()&&Number.isInteger(Number(n.value))));submit.addEventListener('click',()=>sendValue(n.value));
    }
    else if(kind==='company-budget'){
      const n=input(t('Maximum budget (JOD)','الميزانية القصوى (دينار)'),'number',.01,100000,.01);n.inputMode='decimal';n.placeholder=t('Enter amount','اكتب المبلغ');
      const use=node('button','pa-full-day-option',t('Use remaining company budget','استخدم ميزانية الشركة المتبقية'));use.type='button';use.dataset.paReplyChoice='';use.onclick=()=>sendValue(t('Company budget','ميزانية الشركة'));box.append(use);n.addEventListener('input',()=>submit.disabled=!(n.value!==''&&n.checkValidity()));submit.addEventListener('click',()=>sendValue(n.value+' JOD'));
    }
    else if(kind==='team-units'){
      box.classList.add('pa-team-units');const items=[];const kinds={desk:['desks','مكاتب'],private:['private rooms','غرف خاصة'],team:['meeting rooms','غرف اجتماع'],any:['Any','أي نوع']};
      for(const opt of answer.inputOptions||[]){const row=node('div','pa-team-unit-row'),label=node('label','pa-team-unit-label'),check=node('input'),text=node('span','',opt.label);check.type='checkbox';check.dataset.paReplyChoice='';check.dataset.unitKind=opt.value;label.append(check,text);row.append(label);const qty=node('input','pa-unit-qty');qty.type='number';qty.min='1';qty.max='20';qty.step='1';qty.value='1';qty.disabled=true;qty.dataset.paReplyChoice='';qty.setAttribute('aria-label',opt.label+' '+t('quantity','العدد'));if(opt.value!=='any')row.append(qty);box.append(row);items.push({kind:opt.value,check,qty,row});}
      function update(changed){if(changed?.check.checked){if(changed.kind==='any')items.filter(x=>x.kind!=='any').forEach(x=>x.check.checked=false);else items.filter(x=>x.kind==='any').forEach(x=>x.check.checked=false);}
        for(const x of items){x.qty.disabled=!x.check.checked;x.row.classList.toggle('is-selected',x.check.checked);}
        const active=items.filter(x=>x.check.checked);const total=active.filter(x=>x.kind!=='any').reduce((a,x)=>a+Number(x.qty.value),0);
        submit.disabled=!active.length||active.some(x=>x.kind!=='any'&&(!x.qty.value||!x.qty.checkValidity()))||total>20;
      }
      for(const x of items){x.check.addEventListener('change',()=>update(x));x.qty.addEventListener('input',()=>update());}
      const hint=node('p','pa-time-note',t('Select one or more types and enter the quantity for each. Up to 20 units.','اختار نوع واحد أو أكثر وحدد العدد لكل نوع. الحد الأقصى 20 وحدة.'));box.append(hint);
      submit.addEventListener('click',()=>{if(submit.disabled)return;const active=items.filter(x=>x.check.checked);sendValue(active.some(x=>x.kind==='any')?t('Any','أي نوع'):active.map(x=>x.qty.value+' '+t(...kinds[x.kind])).join(answer.language==='ar'?'، ':', '));});update();
    }
    else if(['expert-hours','company-hours','workspace-hours','session-start','hours'].includes(kind)){
      box.classList.add('pa-input-two','pa-expert-hours','pa-expert-time-card');
      const restricted=answer.inputContext==='expert-hours-restricted';
      const allowed=new Map((answer.inputOptions||[]).map(x=>{const [start,ends]=x.value.split('|');return [start,(ends||'').split(',')];}));
      const companyTime=kind==="company-hours";const opening=kind==="hours",sessionStart=kind==="session-start",preferred=companyTime||kind==="workspace-hours"||sessionStart;const minDuration=opening?1:preferred&&!sessionStart?30:60;const values=Array.from({length:preferred||opening?48:47},(_,i)=>String(Math.floor(i/2)).padStart(2,"0")+":"+(i%2?"30":"00"));if(companyTime){const full=node("button","pa-full-day-option",t("Full day","يوم كامل"));full.type="button";full.dataset.paReplyChoice="";full.onclick=()=>sendValue(t("Full day","يوم كامل"));box.append(full,node("span","pa-hourly-divider",t("Or choose preferred hours","أو حدد وقتك المفضل")));}
      const mins=v=>Number(v.slice(0,2))*60+Number(v.slice(3));
      const format=v=>{const h=Number(v.slice(0,2));return (h%12||12)+v.slice(2)+' '+(h<12?t('AM','ص'):t('PM','م'));};
      let start='',end='',active='start';
      function timeField(label,id){const wrap=node('div','pa-time-field'),heading=node('span','pa-time-label',label),btn=node('button','pa-time-trigger');btn.type='button';btn.dataset.paReplyChoice='';btn.dataset.timeField=id;btn.setAttribute('aria-label',label);btn.setAttribute('aria-expanded','false');const icon=node('span','pa-time-clock','◷'),value=node('span','pa-time-value',t('Select time','اختيار الوقت')),chev=node('span','pa-time-chevron','⌄');btn.append(icon,value,chev);wrap.append(heading,btn);box.append(wrap);return{btn,value};}
      const first=timeField(opening?t('Opens at','وقت الفتح'):t('Start time','وقت البداية'),'start'),last=timeField(opening?t('Closes at','وقت الإغلاق'):t('End time','وقت النهاية'),'end');
      const tray=node('div','pa-time-tray'),trayTitle=node('div','pa-time-tray-title'),grid=node('div','pa-time-grid');tray.append(trayTitle,grid);box.append(tray);
      const note=node('p','pa-time-note',opening?t('Opening hours · Amman time','ساعات العمل · توقيت عمّان'):sessionStart?t('One-hour session · availability checked next','جلسة لمدة ساعة · سنتحقق من التوفر بعدها'):preferred?t('Preferred hours · availability checked next','الوقت المطلوب · سنتحقق من التوفر بعدها'):t('At least one hour · Amman time','ساعة على الأقل · توقيت عمّان'));box.append(note);
      function endOptions(){return !start?[]:values.filter(v=>mins(v)-mins(start)>=minDuration&&(!sessionStart||mins(v)-mins(start)===60)&&(!restricted||allowed.get(start)?.includes(v)));}
      function render(){first.value.textContent=start?format(start):t('Select time','اختيار الوقت');last.value.textContent=end?format(end):t('Select time','اختيار الوقت');first.btn.classList.toggle('is-active',active==='start');last.btn.classList.toggle('is-active',active==='end');last.btn.disabled=!start;first.btn.setAttribute('aria-expanded',String(active==='start'));last.btn.setAttribute('aria-expanded',String(active==='end'));submit.disabled=!(start&&end&&endOptions().includes(end));tray.hidden=!active;if(!active)return;
        trayTitle.textContent=active==='start'?(preferred||opening?t('Preferred start time','وقت البداية المطلوب'):t('Available start times','أوقات البداية المتاحة')):(preferred||opening?t('Preferred end time','وقت النهاية المطلوب'):t('Available end times','أوقات النهاية المتاحة'));grid.replaceChildren();
        const choices=active==='start'?values.slice(0,sessionStart?46:preferred||opening?47:45).filter(v=>!restricted||allowed.has(v)):endOptions();
        for(const val of choices){const b=node('button','pa-time-slot',format(val));b.type='button';b.dataset.paReplyChoice='';b.dataset.timeValue=val;b.setAttribute('aria-pressed',String(val===(active==='start'?start:end)));b.addEventListener('click',()=>{if(busy||conversation!==answer.conversation)return;if(active==='start'){start=val;if(!endOptions().includes(end))end='';if(sessionStart){end=endOptions()[0]||'';active='';}else active='end';}else{end=val;active='';}render();});grid.append(b);}
      }
      first.btn.onclick=()=>{if(busy||conversation!==answer.conversation)return;active=active==='start'?'':'start';render();};
      last.btn.onclick=()=>{if(!start||busy||conversation!==answer.conversation)return;active=active==='end'?'':'end';render();};
      submit.addEventListener('click',()=>{if(!submit.disabled)sendValue(sessionStart?start:start+'-'+end);});render();
    }
    else if(kind==='units'){box.classList.add('pa-input-three');const a=input(t('Desks','\u0645\u0643\u0627\u062a\u0628'),'number',0,200,1),b=input(t('Private','\u063a\u0631\u0641 \u062e\u0627\u0635\u0629'),'number',0,200,1),c=input(t('Meeting','\u063a\u0631\u0641 \u0627\u062c\u062a\u0645\u0627\u0639'),'number',0,200,1);function update(){submit.disabled=![a,b,c].every(x=>x.value!==''&&x.checkValidity())||[a,b,c].reduce((n,x)=>n+Number(x.value),0)>200;}[a,b,c].forEach(x=>x.addEventListener('input',update));submit.addEventListener('click',()=>sendValue([a.value,b.value,c.value].join(',')));}
    else if(kind==='decimal'){const el=input(t('Price (JOD)','\u0627\u0644\u0633\u0639\u0631 \u0628\u0627\u0644\u062f\u064a\u0646\u0627\u0631'),'number',answer.inputContext==='daily'?1:.5,100000,.01);el.addEventListener('input',()=>submit.disabled=!(el.value!==''&&el.checkValidity()));submit.addEventListener('click',()=>sendValue(el.value));}
    else if(kind==='addons'){
      const selections=[];for(const option of answer.inputOptions||[]){const row=node('div','pa-addon-row'),label=node('label','pa-addon-label'),check=node('input');check.type='checkbox';label.append(check,node('span','',option.label));const price=node('input','pa-workspace-select');price.type='number';price.min='0';price.max='100000';price.step='.01';price.placeholder=t('JOD','\u062f\u064a\u0646\u0627\u0631');price.disabled=true;price.setAttribute('aria-label',t('Price for ','\u0633\u0639\u0631 ')+option.label);row.append(label,price);box.append(row);selections.push({check,price,id:option.value});check.addEventListener('change',()=>{price.disabled=!check.checked;update()});price.addEventListener('input',update);}
      function update(){submit.disabled=selections.some(s=>s.check.checked&&(s.price.value===''||!s.price.checkValidity()));}update();submit.addEventListener('click',()=>sendValue(selections.filter(s=>s.check.checked).map(s=>s.id+':'+s.price.value).join(',')||'0'));
    }
    else if(kind==='map'){
      const launch=node('button','pa-workspace-next pa-map-open',t('Choose on map','\u0627\u062e\u062a\u0631 \u0627\u0644\u0645\u0648\u0642\u0639 \u0639\u0644\u0649 \u0627\u0644\u062e\u0631\u064a\u0637\u0629'));launch.type='button';box.append(launch);const mapbox=node('div','pa-inline-map');mapbox.hidden=true;box.append(mapbox);
      const view=node('div','pa-map-view');view.tabIndex=0;view.setAttribute('aria-label',t('Interactive map. Drag or arrows to move, plus/minus to zoom, Enter to select center.','\u062e\u0631\u064a\u0637\u0629 \u062a\u0641\u0627\u0639\u0644\u064a\u0629. \u0627\u0633\u062d\u0628 \u0623\u0648 \u0627\u0633\u062a\u062e\u062f\u0645 \u0627\u0644\u0623\u0633\u0647\u0645\u060c \u0648\u0627\u0644\u062a\u0643\u0628\u064a\u0631 \u0648\u0627\u0644\u062a\u0635\u063a\u064a\u0631\u060c \u0648Enter \u0644\u0627\u062e\u062a\u064a\u0627\u0631 \u0627\u0644\u0648\u0633\u0637.'));const tiles=node('div','pa-map-tiles'),marker=node('span','pa-map-pin','\u25cf');marker.hidden=true;view.append(tiles,marker);
      const controls=node('div','pa-map-zoom');const plus=node('button','', '+'),minus=node('button','','\u2212'),centre=node('button','',t('Select center','\u0627\u062e\u062a\u0631 \u0627\u0644\u0648\u0633\u0637'));[plus,minus,centre].forEach(b=>b.type='button');controls.append(plus,minus,centre);view.append(controls);
      const credit=node('a','pa-map-credit','\u00a9 OpenStreetMap contributors');credit.href='https://www.openstreetmap.org/copyright';credit.target='_blank';credit.rel='noopener noreferrer';view.append(credit);
      const status=node('p','pa-map-status',t('Tap the exact entrance.','\u062d\u062f\u062f \u0627\u0644\u0645\u062f\u062e\u0644 \u0639\u0644\u0649 \u0627\u0644\u062e\u0631\u064a\u0637\u0629.'));      const toolbar=node('div','pa-map-instructions'),hint=node('span','',t('Drag to move \u00b7 Scroll to zoom','\u0627\u0633\u062d\u0628 \u0644\u0644\u062a\u062d\u0631\u064a\u0643 \u00b7 \u0639\u062c\u0644\u0629 \u0627\u0644\u0645\u0627\u0648\u0633 \u0644\u0644\u062a\u0643\u0628\u064a\u0631')),expandMap=node('button','pa-map-expand',t('Enlarge map','\u0648\u0633\u0651\u0639 \u0627\u0644\u062e\u0631\u064a\u0637\u0629'));expandMap.type='button';expandMap.setAttribute('aria-expanded','false');toolbar.append(hint,expandMap);mapbox.append(toolbar,view,status);
      expandMap.onclick=()=>{if(busy||conversation!==answer.conversation)return;const expanded=view.classList.toggle('is-expanded');expandMap.textContent=expanded?t('Reduce map','\u0635\u063a\u0651\u0631 \u0627\u0644\u062e\u0631\u064a\u0637\u0629'):t('Enlarge map','\u0648\u0633\u0651\u0639 \u0627\u0644\u062e\u0631\u064a\u0637\u0629');expandMap.setAttribute('aria-expanded',String(expanded));requestAnimationFrame(draw);};
      const cities={Amman:[31.9539,35.9106],Ajloun:[32.3333,35.7528],Aqaba:[29.5321,35.0063],Balqa:[32.0392,35.7279],Irbid:[32.5568,35.8469],Jerash:[32.2747,35.8961],Karak:[31.1853,35.7048],"Ma'an":[30.1964,35.7340],Madaba:[31.7167,35.7939],Mafraq:[32.3420,36.2081],Tafilah:[30.8338,35.6044],Zarqa:[32.0728,36.0880]};
      let camera=(cities[answer.inputContext]||cities.Amman).slice(),z=15,pin=null,drag=null;const cache=new Map(),world=()=>256*2**z,clamp=(x,a,b)=>Math.min(b,Math.max(a,x));
      const project=(lat,lon)=>[(lon+180)/360*world(),(1-Math.asinh(Math.tan(clamp(lat,-85,85)*Math.PI/180))/Math.PI)*world()/2];
      const unproject=(x,y)=>[Math.atan(Math.sinh(Math.PI*(1-2*y/world())))*180/Math.PI,x/world()*360-180];
      function at(x,y){const c=project(...camera);return unproject(c[0]+x-view.clientWidth/2,c[1]+y-view.clientHeight/2);}
      function screen(p){const c=project(...camera),v=project(...p);return[v[0]-c[0]+view.clientWidth/2,v[1]-c[1]+view.clientHeight/2];}
      function ready(p){const v=project(...p),key=z+'/'+Math.floor(v[0]/256)+'/'+Math.floor(v[1]/256);return cache.get(key)?.dataset.ready==='true';}
      function update(){const visible=pin&&screen(pin);submit.disabled=!(visible&&visible[0]>=0&&visible[0]<=view.clientWidth&&visible[1]>=0&&visible[1]<=view.clientHeight&&z>=15&&ready(pin));if(pin&&!submit.disabled)status.textContent=t('Selected: ','\u062a\u0645 \u062a\u062d\u062f\u064a\u062f \u0627\u0644\u0645\u0648\u0642\u0639: ')+pin.map(x=>x.toFixed(6)).join(', ');else if(![...cache.values()].some(x=>x.dataset.ready==='true'))status.textContent=t('Loading map; you can also paste coordinates below.','\u062c\u0627\u0631\u064a \u062a\u062d\u0645\u064a\u0644 \u0627\u0644\u062e\u0631\u064a\u0637\u0629\u061b \u0628\u0625\u0645\u0643\u0627\u0646\u0643 \u0644\u0635\u0642 \u0627\u0644\u0625\u062d\u062f\u0627\u062b\u064a\u0627\u062a \u0628\u0627\u0644\u0634\u0627\u062a.');else status.textContent=t('Tap the exact entrance, zoom as needed.','\u062d\u062f\u062f \u0627\u0644\u0645\u062f\u062e\u0644 \u0628\u062f\u0642\u0629 \u0648\u0643\u0628\u0651\u0631 \u0627\u0644\u062e\u0631\u064a\u0637\u0629 \u0639\u0646\u062f \u0627\u0644\u062d\u0627\u062c\u0629.');}
      function draw(){if(mapbox.hidden||!view.clientWidth)return;view.dataset.zoom=String(z);const c=project(...camera),x0=c[0]-view.clientWidth/2,y0=c[1]-view.clientHeight/2,used=new Set();for(let x=Math.floor(x0/256);x<=Math.floor((x0+view.clientWidth-1)/256);x++)for(let y=Math.floor(y0/256);y<=Math.floor((y0+view.clientHeight-1)/256);y++){if(x<0||y<0||x>=2**z||y>=2**z)continue;const key=z+'/'+x+'/'+y;used.add(key);let img=cache.get(key);if(!img){img=node('img');img.alt='';img.draggable=false;img.referrerPolicy='strict-origin-when-cross-origin';cache.set(key,img);tiles.append(img);img.addEventListener('load',()=>{img.dataset.ready='true';update()});img.addEventListener('error',()=>{img.dataset.ready='false';update()});img.src='https://tile.openstreetmap.org/'+key+'.png';}img.style.left=(x*256-x0)+'px';img.style.top=(y*256-y0)+'px';}
      for(const [k,img] of cache)if(!used.has(k)){img.remove();cache.delete(k);}if(pin){const [x,y]=screen(pin);marker.style.left=x+'px';marker.style.top=y+'px';marker.hidden=x<0||y<0||x>view.clientWidth||y>view.clientHeight;}else marker.hidden=true;update();}
      function move(dx,dy){const c=project(...camera),p=unproject(c[0]+dx,c[1]+dy);camera=[clamp(p[0],-85,85),clamp(p[1],-179.99,179.99)];draw();}
      function zoom(n){z=clamp(z+n,10,19);draw();}
      function choose(x,y){const p=at(x,y);if(!ready(p))return;pin=p;if(z<15){camera=p.slice();z=16;}draw();}
      function clearDrag(){drag=null;view.classList.remove('is-dragging');tiles.style.transform='';marker.style.transform='translate(-50%,-50%)';}
      view.addEventListener('pointerdown',e=>{if(e.target.closest('button,a')||e.button!==0||busy||conversation!==answer.conversation)return;drag={x:e.clientX,y:e.clientY,id:e.pointerId,dx:0,dy:0};view.setPointerCapture(e.pointerId);view.classList.add('is-dragging');});
      view.addEventListener('pointermove',e=>{if(!drag||drag.id!==e.pointerId)return;drag.dx=e.clientX-drag.x;drag.dy=e.clientY-drag.y;if(Math.abs(drag.dx)+Math.abs(drag.dy)>5){tiles.style.transform='translate('+drag.dx+'px,'+drag.dy+'px)';marker.style.transform='translate(calc(-50% + '+drag.dx+'px),calc(-50% + '+drag.dy+'px))';}});
      view.addEventListener('pointerup',e=>{if(!drag||drag.id!==e.pointerId)return;let dx=e.clientX-drag.x,dy=e.clientY-drag.y;clearDrag();if(Math.abs(dx)+Math.abs(dy)>5)move(-dx,-dy);else{const r=view.getBoundingClientRect();choose(e.clientX-r.left,e.clientY-r.top);}});
      view.addEventListener('pointercancel',clearDrag);view.addEventListener('lostpointercapture',()=>{if(drag)clearDrag();});
      let wheelAt=0,wheelDelta=0;view.addEventListener('wheel',e=>{if(mapbox.hidden||busy||conversation!==answer.conversation||e.target.closest('button,a'))return;e.preventDefault();wheelDelta+=e.deltaY*(e.deltaMode===1?16:1);if(Math.abs(wheelDelta)<35||performance.now()-wheelAt<120)return;wheelAt=performance.now();const direction=wheelDelta<0?1:-1;wheelDelta=0;const rect=view.getBoundingClientRect(),x=e.clientX-rect.left,y=e.clientY-rect.top,anchor=at(x,y),next=clamp(z+direction,10,19);if(next===z)return;z=next;const p=project(...anchor),c=unproject(p[0]-x+view.clientWidth/2,p[1]-y+view.clientHeight/2);camera=[clamp(c[0],-85,85),clamp(c[1],-179.99,179.99)];draw();},{passive:false});
      view.addEventListener('keydown',e=>{const delta={ArrowLeft:[-80,0],ArrowRight:[80,0],ArrowUp:[0,-80],ArrowDown:[0,80]}[e.key];if(delta){e.preventDefault();move(...delta);}else if(e.key==='+'||e.key==='-'){e.preventDefault();zoom(e.key==='+'?1:-1);}else if(e.key==='Enter'){e.preventDefault();choose(view.clientWidth/2,view.clientHeight/2);}});
      plus.onclick=()=>zoom(1);minus.onclick=()=>zoom(-1);centre.onclick=()=>choose(view.clientWidth/2,view.clientHeight/2);
      launch.onclick=()=>{if(busy||conversation!==answer.conversation)return;mapbox.hidden=!mapbox.hidden;if(!mapbox.hidden){requestAnimationFrame(draw);view.focus({preventScroll:true});}else submit.disabled=true;};
      submit.textContent=t('Confirm location','\u062a\u0623\u0643\u064a\u062f \u0627\u0644\u0645\u0648\u0642\u0639');submit.addEventListener('click',()=>{if(pin&&!submit.disabled)sendValue(pin.map(x=>x.toFixed(6)).join(','));});
    }else return false;
    box.append(submit);result.append(box);return true;
  }

  function render(result,answer){
    result.replaceChildren();
    result.classList.toggle('pa-action-preview',answer.kind==='action-preview');
    result.dir=answer.language==='ar'?'rtl':answer.language==='en'?'ltr':'auto';
    // The response text stays intact, including Markdown formatting and code blocks.
    const message=node('div','pa-answer-text');
    answerText(message,answer.message||'');result.append(message);
    const cards=Array.isArray(answer.cards)?answer.cards:[];
    if(cards.length){
      const group=node('div','pa-records');
      for(const card of cards){
        group.append(answer.kind==='finance-review'?financeCard(card,answer):recordCard(card,answer.kind,answer.language,answer.intent));
      }
      if(cards.length>1)group.classList.add('pa-multiple-records');
      result.append(group);
    }
    if(answer.actions?.length){
      const actions=node('div','pa-answer-actions');
      for(const action of answer.actions){
        const a=safeLink(action);if(!a)continue;
        if(context?.role==='admin'&&(answer.intent==='approvals'||answer.intent==='admin_financial_queue')){
          const url=new URL(a.href,location.origin),tab=url.searchParams.get('tab'),pending=url.searchParams.get('state')==='pending';
          const ar=answer.language==='ar';let prompt=null;
          if(url.pathname==='/Admin/Approvals'&&tab==='pending'&&!url.searchParams.has('kind'))
            prompt=ar?'\u0645\u064a\u0646 \u0645\u062d\u0642\u0642 \u0627\u0644\u0634\u0631\u0648\u0637 \u0648\u0645\u064a\u0646 \u0644\u0627\u061f':'Which applicants meet the requirements? Check the evidence for all applications.';
          else if(url.pathname==='/Admin/Financials'&&pending&&tab==='payouts')
            prompt=ar?'\u0627\u0639\u0631\u0636 \u0637\u0644\u0628\u0627\u062a \u0633\u062d\u0628 \u0627\u0644\u0623\u0631\u0628\u0627\u062d \u0627\u0644\u0645\u0639\u0644\u0642\u0629':'Show pending payout requests';
          else if(url.pathname==='/Admin/Financials'&&pending&&tab==='invoices')
            prompt=ar?'\u0627\u0639\u0631\u0636 \u0637\u0644\u0628\u0627\u062a \u0645\u0631\u0627\u062c\u0639\u0629 \u062f\u0641\u0639 \u0627\u0644\u0634\u0631\u0643\u0627\u062a':'Show pending company payment references';
          if(prompt){
            const label=url.pathname==='/Admin/Approvals'?(ar?'\u0641\u062d\u0635 \u0634\u0631\u0648\u0637 \u0627\u0644\u062a\u0633\u062c\u064a\u0644':'Check registration requirements'):a.textContent;
            quick(prompt,actions,undefined,label);actions.lastElementChild.classList.add('pa-action');continue;
          }
        }
        actions.append(a);
      }
      if(actions.childElementCount)result.append(actions);
    }
    if(answer.steps?.length){
      const nav=node('section','pa-navigation');
      nav.dir=answer.language==='ar'?'rtl':'ltr';
      nav.append(node('h4','',answer.language==='ar'?'\u062e\u0637\u0648\u0627\u062a \u0627\u0644\u0648\u0635\u0648\u0644':'How to get there'));
      const list=node('ol');answer.steps.slice(0,4).forEach(text=>list.append(node('li','',text)));
      nav.append(list);result.append(nav);
    }
    const hasWorkspaceInput=workspaceInput(result,answer);
    if(!hasWorkspaceInput&&answer.suggestions?.length){
      const follow=node('div','pa-followups');
      answer.suggestions.slice(0,(answer.intent==='guest_registration'||answer.intent==='company_help_menu')?4:3).forEach(t=>quick(t,follow,answer.conversation||null));
      result.append(follow);
    }
    scrollAnswer(result);
  }
  function problem(result,status){if(status===401||status===403){lockConversation(true);state.textContent=L('Please sign in again.','سجّل دخولك مجددًا.');return;}result.replaceChildren();const text=status===401||status===403?L('Please sign in again so we can continue.','سجّل دخولك مجددًا وبنكمل.'):status===503?L('I cannot verify whether an action completed. Check the relevant page before trying again.','\u0644\u0645 \u0623\u062a\u0645\u0643\u0646 \u0645\u0646 \u0627\u0644\u062a\u0623\u0643\u062f \u0645\u0646 \u0625\u0646\u062c\u0627\u0632 \u0627\u0644\u0625\u062c\u0631\u0627\u0621. \u0631\u0627\u062c\u0639 \u0627\u0644\u0635\u0641\u062d\u0629 \u0642\u0628\u0644 \u0625\u0639\u0627\u062f\u0629 \u0627\u0644\u0645\u062d\u0627\u0648\u0644\u0629.'):status===429?L('Give me a moment, then try again.','خلّينا ننتظر شوي، وبعدها جرّب مرة ثانية.'):L('I could not complete the reply right now. Your question is still here; try again in a moment.','ما قدرت أكمل الجواب هسا. سؤالك محفوظ هون؛ جرّب كمان مرة بعد شوي.');paragraph(result,text);const retry=node('button','pa-retry',L('Try again','جرّب مرة ثانية'));retry.type='button';retry.addEventListener('click',()=>form.requestSubmit());if(status!==503)result.append(retry);scroll();}
  form.addEventListener('submit',async event=>{event.preventDefault();if(busy||!context)return;let requestContext=context;const prompt=field.value.trim();if(!prompt)return;
    busy=true;send.disabled=true;
    try{
      const check=await fetch('/AI/Assistant/Context',{credentials:'same-origin',cache:'no-store'});
      if(!check.ok){if(check.status===401||check.status===403)lockConversation(true);throw Error();}
      const fresh=await check.json();
      if(context!==requestContext)return;
      if(fresh.chatScope!==requestContext.chatScope){lockConversation(true);await load();return;}
      context=fresh;requestContext=fresh;watchExpiry();
    }catch{state.textContent=L('Could not verify your session. Please try again.','تعذّر التحقق من جلستك. حاول مجددًا.');return;}
    finally{busy=false;send.disabled=!context;}
    thread.querySelectorAll('[data-pa-reply-choice]').forEach(button=>button.disabled=true);welcome.hidden=true;tools.hidden=true;toolsToggle.setAttribute('aria-expanded','false');const q=node('div','pa-question',prompt);q.dir='auto';const result=node('article','pa-answer pa-pending');result.setAttribute('role','status');result.append(node('span','pa-typing',L('Thinking…','عم بجهّز جوابك…')));thread.append(q,result);field.value='';resizeField();busy=true;reset.disabled=true;send.disabled=true;form.setAttribute('aria-busy','true');state.textContent='';scroll();requestController=new AbortController();const timeout=setTimeout(()=>requestController.abort(),145000);try{const response=await fetch(context.role==='guest'?'/AI/Assistant/AskGuest':'/AI/Assistant/Ask',{method:'POST',credentials:'same-origin',signal:requestController.signal,headers:{'Content-Type':'application/json',[context.header||'RequestVerificationToken']:context.token},body:JSON.stringify({prompt,language:ar?'ar':'en',page,conversation})});if(context!==requestContext)return;if(!response.ok){if(!field.value)field.value=prompt;problem(result,response.status);return;}const answer=await response.json();if(context!==requestContext)return;if(!answer.message||!Array.isArray(answer.cards))throw Error();conversation=answer.conversation||null;saveHistory(prompt,answer);render(result,answer);window.dispatchEvent(new Event('nx:assistant-reply'));}catch{if(context===requestContext){if(!field.value)field.value=prompt;problem(result,0);}}finally{clearTimeout(timeout);result.classList.remove('pa-pending');result.removeAttribute('role');busy=false;reset.disabled=false;send.disabled=!context;form.removeAttribute('aria-busy');resizeField();}});
  reset.addEventListener('click',async()=>{if(busy||!context)return;const resetContext=context;busy=true;reset.disabled=true;send.disabled=true;try{if(context.role!=='guest'){const response=await fetch('/AI/Assistant/Reset',{method:'POST',credentials:'same-origin',headers:{[context.header||'RequestVerificationToken']:context.token}});if(!response.ok)throw Error('reset');}if(context!==resetContext)return;clearHistory();turns=[];conversation=null;thread.replaceChildren();welcome.hidden=false;field.value='';state.textContent='';resizeField();field.focus();body.scrollTop=0;}catch{state.textContent=L('Could not reset the conversation. Please try again.','\u0644\u0645 \u064a\u062a\u0645 \u0625\u0639\u0627\u062f\u0629 \u0636\u0628\u0637 \u0627\u0644\u0645\u062d\u0627\u062f\u062b\u0629. \u062d\u0627\u0648\u0644 \u0645\u062c\u062f\u062f\u0627.');}finally{busy=false;reset.disabled=false;send.disabled=false;}});
  field.addEventListener('input',resizeField);field.addEventListener('keydown',event=>{if(event.key==='Enter'&&!event.shiftKey&&!event.isComposing){event.preventDefault();form.requestSubmit();}});

  window.addEventListener('pagehide',event=>{
    if(event.persisted)lockConversation();
  });
  window.addEventListener('pageshow',event=>{
    if(!event.persisted)return;
    context=null;
    conversation=null;
    field.value='';
    field.disabled=true;
    send.disabled=true;
    load();
  });

  load();const companion=document.createElement('script');companion.src=NX.versionedAsset('/js/nexus-companion.js?v=20261229-compact3');document.head.append(companion);
})();


