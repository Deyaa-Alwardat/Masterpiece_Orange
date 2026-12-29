/* Owner step 1: native, accessible inline feedback. Server repeats every required check. */
document.addEventListener("DOMContentLoaded", () => {
  const form = document.getElementById("ownerSpaceDetailsForm");
  if (!form) return;
  const fields = [...form.querySelectorAll("input[required],select[required],textarea[required]")];
  const tr = (en, ar) => document.documentElement.dir === "rtl" ? ar : en;
  const normalize = s => s.replace(/[\u061c\u200e\u200f\u202a-\u202e\u2066-\u2069\ufeff]/g,"").replace(/[\u0660-\u0669\u06f0-\u06f9]/g,c=>String(c.charCodeAt(0)&15)).replace(/\u066b/g,".").replace(/\u060c/g,",").replace(/\u2212/g,"-");
  const number = "[+-]?[0-9]{1,3}(?:\\.[0-9]{1,24})?";
  const pair = new RegExp("^\\s*("+number+")\\s*,\\s*("+number+")\\s*$");
  const marker = new RegExp("!3d("+number+")!4d("+number+")(?![\\d.])","g");
  const google = new Set(["www.google.com","google.com","maps.google.com","www.google.jo","maps.google.jo"]);
  function validPin(value){
    if (!value.trim() || value.length>1000 || /[\u0000-\u001f\u007f-\u009f]/.test(value.trim())) return false;
    const raw=normalize(value.trim()).trim();let match=pair.exec(raw);
    if(!match) {
      let u;try{u=new URL(raw)}catch{return false}
      if(u.protocol!=="https:" || u.port || u.username || u.password)return false;
      if(google.has(u.hostname) && (u.hostname.startsWith("maps.") || u.pathname.toLowerCase().startsWith("/maps"))){
        if(u.pathname.toLowerCase().startsWith("/maps/dir") || u.searchParams.has("destination"))return false;
        for(const k of ["query","q"]){const values=u.searchParams.getAll(k);if(values.length===1&&(match=pair.exec(normalize(values[0]))))break;}
        if(!match && u.pathname.toLowerCase().startsWith("/maps/place/")){
          let path;try{path=normalize(decodeURIComponent(u.pathname))}catch{return false}
          const found=[...path.matchAll(marker)];if(found.length===1)match=found[0];
        }
      } else if(["www.openstreetmap.org","openstreetmap.org"].includes(u.hostname)){
        const lat=u.searchParams.getAll("mlat"),lon=u.searchParams.getAll("mlon");
        if(lat.length===1 && lon.length===1)match=pair.exec(normalize(lat[0]+","+lon[0]));
      }
    }
    if(!match)return false;
    const lat=Number(match[1]),lon=Number(match[2]);
    return lat>=-85&&lat<=85&&lon>=-180&&lon<=180&&(Math.abs(lat)>=.0000005||Math.abs(lon)>=.0000005);
  }
  const key=f=>f.name.replace("Edit.",""), by=name=>form.elements.namedItem("Edit."+name);
  function message(f){
    const value=f.value.trim(), k=key(f);
    const required={
      Name:tr("Enter the workspace name.","أدخل اسم مساحة العمل."),
      Area:tr("Enter the neighbourhood.","أدخل اسم المنطقة."),
      City:tr("Choose a governorate.","اختر المحافظة."),
      Address:tr("Enter the workspace address.","أدخل عنوان مساحة العمل."),
      MapLocation:tr("Add the workspace map pin.","أضف موقع مساحة العمل على الخريطة."),
      Description:tr("Enter a short workspace description.","أدخل وصفاً مختصراً لمساحة العمل."),
      DailyPrice:tr("Enter the daily price.","أدخل السعر اليومي."),
      HourlyPrice:tr("Enter the hourly price.","أدخل السعر بالساعة."),
      Opens:tr("Choose an opening time.","اختر وقت الفتح."),
      Closes:tr("Choose a closing time.","اختر وقت الإغلاق.")
    };
    if(!value || f.validity.valueMissing)return required[k] || tr("This field is required.","هذا الحقل مطلوب.");
    if((k==="Name"||k==="Area")&&(value.length<2||/[\u0000-\u001f\u007f]/.test(value)))return tr("Enter at least 2 characters.","أدخل حرفين على الأقل.");
    if(k==="MapLocation"&&!validPin(value))return tr("Enter valid coordinates or a full Google Maps link with a pinned location.","أدخل إحداثيات صحيحة أو رابط خرائط Google كاملاً يحتوي على موقع محدد.");
    if(k==="Closes"&&by("Opens").value&&f.value<=by("Opens").value)return tr("Closing time must be after opening time.","يجب أن يكون وقت الإغلاق بعد وقت الفتح.");
    if(f.validity.badInput||f.validity.rangeUnderflow||f.validity.rangeOverflow)return k==="DailyPrice"?tr("Enter a price from 1 to 100,000 JOD.","أدخل سعراً من 1 إلى 100,000 دينار."):tr("Enter a price from 0.50 to 100,000 JOD.","أدخل سعراً من 0.50 إلى 100,000 دينار.");
    if(f.validity.stepMismatch)return tr("Use up to 2 decimal places.","استخدم منزلتين عشريتين كحد أقصى.");
    if(f.validity.tooLong || (f.maxLength>0 && value.length>f.maxLength))return tr("Keep this value within "+f.maxLength+" characters.","الحد الأقصى "+f.maxLength+" حرفاً.");
    return f.validity.valid?"":tr("Enter a valid value.","أدخل قيمة صحيحة.");
  }
  function display(f, text){
    const output=form.querySelector('[data-valmsg-for="'+f.name+'"]');
    if(!output)return;
    output.id ||= f.id+"-error";
    const ids=new Set((f.getAttribute("aria-describedby")||"").split(/\s+/).filter(Boolean));ids.add(output.id);f.setAttribute("aria-describedby",[...ids].join(" "));
    output.classList.toggle("field-validation-error",!!text);output.classList.toggle("field-validation-valid",!text);
    f.classList.toggle("input-validation-error",!!text);
    if(text)f.setAttribute("aria-invalid","true");else f.removeAttribute("aria-invalid");
    output.setAttribute("aria-live","polite");output.textContent=text;
  }
  // Keep server-supplied messages and native form validation if this script cannot run.
  form.noValidate=true;
  fields.forEach(f=>{
    const out=form.querySelector('[data-valmsg-for="'+f.name+'"]');
    if(out?.textContent.trim())display(f,out.textContent.trim());
    f.addEventListener("blur",()=>display(f,message(f)));
    f.addEventListener("input",()=>{
      if(f.hasAttribute("aria-invalid"))display(f,message(f));
      if(key(f)==="Opens"&&by("Closes").hasAttribute("aria-invalid"))display(by("Closes"),message(by("Closes")));
    });
  });
  form.addEventListener("submit",event=>{
    const bad=[];fields.forEach(f=>{const msg=message(f);display(f,msg);if(msg)bad.push(f)});
    if(bad.length){event.preventDefault();event.stopImmediatePropagation();const first=bad[0];if(key(first)==="MapLocation" && !first.closest("details")?.open){const button=document.getElementById("ownerMapOpen");(button||first).focus();(button||first).scrollIntoView({block:"nearest",behavior:"instant"});}else{first.focus();first.scrollIntoView({block:"nearest",behavior:"instant"});}return;}
    if(!form.checkValidity()){event.preventDefault();event.stopImmediatePropagation();form.reportValidity();}
  },true);
});