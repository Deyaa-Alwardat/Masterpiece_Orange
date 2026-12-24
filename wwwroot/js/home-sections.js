(() => {
  const NX = window.NX;
  const copy = (en, ar) => document.documentElement.lang.startsWith("ar") ? ar : en;
  const explainer = document.querySelector(".expert-request-explainer");
  if (explainer) {
    const scenarios = [
      {label:copy("Grow my career","أطوّر مساري"), request:copy("I’m applying for my first tech job and need help improving my CV.","بقدّم لأول وظيفة تقنية وبحتاج مساعدة بتحسين سيرتي الذاتية."), skills:[copy("CV review","مراجعة السيرة"),copy("Career guidance","إرشاد مهني")], role:copy("Career coach","مستشار مهني")},
      {label:copy("Solve a tech problem","أحل مشكلة تقنية"), request:copy("My SQL queries are slow. I need help improving database performance.","استعلامات SQL عندي بطيئة وبحتاج مساعدة بتحسين أداء قاعدة البيانات."), skills:[copy("SQL","SQL"),copy("Performance tuning","تحسين الأداء")], role:copy("Database specialist","متخصص قواعد بيانات")},
      {label:copy("Review my project","أراجع مشروعي"), request:copy("I need an expert to review my web project and help me plan the next improvements.","بحتاج خبير يراجع مشروعي ويساعدني أخطط للتحسينات القادمة."), skills:[copy("Code review","مراجعة الكود"),copy("Project planning","تخطيط المشروع")], role:copy("Software mentor","مرشد برمجي")}
    ];
    const demo=document.createElement("div");
    demo.className="expert-journey";
    demo.setAttribute("data-no-i18n","");
    demo.innerHTML='<div class="journey-label">'+NX.ic("search")+copy("TRY THE JOURNEY · DEMO","جرّب الرحلة · مثال توضيحي")+'</div><h4>'+copy("What’s your next move?","شو خطوتك الجاية؟")+'</h4><div class="journey-options">'+scenarios.map((x,i)=>'<button type="button" data-scenario="'+i+'" aria-pressed="'+(i===0)+'">'+x.label+'</button>').join('')+'</div><div class="journey-stage" aria-live="polite"></div><div class="journey-progress" aria-hidden="true"><span></span><span></span><span></span></div><div class="journey-actions"><button type="button" class="journey-next"></button><button type="button" class="journey-reset">'+copy("Start again","ابدأ من جديد")+'</button></div>';
    explainer.append(demo);explainer.classList.add("has-example");
    const stage=demo.querySelector('.journey-stage'),next=demo.querySelector('.journey-next');
    let selected=0,step=0,timer;
    function render(){
      const data=scenarios[selected];
      demo.querySelectorAll('[data-scenario]').forEach((b,i)=>b.setAttribute('aria-pressed',String(i===selected)));
      demo.querySelectorAll('.journey-progress span').forEach((b,i)=>b.classList.toggle('is-done',i<=step));
      stage.innerHTML=step===0?'<div class="journey-message"><span>'+NX.ic('chat')+'</span><div><small>'+copy('Your challenge','تحدّيك')+'</small><p>'+data.request+'</p></div></div>':step===1?'<div class="journey-scan">'+NX.ic('search')+'<strong>'+copy('Finding relevant expertise','نبحث عن الخبرة المناسبة')+'</strong><div>'+data.skills.map(x=>'<span>'+NX.ic('check')+x+'</span>').join('')+'</div><small>'+copy('This is a preview of the matching process.','هذا عرض توضيحي لخطوات المطابقة.')+'</small></div>':'<div class="journey-expert"><span class="journey-avatar">'+NX.ic('user')+'</span><small>'+copy('EXAMPLE EXPERT PROFILE','مثال لملف خبير')+'</small><strong>'+data.role+'</strong><p>'+copy('Relevant to your request','خبرة مرتبطة بطلبك')+'</p><div>'+data.skills.map(x=>'<span>'+x+'</span>').join('')+'</div></div>';
      next.disabled=step===1;
      next.textContent=step===0?copy('Find my direction →','اكتشف الاتجاه المناسب ←'):step===1?copy('Exploring skills…','نستكشف المهارات…'):copy('Use this request →','استخدم هذا الطلب ←');
      demo.dataset.step=step;
    }
    function reset(){clearTimeout(timer);step=0;render()}
    demo.querySelectorAll('[data-scenario]').forEach(b=>b.addEventListener('click',()=>{selected=Number(b.dataset.scenario);reset()}));
    demo.querySelector('.journey-reset').addEventListener('click',reset);
    next.addEventListener('click',()=>{
      if(step===0){step=1;render();timer=setTimeout(()=>{step=2;render()},1600)}
      else if(step===2){const field=document.querySelector('#homeExpertPrompt');if(field&&!field.disabled){field.value=scenarios[selected].request;field.dispatchEvent(new Event('input',{bubbles:true}));field.focus();field.scrollIntoView({block:'center',behavior:matchMedia('(prefers-reduced-motion: reduce)').matches?'instant':'smooth'})}}
    });
    addEventListener('pagehide',()=>clearTimeout(timer));render();
  }

  const description = [
    copy("See what you can request during your workspace booking.", "شوف شو ممكن تطلب أثناء حجزك للمساحة."),
    copy("See upcoming reservations and manage your workspace plans.", "شوف حجوزاتك القادمة وأدر خططك للمساحة."),
    copy("Book spaces for your team and organize company reservations.", "احجز مساحات لفريقك ونظّم حجوزات شركتك."),
  ];
  document.querySelectorAll(".home-service-links a").forEach((link, index) => {
    const text = [...link.childNodes].find(node => node.nodeType === Node.TEXT_NODE && node.textContent.trim());
    if (!text || !description[index]) return;
    const body = document.createElement("span");
    body.className = "service-card-copy";
    const title = document.createElement("strong");
    title.textContent = text.textContent.trim();
    const detail = document.createElement("small");
    detail.textContent = description[index];
    detail.setAttribute("data-no-i18n", "");
    body.append(title, detail);
    text.replaceWith(body);
    if (index === 0) {
      const examples = document.createElement("span");
      examples.className = "desk-service-examples";
      examples.setAttribute("data-no-i18n", "");
      examples.innerHTML = [
        ["wifi", copy("Wi-Fi", "واي فاي")],
        ["printer", copy("Printing", "طباعة")],
        ["coffee", copy("Refreshments", "ضيافة")]
      ].map(([icon, label]) => '<span>' + NX.ic(icon) + label + '</span>').join("");
      body.append(examples);
    }
  });
  const previews=[
    '<div class="service-mini-request">'+NX.ic('coffee')+'<span>'+copy('A little help, right at your desk','مساعدة بسيطة، لحد مكتبك')+'</span><i>'+NX.ic('check')+'</i></div>',
    '<div class="service-mini-calendar">'+['M','T','W','T','F'].map((x,i)=>'<span class="'+(i===2?'chosen':'')+'"><small>'+x+'</small><b>'+String(i+6).padStart(2,'0')+'</b></span>').join('')+'</div>',
    '<div class="service-mini-team">'+['user','user','user'].map(x=>'<span>'+NX.ic(x)+'</span>').join('')+'<strong>'+copy('Room for your whole team','مساحة لكل فريقك')+'</strong></div>'
  ];
  document.querySelectorAll('.home-service-links a').forEach((link,i)=>{const visual=document.createElement('div');visual.className='service-preview';visual.setAttribute('aria-hidden','true');visual.innerHTML=previews[i];link.append(visual)});
  const services = document.querySelector(".home-service-links");
  if (services && "IntersectionObserver" in window) {
    const reveal = new IntersectionObserver(([entry]) => {
      if (!entry.isIntersecting) return;
      services.classList.add("services-entered");
      reveal.disconnect();
    }, { threshold: .2 });
    reveal.observe(services);
  }
  document.querySelectorAll("#homeOverview .overview-card").forEach(card => {
    const arrow = document.createElement("span");
    arrow.className = "overview-card-arrow";
    arrow.setAttribute("aria-hidden", "true");
    arrow.innerHTML = NX.ic("arrow-go");
    card.append(arrow);
  });
})();
