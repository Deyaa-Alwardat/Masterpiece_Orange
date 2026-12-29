
/* Register-only UX enhancement. Shared login.js owns form and account state.
   No asset replacements or changes to hotspot positions. */
(() => {
  const ar=()=>document.documentElement.lang.startsWith("ar"),t=(en,arabic)=>ar()?arabic:en;
  const map={
    user:{n:"01",detail:["Book spaces & experts","احجز المساحات والخبراء"]},
    expert:{n:"02",detail:["Offer consultations","قدّم الاستشارات"]},
    owner:{n:"03",detail:["List your workspace","اعرض مساحة العمل"]},
    company:{n:"04",detail:["Manage team bookings","أدر حجوزات الفريق"]}
  };
  document.addEventListener("DOMContentLoaded",()=>{
    if(document.body.dataset.authPage!=="register")return;
    const scene=document.querySelector("#scene"),camera=scene?.querySelector(".sp-camera"),stage=document.querySelector("#stage"),nav=document.querySelector("#orbitNav"),formRoot=document.querySelector("#authRoot");
    if(!camera||!stage||!nav||!formRoot)return;
    const label=scene.querySelector(".sp-scene-label"),status=stage.querySelector(".sp-status");
    const reduce=window.matchMedia("(prefers-reduced-motion: reduce)");
    scene.classList.add("sr-scene");
    const spotlight=document.createElement("span");spotlight.className="sr-spotlight";spotlight.setAttribute("aria-hidden","true");camera.insertBefore(spotlight,camera.querySelector(".sp-pin"));
    const state=document.createElement("span");state.className="sr-scene-state";state.setAttribute("data-no-i18n","");scene.append(state);
    const jump=document.createElement("button");jump.type="button";jump.className="sr-mobile-jump";jump.hidden=true;jump.setAttribute("data-no-i18n","");jump.textContent=t("Continue to your details ↓","تابع إلى بياناتك ↓");status.after(jump);
    jump.addEventListener("click",()=>{const anchor=formRoot.querySelector(".form-title");if(anchor){anchor.setAttribute("tabindex","-1");anchor.focus({preventScroll:true});anchor.scrollIntoView({behavior:reduce.matches?"instant":"smooth",block:"start"})}});
    let last="",lastFocus="",timer;
    function details(){nav.querySelectorAll(".pt[data-r]").forEach(button=>{const r=map[button.dataset.r];if(!r||button.querySelector(".sr-role-detail"))return;const item=document.createElement("span");item.className="sr-role-detail";item.setAttribute("data-no-i18n","");item.setAttribute("aria-hidden","true");item.textContent=t(...r.detail);button.append(item)})}
    function sceneState(first=false){
      details();
      const role=document.body.dataset.role, focused=camera.dataset.focus==="true",p=camera.querySelector('.sp-pin[data-r="'+role+'"]');
      const position=p?{x:p.style.getPropertyValue("--px"),y:p.style.getPropertyValue("--py")}:null;
      if(position){scene.style.setProperty("--sr-px",position.x);scene.style.setProperty("--sr-py",position.y)}
      label.textContent=focused&&map[role]?t("STUDIO / "+map[role].n,"الاستوديو / "+map[role].n):t("STUDIO / 4 ZONES","الاستوديو / 4 مناطق");
      state.textContent=focused?t("Focused zone","المنطقة المختارة"):t("Choose a zone","اختر المنطقة");
      const changed=role!==last||String(focused)!==lastFocus;
      if(changed&&!first&&!reduce.matches){
        scene.classList.remove("sr-change","sr-arrive");status.classList.remove("sr-transition");void scene.offsetWidth;
        if(focused)scene.classList.add("sr-change");status.classList.add("sr-transition");clearTimeout(timer);timer=setTimeout(()=>{scene.classList.remove("sr-change");status.classList.remove("sr-transition")},900);
      }
      last=role;lastFocus=String(focused);
      const active=formRoot.querySelector("[data-register-step]:not([hidden])");
      jump.hidden=!focused||Number(active?.dataset.registerStep)!==1;
    }
    new MutationObserver(()=>sceneState()).observe(document.body,{attributes:true,attributeFilter:["data-role"]});
    new MutationObserver(()=>sceneState()).observe(camera,{attributes:true,attributeFilter:["data-focus","style"]});
    new MutationObserver(details).observe(formRoot,{childList:true,subtree:true});
    document.addEventListener("nx:registration-step",e=>{requestAnimationFrame(()=>{sceneState();const n=Number(e.detail.step);const panel=formRoot.querySelector('[data-register-step="'+n+'"]');if(panel&&!panel.classList.contains("reg-email")&&!reduce.matches){panel.classList.remove("sr-step-arrive");void panel.offsetWidth;panel.classList.add("sr-step-arrive")}})});
    // Reuse the actual visible registration step, including the shorter member flow.
    const beacon=document.createElement("div");
    beacon.className="sr-beacon";
    beacon.setAttribute("aria-hidden","true");
    beacon.setAttribute("data-no-i18n","");
    scene.append(beacon);
    const heading=stage.querySelector(".sp-head h1"), hint=stage.querySelector(".sp-head p");
    const steps={
      details:[t("Find your place.","اختر مساحتك."),t("Select a room or choose your account type.","اختر غرفة أو حدّد نوع حسابك.")],
      security:[t("Protect your account.","احمِ حسابك."),t("Choose a password you only use for NEXUS.","اختر كلمة مرور تستخدمها فقط في نيكسس.")],
      documents:[t("Your credentials.","مستنداتك."),t("Add the documents required for your role.","أضف المستندات المطلوبة لنوع حسابك.")],
      email:[t("Verify your email.","أكّد بريدك الإلكتروني."),t("Use the six-digit code to finish registration.","استخدم الرمز المكوّن من ستة أرقام لإكمال التسجيل.")]
    };
    function updateStage(){
      const panel=formRoot.querySelector("[data-register-step]:not([hidden])");
      const key=panel?.classList.contains("reg-email")?"email":panel?.id==="regSecurity"?"security":panel?.id==="regS2"?"documents":"details";
      const [title,subtitle]=steps[key];
      stage.dataset.step=key;
      heading.textContent=title;
      hint.textContent=subtitle;
      beacon.replaceChildren();
      if(key==="details")return;
      const icon=key==="email"?formRoot.querySelector(".reg-otp-finger")?.cloneNode(true):null;
      const lens=document.createElement("span");
      if(icon){icon.removeAttribute("class");lens.append(icon)}
      else lens.innerHTML=window.NX.ic(key==="security"?"lock":"file");
      beacon.append(lens);
      const caption=document.createElement("strong");
      caption.textContent=title;
      beacon.append(caption);
    }
    document.addEventListener("nx:registration-step",updateStage);
    updateStage();
    sceneState(true);if(!reduce.matches){scene.classList.add("sr-arrive");setTimeout(()=>scene.classList.remove("sr-arrive"),920)}
  });
})();
