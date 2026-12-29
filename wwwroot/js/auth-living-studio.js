
/* Independent decorative walking visitors, not part of the account flow. */
(() => {
  document.addEventListener("DOMContentLoaded",()=>{
    if(document.body.dataset.authPage!=="register")return;
    const scene=document.querySelector("#scene.sr-scene"),camera=scene?.querySelector(".sp-camera");
    if(!scene||!camera)return;
    const reduced=window.matchMedia("(prefers-reduced-motion: reduce)"), ar=()=>document.documentElement.lang.startsWith("ar"), t=(en,arabic)=>ar()?arabic:en;
    const svg=document.createElementNS("http://www.w3.org/2000/svg","svg");svg.setAttribute("width","0");svg.setAttribute("height","0");svg.setAttribute("aria-hidden","true");svg.style.position="absolute";svg.style.pointerEvents="none";
    // Remove low-alpha halo from the generated sprite at display time only.
    svg.innerHTML='<defs><filter id="nexus-living-alpha" x="0%" y="0%" width="100%" height="100%" color-interpolation-filters="sRGB"><feComponentTransfer><feFuncA type="table" tableValues="0 0 0 0 .04 1 1 1"/></feComponentTransfer></filter></defs>';
    document.body.append(svg);
    const names=["corridor","member"];
    for(const name of names){const w=document.createElement("span");w.className="living-walker living-walker--"+name;w.setAttribute("aria-hidden","true");const f=document.createElement("span");f.className="living-figure";w.append(f);camera.append(w)}
    const toggle=document.createElement("button");toggle.type="button";toggle.className="living-motion-control";toggle.setAttribute("data-no-i18n","");scene.append(toggle);
    let paused=false;try{paused=sessionStorage.getItem("nx-living-people-paused")==="1"}catch{}
    function render(){const off=paused||reduced.matches;scene.classList.toggle("living-paused",off);toggle.hidden=reduced.matches;toggle.setAttribute("aria-pressed",String(off));toggle.setAttribute("aria-label",off?t("Resume moving people","تشغيل حركة الأشخاص"):t("Pause moving people","إيقاف حركة الأشخاص"));toggle.innerHTML=(off?'<svg viewBox="0 0 20 20" aria-hidden="true"><path d="m6 4 10 6-10 6z"/></svg>':'<svg viewBox="0 0 20 20" aria-hidden="true"><path d="M7 4v12M13 4v12"/></svg>')+'<span>'+ (off?t("Play people","تشغيل الأشخاص"):t("Pause people","إيقاف الأشخاص"))+'</span>';}
    toggle.addEventListener("click",()=>{paused=!paused;try{sessionStorage.setItem("nx-living-people-paused",paused?"1":"0")}catch{}render()});reduced.addEventListener("change",render);
    if("IntersectionObserver" in window)new IntersectionObserver(([entry])=>scene.classList.toggle("living-offscreen",!entry.isIntersecting),{threshold:.05}).observe(scene);
    document.addEventListener("visibilitychange",()=>scene.classList.toggle("living-offscreen",document.hidden));
    render();
  });
})();

