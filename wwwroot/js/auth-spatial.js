
/* Spatial illustration integration: use the same LoginScene interface consumed by login.js.
   No auth, verification or account state is stored here. */
(() => {
  const isAr = () => document.documentElement.lang.startsWith("ar");
  const t = (en, ar) => isAr() ? ar : en;
  const roles = {
    user: { number:"01", x:19, y:19, en:"Member", ar:"عضو", title:["A seat for your best work.","مساحة لأفضل أعمالك."], detail:["Book desks, rooms and experts.","احجز المكاتب والقاعات والخبراء."] },
    expert: { number:"02",x:46,y:40,en:"Expert",ar:"خبير",title:["Share your expertise.","شارك خبرتك."],detail:["Manage consultations and meet new clients.","أدر استشاراتك وتواصل مع عملاء جدد."] },
    owner: { number:"03",x:18,y:74,en:"Space owner",ar:"مالك مساحة",title:["Make your space work.","استثمر مساحتك."],detail:["List your workspace and manage bookings.","اعرض مساحتك وأدر الحجوزات."] },
    company: { number:"04",x:75,y:48,en:"Company",ar:"شركة",title:["Bring your team together.","اجمع فريقك."],detail:["Organize bookings and workdays for your team.","نظّم حجوزات فريقك وأيام عمله."] },
    admin: { number:"",en:"Admin",ar:"مدير النظام" }
  };
  function create(root, options) {
    const register = document.body.dataset.authPage === "register";
    const recovery = !!document.body.dataset.authFlow;
    const nav = document.getElementById("orbitNav");
    const stage = document.getElementById("stage");
    const camera = root.querySelector(".sp-camera");
    const reset = stage.querySelector(".sp-reset");
    const title = stage.querySelector(".sp-status-title");
    const desc = stage.querySelector(".sp-status-desc");
    const head = stage.querySelector(".sp-head");
    let role = options.roles[0], first = true, focused = false, locked = false;
    const text = pair => t(pair[0], pair[1]);
    const label = id => t(roles[id].en,roles[id].ar);
    head.querySelector(".sp-kicker").textContent=t("Your connected workspace","مساحة عملك المتكاملة");
    head.querySelector("h1").textContent=register?t("Explore your NEXUS studio.","استكشف استوديو نيكسس."):t("Room for what comes next.","مساحة لخطوتك القادمة.");
    head.querySelector("p").textContent=register?t("Choose a zone to discover the right account for you.","اختر المنطقة المناسبة لاكتشاف نوع الحساب الذي يناسبك."):t("Work where you want. Meet who you need.","اعمل حيث تريد، والتقِ بمن تحتاج.");
    root.querySelector(".sp-scene-label").textContent=register?t("STUDIO / 4 ZONES","الاستوديو / 4 مناطق"):t("STUDIO / 01","الاستوديو / 01");
    root.querySelector("img").alt=register?t("Illustration of a shared workplace with several zones","رسم توضيحي لمساحة عمل متعددة المناطق"):t("Illustration of a refined private workspace","رسم توضيحي لمكتب عمل خاص");
    stage.querySelector(".sp-credit").firstChild.textContent=t("Illustrative spatial render · Not a live 3D model · ","رسم توضيحي مكاني · ليس نموذجاً ثلاثي الأبعاد حياً · ");
    reset.textContent=t("↶ Overview","↶ نظرة عامة"); reset.hidden=!register;
    nav.replaceChildren();
    nav.setAttribute("role","radiogroup");
    nav.setAttribute("aria-label",t("Choose your account type","اختر نوع حسابك"));
    function pick(id){ if(locked)return; if(id===role){setRole(id,false);return;} options.onPick(id); }
    for(const id of options.roles){
      const button=document.createElement("button");button.type="button";button.className="pt";button.dataset.r=id;button.setAttribute("role","radio");button.setAttribute("aria-checked","false");button.setAttribute("aria-label",label(id));button.innerHTML='<span class="pt-dot" aria-hidden="true"></span><span class="pt-lbl"></span>';
      button.querySelector(".pt-dot").textContent=roles[id].number||"•";button.querySelector(".pt-lbl").textContent=label(id);button.addEventListener("click",()=>pick(id));nav.append(button);
      if(register&&id!=="admin"){
        const r=roles[id],pin=document.createElement("button");pin.type="button";pin.className="sp-pin";pin.dataset.r=id;pin.setAttribute("aria-pressed","false");pin.setAttribute("aria-label",t("Choose "+r.en,"اختر "+r.ar));pin.style.setProperty("--px",r.x+"%");pin.style.setProperty("--py",r.y+"%");pin.innerHTML="<b aria-hidden='true'>"+r.number+"</b><span></span>";pin.querySelector("span").textContent=label(id);pin.addEventListener("click",()=>pick(id));camera.append(pin);
      }
    }
    nav.addEventListener("keydown",e=>{
      if(locked)return; const delta={ArrowRight:1,ArrowDown:1,ArrowLeft:-1,ArrowUp:-1}[e.key];
      if(delta===undefined&&e.key!=="Home"&&e.key!=="End")return;
      e.preventDefault(); const next=e.key==="Home"?0:e.key==="End"?options.roles.length-1:(options.roles.indexOf(role)+delta+options.roles.length)%options.roles.length;const id=options.roles[next];pick(id);nav.querySelector('[data-r="'+id+'"]').focus({preventScroll:true});
    });
    function overview(){focused=false;camera.dataset.focus="false";camera.style.setProperty("--sp-scale",1);camera.style.setProperty("--sp-origin","50% 50%");}
    reset.addEventListener("click",overview);
    function setRole(id, preserveFirst=true){
      if(!roles[id])return;role=id;
      nav.querySelectorAll(".pt").forEach(b=>{const on=b.dataset.r===role;b.classList.toggle("on",on);b.setAttribute("aria-checked",String(on));b.tabIndex=on?0:-1;});
      camera.querySelectorAll(".sp-pin").forEach(b=>{const on=b.dataset.r===role;b.setAttribute("aria-pressed",String(on));});
      if(register&&roles[role].title){title.textContent=text(roles[role].title);desc.textContent=text(roles[role].detail);
        if(!(first&&preserveFirst)&&!window.matchMedia("(prefers-reduced-motion: reduce)").matches){
          focused=true;camera.dataset.focus="true";camera.style.setProperty("--sp-origin",roles[role].x+"% "+roles[role].y+"%");camera.style.setProperty("--sp-scale",1.20);
        }
      }else if(register){title.textContent=t("Find your place.","اعثر على مكانك.");desc.textContent=t("Select an account type to continue.","اختر نوع الحساب للمتابعة.");overview();}
      else {title.textContent=t("Workspace · Expertise · Community","مساحة عمل · خبرة · مجتمع");desc.textContent=t("Everything your workday needs, in one place.","كل ما تحتاجه ليوم عملك، في مكان واحد.");}
      first=false;
    }
    document.addEventListener("nx:registration-step",e=>{
      const newLocked=Number(e.detail.step)!==1;locked=newLocked;camera.querySelectorAll(".sp-pin").forEach(b=>b.disabled=newLocked);
      if(locked&&register)reset.hidden=false;
    });
    if(register){
      const header=document.querySelector(".register-header");
      if(header){const tools=document.createElement("div");tools.className="register-utilities";const home=header.querySelector(".register-home");if(home){const span=home.querySelector("span");if(span)span.textContent=t("Back to home","العودة للرئيسية");tools.append(home);}["langBtn","themeBtn"].forEach(id=>{const b=document.getElementById(id);if(b)tools.append(b);});header.append(tools);const brand=header.querySelector(".register-brand");const image=brand?.querySelector("img");if(image&&window.NX.LOGO)image.outerHTML=window.NX.LOGO;}
    }
    if(recovery){nav.hidden=true;}
    root.classList.add("ready");
    return {setRole,surge(){ /* Auth owns success feedback. */ }};
  }
  (window.NX=window.NX||{}).LoginScene={create};
})();


