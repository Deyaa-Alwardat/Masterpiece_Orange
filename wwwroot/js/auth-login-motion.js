
/* Login-only illustration motion; all interaction stays decorative. */
(() => {
  const ar = () => document.documentElement.lang.startsWith("ar");
  const t = (en, arabic) => ar() ? arabic : en;
  const roles = {
    user:{num:"01",x:0,y:0,scale:1.055,glow:"45% 48%",name:["Workspace · Expertise · Community","مساحة عمل · خبرة · مجتمع"],desc:["Everything your workday needs, in one place.","كل ما تحتاجه ليوم عملك، في مكان واحد."]},
    expert:{num:"02",x:2.2,y:1.2,scale:1.125,glow:"40% 44%",name:["Your expertise, your next opportunity.","خبرتك، فرصتك القادمة."],desc:["Manage consultations and meet new clients.","أدر استشاراتك وتواصل مع عملاء جدد."]},
    owner:{num:"03",x:-2.5,y:1.4,scale:1.12,glow:"68% 38%",name:["Make your space work.","استثمر مساحتك."],desc:["Manage workspaces, bookings and your business.","أدر مساحات العمل والحجوزات وأعمالك."]},
    company:{num:"04",x:-1.8,y:-1.8,scale:1.13,glow:"70% 60%",name:["A better workday for your team.","يوم عمل أفضل لفريقك."],desc:["Coordinate spaces and bookings in one place.","نسّق المساحات والحجوزات في مكان واحد."]},
    admin:{num:"05",x:0,y:0,scale:1.035,glow:"50% 45%",name:["Keep the network moving.","حافظ على سير المنصة."],desc:["Secure access for authorized NEXUS staff.","وصول آمن لموظفي نيكسس المخوّلين."]}
  };
  document.addEventListener("DOMContentLoaded",()=>{
    if(document.body.dataset.authPage!=="login"||document.body.dataset.authFlow)return;
    const scene=document.querySelector("#scene"), camera=scene?.querySelector(".sp-camera"), stage=document.querySelector("#stage");
    if(!camera||!stage)return;
    const status=stage.querySelector(".sp-status"), label=scene.querySelector(".sp-scene-label"),
          title=stage.querySelector(".sp-status-title"), desc=stage.querySelector(".sp-status-desc");
    const media=window.matchMedia("(prefers-reduced-motion: reduce)");
    const hover=window.matchMedia("(hover: hover) and (pointer: fine)");
    scene.classList.add("lm-scene");
    for(const name of ["lm-light","lm-sweep"]){const el=document.createElement("span");el.className=name;el.setAttribute("aria-hidden","true");scene.append(el);}
    const toggle=document.createElement("button");toggle.type="button";toggle.className="lm-motion-control";toggle.setAttribute("data-no-i18n","");scene.append(toggle);
    const getPref=()=>{try{return sessionStorage.getItem("nx-login-motion-paused")==="1"}catch{return false}};
    let paused=getPref(), last="", timer, raf=0, pointer={x:0,y:0};
    const effectivePause=()=>paused||media.matches;
    function icon(play){return play?'<svg viewBox="0 0 20 20" aria-hidden="true"><path d="m6 4 10 6-10 6z"/></svg>':'<svg viewBox="0 0 20 20" aria-hidden="true"><path d="M7 4v12M13 4v12"/></svg>'}
    function paintPause(){
      const p=effectivePause();scene.classList.toggle("lm-paused",p);toggle.hidden=media.matches;
      toggle.innerHTML=icon(p)+'<span>'+ (p?t("Play motion","تشغيل الحركة"):t("Pause motion","إيقاف الحركة"))+'</span>';
      toggle.setAttribute("aria-pressed",String(p));toggle.setAttribute("aria-label",p?t("Play office animation","تشغيل حركة المكتب"):t("Pause office animation","إيقاف حركة المكتب"));
      if(p)resetPointer();
    }
    function resetPointer(){scene.classList.remove("lm-hover");scene.style.setProperty("--lm-pointer-x","0px");scene.style.setProperty("--lm-pointer-y","0px");}
    function changeRole(first){
      const r=roles[document.body.dataset.role]||roles.user,id=document.body.dataset.role||"user";
      if(id===last&&!first)return;last=id;
      scene.style.setProperty("--lm-x",r.x+"%");scene.style.setProperty("--lm-y",r.y+"%");scene.style.setProperty("--lm-scale",r.scale);
      const [x,y]=r.glow.split(" ");scene.style.setProperty("--lm-glow-x",x);scene.style.setProperty("--lm-glow-y",y);
      label.textContent=t("STUDIO / "+r.num,"الاستوديو / "+r.num);
      title.textContent=t(...r.name);desc.textContent=t(...r.desc);
      if(!first&&!effectivePause()){scene.classList.remove("lm-enter","lm-change");status.classList.remove("lm-caption-animate");void scene.offsetWidth;scene.classList.add("lm-change");status.classList.add("lm-caption-animate");clearTimeout(timer);timer=setTimeout(()=>{scene.classList.remove("lm-change");status.classList.remove("lm-caption-animate")},1050)}
    }
    toggle.addEventListener("click",()=>{paused=!paused;try{sessionStorage.setItem("nx-login-motion-paused",paused?"1":"0")}catch{}paintPause()});
    media.addEventListener("change",paintPause);
    scene.addEventListener("pointermove",e=>{
      if(effectivePause()||!hover.matches||e.pointerType==="touch")return;
      const rect=scene.getBoundingClientRect();pointer={x:Math.max(-1,Math.min(1,(e.clientX-rect.left)/rect.width*2-1)),y:Math.max(-1,Math.min(1,(e.clientY-rect.top)/rect.height*2-1))};
      if(raf)return;raf=requestAnimationFrame(()=>{raf=0;scene.classList.add("lm-hover");scene.style.setProperty("--lm-pointer-x",(pointer.x*7).toFixed(1)+"px");scene.style.setProperty("--lm-pointer-y",(pointer.y*5).toFixed(1)+"px");scene.style.setProperty("--lm-glow-x",((pointer.x+1)*50).toFixed(1)+"%");scene.style.setProperty("--lm-glow-y",((pointer.y+1)*50).toFixed(1)+"%")});
    });
    scene.addEventListener("pointerleave",()=>{if(raf){cancelAnimationFrame(raf);raf=0}resetPointer()});
    new MutationObserver(()=>changeRole(false)).observe(document.body,{attributes:true,attributeFilter:["data-role"]});
    paintPause();changeRole(true);
    if(!effectivePause()){scene.classList.add("lm-enter");setTimeout(()=>scene.classList.remove("lm-enter"),990)}
  });
})();

