/* Role selection uses login.js's existing contract. The scene never reads input values. */
(() => {
  const NX = window.NX;
  const $ = s => document.querySelector(s);
  const rtl = document.documentElement.dir === "rtl";
  const t = (en, ar) => rtl ? ar : en;
  const copy = {
    user: [t("Member","عضو"),t("A desk for your day.","مكتبك لهذا اليوم."),t("Book a workspace or meet an expert.","احجز مساحة عمل أو موعدًا مع خبير.")],
    expert: [t("Expert","خبير"),t("Your next consultation.","استشارتك القادمة."),t("Meet clients and manage your availability.","قابل عملاءك ونظّم مواعيدك.")],
    owner: [t("Space owner","مالك مساحة"),t("Your space at a glance.","مساحتك في لمحة."),t("Manage rooms, desks and reservations.","أدر القاعات والمكاتب والحجوزات.")],
    company: [t("Company","شركة"),t("A room for the team.","مساحة تجمع فريقك."),t("Plan meetings and book for your team.","خطّط للاجتماعات واحجز لفريقك.")],
    admin: [t("Admin","مدير"),t("Platform operations.","إدارة المنصة."),t("Review activity and manage access.","راجع النشاط وأدر صلاحيات الوصول.")]
  };
  NX.LoginScene = {create(scene, options) {
    const nav = $("#orbitNav"), art = $("#art"), card = $("#authCard"), motion = $("#motion");
    const reduced = matchMedia("(prefers-reduced-motion: reduce)");
    const state = {paused:false};
    let room, index=0;
    const roles = options.roles;
    const dust=document.createElement("div");
    dust.className="projector-dust";
    dust.setAttribute("aria-hidden","true");
    for (let i=0;i<24;i++) {
      const particle=document.createElement("i");
      particle.style.setProperty("--x", (7+(i*37)%86)+"%");
      particle.style.setProperty("--delay", -(i*1.21%5)+"s");
      dust.append(particle);
    }
    art.prepend(dust);
    nav.setAttribute("role","radiogroup");
    nav.setAttribute("aria-labelledby","sceneCap");
    for (const id of roles) {
      const button = document.createElement("button");
      button.type="button";
      button.dataset.r=id;
      button.setAttribute("role","radio");
      button.innerHTML=options.icons[id];
      const label = document.createElement("span");
      label.textContent = copy[id][0];
      button.append(label);
      button.onclick=()=>options.onPick(id);
      nav.append(button);
    }
    nav.onkeydown = e => {
      const move = {ArrowLeft:rtl?1:-1,ArrowRight:rtl?-1:1,ArrowUp:-1,ArrowDown:1}[e.key];
      const next=e.key==="Home"?0:e.key==="End"?roles.length-1:(index+move+roles.length)%roles.length;
      if (!Number.isInteger(next)) return;
      e.preventDefault();
      options.onPick(roles[next]);
      nav.children[next].focus();
    };
    function light() {
      const el=card.contains(document.activeElement) ? document.activeElement : null;
      const target = el?.closest(".fl,.login-role-selector") || el;
      const panel=card.getBoundingClientRect(), r=target?.getBoundingClientRect();
      const dy=r ? r.y+r.height*.5-panel.y : panel.height*.32;
      card.style.setProperty("--focus",dy+"px");
      const svg=$("#trace");
      if (!svg.clientWidth) return;
      const base=svg.getBoundingClientRect(), a=art.getBoundingClientRect();
      const x=a.left+a.width*.72-base.left, y=a.top+a.height*.54-base.top;
      const end=panel.left-base.left, dest=panel.top-base.top+dy, mid=(x+end)*.5;
      const path="M"+x+" "+y+" C"+mid+" "+y+" "+mid+" "+dest+" "+end+" "+dest;
      $("#flow").setAttribute("d",path);
      $("#signal").setAttribute("d",path);
      svg.classList.toggle("focused",!!r);
    }
    function pulse() {
      if(state.paused || reduced.matches) return;
      room?.pulse();
      $("#signal").getAnimations().forEach(a=>a.cancel());
      $("#signal").animate([{strokeDashoffset:100,opacity:0},{opacity:1,offset:.55},{strokeDashoffset:0,opacity:0}],550);
    }
    function setRole(id) {
      index=roles.indexOf(id);
      for(const b of nav.children) {
        const on=b.dataset.r===id;
        b.setAttribute("aria-checked",String(on)); b.tabIndex=on?0:-1;
      }
      $("#caption h1").textContent=copy[id][1];
      $("#caption p").textContent=copy[id][2];
      room?.change(index);
      requestAnimationFrame(light);
      if (!state.paused && !reduced.matches) {
        $("#shine").animate([{transform:"translateX(-110%)"},{transform:"translateX(110%)"}],850);
      }
    }
    function tools(){
      motion.hidden=reduced.matches;
      motion.textContent=state.paused?"▷":"Ⅱ";
      motion.setAttribute("aria-label",state.paused?t("Play motion","تشغيل الحركة"):t("Pause motion","إيقاف الحركة"));
      document.body.classList.toggle("paused",state.paused);
      room?.wake();
    }
    motion.onclick=()=>{state.paused=!state.paused;tools()};
    reduced.addEventListener("change",tools);
    tools();
    $("#swipe").textContent=t("Drag to rotate","اسحب للتدوير");
    for(const [key,en,ar] of [["closer","Zoom in","تكبير"],["further","Zoom out","تصغير"],["orbitReset","Reset camera","إعادة ضبط الكاميرا"],["art canvas","3D workspace. Use arrow keys to rotate.","مساحة عمل ثلاثية الأبعاد. حرّك بالأسهم."]]){
      $("#"+key).setAttribute("aria-label",t(en,ar));
    }
    card.addEventListener("focusin",()=>{light();pulse()});
    card.addEventListener("focusout",()=>requestAnimationFrame(light));
    card.addEventListener("input",pulse);
    new ResizeObserver(light).observe(card);
    window.addEventListener("resize",light);
    new MutationObserver(()=>room?.wake()).observe(document.documentElement,{attributes:true,attributeFilter:["data-theme"]});
    const fallback=()=>{art.classList.add("no-gl");$("#art canvas").tabIndex=-1;};
    $("#art canvas").addEventListener("webglcontextlost",fallback);
    requestAnimationFrame(()=>{
      try {
        room=NX.mountLoginRoom(art,state);
        if (!room) return fallback();
        room.change(index);
      } catch {fallback()}
    });
    return {setRole,surge:pulse};
  }};
})();
