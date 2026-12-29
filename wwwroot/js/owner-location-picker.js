/* NEXUS owner location picker: direct, visible OSM tiles; no geolocation or search API.
   Pin is only committed to the existing form input after explicit confirmation. */
document.addEventListener("DOMContentLoaded",()=>{
  const $=id=>document.getElementById(id), input=$("Edit_MapLocation"), picker=$("ownerLocationPicker");
  if(!input||!picker)return;
  const tr=(en,ar)=>document.documentElement.dir==="rtl"?ar:en;
  const open=$("ownerMapOpen"),panel=$("ownerMapPanel"),view=$("ownerMapViewport"),layer=$("ownerMapTiles"),
    marker=$("ownerMapMarker"), state=$("ownerMapState"), confirm=$("ownerMapConfirm"), centerBtn=$("ownerMapCenter"),
    summary=$("ownerLocationSummary"),status=$("ownerLocationStatus"),clear=$("ownerMapClear");
  // Approximate city centers are an initial camera position only. Never treated as a selected pin.
  const cities={Amman:[31.9539,35.9106],Ajloun:[32.3333,35.7528],Aqaba:[29.5321,35.0063],Balqa:[32.0392,35.7279],Irbid:[32.5568,35.8469],Jerash:[32.2747,35.8961],Karak:[31.1853,35.7048],"Ma'an":[30.1964,35.7340],Madaba:[31.7167,35.7939],Mafraq:[32.3420,36.2081],Tafilah:[30.8338,35.6044],Zarqa:[32.0728,36.0880]};
  const size=256,minZ=7,maxZ=19;
  const clamp=(v,a,b)=>Math.max(a,Math.min(b,v)), world=z=>size*2**z;
  const project=(lat,lon,z)=>{const a=clamp(lat,-85,85)*Math.PI/180;return [(lon+180)/360*world(z),(1-Math.asinh(Math.tan(a))/Math.PI)/2*world(z)]};
  const unproject=(x,y,z)=>[Math.atan(Math.sinh(Math.PI*(1-2*y/world(z))))*180/Math.PI,x/world(z)*360-180];
  let zoom=14,camera=[31.9539,35.9106],pin=null,tiles=new Map(),drag=null,opened=false;
  function pair(value){const norm=value.replace(/[\u061c\u200e\u200f\u202a-\u202e\u2066-\u2069\ufeff]/g,"").replace(/[\u0660-\u0669\u06f0-\u06f9]/g,c=>String(c.charCodeAt(0)&15)).replace(/\u066b/g,".").replace(/\u060c/g,",").replace(/\u2212/g,"-");const m=norm.match(/^\s*([+-]?\d{1,3}(?:\.\d{1,24})?)\s*,\s*([+-]?\d{1,3}(?:\.\d{1,24})?)\s*$/);if(!m)return null;const p=[Number(m[1]),Number(m[2])];return p[0]>=-85&&p[0]<=85&&p[1]>=-180&&p[1]<=180&&(p[0]||p[1])?p:null}
  function parsePin(value){
    if(!value.trim()||value.length>1000||/[\u0000-\u001f\u007f-\u009f]/.test(value.trim()))return null;
    let p=pair(value);if(p)return p;
    let url;try{url=new URL(value.trim())}catch{return null}
    if(url.protocol!=="https:"||url.port||url.username||url.password)return null;
    const google=new Set(["www.google.com","google.com","maps.google.com","www.google.jo","maps.google.jo"]), path=url.pathname.toLowerCase();
    if(google.has(url.hostname)&&(url.hostname.startsWith("maps.")||path.startsWith("/maps"))){
      if(path.startsWith("/maps/dir")||url.searchParams.has("destination"))return null;
      for(const k of ["query","q"]){const values=url.searchParams.getAll(k);if(values.length===1&&(p=pair(values[0])))return p}
      if(path.startsWith("/maps/place/")){
        let decoded;try{decoded=decodeURIComponent(url.pathname)}catch{return null}
        const matches=[...decoded.matchAll(/!3d([+-]?\d{1,3}(?:\.\d{1,24})?)!4d([+-]?\d{1,3}(?:\.\d{1,24})?)(?![\d.])/g)];
        if(matches.length===1)return pair(matches[0][1]+","+matches[0][2]);
      }
    }else if(["www.openstreetmap.org","openstreetmap.org"].includes(url.hostname)){
      const lat=url.searchParams.getAll("mlat"),lon=url.searchParams.getAll("mlon");
      if(lat.length===1&&lon.length===1)return pair(lat[0]+","+lon[0]);
    }
    return null;
  }
  function updateSummary(){
    const has=!!input.value.trim(),coords=parsePin(input.value),verified=coords&&(Math.abs(coords[0])>=.0000005||Math.abs(coords[1])>=.0000005);
    clear.hidden=!has;
    open.textContent=verified?tr("Review location","مراجعة الموقع"):tr("Choose location on map","اختيار الموقع على الخريطة");
    summary.textContent=verified?tr("Location pin ready","الموقع محدد وجاهز"):has?tr("Check the pasted location","تحقق من الموقع الملصق"):tr("Choose the workspace entrance","حدد مدخل مساحة العمل");
    status.textContent=verified?tr("Pin recognized. It will be saved when you continue.","تم تحديد النقطة. ستحفظ عند متابعة النموذج."):
      has?tr("The link must contain exact coordinates. Copy coordinates instead of a shortened share link.","الرابط لازم يحتوي إحداثيات دقيقة. انسخ الإحداثيات بدل رابط المشاركة المختصر."):
      tr("Choose the exact entrance inside the map.","حددي مدخل المساحة على الخريطة.");
    picker.classList.toggle("has-location",!!verified);
    const verify=$("ownerMapVerify");if(verify){verify.hidden=!verified;if(verified)verify.href="https://www.google.com/maps/search/?"+new URLSearchParams({api:"1",query:coords.map(n=>n.toFixed(6)).join(",")}).toString()}
  }
  function screen(point){const c=project(...camera,zoom),p=project(...point,zoom);return [p[0]-c[0]+view.clientWidth/2,p[1]-c[1]+view.clientHeight/2]}
  function pointAt(x,y){const c=project(...camera,zoom);return unproject(c[0]+x-view.clientWidth/2,c[1]+y-view.clientHeight/2,zoom)}
  function usableAt(x,y){if(x<0||y<0||x>view.clientWidth||y>view.clientHeight)return false;const p=pointAt(x,y),q=project(...p,zoom);const key=zoom+"/"+Math.floor(q[0]/size)+"/"+Math.floor(q[1]/size);return tiles.get(key)?.dataset.ready==="true"}
  function syncStatus(){
    if(!opened)return;
    const loaded=[...tiles.values()].some(t=>t.dataset.ready==="true"), pending=[...tiles.values()].some(t=>!t.dataset.ready);
    const p=pin?screen(pin):null,ready=p&&usableAt(...p)&&zoom>=15;
    confirm.disabled=!ready;
    centerBtn.disabled=!usableAt(view.clientWidth/2,view.clientHeight/2);
    if(!loaded)state.textContent=pending?tr("Loading map…","جاري تحميل الخريطة…"):tr("Map unavailable. Enter coordinates manually or try again.","الخريطة غير متاحة. الصق رابط الموقع المحدد من خرائط Google أدناه.");
    else if(pin&&zoom<15)state.textContent=tr("Zoom in to refine the location before confirming.","كبّر الخريطة لتحديد الموقع بدقة قبل التأكيد.");
    else if(pin&&!ready)state.textContent=tr("Bring the purple pin into the visible map to confirm.","أظهر العلامة البنفسجية داخل الخريطة للتأكيد.");
    else if(pin)state.textContent=tr("Purple pin selected. Confirm the exact entrance.","تم اختيار العلامة البنفسجية. أكد المدخل الصحيح.");
    else state.textContent=tr("Tap the exact entrance or select the center.","اضغط على المدخل المطلوب أو اختر مركز الخريطة.");
  }
  function render(){
    if(!opened||!view.clientWidth||!view.clientHeight)return;
    const c=project(...camera,zoom),x0=c[0]-view.clientWidth/2,y0=c[1]-view.clientHeight/2,n=2**zoom,visible=new Set();
    for(let tx=Math.floor(x0/size);tx<=Math.floor((x0+view.clientWidth-1)/size);tx++){
      for(let ty=Math.floor(y0/size);ty<=Math.floor((y0+view.clientHeight-1)/size);ty++){
        if(tx<0||tx>=n||ty<0||ty>=n)continue;
        const key=zoom+"/"+tx+"/"+ty;visible.add(key);let im=tiles.get(key);
        if(!im){
          im=document.createElement("img");im.alt="";im.draggable=false;im.width=size;im.height=size;im.referrerPolicy="strict-origin-when-cross-origin";
          im.addEventListener("load",()=>{im.dataset.ready="true";syncStatus()});
          im.addEventListener("error",()=>{im.dataset.ready="false";syncStatus()});
          tiles.set(key,im);layer.append(im);
          // Fetch only currently visible tiles. Browser honors the tile service's HTTP cache headers.
          im.src="https://tile.openstreetmap.org/"+key+".png";
        }
        im.style.left=tx*size-x0+"px";im.style.top=ty*size-y0+"px";
      }
    }
    for(const [k,im] of tiles)if(!visible.has(k)){im.remove();tiles.delete(k)}
    if(pin){const p=screen(pin);marker.style.left=p[0]+"px";marker.style.top=p[1]+"px";marker.hidden=p[0]<0||p[1]<0||p[0]>view.clientWidth||p[1]>view.clientHeight}else marker.hidden=true;
    $("ownerMapZoomIn").disabled=zoom>=maxZ;$("ownerMapZoomOut").disabled=zoom<=minZ;
    syncStatus();
  }
  function setCamera(p){camera=[clamp(p[0],-85,85),clamp(p[1],-179.99,179.99)];render()}
  function move(dx,dy){const p=project(...camera,zoom);setCamera(unproject(p[0]+dx,p[1]+dy,zoom))}
  function changeZoom(increment){const next=clamp(zoom+increment,minZ,maxZ);if(next!==zoom){zoom=next;render()}}
  function select(x,y){
    if(!usableAt(x,y)){state.textContent=tr("Wait for the map at this point to load, or paste a pin link.","انتظر تحميل الخريطة عند هذه النقطة أو الصق رابط الموقع.");return}
    const p=pointAt(x,y);if(p[0]<-85||p[0]>85||p[1]<-180||p[1]>180||(!p[0]&&!p[1]))return;
    pin=p;if(zoom<15){zoom=16;camera=p.slice()}render();
  }
  function closeMap(restore=true){
    opened=false;panel.hidden=true;open.setAttribute("aria-expanded","false");pin=null;marker.hidden=true;confirm.disabled=true;
    layer.replaceChildren();tiles.clear();drag=null;layer.style.transform="";
    if(restore)open.focus();
  }
  function openMap(){
    if(opened){closeMap();return}
    const existing=parsePin(input.value);
    camera=(existing||cities[$("Edit_City")?.value]||cities.Amman).slice();zoom=existing?17:15;pin=existing;
    opened=true;panel.hidden=false;open.setAttribute("aria-expanded","true");view.focus({preventScroll:true});
    requestAnimationFrame(render);
  }
  for(const [id,en,ar] of [
    ["ownerMapInstructions","Drag, zoom and tap the exact entrance.","حرك الخريطة وكبّرها واضغط على المدخل."],
    ["ownerMapKeyboardHelp","Keyboard: arrows to move, plus/minus to zoom, Enter to select the center.","لوحة المفاتيح: الأسهم للتحريك، زائد وناقص للتكبير والتصغير، Enter لاختيار المركز."],
    ["ownerMapCancel","Cancel","إلغاء"],["ownerMapCenter","Select center","اختيار المركز"],
    ["ownerMapConfirm","Confirm location","تأكيد الموقع"],["ownerMapClear","Clear","مسح"],
    ["ownerMapStepOne","Find the exact entrance","حدد المدخل الصحيح"],

    ["ownerMapStepOneHelp","Search for your workspace address in Google Maps.","ابحث عن عنوان المساحة في خرائط Google."],
    ["ownerMapStepTwo","Paste the location","الصق الموقع"],
    ["ownerMapStepTwoHelp","On a computer, right-click the exact pin and copy coordinates. On mobile, hold the location and copy its coordinates.","على الكمبيوتر اضغط بزر الفأرة الأيمن على المكان وانسخ الإحداثيات. على الهاتف اضغط مطولاً على الموقع وانسخ الإحداثيات."],
    ["ownerMapHelp","Paste coordinates or a full Google Maps URL containing the pin. Short share links and directions links do not contain a verified pin. The location is public only after approval.","الصق الإحداثيات أو رابط Google Maps الكامل الذي يحتوي نقطة محددة. الروابط المختصرة وروابط الاتجاهات لا تؤكد النقطة. يظهر الموقع للعموم بعد الموافقة."],
    ["ownerMapVerify","View selected pin in Google Maps ↗","عرض الموقع المحدد على خرائط Google ↗"],
    ["ownerMapAlternateTitle","Prefer to choose directly here?","تفضل تحديد الموقع هنا؟"],
    ["ownerMapAlternateHelp","Use the built-in map instead.","استخدم الخريطة الداخلية بدلاً من ذلك."]
  ]){const node=$(id);if(node){node.setAttribute("data-no-i18n","");node.textContent=tr(en,ar)}}
  view.setAttribute("aria-label",tr("Interactive workspace map","خريطة مساحة العمل التفاعلية"));
  $("ownerMapZoomIn").setAttribute("aria-label",tr("Zoom in","تكبير"));$("ownerMapZoomOut").setAttribute("aria-label",tr("Zoom out","تصغير"));
  $("Edit_City")?.addEventListener("change",()=>{if(opened&&!pin){zoom=15;setCamera(cities[$("Edit_City").value]||cities.Amman)}});
  // No geocoding provider is configured. Offer a deliberate external address search instead.
  const search=$("ownerMapSearch"), cityJump=$("ownerMapCityJump");
  const updateSearch=()=>{
    if(!search)return;
    const parts=[$("Edit_Name")?.value,$("Edit_Address")?.value,$("Edit_Area")?.value,$("Edit_City")?.value,"Jordan"].filter(x=>x?.trim());
    const query=new URLSearchParams({api:"1",query:parts.join(", ")});
    search.href="https://www.google.com/maps/search/?"+query.toString();
  };
  if(search){const label=$("ownerGoogleSearchLabel");if(label){label.setAttribute("data-no-i18n","");label.textContent=tr("Open Google Maps","افتح خرائط Google")}search.addEventListener("click",updateSearch);for(const field of ["Edit_Name","Edit_Address","Edit_Area","Edit_City"])$(field)?.addEventListener("input",updateSearch);updateSearch()}
  if(cityJump){cityJump.setAttribute("data-no-i18n","");cityJump.textContent=tr("Jump to governorate","انتقل إلى المحافظة");cityJump.addEventListener("click",()=>{zoom=15;pin=null;setCamera(cities[$("Edit_City")?.value]||cities.Amman)})}
  // The key-free map is the primary action. Manual coordinates remain a fallback.
  picker.classList.add("oi-osm-primary");
  const steps=picker.querySelector(".oi-location-steps"), primary=picker.querySelector(".oi-location-alternate");
  if(steps&&primary){picker.insertBefore(primary,steps);picker.insertBefore(panel,steps)}
  open.classList.remove("btn-secondary");open.classList.add("btn-primary");
  picker.querySelector(".oi-location-step:not(.oi-location-step-input)")?.setAttribute("hidden","");
  const setCopy=(id,en,ar)=>{const el=$(id);if(el){el.setAttribute("data-no-i18n","");el.textContent=tr(en,ar)}};
  setCopy("ownerMapAlternateTitle","Select the workspace on the map","اختاري موقع المساحة على الخريطة");
  setCopy("ownerMapAlternateHelp","Choose the exact entrance, then confirm. No key or account needed.","اختاري المدخل بدقة ثم أكدي الموقع. لا يلزم مفتاح أو حساب.");
  setCopy("ownerMapStepTwo","Or enter coordinates manually","أو أدخلي الإحداثيات يدوياً");
  setCopy("ownerMapStepTwoHelp","Use this only if you already have a pin.","استخدمي هذا الخيار فقط إذا كان لديك موقع محدد مسبقاً.");
  setCopy("ownerMapHelp","Coordinates are saved only when you continue.","يتم حفظ الإحداثيات عند المتابعة فقط.");
  // A single decision: select or review the pin. Keep manual coordinates available on demand.
  const top=picker.querySelector(".oi-location-top"), alt=picker.querySelector(".oi-location-alternate");
  if(top&&alt){top.append(open);alt.hidden=true}
  const manual=document.createElement("details");manual.className="oi-location-manual";
  const manualTitle=document.createElement("summary");manualTitle.setAttribute("data-no-i18n","");manualTitle.textContent=tr("Enter coordinates manually","إدخال الإحداثيات يدويًا");
  if(steps){
    const validation=steps.querySelector('[data-valmsg-for="Edit.MapLocation"]');
    if(validation){validation.classList.add("oi-map-validation");picker.insertBefore(validation,steps)}
    manual.append(manualTitle);picker.insertBefore(manual,steps);manual.append(steps);
    const manualCopy=steps.querySelector(".oi-location-step-input .oi-location-step-copy");if(manualCopy)manualCopy.hidden=true;
  }
  const form=picker.closest("form"), fields=form?.querySelector(".oi-space-form-fields");
  if(fields){
    const field=id=>document.getElementById(id)?.closest(".oi-field");
    const name=field("Edit_Name"), desc=field("Edit_Description"), area=field("Edit_Area"), rate=field("Edit_DailyPrice");
    for(const id of ["Edit_Name","Edit_Area","Edit_Address"]){document.getElementById(id)?.setAttribute("autocomplete","off")}
    // Keep description in the original Razor field order after pricing and opening hours.
    const header=(before,en,ar)=>{if(!before)return;const h=document.createElement("h3");h.className="oi-form-section-heading oi-wide";h.setAttribute("data-no-i18n","");h.textContent=tr(en,ar);fields.insertBefore(h,before)};
    if(name)name.classList.add("oi-wide");
    header(name,"01  Workspace basics","01  معلومات المساحة");
    header(area,"02  Location","02  الموقع");
    header(rate,"03  Pricing and opening hours","03  الأسعار وساعات العمل");
    const approval=document.getElementById("Edit_InstantApproval")?.closest("label");
    header(desc,"04  Description","04  \u0627\u0644\u0648\u0635\u0641");
    header(approval,"05  Booking and included services","05  الحجز والخدمات");
    for(const para of fields.querySelectorAll(":scope > p.oi-help")) {
      if(para.textContent.includes("All fields marked")) {if(!fields.querySelector(".oi-choices input[type=checkbox]"))para.textContent=para.textContent.replace("Amenities and add-on services are optional.","Add-on services are optional.");para.classList.add("oi-required-note");fields.insertBefore(para,fields.firstChild)}
      else if(para.textContent.includes("Default prices")) {para.classList.add("oi-pricing-note");if(rate)fields.insertBefore(para,rate)}
    }
    for(const row of fields.querySelectorAll(".oi-addon")){
      const cb=row.querySelector('input[type="checkbox"]');
      if(!cb)continue;
      const sync=()=>row.classList.toggle("oi-addon-selected",cb.checked);
      cb.addEventListener("change",sync);sync();
    }
  }
  open.hidden=false;open.addEventListener("click",openMap);
  clear.addEventListener("click",()=>{input.value="";input.dispatchEvent(new Event("input",{bubbles:true}));if(opened)closeMap(false);input.focus()});
  input.addEventListener("input",()=>{updateSummary()});
  $("ownerMapCancel").addEventListener("click",()=>closeMap());
  $("ownerMapZoomIn").addEventListener("click",()=>changeZoom(1));
  $("ownerMapZoomOut").addEventListener("click",()=>changeZoom(-1));
  centerBtn.addEventListener("click",()=>select(view.clientWidth/2,view.clientHeight/2));
  confirm.addEventListener("click",()=>{
    if(!pin||confirm.disabled)return;
    input.value=pin.map(n=>n.toFixed(6)).join(", ");input.dispatchEvent(new Event("input",{bubbles:true}));input.dispatchEvent(new Event("change",{bubbles:true}));updateSummary();if(manual)manual.open=false;closeMap();
  });
  view.addEventListener("pointerdown",e=>{
    if(e.target.closest("button,a")||e.button!==0)return;
    view.setPointerCapture(e.pointerId);drag={id:e.pointerId,x:e.clientX,y:e.clientY,dx:0,dy:0,moved:false};view.classList.add("is-dragging");
  });
  view.addEventListener("pointermove",e=>{
    if(!drag||drag.id!==e.pointerId)return;
    drag.dx=e.clientX-drag.x;drag.dy=e.clientY-drag.y;drag.moved ||= Math.hypot(drag.dx,drag.dy)>5;
    if(drag.moved){layer.style.transform="translate("+drag.dx+"px,"+drag.dy+"px)";marker.style.transform="translate(calc(-50% + "+drag.dx+"px),calc(-100% + "+drag.dy+"px))"}
  });
  const end=e=>{
    if(!drag||drag.id!==e.pointerId)return;
    const d=drag;drag=null;view.classList.remove("is-dragging");layer.style.transform="";marker.style.transform="";
    if(e.type==="pointercancel")return;
    if(d.moved)move(-d.dx,-d.dy);else {const r=view.getBoundingClientRect();select(e.clientX-r.left,e.clientY-r.top)}
  };
  view.addEventListener("pointerup",end);view.addEventListener("pointercancel",end);
  view.addEventListener("keydown",e=>{
    if(e.target!==view)return;let handled=true;
    if(e.key==="ArrowLeft")move(-80,0);else if(e.key==="ArrowRight")move(80,0);else if(e.key==="ArrowUp")move(0,-80);else if(e.key==="ArrowDown")move(0,80);
    else if(e.key==="+"||e.key==="=")changeZoom(1);else if(e.key==="-")changeZoom(-1);else if(e.key==="Enter"||e.key===" ")select(view.clientWidth/2,view.clientHeight/2);
    else if(e.key==="Escape")closeMap();else handled=false;
    if(handled){e.preventDefault();e.stopPropagation()}
  });
  if(window.ResizeObserver)new ResizeObserver(()=>{if(opened)render()}).observe(view);
  const dialog=picker.closest("dialog");dialog?.addEventListener("close",()=>{if(opened)closeMap(false)});
  input.placeholder=tr("Latitude, longitude or full pin URL","خط العرض، خط الطول أو رابط الموقع الكامل");
  updateSummary();
});

