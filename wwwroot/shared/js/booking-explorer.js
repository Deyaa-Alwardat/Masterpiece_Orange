/* NEXUS spatial booking studio. All previews are generated from real inventory
   or owner-saved coordinates; they are illustrations, not photos or a building scan. */
(() => {
  "use strict";
  const NX=window.NX, ar=()=>document.documentElement.lang==="ar", t=(en,arabic)=>ar()?arabic:en;
  const el=(tag,cls,content)=>{const n=document.createElement(tag);if(cls)n.className=cls;if(content!=null)n.textContent=content;return n;};
  const button=(cls,label)=>{const b=el("button",cls,label);b.type="button";return b;};
  const allUnits=(d,r)=>[...d,...r];
  const coord=p=>Array.isArray(p)&&p.length===2&&p.every(v=>typeof v==="number"&&Number.isFinite(v)&&v>=0&&v<=1);
  function savedLayout(raw){
    if(!raw||!(raw.configured??raw.Configured))return null;
    const w=Number(raw.w??raw.W),d=Number(raw.d??raw.D);
    if(!Number.isFinite(w)||w<=0||!Number.isFinite(d)||d<=0)return null;
    return {w,d,plan:raw.plan??raw.Plan??"",desks:raw.desks??raw.Desks??{},rooms:raw.rooms??raw.Rooms??{}};
  }
  const hasPosition=(layout,u)=>!!layout&&coord((u.type?layout.rooms:layout.desks)[u.id]);
  const ordered=units=>[...units].sort((a,b)=>Number(a.sqlId)-Number(b.sqlId)||String(a.id).localeCompare(String(b.id),"en",{numeric:true}));
  function mount(host,options){
    const wrap=el("section","bx-explorer bx-studio");wrap.setAttribute("aria-label",t("Interactive 3D booking explorer","مستكشف الحجز التفاعلي ثلاثي الأبعاد"));wrap.setAttribute("data-no-i18n","");
    host.before(wrap);
    const heading=el("header","bx-heading"),copy=el("div","bx-heading-copy"),source=el("span","bx-source");
    copy.append(el("span","bx-kicker",t("NEXUS / SPACE EXPLORER","NEXUS / مستكشف المساحة")),el("h3","bx-title",t("Find your perfect spot","اعثر على مكانك المثالي")),el("p","bx-subtitle",t("Choose a point or preview to explore the space before booking.","اختر نقطة أو معاينة لاستكشاف المساحة قبل الحجز.")));
    heading.append(copy,source);wrap.append(heading);
    const toolbar=el("div","bx-toolbar"),views=el("div","bx-view-tabs");views.setAttribute("role","group");views.setAttribute("aria-label",t("Choose 3D view","اختر طريقة العرض"));
    const mapView=button("bx-tab",t("◇  3D floor","◇  مخطط ثلاثي الأبعاد")),walkView=button("bx-tab",t("↗  Walk inside","↗  تجوّل بالداخل"));views.append(mapView,walkView);
    const switcher=el("div","bx-switcher");switcher.setAttribute("role","group");switcher.setAttribute("aria-label",t("Floor layout mode","نوع المخطط"));
    const automatic=button("bx-tab",t("Inventory layout","مخطط الوحدات")),saved=button("bx-tab",t("Owner floor plan","مخطط المالك"));switcher.append(automatic,saved);toolbar.append(views,switcher);wrap.append(toolbar);
    const stats=el("div","bx-stats");stats.setAttribute("aria-label",t("Inventory overview","نظرة عامة على الوحدات"));wrap.append(stats);
    const studio=el("div","bx-studio-grid"),visual=el("div","bx-visual"),stage=el("div","bx-stage"),markers=el("div","bx-markers");
    host.classList.add("bx-canvas");stage.append(host,markers);visual.append(stage);
    const stripHeader=el("div","bx-strip-heading"),stripTitle=el("strong",null,t("Explore the units","استكشف الوحدات")),stripCount=el("span","bx-strip-count"),stripNav=el("div","bx-strip-nav");
    const prev=button("bx-strip-arrow","‹"),next=button("bx-strip-arrow","›");
    prev.setAttribute("aria-label",t("Previous unit previews","المعاينات السابقة"));next.setAttribute("aria-label",t("Next unit previews","المعاينات التالية"));
    stripNav.append(prev,next);stripHeader.append(stripTitle,stripCount,stripNav);if((document.body.dataset.cardRole==="user"||document.body.dataset.serverPage==="company-booking")){stripTitle.textContent=t("Choose a desk or room","\u0627\u062e\u062a\u0631 \u0645\u0643\u062a\u0628\u0627\u064b \u0623\u0648 \u063a\u0631\u0641\u0629");}
    const strip=el("div","bx-thumbnail-strip");strip.setAttribute("role","group");strip.setAttribute("aria-label",t("Unit previews","معاينات الوحدات"));visual.append(stripHeader,strip);
    const details=el("aside","bx-details"),announcement=el("span","bx-live"),guide=el("p","bx-guide"),disclosure=el("p","bx-disclosure");
    details.setAttribute("role","region");details.setAttribute("aria-label",t("Inspected unit details","تفاصيل الوحدة قيد المعاينة"));announcement.setAttribute("role","status");announcement.setAttribute("aria-live","polite");announcement.setAttribute("aria-atomic","true");
    studio.append(visual,details);wrap.append(studio,announcement,guide,disclosure);
    let desks=ordered(options.desks||[]),rooms=ordered(options.rooms||[]),picked=options.picked||[],verified=options.verified!==false,inspected=options.inspected||picked.at(-1)||null;
    const layout=savedLayout(options.layout),placedCount=()=>allUnits(desks,rooms).filter(u=>hasPosition(layout,u)).length,complete=()=>allUnits(desks,rooms).length>0&&placedCount()===allUnits(desks,rooms).length;
    let mode=(options.mode==="saved"&&placedCount()||options.mode!=="automatic"&&complete())?"saved":"automatic";
    let map=null,walk=null,model=null,view=options.view==="walk"?"walk":"map",camera=options.camera||null,anchors=[],markNodes=new Map(),thumbNodes=new Map(),thumbObserver=null,thumbCache=new Map(),disposed=false;
    const seen=()=>allUnits(desks,rooms),unitById=id=>seen().find(u=>u.id===id),kindOf=u=>u.type?"room":"desk";
    const displayed=()=>mode==="saved"?seen().filter(u=>hasPosition(layout,u)):seen(); const stripUnits=()=>{const units=displayed(),groups=[units.filter(u=>!u.type),units.filter(u=>u.type==="private"),units.filter(u=>u.type==="team"),units.filter(u=>u.type&&u.type!=="private"&&u.type!=="team")],result=[];for(let i=0;i<Math.max(0,...groups.map(g=>g.length));i++)for(const g of groups)if(g[i])result.push(g[i]);return result;};
    const stateFor=u=>!verified||u.busy||u.blocked?"unavailable":picked.includes(u.id)?"selected":"available";
    const statusFor=u=>!verified?t("Check availability","تحقق من التوفر"):u.blocked?t("Blocked","محجوبة"):u.busy?t("Unavailable","غير متاحة"):picked.includes(u.id)?t("Selected","مختارة"):t("Available","متاحة");
    const nameFor=u=>u.name||u.label||(u.type?u.id:t("Desk ","مكتب ")+String(u.id).replace(/^D/i,""));
    const typeFor=u=>u.type==="team"?t("Meeting room","غرفة اجتماعات"):u.type==="private"?t("Private room","غرفة خاصة"):t("Desk","مكتب");
    const rateFor=u=>{const raw=options.durationType==="hourly"?u.hourlyPrice:u.price,price=Number(raw);return raw!=null&&raw!==""&&Number.isFinite(price)&&price>=0?new Intl.NumberFormat(ar()?"ar-JO-u-nu-latn":"en-JO",{minimumFractionDigits:2,maximumFractionDigits:2}).format(price)+" JOD":"–";};
    const period=()=>options.durationType==="hourly"?t("/ hour","/ ساعة"):t("/ day","/ يوم");
    const statusChip=u=>{const s=el("span","bx-status",statusFor(u));s.dataset.state=stateFor(u);return s;};
    function ensureInspected(){
      const units=displayed();if(!units.some(u=>u.id===inspected))inspected=units.find(u=>picked.includes(u.id))?.id||units.find(u=>!u.busy&&!u.blocked)?.id||units[0]?.id||null;
    }
    function chooseUnit(id){
      const u=unitById(id);if(!u||!verified||u.busy||u.blocked)return;
      if(options.singleRoom&&u.type&&picked.includes(id))return;
      // Selection, limits and checkout stay on the pre-existing server-backed route.
      options.onPick?.(id,kindOf(u));
    }
    function actionFor(u){
      const selected=picked.includes(u.id),b=button("bx-primary",!verified?t("Check schedule first","تحقق من الموعد أولاً"):u.busy||u.blocked?t("Not bookable now","غير متاحة للحجز الآن"):selected?(options.singleRoom&&u.type?t("Room selected ✓","الغرفة مختارة ✓"):t("Remove selection −","إلغاء الاختيار −")):t("Select this "+(u.type?"room":"desk")+"  →",u.type?"اختر هذه الغرفة ←":"اختر هذا المكتب ←"));
      b.disabled=!verified||!!u.busy||!!u.blocked||!!(options.singleRoom&&u.type&&selected);b.addEventListener("click",()=>chooseUnit(u.id));return b;
    }
    function statsRefresh(){
      const counts=[seen().length,verified?seen().filter(u=>!u.busy&&!u.blocked).length:null,picked.length];
      if((document.body.dataset.cardRole==="user"||document.body.dataset.serverPage==="company-booking")){
        const labels=[["available",t("Available","متاح")],["selected",t("Selected","مختار")],["unavailable",t("Unavailable","غير متاح")]];
        stats.replaceChildren(...labels.map(([state,label])=>{const ch=el("div","bx-stat");ch.dataset.state=state;const count=verified?seen().filter(u=>stateFor(u)===state).length:null;ch.append(el("span","bx-stat-dot"),el("b",null,count==null?"-":String(count)),el("span",null,label));return ch;}));
        return;
      }
      stats.replaceChildren(...[[t("Units listed","الوحدات المدرجة"),counts[0],"neutral"],[t("Available","المتاحة"),counts[1],"available"],[t("Selected","المختارة"),counts[2],"selected"]].map(([label,count,state])=>{const ch=el("div","bx-stat");ch.dataset.state=state;ch.append(el("span","bx-stat-dot"),el("b",null,count==null?"–":String(count)),el("span",null,label));return ch;}));
    }
    function previewFor(id,size="small"){
      const key=id+"|"+size+"|"+(document.documentElement.dataset.theme||"dark");
      if(thumbCache.has(key))return thumbCache.get(key);
      let src=null;try{src=model?.renderUnitPreview?.(id,size==="large"?520:192,size==="large"?340:122)||null;}catch(e){console.warn("Unit close-up unavailable",e);}
      if(src){if(thumbCache.size>=42)thumbCache.delete(thumbCache.keys().next().value);thumbCache.set(key,src);}
      return src;
    }
    function imageFor(u,size){
      const frame=el("div","bx-model-image");const src=previewFor(u.id,size);
      if(src){const img=el("img");img.src=src;img.alt=t("Illustrative 3D model of ","نموذج ثلاثي الأبعاد توضيحي لـ ")+nameFor(u);img.decoding="async";frame.append(img);}
      else{const fallback=el("span","bx-model-fallback",u.type?"◇":"▤");fallback.setAttribute("aria-label",t("Model preview unavailable","المعاينة غير متاحة"));frame.append(fallback);}
      return frame;
    }
    function paintThumbnail(id){
      const b=thumbNodes.get(id),u=unitById(id);if(!b||!u||b.dataset.rendered==="true")return;
      b.firstChild.replaceWith(imageFor(u,"small"));b.dataset.rendered="true";
    }
    function updateStrip(){
      const units=displayed();stripCount.textContent=units.length?t(units.length+" units",units.length+" وحدة"):"";
      for(const u of units){
        const b=thumbNodes.get(u.id);if(!b)continue;
        b.dataset.state=stateFor(u);b.dataset.inspected=String(u.id===inspected);b.setAttribute("aria-pressed",String(u.id===inspected));b.setAttribute("aria-label",t("Inspect ","معاينة ")+nameFor(u)+" · "+statusFor(u));
        b.lastChild.lastChild.textContent=statusFor(u);
      }
    }
    function rebuildStrip(){
      thumbObserver?.disconnect();thumbNodes.clear();strip.replaceChildren();
      const units=stripUnits();stripHeader.hidden=strip.hidden=!units.length;
      for(const u of units){
        const b=button("bx-thumbnail",""),placeholder=el("div","bx-model-image"),caption=el("div","bx-thumb-caption"),name=el("strong",null,nameFor(u)),status=el("span","bx-thumb-status");name.dir="auto";caption.append(name,status);
        b.dataset.unitId=u.id;b.dataset.rendered="false";b.append(placeholder,caption);b.addEventListener("click",()=>inspect(u.id,b));b.addEventListener("focus",()=>paintThumbnail(u.id));strip.append(b);thumbNodes.set(u.id,b);
      }
      updateStrip();
      // Only on-screen previews are drawn, and full images are generated on demand.
      if("IntersectionObserver" in window){
        thumbObserver=new IntersectionObserver(entries=>{for(const entry of entries)if(entry.isIntersecting){paintThumbnail(entry.target.dataset.unitId);thumbObserver?.unobserve(entry.target);}}, {root:strip,rootMargin:"0px 80px",threshold:.01});
        thumbNodes.forEach(b=>thumbObserver.observe(b));
      }else units.slice(0,12).forEach(u=>paintThumbnail(u.id));
      const active=thumbNodes.get(inspected);if(active)paintThumbnail(inspected);
    }
    function moveStrip(direction){
      const items=stripUnits(),index=items.findIndex(u=>u.id===inspected);if(!items.length)return;
      const target=items[(index+direction+items.length)%items.length],b=thumbNodes.get(target.id);inspect(target.id,b);b?.focus({preventScroll:true});
      b?.scrollIntoView({block:"nearest",inline:"nearest",behavior:"instant"});
    }
    prev.addEventListener("click",()=>moveStrip(-1));next.addEventListener("click",()=>moveStrip(1));
    strip.addEventListener("keydown",e=>{if(e.key==="ArrowLeft"||e.key==="ArrowRight"){e.preventDefault();moveStrip((e.key==="ArrowRight"?1:-1)*(ar()?-1:1));}});
    function reflectDetails(){
      statsRefresh();updateStrip();
      const u=unitById(inspected);details.replaceChildren();
      if(!u){announcement.textContent="";details.append(el("div","bx-detail-empty-icon","⌖"),el("div","bx-detail-copy"));details.lastChild.append(el("div","bx-detail-title",t("Inspect a desk or room","تحقق من مكتب أو غرفة")),el("p","bx-helper",t("Choose a point on the floor or a unit preview.","اختر نقطة على المخطط أو معاينة وحدة.")));return;}
      const spoken=nameFor(u)+" · "+statusFor(u)+" · "+rateFor(u)+" "+period();if(announcement.textContent!==spoken)announcement.textContent=spoken;
      const art=imageFor(u,"large"),badge=el("span","bx-preview-badge",t("MODEL CLOSE-UP","معاينة النموذج"));art.append(badge);
      const info=el("div","bx-inspector-info"),eyebrow=el("span","bx-inspector-eyebrow",typeFor(u)),title=el("strong","bx-inspector-title",nameFor(u));title.dir="auto";
      const headingRow=el("div","bx-inspector-heading");headingRow.append(eyebrow,title,statusChip(u));
      const facts=el("div","bx-inspector-facts"),cap=el("div"),price=el("div"),capLabel=el("span",null,t("Capacity","السعة")),rateLabel=el("span",null,t("Rate","السعر"));
      cap.append(capLabel,el("strong",null,String(u.capacity??1)+" "+((u.capacity??1)===1?t("person","شخص"):t("people","أشخاص"))));
      const rate=el("div","bx-price");rate.append(el("strong",null,rateFor(u)),el("span",null,period()));price.append(rateLabel,rate);facts.append(cap,price);
      const helper=el("p","bx-helper",verified?t("Available units match your checked schedule. Final pricing is confirmed during review.","الوحدات المتاحة حسب موعدك. يتم تأكيد السعر النهائي في المراجعة."):t("Apply your schedule changes before choosing a unit.","طبّق تغييرات الموعد قبل اختيار الوحدة."));
      info.append(headingRow,facts,actionFor(u),helper);details.append(art,info);
    }
    function inspect(id,anchor=null){
      if(!unitById(id)||!displayed().some(u=>u.id===id))return;
      inspected=id;options.onInspect?.(id);map?.setInspected?.(id);walk?.setInspected?.(id);paintThumbnail(id);reflectDetails();
      const b=thumbNodes.get(id);
      if(b&&anchor!==b){const sr=strip.getBoundingClientRect(),br=b.getBoundingClientRect();if(br.left<sr.left||br.right>sr.right)strip.scrollBy({left:br.left<sr.left?br.left-sr.left:br.right-sr.right,behavior:"instant"});}
    }
    function anchorsChanged(nextAnchors){
      if(disposed)return;anchors=nextAnchors||[];
      if(view!=="map")return;
      const shown=new Set(),occupied=[],W=stage.clientWidth||1,H=stage.clientHeight||1;
      for(const a of [...anchors].sort((a,b)=>Number(b.id===inspected)-Number(a.id===inspected)||Number(picked.includes(b.id))-Number(picked.includes(a.id))||a.depth-b.depth)){
        const u=unitById(a.id);if(!u||a.x*W<13||(1-a.x)*W<13||a.y*H<13||(1-a.y)*H<13||occupied.some(q=>Math.hypot((a.x-q.x)*W,(a.y-q.y)*H)<24))continue;
        occupied.push(a);shown.add(a.id);let b=markNodes.get(a.id);
        if(!b){b=button("bx-marker","");b.dataset.unitId=a.id;b.addEventListener("click",()=>{const current=unitById(a.id);if(options.removeSelectedMarker&&current&&stateFor(current)==="selected"&&!(options.singleRoom&&current.type)){chooseUnit(a.id);return;}inspect(a.id,b);});markNodes.set(a.id,b);markers.append(b);}
        b.hidden=false;b.style.left=(a.x*100)+"%";b.style.top=(a.y*100)+"%";b.dataset.state=stateFor(u);b.dataset.inspected=String(a.id===inspected);b.title=nameFor(u)+" · "+statusFor(u);b.setAttribute("aria-label",t("Inspect ","تفاصيل ")+b.title);b.setAttribute("aria-pressed",String(a.id===inspected));const removable=!!options.removeSelectedMarker&&stateFor(u)==="selected"&&!(options.singleRoom&&u.type);b.dataset.removable=String(removable);if(removable){b.title=t("Remove ","\u0625\u0632\u0627\u0644\u0629 ")+nameFor(u);b.setAttribute("aria-label",b.title);}
      }
      for(const [id,b] of markNodes)b.hidden=!shown.has(id);
    }
    function mapArgs(){
      let ds=desks,rs=rooms;
      if(mode==="saved"){ds=desks.filter(u=>hasPosition(layout,u));rs=rooms.filter(u=>hasPosition(layout,u));}
      if(!verified){ds=ds.map(u=>({...u,busy:true}));rs=rs.map(u=>({...u,busy:true}));}
      return [ds,rs];
    }
    function renderMap(){
      map?.destroy();map=null;if(walk){camera=walk.camera();walk.destroy();walk=null;}
      model=null;thumbCache.clear();thumbObserver?.disconnect();host.replaceChildren();markers.replaceChildren();markNodes.clear();anchors=[];host.classList.remove("bw-walk");
      automatic.setAttribute("aria-pressed",String(mode==="automatic"));saved.setAttribute("aria-pressed",String(mode==="saved"));
      const count=placedCount(),total=desks.length+rooms.length;
      views.hidden=!total;mapView.setAttribute("aria-pressed",String(view==="map"));walkView.setAttribute("aria-pressed",String(view==="walk"));switcher.hidden=count===0||complete();saved.disabled=count===0;
      const human=mode==="saved";source.textContent=human?t("OWNER PLACEMENT","مواضع المالك"):t("INVENTORY MODEL","مخطط توضيحي");
      disclosure.textContent=human?(complete()?t("Owner-saved unit positions. Furniture, walls and close-ups are illustrative, not a scan.","مواضع حددها المالك. الأثاث والجدران والمعاينات توضيحية وليست مسحاً للمبنى."):t("Only owner-placed units appear. Switch to Inventory layout to see every unit.","تظهر وحدات المالك فقط؛ انتقل إلى مخطط الوحدات لعرضها جميعاً.")):t("Illustrative model and close-ups generated from real inventory, not actual building photography.","النموذج والمعاينات توضيحية من الوحدات الحقيقية وليست صور المبنى الفعلية.");
      ensureInspected();stage.hidden=!total;guide.hidden=!total;statsRefresh();
      if(!total){rebuildStrip();details.replaceChildren(el("strong","bx-inspector-title",t("No bookable units listed","لا توجد وحدات قابلة للحجز")),el("p","bx-helper",t("This workspace has no published inventory yet.","لم تنشر هذه المساحة وحدات بعد.")));return;}
      const [ds,rs]=mapArgs(),mp={desks:ds,rooms:rs,picked,layout:human?layout:null,focus:options.focus,booking:true,label:options.label,contextual:true,inspected,onInspect:id=>inspect(id),onAnchors:anchorsChanged};
      try{
        map=NX.Room3D.mount(host,mp);model=map;
        if(view==="walk"){
          const scene=map.getLayout();map.destroy();map=null;anchors=[];
          try{walk=NX.BookingWalkthrough.mount(host,{scene,desks:ds,rooms:rs,picked,verified,inspected,inspectOnly:true,onInspect:(id,anchor)=>inspect(id,anchor),onAnchors:anchorsChanged});if(camera)walk.restore(camera);}
          catch(error){console.warn("Walkthrough unavailable",error);host.replaceChildren();host.classList.remove("bw-walk");view="map";options.onView?.(view);walkView.disabled=true;walkView.setAttribute("aria-pressed","false");mapView.setAttribute("aria-pressed","true");map=NX.Room3D.mount(host,mp);model=map;}
        }
        guide.textContent=view==="walk"?t("Drag to look around · WASD, arrows or touch to move · inspect a point or preview.","اسحب للنظر حولك · استخدم WASD أو الأسهم أو اللمس · افحص نقطة أو معاينة."):t("Drag to rotate · +/− to zoom · select a point or preview to inspect it.","اسحب للتدوير · +/− للتكبير · اختر نقطة أو معاينة للتحقق منها.");
      }catch(error){console.warn("3D floor preview could not mount",error);stage.hidden=guide.hidden=true;disclosure.textContent=t("The 3D view is unavailable. Use the unit previews or list below.","العرض ثلاثي الأبعاد غير متاح. استخدم معاينات الوحدات أو القائمة أدناه.");}
      rebuildStrip();reflectDetails();
    }
    function switchMode(newMode){if(newMode===mode)return;mode=newMode;if(walk){walk.destroy();walk=null;}camera=null;options.onMode?.(mode);options.onCamera?.(null);renderMap();}
    function switchView(newView){if(newView===view)return;view=newView;options.onView?.(view);renderMap();}
    mapView.addEventListener("click",()=>switchView("map"));walkView.addEventListener("click",()=>switchView("walk"));automatic.addEventListener("click",()=>switchMode("automatic"));saved.addEventListener("click",()=>switchMode("saved"));
    const themeObserver=new MutationObserver(()=>{thumbCache.clear();for(const [id,b] of thumbNodes){if(b.dataset.rendered==="true"){b.dataset.rendered="false";paintThumbnail(id);}}reflectDetails();});
    themeObserver.observe(document.documentElement,{attributes:true,attributeFilter:["data-theme"]});
    renderMap();
    return {get rendered(){return !!map||!!walk;},inspect:id=>inspect(id),
      set(nd,nr,np,v=verified){
        const previous=seen().map(u=>[u.id,u.zone,u.type,u.capacity].join(":")).join("|");desks=ordered(nd);rooms=ordered(nr);picked=np;verified=v;
        const curr=seen().map(u=>[u.id,u.zone,u.type,u.capacity].join(":")).join("|"),total=desks.length+rooms.length;
        if(mode==="saved"&&!placedCount())mode="automatic";
        if(!total||curr!==previous){renderMap();return;}
        if(map){const [ds,rs]=mapArgs();map.set(ds,rs,picked);reflectDetails();}
        else if(walk){const [ds,rs]=mapArgs();walk.set(ds,rs,picked,verified);reflectDetails();}else renderMap();
      },
      destroy(){disposed=true;thumbObserver?.disconnect();themeObserver.disconnect();map?.destroy();if(walk){options.onCamera?.(walk.camera());walk.destroy();}thumbCache.clear();wrap.before(host);wrap.remove();}
    };
  }
  NX.BookingExplorer={mount};
})();

