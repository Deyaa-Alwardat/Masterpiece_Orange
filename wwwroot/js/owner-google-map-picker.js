/* Optional official Google Maps picker. Uses only a locally configured browser API key.
   Exact coordinates return to the same MapLocation input; OpenStreetMap and pasted pins remain available. */
document.addEventListener("DOMContentLoaded",()=>{
  const $=id=>document.getElementById(id), root=$("ownerGooglePicker"), input=$("Edit_MapLocation");
  if(!root||!input)return;
  const key=root.dataset.apiKey, open=$("ownerGoogleOpen"),panel=$("ownerGooglePanel"),canvas=$("ownerGoogleCanvas"),
    status=$("ownerGoogleStatus"),cancel=$("ownerGoogleCancel"),confirm=$("ownerGoogleConfirm");
  if(!/^[A-Za-z0-9_-]{20,150}$/.test(key||"")){root.hidden=true;return}
  const tr=(en,ar)=>document.documentElement.dir==="rtl"?ar:en;
  const labels=[
    ["ownerGoogleTitle","Choose the entrance inside Google Maps","حدد المدخل على خرائط Google"],
    ["ownerGoogleHelp","Click the exact workspace entrance to place a pin, then confirm.","اضغط على مدخل المساحة لتحديد النقطة، ثم أكد الموقع."],
    ["ownerGoogleOpen","Choose in Google Maps","حدد في خرائط Google"],
    ["ownerGoogleCancel","Cancel","إلغاء"],["ownerGoogleConfirm","Confirm location","تأكيد الموقع"]
  ];
  for(const [id,en,ar] of labels){const node=$(id);node.setAttribute("data-no-i18n","");node.textContent=tr(en,ar)}
  const cities={Amman:[31.9539,35.9106],Ajloun:[32.3333,35.7528],Aqaba:[29.5321,35.0063],Balqa:[32.0392,35.7279],Irbid:[32.5568,35.8469],Jerash:[32.2747,35.8961],Karak:[31.1853,35.7048],"Ma'an":[30.1964,35.7340],Madaba:[31.7167,35.7939],Mafraq:[32.3420,36.2081],Tafilah:[30.8338,35.6044],Zarqa:[32.0728,36.0880]};
  let loader=null,map=null,marker=null,pin=null,opened=false,epoch=0,ready=false,failed=false;
  function fail(){
    failed=true;ready=false;pin=null;confirm.disabled=true;
    status.textContent=tr("Google Maps is not available. Use the built-in map or paste a verified pin below.","خرائط Google غير متاحة حالياً. استخدم الخريطة الداخلية أو الصق موقعاً محدداً أدناه.");
  }
  function load(){
    if(loader)return loader;
    if(window.google?.maps?.importLibrary)return Promise.resolve();
    loader=new Promise((resolve,reject)=>{
      let settled=false;
      const done=(ok)=>{if(settled)return;settled=true;clearTimeout(timer);delete window.nexusGoogleMapsReady;ok?resolve():reject(new Error("Google Maps unavailable"))};
      const timer=setTimeout(()=>done(false),15000);
      const previous=window.gm_authFailure;
      window.gm_authFailure=()=>{fail();done(false);if(typeof previous==="function")previous()};
      window.nexusGoogleMapsReady=()=>done(true);
      const script=document.createElement("script");script.async=true;
      script.referrerPolicy="strict-origin-when-cross-origin";
      script.src="https://maps.googleapis.com/maps/api/js?"+new URLSearchParams({key,loading:"async",callback:"nexusGoogleMapsReady",v:"weekly",language:document.documentElement.dir==="rtl"?"ar":"en"}).toString();
      script.addEventListener("error",()=>done(false),{once:true});document.head.append(script);
    });return loader;
  }
  function existing(){
    const value=input.value.trim().replace(/[\u061c\u200e\u200f\u202a-\u202e\u2066-\u2069\ufeff]/g,"").replace(/[\u0660-\u0669\u06f0-\u06f9]/g,c=>String(c.charCodeAt(0)&15)).replace(/\u066b/g,".").replace(/\u060c/g,",");
    const m=value.match(/^\s*([+-]?\d{1,3}(?:\.\d{1,24})?)\s*,\s*([+-]?\d{1,3}(?:\.\d{1,24})?)\s*$/);
    if(!m)return null;const lat=Number(m[1]),lng=Number(m[2]);
    return lat>=-85&&lat<=85&&lng>=-180&&lng<=180&&(Math.abs(lat)>=.0000005||Math.abs(lng)>=.0000005)?{lat,lng}:null;
  }
  function setPin(lat,lng){
    if(!opened||!ready||failed||!Number.isFinite(lat)||!Number.isFinite(lng)||lat<-85||lat>85||lng<-180||lng>180||Math.abs(lat)<.0000005&&Math.abs(lng)<.0000005)return;
    pin={lat,lng};marker.position=pin;marker.map=map;
    confirm.disabled=false;status.textContent=tr("Pin selected. Confirm to use this location.","تم تحديد النقطة. أكّد لاستخدام هذا الموقع.");
  }
  function close(){
    opened=false;epoch++;panel.hidden=true;open.setAttribute("aria-expanded","false");confirm.disabled=true;pin=null;open.focus();
  }
  async function show(){
    if(opened){close();return}
    opened=true;const id=++epoch;panel.hidden=false;open.setAttribute("aria-expanded","true");confirm.disabled=true;pin=null;
    if(failed){fail();return}
    status.textContent=tr("Loading Google Maps…","يتم تحميل خرائط Google…");
    try{
      await load();if(failed||!opened||id!==epoch)return;
      const {Map}=await google.maps.importLibrary("maps"),{AdvancedMarkerElement}=await google.maps.importLibrary("marker");
      if(failed||!opened||id!==epoch)return;
      const old=existing(),fallback=cities[$("Edit_City")?.value]||cities.Amman;
      const center=old||{lat:fallback[0],lng:fallback[1]};
      if(!map){
        map=new Map(canvas,{center,zoom:old?17:14,mapId:"DEMO_MAP_ID",mapTypeControl:false,streetViewControl:false,fullscreenControl:false,clickableIcons:false,gestureHandling:"cooperative"});
        marker=new AdvancedMarkerElement({title:tr("Selected workspace entrance","مدخل المساحة المحدد")});
        map.addListener("click",event=>{if(event.latLng)setPin(event.latLng.lat(),event.latLng.lng())});
      }else{map.setCenter(center);map.setZoom(old?17:14);marker.map=null}
      ready=true;status.textContent=tr("Zoom in and click the exact entrance. Nothing is saved until confirmed.","قرّب الخريطة واضغط على المدخل الصحيح. لن يحفظ شيء قبل التأكيد.");
      if(old)setPin(old.lat,old.lng);
    }catch{if(id===epoch&&opened)fail()}
  }
  open.addEventListener("click",show);cancel.addEventListener("click",close);
  confirm.addEventListener("click",()=>{
    if(!opened||!ready||failed||!pin||confirm.disabled)return;
    input.value=pin.lat.toFixed(6)+", "+pin.lng.toFixed(6);
    input.dispatchEvent(new Event("input",{bubbles:true}));input.dispatchEvent(new Event("change",{bubbles:true}));
    close();
  });
  root.closest("dialog")?.addEventListener("close",()=>{if(opened){opened=false;epoch++;panel.hidden=true;open.setAttribute("aria-expanded","false");confirm.disabled=true;pin=null}});
});