/* Scoped owner controls: retain native submitted values and keep the picker inside the dialog. */
document.addEventListener("DOMContentLoaded",()=>{
  const form=document.getElementById("ownerSpaceDetailsForm");if(!form)return;
  const closeButton=form.closest("dialog")?.querySelector("header [data-close-dialog]");if(closeButton)closeButton.innerHTML='<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M6 6L18 18M18 6L6 18" stroke-linecap="round"/></svg>';
  const ar=document.documentElement.dir==="rtl", tr=(en,a)=>ar?a:en;
  let active=null;
  function close(focus=false){if(!active)return;const old=active;active=null;old.panel.remove();old.button.setAttribute("aria-expanded","false");if(focus)old.button.focus({preventScroll:true});}
  function open(button,panel){close();active={button,panel};button.setAttribute("aria-expanded","true");button.after(panel);requestAnimationFrame(()=>{if(active?.panel!==panel)return; const body=form.querySelector(".oi-space-form-body");if(body){const overflow=panel.getBoundingClientRect().bottom-body.getBoundingClientRect().bottom+10;if(overflow>0)body.scrollTop+=overflow;}if(panel.classList.contains("oi-city-options")){const selected=panel.querySelector("[aria-selected=true]");panel.scrollTop=selected?Math.max(0,selected.offsetTop-panel.clientHeight/2+selected.clientHeight/2):0;}});}
  document.addEventListener("pointerdown",e=>{if(active&&!active.button.contains(e.target)&&!active.panel.contains(e.target))close()});
  form.addEventListener("keydown",e=>{if(e.key==="Escape"&&active){e.preventDefault();e.stopPropagation();close(true)}});
  form.closest("dialog")?.addEventListener("close",()=>close());
  const make=(tag,cls,content)=>{const el=document.createElement(tag);el.className=cls;if(content!==undefined)el.textContent=content;return el};
  function enhance(field){
    if(!field||field.dataset.oiControl)return;field.dataset.oiControl="1";
    const isTime=field.type==="time",label=form.querySelector('label[for="'+field.id+'"]');
    const btn=make("button","oi-control-trigger");btn.type="button";btn.id=field.id+"Custom";btn.setAttribute("aria-expanded","false");btn.setAttribute("aria-haspopup","dialog");
    const value=make("span","oi-control-value");const icon=make("span","oi-control-icon");icon.setAttribute("aria-hidden","true");icon.innerHTML=isTime?'<svg class="i"><use href="#i-clock"/></svg>':'<svg class="i"><use href="#i-chev-d"/></svg>';btn.append(value,icon);
    function format(v){if(!v)return tr("Choose time","\u0627\u062e\u062a\u0631 \u0627\u0644\u0648\u0642\u062a");const [h,m]=v.split(":").map(Number);return String(h%12||12).padStart(2,"0")+":"+String(m).padStart(2,"0")+" "+(h>=12?"PM":"AM")}
    const update=()=>{value.textContent=isTime?format(field.value):(field.selectedOptions[0]?.textContent||"");btn.setAttribute("aria-label",(label?.textContent.trim()||field.id)+": "+value.textContent);btn.disabled=field.disabled};
    const commit=v=>{field.value=v;field.dispatchEvent(new Event("input",{bubbles:true}));field.dispatchEvent(new Event("change",{bubbles:true}));update();close(true)};
    field.after(btn);field.classList.add("oi-native-control");if(label)label.htmlFor=btn.id;
    field.addEventListener("input",update);field.addEventListener("change",update);field.addEventListener("invalid",e=>{e.preventDefault();btn.focus();show()});
    form.addEventListener("reset",()=>queueMicrotask(update));update();
    function show(){
      if(active?.button===btn){close(true);return;}
      const panel=make("div","oi-control-panel");panel.setAttribute("role","dialog");panel.setAttribute("aria-label",label?.textContent.trim()||field.id);
      if(!isTime){panel.classList.add("oi-city-options");panel.setAttribute("role","listbox");
        const choices=[...field.options].map(o=>{const b=make("button","oi-control-option",o.textContent);b.type="button";b.setAttribute("role","option");b.setAttribute("aria-selected",String(o.selected));b.disabled=o.disabled;b.addEventListener("click",()=>commit(o.value));panel.append(b);return b});
        panel.addEventListener("keydown",e=>{if(e.key==="ArrowDown"||e.key==="ArrowUp"){e.preventDefault();const i=choices.indexOf(document.activeElement);choices[(i+(e.key==="ArrowDown"?1:-1)+choices.length)%choices.length].focus()}});open(btn,panel);(choices[field.selectedIndex]||choices[0])?.focus({preventScroll:true});return;
      }
      const [initialH,initialM]=(field.value||"09:00").split(":").map(Number);let h=initialH%12||12,m=initialM,period=initialH>=12?1:0;
      const grid=make("div","oi-time-grid"),groups=[];
      function column(title,count,initial,select,labels){const col=make("div","oi-time-column");col.append(make("strong","oi-time-label",title));const list=make("div","oi-time-list");const items=[];for(let i=0;i<count;i++){const b=make("button","oi-time-option",(labels?labels[i]:String(i).padStart(2,"0")));b.type="button";b.setAttribute("aria-pressed",String(i===initial));b.addEventListener("click",()=>{select(i);items.forEach((x,j)=>x.setAttribute("aria-pressed",String(j===i)))});items.push(b);list.append(b)}col.append(list);grid.append(col);groups.push({list,selected:items[initial]})}
      column(tr("Hour","\u0627\u0644\u0633\u0627\u0639\u0629"),12,h-1,v=>h=v+1,Array.from({length:12},(_,i)=>String(i+1).padStart(2,"0")));column(tr("Minute","\u0627\u0644\u062f\u0642\u064a\u0642\u0629"),60,m,v=>m=v);column(tr("Period","\u0627\u0644\u0641\u062a\u0631\u0629"),2,period,v=>period=v,["AM","PM"]);
      const apply=make("button","oi-time-apply",tr("Apply time","\u062a\u0623\u0643\u064a\u062f \u0627\u0644\u0648\u0642\u062a"));apply.type="button";apply.addEventListener("click",()=>commit(String(h%12+period*12).padStart(2,"0")+":"+String(m).padStart(2,"0")));panel.append(grid,apply);open(btn,panel);requestAnimationFrame(()=>groups.forEach(({list,selected})=>{if(selected)list.scrollTop=selected.offsetTop-list.offsetTop-list.clientHeight/2+selected.clientHeight/2}));
    }
    btn.addEventListener("click",show);btn.addEventListener("keydown",e=>{if(e.key==="ArrowDown"){e.preventDefault();show()}});
  }
  for(const id of ["Edit_City","Edit_Opens","Edit_Closes"])enhance(document.getElementById(id));
});




