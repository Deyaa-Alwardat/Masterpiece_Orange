/* Original space design and interactions; SQL reads and protected MVC review replace the demo data calls. */
document.addEventListener("DOMContentLoaded", async () => {
  const NX = window.NX,
    $ = NX.$,
    esc = NX.esc,
    ic = NX.ic;
  const root = $("#spaceRoot");
  try {
  const source = NX.WorkspaceData;
  const id = NX.qs("id") || source.initial.space.id;
  const user = NX.Auth.user();
  if(user?.role === "owner")document.body.classList.add("owner-space-preview");
  const ownerPreview=user?.role==="owner" && NX.qs("ownerPreview")==="true";
  const canBook = !!user && (user.role === "user" || user.role === "company");
  const canSave = canBook || (!!user && user.role === "expert");
  let date = NX.qs("date") && NX.qs("date") >= NX.todayISO ? NX.qs("date") : source.initial.date,
    durationType = NX.qs("durationType") === "hourly" ? "hourly" : "daily",
    startTime = NX.qs("startTime") || "",
    endTime = NX.qs("endTime") || "",
    selectedZone = ["quiet", "social"].includes(NX.qs("zone")) ? NX.qs("zone") : "",
    unitType = ["private", "team"].includes(NX.qs("type")) ? NX.qs("type") : "desk",
    people = Math.max(0, Math.floor(Number(NX.qs("people"))) || 0),
    services = (NX.qs("services") || "").split(",").filter(Boolean),
    scheduleError = source.initial.error || "",
    sp = await source.space(id, date, { durationType, startTime, endTime }),
    picked = [],
    fav = false;
  if (canSave) fav = (await source.favorites()).spaces.includes(id);
  if (!sp) {
    root.innerHTML = `<div class="empty">${ic("search")}<h3>Space not found</h3><p>The link may have changed, or the space is not live yet.</p><a class="btn btn-primary" href="${NX.page("spaces")}">All spaces</a></div>`;
    return;
  }
  const bookingSettings = await source.publicSettings();
  const bookingWindow = Number(bookingSettings.bookingWindow) || 30;
  const workspaceCommissionRate = Number(bookingSettings.workspaceUserFee ?? 6) / 100;
  document.title = sp.name + " | NEXUS";
  let hint = null, checkingAvailability = false, availabilityRevision = 0;
  const preferred = source.initial.selection.length ? source.initial.selection.map(String) : (NX.qs("unitIds") || "").split(",");
  picked = sp.desks.concat(sp.rooms || []).filter(u => (preferred.includes(u.id) || preferred.includes(String(u.sqlId))) && !u.busy && !u.blocked).map(u => u.id);
  if(picked.length && sp.rooms.some(u => u.id === picked[0])) { const r = sp.rooms.find(u => u.id === picked[0]); unitType = r.type; people = people || NX.UNIT_TYPES[unitType].min; }
  const dayChips = () =>
    Array.from({ length: 10 }, (_, i) => {
      const d = NX.addDays(NX.todayISO, i),
        o = new Date(d + "T12:00:00");
      return `<button type="button" class="dchip" data-date="${d}" aria-pressed="${d === date}"><small>${i === 0 ? "Today" : o.toLocaleDateString("en-GB", { weekday: "short" })}</small><b>${o.getDate()}</b></button>`;
    }).join("");
  const zone = (z, label) => {
    const ds = sp.desks.filter((d) => d.zone === z);
    if (!ds.length) return "<p class=\"hint\">No desks in this zone.</p>";
    return `<div class="zone ${z === "quiet" ? "q" : "s"}"><h3 class="zone-t">${label}</h3><div class="desks">${ds
      .map(
        (d) =>
          `<button type="button" class="desk${picked.includes(d.id) ? " sel" : ""}" data-desk="${d.id}" ${d.busy || d.blocked ? "disabled" : ""} aria-pressed="${picked.includes(d.id)}" aria-label="Desk ${+d.id.slice(1)}, ${d.busy || d.blocked ? "unavailable" : "available"}">${+d.id.slice(1)}</button>`,
      )
      .join("")}</div></div>`;
  };
  const unavailable = (d) => d.busy || d.blocked;
  const freeN = () => sp.desks.filter((d) => !unavailable(d)).length;
  const zoneDesks = (z) => sp.desks.filter((d) => d.zone === z);
  const zoneFreeN = (z) => zoneDesks(z).filter((d) => !unavailable(d)).length;
  const UT = NX.UNIT_TYPES;
  const isRoom = () => unitType !== "desk";
  const roomsOf = (t) => (sp.rooms || []).filter((r) => r.type === t);
  const roomFree = (t) => roomsOf(t).filter((r) => !unavailable(r)).length;
  const pickedRoom = () => (isRoom() ? roomsOf(unitType).find((r) => r.id === picked[0]) : null);
  const svcOptions = () => NX.bookableServices(sp, unitType);
  const svcList = () => services.filter((k) => svcOptions().includes(k));
  const here = () => NX.page("space", { id, date, durationType, unitIds: picked.join(","), ...(isRoom() ? { type: unitType, ...(people ? { people } : {}) } : {}), ...(svcList().length ? { services: svcList().join(",") } : {}), ...(selectedZone ? { zone: selectedZone } : {}), ...(durationType === "hourly" ? { startTime, endTime } : {}) });

  const minutes = value => { const [h,m]=String(value).split(':').map(Number);return h*60+m; };
  const fmtTime = value => String(Math.floor(value/60)).padStart(2,'0')+':'+String(value%60).padStart(2,'0');
  // The server publishes canonical hours. Unknown schedules never fall back to 09:00–18:00.
  const hoursRanges = () => {
    if(sp.hours==='24/7')return [[0,1410]];
    const match=String(sp.hours||'').match(/^(\d{2}:\d{2})-(\d{2}:\d{2})$/);
    if(!match)return [];
    const open=minutes(match[1]),close=minutes(match[2]);
    return close>open?[[open,close]]:[[0,close],[open,1410]];
  };
  const hourlyRange = () => {const ranges=hoursRanges();return {first:ranges[0]?.[0]??0,last:ranges.at(-1)?.[1]??0};};
  const timeOptions = (minimum,maximum,current,isEnd=false) => {
    const options=[];
    for(let value=Math.ceil(minimum/30)*30;value<=Math.min(1410,maximum);value+=30){
      const valid=hoursRanges().some(([lo,hi])=>isEnd?value>lo&&value<=hi&&(!startTime||minutes(startTime)>=lo&&minutes(startTime)<value):value>=lo&&value+30<=hi);
      if(valid){const time=fmtTime(value);options.push('<option value="'+time+'"'+(time===current?' selected':'')+'>'+esc(NX.fmtTime(time))+'</option>');}
    }
    return options.join('');
  };
  const validHourlyPeriod = () => startTime&&endTime&&startTime<endTime&&hoursRanges().some(([lo,hi])=>minutes(startTime)>=lo&&minutes(endTime)<=hi);
  const periodOk = () => !checkingAvailability&&!scheduleError&&(durationType==='daily'||validHourlyPeriod());
  const canShowDesks = () => !isRoom()&&periodOk();
  const unitCount = () => durationType==='hourly'?(startTime&&endTime?(minutes(endTime)-minutes(startTime))/60:0):1;
  const baseAmount = () => {
    const r = pickedRoom();
    if (r) return durationType === "hourly" ? r.hourlyPrice * unitCount() : r.price;
    return sp.desks.filter(d => picked.includes(d.id)).reduce((sum,d) => sum + (durationType === "hourly" ? d.hourlyPrice * unitCount() : d.price), 0);
  };
  const peopleError = () => {
    const r = pickedRoom();
    if (!r) return "";
    if (people < UT[unitType].min) return `Tell us how many people (at least ${UT[unitType].min}).`;
    if (people > r.capacity) return `${r.name} fits up to ${r.capacity} people.`;
    return "";
  };
  const ready = () => periodOk() && (isRoom() ? !!pickedRoom() && !peopleError() : picked.length > 0);
  // Explain the next missing input rather than asking users to choose an already selected room.
  const missingBookingInput = () => {
    const tr=(en,ar)=>document.documentElement.lang==='ar'?ar:en;
    if(checkingAvailability)return tr('Checking availability…','جارٍ التحقق من التوفر…');
    if(!periodOk())return tr('Choose a valid date and time','اختر تاريخًا ووقتًا مناسبين');
    if(isRoom()&&pickedRoom()){
      return !people?tr('Enter number of people','أدخل عدد الأشخاص'):tr('Check number of people','تحقق من عدد الأشخاص');
    }
    return isRoom()?tr('Choose a room','اختر غرفة'):tr('Choose a desk','اختر مكتبًا');
  };
  const commissionAmount = () => Math.round(baseAmount() * workspaceCommissionRate * 100) / 100;
  const servicesAmount = () => Math.round(svcList().reduce((a, k) => a + NX.servicePrice(sp, k), 0) * 100) / 100;
  const totalAmount = () => Math.round((baseAmount() + commissionAmount() + servicesAmount()) * 100) / 100;

  function reviewForm() {
    const hidden = (name,value) => `<input type="hidden" name="${name}" value="${esc(value)}">`;
    const action = user.role === "company" ? "/Companies/Booking/Review" : "/Spaces/Spaces/Review";
    const fields = {"__RequestVerificationToken":source.token(),"Selection.SpaceId":id,"Selection.BookingDate":date,"Selection.DurationType":durationType,"Selection.StartTime":startTime,"Selection.EndTime":endTime,"Selection.People":isRoom()?people:Math.max(1,picked.length)};
    return `<form method="post" action="${action}" id="workspaceSelection">${Object.entries(fields).map(([k,v])=>hidden(k,v)).join("")}${picked.map(v=>hidden("Selection.UnitIds",sp.desks.concat(sp.rooms || []).find(u => u.id === v)?.sqlId || 0)).join("")}${svcList().map(v=>hidden("Selection.ServiceIds",v.slice(3))).join("")}<button type="submit" id="bGo" class="btn btn-primary btn-lg btn-block" ${ready()?"":"disabled"}>${ready()?"Review booking":missingBookingInput()}</button></form>`;
  }
  function cta() {
    const period = durationType === "hourly" ? `${esc(NX.fmtTime(startTime))}–${esc(NX.fmtTime(endTime))} (${unitCount()} ${unitCount() === 1 ? "hour" : "hours"})` : "Full day";
    const summary = `<div class="row"><span class="muted">Date & time</span><b>${NX.fmtDate(date)} · ${period}</b></div>
       <div class="row"><span class="muted">Type</span><b>${esc(UT[unitType].label)}</b></div>
       ${isRoom() ? `<div class="row"><span class="muted">Room</span><b>${pickedRoom() ? esc(pickedRoom().name) : "Not selected"}</b></div>
       <div class="row"><span class="muted">Capacity</span><b>${pickedRoom() ? `${people || "—"} of ${pickedRoom().capacity} people` : "—"}</b></div>` : `<div class="row"><span class="muted">Desks</span><b>${picked.length ? esc(picked.map((p) => +p.slice(1)).join(", ")) : "Not selected"}</b></div>`}
       <div class="row"><span class="muted">Base price</span><b>${NX.jod(baseAmount())}</b></div>
       <div class="row"><span class="muted">Service fee (${Math.round(workspaceCommissionRate * 1000) / 10}%)</span><b>${NX.jod(commissionAmount())}</b></div>
       
       ${svcList().length ? `<div class="row"><span class="muted">Services</span><b>${esc(NX.serviceNames(svcList()).join(", "))}</b></div>
       <div class="row"><span class="muted">Services total</span><b>${servicesAmount() ? NX.jod(servicesAmount()) : "Included"}</b></div>` : ""}
       <div class="row sx-summary-total"><span>Total</span><span class="total">${NX.jod(totalAmount())}</span></div>
       ${sp.instant ? "" : `<div class="row sx-summary-status"><span class="muted">Status</span><b>Needs owner approval</b></div>`}`;
    let action;
    if (!user) {
      /* a visitor who is not signed in: keep their choice and send them to sign-up, then straight back to review it */
      const rv = "space.html?" + new URLSearchParams({id,date,durationType,type:unitType,unitIds:picked.join(","),people,startTime,endTime}).toString();
      action = `<a class="btn btn-primary btn-lg btn-block${ready() ? "" : " disabled"}" ${ready() ? "" : 'aria-disabled="true"'} href="${ready() ? NX.Auth.registerUrl(rv) : "#"}">${ready() ? "Create an account to book" : missingBookingInput()}</a><p class="hint" style="margin-top:.6rem;text-align:center">Already a member? <a class="link" href="${NX.page("login", { role: "user", next: rv })}">Sign in</a> · Booking for a company? <a class="link" href="${NX.page("register", { role: "company", next: "company-booking.html" })}">Company account</a></p>`;
    }
    else if (!canBook)
      action = `<div class="note">You are signed in as ${esc(NX.ROLES[user.role].label.toLowerCase())}. Use a member or company account to book desks.</div>`;
    else
      action = reviewForm();
    return `<div class="card pad"><h2 class="h3">Booking summary</h2>${summary}<div style="margin-top:1rem">${action}</div>
      ${sp.instant ? "" : '<p class="hint" style="margin-top:.6rem">This space confirms each booking manually.</p>'}</div>
      <div class="card pad"><h2 class="h3">Need help first?</h2><div class="stack" style="display:grid;gap:.6rem">
        ${sp.ownerEmail && canBook ? `<a class="btn btn-ghost btn-block" href="${NX.page(user.role + "-messages", { to: sp.ownerEmail, subject: "Question about " + sp.name, returnTo: here() })}">${ic("inbox")} Message the owner</a>` : ""}
        <a class="btn btn-ghost btn-block" href="${NX.page("services")}">${ic("zap")} Desk services</a>
        <a class="btn btn-ghost btn-block" href="${NX.page("experts")}">${ic("spark")} I need an expert</a></div></div>`;
  }

  const stars = (n) => NX.stars(n);
  const reviews = () =>
    sp.feedback && sp.feedback.length
      ? `<div class="card pad"><h2 class="h3">Guest reviews</h2>${sp.feedback
          .slice(0, 4)
          .map(
            (f) =>
              `<div class="row" style="display:block"><div>${stars(f.rating)} <b>${esc(f.fromName)}</b></div><p class="muted" style="margin-top:.2rem">“${esc(f.text)}”</p></div>`,
          )
          .join("")}</div>`
      : "";

  function roomList() {
    if (!periodOk()) return `<p class="hint">Choose a valid date and time to see room availability.</p>`;
    const list = roomsOf(unitType);
    const r = pickedRoom();
    const err = peopleError();
    return `<h3 class="zone-t">${UT[unitType].label}s</h3><div class="rooms">${list.map((room) => {
      const off = unavailable(room), sel = picked.includes(room.id);
      const price = durationType === "hourly" ? `${NX.jod(room.hourlyPrice)} / hour` : `${NX.jod(room.price)} / day`;
      return `<button type="button" class="room${sel ? " sel" : ""}" data-room="${room.id}" ${off ? "disabled" : ""} aria-pressed="${sel}" aria-label="${esc(room.name)}, up to ${room.capacity} people, ${off ? "unavailable for this time" : "available"}"><span class="room-n">${esc(room.name)}</span><span class="room-c">${ic("users")} Up to ${room.capacity} people</span><span class="room-p">${price}</span><span class="room-s">${off ? "Unavailable for this time" : "Available"}</span></button>`;
    }).join("")}</div>
    ${r ? `<div class="field people-f"><label for="people">How many people? <span class="hint">(max ${r.capacity})</span></label><input id="people" type="number" inputmode="numeric" min="${UT[unitType].min}" max="${r.capacity}" value="${people || ""}" placeholder="${UT[unitType].min}–${r.capacity}" aria-describedby="people-e"><div class="err" id="people-e" role="alert">${people ? esc(err) : ""}</div></div>` : `<p class="hint">Pick a room to continue.</p>`}`;
  }
  function servicePicker() {
    const opts = svcOptions();
    if (!opts.length) {
      if(user?.role!=="user"&&user?.role!=="company")return "";
      const ar=document.documentElement.lang==="ar";
      return '<section class="ws-service-section ws-no-services" aria-labelledby="workspaceServicesTitle"><h3 id="workspaceServicesTitle">'+(ar?'\u0627\u0644\u062e\u062f\u0645\u0627\u062a \u0627\u0644\u0625\u0636\u0627\u0641\u064a\u0629':'Optional add-ons')+'</h3><div><span>'+ic('check')+' '+(ar?'\u0645\u064a\u0627\u0647 \u0645\u062c\u0627\u0646\u064a\u0629':'Bottled water included free')+'</span><p>'+(ar?'\u0644\u0627 \u062a\u0648\u062c\u062f \u062e\u062f\u0645\u0627\u062a \u0625\u0636\u0627\u0641\u064a\u0629 \u0645\u0646\u0634\u0648\u0631\u0629 \u062d\u0627\u0644\u064a\u0627\u064b.':'This workspace has not published any optional add-ons.')+'</p></div></section>';
    }
    const t=text=>NX.i18n?.t(text)||text;
    return '<section class="ws-service-section" aria-labelledby="workspaceServicesTitle"><header class="ws-service-header"><span class="ws-section-symbol" aria-hidden="true">'+ic('zap')+'</span><div><h3 id="workspaceServicesTitle">'+esc(t('Optional add-ons'))+'</h3><p>'+esc(t('Optional extras from this workspace.'))+'</p></div><span class="ws-optional-tag">'+esc(t('Optional'))+'</span></header><div class="ws-service-grid" role="group" aria-label="'+esc(t('Add services to this booking'))+'">'+opts.map(k=>{
      const service=NX.SERVICES[k],name=service.en;
      const kind=/coffee|قهو/i.test(name)?'coffee':/project|عرض/i.test(name)?'projector':/snack|وجبات|وجبة/i.test(name)?'snacks':/tea|شاي/i.test(name)?'tea':'other';
      const symbol=kind==='other'?ic(service.icon):'<svg class="i" aria-hidden="true"><use href="/assets/icons/bootstrap-services.svg#'+kind+'"/></svg>';
      return '<label class="ws-service-card" data-service-kind="'+kind+'"><input type="checkbox" data-svc="'+esc(k)+'"'+(services.includes(k)?' checked':'')+'><span class="ws-service-icon" aria-hidden="true">'+symbol+'</span><span class="ws-service-copy"><strong>'+esc(name)+'</strong><small>'+esc(NX.priceTag(sp,k))+'</small></span><span class="ws-service-check" aria-hidden="true">'+ic('check')+'</span></label>';
    }).join('')+'</div><p class="ws-service-note">'+ic('shield')+'<span>'+esc(t('Only selected extras are added to your booking total.'))+'</span></p></section>';
  }
  /* ---------- 3D floor map: every zone and every room of the space ---------- */
  let floor = null, inspected = null, floorMode = null, floorView = null, floorCamera = null;
  const galleryCard = () => {
    const has = (sp.photos && sp.photos.length) || sp.pano;
    return has ? `<section class="card pad ph-card" aria-label="Photos"><div id="f3photos" class="ph-wrap"></div></section>` : "";
  };
  const ZONES = { quiet: ["Quiet", "Focus time, no calls"], social: ["Social", "Talk and collaborate"] };
  const mapFocus = () => (isRoom() ? unitType : selectedZone || "all");
  const pickerCard = () => {
    if (!NX.Room3D) return "";
    const total = sp.desks.length + (sp.rooms || []).length;

    const chips = isRoom() ? "" : `<div class="zf" role="group" aria-label="Filter the map by zone">
        <button type="button" data-zf="" aria-pressed="${!selectedZone}"><b>All desks</b><small>${freeN()} free</small></button>
        ${["quiet", "social"].filter((z) => zoneDesks(z).length).map((z) => `<button type="button" data-zf="${z}" aria-pressed="${selectedZone === z}"><b>${ZONES[z][0]}</b><small>${ZONES[z][1]} · ${zoneFreeN(z)} free</small></button>`).join("")}</div>`;
    const sel = picked.map((k) => sp.desks.concat(sp.rooms || []).find((u) => u.id === k)).filter(Boolean);
    const tray = sel.length
      ? `<ul class="sel-tray" aria-label="Your pick">${sel.map((u) => `<li><span class="sd"></span><b>${u.type ? esc(u.name) : "Desk " + (+String(u.id).replace(/\D/g, ""))}</b>${u.zone ? `<small>${ZONES[u.zone] ? ZONES[u.zone][0] : ""}</small>` : ""}<button type="button" data-unpick="${u.id}" aria-label="Remove">${ic("close")}</button></li>`).join("")}</ul>`
      : `<p class="sel-empty">${ic("pointer") || ""}${isRoom() ? "Inspect a marked room, then select it." : "Inspect a marked desk, then select it."}</p>`;
    const list = isRoom()
      ? ""
      : `<details class="dl"${sp.layout?.unplaced?.length ? " open" : ""}><summary>${ic("list") || ""}<span>Prefer a list? Choose your desk here</span></summary>${["quiet", "social"].filter((z) => zoneDesks(z).length).map((z) => `<div class="dl-g"><h4><i class="z-${z}"></i>${ZONES[z][0]} zone <small>${zoneFreeN(z)} free</small></h4><div class="desks">${zoneDesks(z).map((d) => `<button type="button" class="desk${picked.includes(d.id) ? " sel" : ""}" data-desk="${d.id}" ${unavailable(d) || !periodOk() ? "disabled" : ""} aria-pressed="${picked.includes(d.id)}" aria-label="Desk ${+d.id.slice(1)}, ${unavailable(d) ? "unavailable" : "available"}">${+d.id.slice(1)}</button>`).join("")}</div></div>`).join("")}</details>`;
    return `<section class="pk" aria-label="Pick on the map"><div class="pk-h"><h3 class="zone-t">${ic("layers") || ""}Pick it on the map</h3><p class="hint">${isRoom() ? "Rooms are highlighted. Drag to turn the floor." : "Drag to turn the floor and inspect a desk before selecting it."}</p></div>${chips}
      <div id="f3host" class="r3d-host"${total > 16 ? ' style="aspect-ratio:16/11"' : ""}></div>
      <div class="legend"><span><i></i>Available</span><span><i class="b"></i>Taken / blocked</span><span><i class="s"></i>Your pick</span></div>${tray}${list}</section>`;
  };
  function togglePick(k) {
    picked = picked.includes(k) ? picked.filter((x) => x !== k) : picked.concat(k);
    if (picked.length > 8) {
      picked.pop();
      NX.toast("You can book up to 8 desks at once.", true);
    }
  }
  function pick3d(uid, kind) {
    if (!periodOk()) { NX.toast(scheduleError || "Choose a valid start and end time first.", true); return; }
    if (kind === "room") {
      const r = (sp.rooms || []).find((x) => x.id === uid);
      if (!r || unavailable(r)) return;
      unitType = r.type;
      picked = [uid];
      if (people > r.capacity) people = r.capacity;
      if (durationType === "hourly" && !startTime) setDefaultHourRange();
    } else {
      const d = sp.desks.find((x) => x.id === uid);
      if (!d || unavailable(d)) return;
      if (unitType !== "desk") { unitType = "desk"; picked = []; }
      togglePick(uid);
    }
    history.replaceState(null, "", here());
    render();
  }
  function mountFloor() {
    if (floor) { try { floor.destroy(); } catch (e) { /* host already gone */ } floor = null; }
    const host = $("#f3host", root);
    if (!host || !NX.Room3D) return;
    try {
      floor = NX.BookingExplorer.mount(host, { desks: sp.desks, rooms: sp.rooms || [], picked, focus: mapFocus(), layout: sp.layout, durationType, verified: periodOk(), inspected, mode: floorMode, view: floorView, camera: floorCamera,
        singleRoom:true, onInspect: id => { inspected = id; }, onMode: mode => { floorMode = mode; }, onView: view => { floorView = view; }, onCamera: camera => { floorCamera = camera; }, onPick: pick3d, label: "3D floor map of " + sp.name });
    } catch (e) { host.remove(); root.querySelector(".dl")?.setAttribute("open",""); }
  }
  function render() {
    root.innerHTML = `<a class="back" href="${user?.role === "owner" ? "/Owners/Inventory" : NX.page("spaces")}">${ic("arrow-l")} <span>${user?.role === "owner" ? "Back to my spaces" : "All spaces"}</span></a>
    ${source.initial.notice ? `<div class="note" role="alert">${esc(source.initial.notice)}</div>` : ""}<header class="sx-hero${sp.cover ? " sx-has-cover" : ""}" style="--h:${sp.hue}">${sp.cover ? `<img class="sx-cover-image" src="${esc(sp.cover)}" alt=""/><span class="sx-cover-shade" aria-hidden="true"></span>` : ""}<div class="ws-hero-content"><div style="display:flex;justify-content:space-between;gap:1rem;align-items:flex-start"><h1>${esc(sp.name)}</h1>
      ${canSave ? `<button class="fav-b${fav ? " on" : ""}" id="favBtn" type="button" aria-pressed="${fav}" aria-label="Save space">${ic("heart")}</button>` : ""}</div>
      <div class="meta"><span>${ic("pin")} ${esc(sp.area)}, ${esc(sp.city)}</span>${root.dataset.mapLink ? `<a class="ws-map-jump ws-map-directions" href="${esc(root.dataset.mapLink)}" target="_blank" rel="noopener noreferrer">${ic("arrow-r")}<span>${root.dataset.mapExact === "true" ? "Get directions" : "Search the area"}</span></a>` : ""}${sp.rating ? `<span class="rate">${ic("star")}${sp.rating}</span>` : ""}<span>${ic("desk")} <b>${freeN()}</b> of ${sp.desks.length} desks free</span>${(sp.rooms || []).length ? `<span>${ic("building")} <b>${(sp.rooms || []).length}</b> rooms</span>` : ""}<span class="ws-rate-meta">${ic("wallet")} <b>${NX.jod(sp.price)}</b> / desk / day</span><span class="ws-rate-meta">${ic("clock")} <b>${NX.jod(sp.hourlyPrice)}</b> / desk / hour</span></div>
      ${sp.description ? `<p class="muted" style="max-width:46rem;margin-top:.6rem">${esc(sp.description)}</p>` : ""}
      <div class="chips-i">${sp.am.map((a) => `<span class="tag">${esc(NX.AMENITIES[a] || a)}</span>`).join("")}${sp.hours ? `<span class="tag">${ic("clock")} ${esc(sp.hours.replace(/\b\d{1,2}:\d{2}\b/g, (time) => NX.fmtTime(time)))}</span>` : ""}</div></div></header>
    <div class="detail"><div class="stack-l" style="display:grid;gap:1.2rem;align-content:start">${user?.role==="user"?"":galleryCard()}<div class="card pad sx-booking-panel">
      <h2 class="h3 sx-step-heading sx-step-one">What would you like to book?</h2>
      <div class="type-options" role="group" aria-label="Booking type">${["desk", "private", "team"].map((t) => {
        const free = t === "desk" ? freeN() : roomFree(t), total = t === "desk" ? sp.desks.length : roomsOf(t).length;
        return `<button type="button" class="type-choice${unitType === t ? " is-selected" : ""}" data-type="${t}" aria-pressed="${unitType === t}" ${total ? "" : "disabled"}><span class="zone-choice-icon">${ic(UT[t].icon)}</span><span class="zone-choice-copy"><b>${UT[t].label}</b><small>${UT[t].note}</small></span><span class="zone-choice-count">${total ? `${free} of ${total} free` : "Not offered"}</span></button>`;
      }).join("")}</div>
      ${isRoom() ? "" : `${hint ? `<div class="hint-d">You were looking at the “${esc(hint)}” — pick any free desk that suits you.</div>` : ""}
      `}
      ${user?.role==="user" ? `<h3 class="sx-step-heading sx-step-two">${NX.i18n?.rtl?"اختاري التاريخ والمدة":"Choose date and booking length"}</h3>`:""}<div class="booking-period">
        <div class="field"><label for="durationType">Booking length</label><select id="durationType"><option value="daily"${durationType === "daily" ? " selected" : ""}>By day</option><option value="hourly"${durationType === "hourly" ? " selected" : ""}>By the hour</option></select></div>
        <div class="field"><label for="bookingDate">Date</label><input id="bookingDate" type="date" min="${NX.todayISO}" max="${NX.addDays(NX.todayISO, bookingWindow)}" value="${esc(date)}" required></div>
        ${durationType === "hourly" ? (() => { const range = hourlyRange(); return `<div class="field"><label for="startTime">Start time</label><select id="startTime">${timeOptions(range.first, Math.max(range.first, range.last - 30), startTime)}</select></div><div class="field"><label for="endTime">End time</label><select id="endTime">${timeOptions(range.first + 30, range.last, endTime,true)}</select></div>`; })() : `<div class="field"><span class="lb">Daily rate</span><b>${isRoom() ? "per room" : NX.jod(sp.price) + " / desk"}</b></div>`}
      </div>${checkingAvailability ? `<p class="hint" role="status">${NX.i18n?.rtl ? "جارٍ التحقق من التوفر…" : "Checking availability…"} </p>` : ""}${scheduleError ? `<p class="err" role="alert">${esc(scheduleError)}</p>` : ""}
      ${pickerCard()}${isRoom() ? roomList() : ""}
    ${servicePicker()}</div>${user?.role==="user"?galleryCard():""}${reviews()}</div><aside class="sticky" id="side">${cta()}</aside></div>`;
    if(ownerPreview){
      const nav=document.createElement('div');nav.className='owner-preview-bar';const copy=document.createElement('div');const label=document.createElement('strong');label.textContent=NX.i18n.t('Public workspace preview');const desc=document.createElement('span');desc.textContent=NX.i18n.t('See your published workspace as a visitor. No booking is submitted.');copy.append(label,desc);nav.append(copy);const manage=document.createElement('a');manage.className='btn btn-primary';manage.href='/Owners/Inventory?space='+encodeURIComponent(id);manage.textContent=NX.i18n.t('Manage workspace');nav.append(manage);root.querySelector('.back')?.after(nav);
      const summary=root.querySelector('#side>.card');if(summary){const h=summary.querySelector('h2');if(h)h.textContent=NX.i18n.t('Preview booking summary');const note=summary.querySelector('.note');if(note)note.textContent=NX.i18n.t('Preview only. Customers can complete a booking from their own accounts.');}
      root.querySelector('#side>.card:nth-child(2)')?.classList.add('owner-preview-help');
    }
    document.body.dataset.themedControls="";
    root.querySelectorAll("select").forEach(select=>select.dataset.nxSelect="");
    if(NX.FormControls)NX.FormControls.enhance(root);
    else if(!document.getElementById("spaceFormControls")){
      const css=document.createElement("link");css.rel="stylesheet";css.href="/shared/components/form-controls.css";document.head.append(css);
      const js=document.createElement("script");js.id="spaceFormControls";js.src="/js/workspace-controls.js";document.body.append(js);
    }
    mountFloor();
    if (NX.photoGallery && $("#f3photos", root)) {
      // The standalone workspace layout does not render the shared dialog.
      if(!document.getElementById("dlg")){
        const dialog=document.createElement("dialog");
        dialog.id="dlg";dialog.className="dlg";dialog.setAttribute("aria-labelledby","dlg-t");
        document.body.append(dialog);
      }
      NX.photoGallery($("#f3photos", root), sp.photos, sp.name, sp.pano);
    }

    if (user?.role==="user" && sp.cover) {
      const host=$("#f3photos",root),cover=root.querySelector(".sx-hero .sx-cover-image"),first=host?.querySelector(".ph-t[data-i]"),pano=host?.querySelector(".ph-t[data-pano]");
      if(cover&&(first||pano)){
        const controls=document.createElement("div");controls.className="ws-cover-gallery-actions";
        if(first){const b=document.createElement("button");b.type="button";b.innerHTML=ic("image")||ic("file");b.append(document.createTextNode((NX.i18n?.rtl?"عرض كل الصور":"View all photos")+" ("+(sp.photos?.length||1)+")"));b.addEventListener("click",()=>first.click());controls.append(b);}
        if(pano){const b=document.createElement("button");b.type="button";b.textContent=NX.i18n?.rtl?"جولة 360°":"360° tour";b.addEventListener("click",()=>pano.click());controls.append(b);}
        cover.after(controls);host.closest(".ph-card").hidden=true;
      }
    }

  }
  function setDefaultHourRange() {
    const parts=new Intl.DateTimeFormat('en-GB',{timeZone:'Asia/Amman',hour:'2-digit',minute:'2-digit',hourCycle:'h23'}).formatToParts(new Date());
    const current=Number(parts.find(p=>p.type==='hour').value)*60+Number(parts.find(p=>p.type==='minute').value);
    const earliest=date===NX.todayISO?Math.floor(current/30+1)*30:0;
    const range=hoursRanges().find(([lo,hi])=>Math.max(Math.ceil(lo/30)*30,earliest)+30<=hi);
    if(!range){startTime='';endTime='';return;}
    const next=Math.max(Math.ceil(range[0]/30)*30,earliest);startTime=fmtTime(next);endTime=fmtTime(Math.min(Math.floor(range[1]/30)*30,next+60));
  }
  async function refreshAvailability() {
    const revision = ++availabilityRevision;
    checkingAvailability = false;
    scheduleError = "";
    if (!date || date < NX.todayISO || date > NX.addDays(NX.todayISO, bookingSettings.bookingWindow)) {
      scheduleError = !date
        ? "Choose a booking date."
        : date < NX.todayISO
          ? "Pick today or a future date."
          : `You can book up to ${bookingWindow} days ahead.`;
      picked = [];
      render();
      return;
    }
    if (durationType === "hourly" && (!startTime || !endTime || startTime >= endTime)) {
      scheduleError = "Choose a valid start and end time.";
      picked = [];
      render();
      return;
    }
    checkingAvailability = true;
    render();
    try {
      const next = await source.space(id, date, { durationType, startTime, endTime });
      if (revision !== availabilityRevision) return;
      sp = next;
      picked = picked.filter((uid) => !unavailable(sp.desks.concat(sp.rooms || []).find((u) => u.id === uid) || { busy: true }));
    } catch (error) {
      if (revision !== availabilityRevision) return;
      scheduleError = error.message;
      picked = [];
    }
    checkingAvailability = false;
    render();
  }
  root.addEventListener("click", async (e) => {
    const target = e.target instanceof Element ? e.target : e.target?.parentElement;
    const dc = target?.closest("[data-date]");
    if (dc) {
      date = dc.dataset.date;
      history.replaceState(null, "", here());
      await refreshAvailability();
      return;
    }
    const zf = target?.closest("[data-zf]");
    if (zf) {
      selectedZone = zf.dataset.zf;
      history.replaceState(null, "", here());
      render();
      return;
    }
    const up = target?.closest("[data-unpick]");
    if (up) {
      picked = picked.filter((x) => x !== up.dataset.unpick);
      history.replaceState(null, "", here());
      render();
      return;
    }
    const tc = target?.closest("[data-type]");
    if (tc && !tc.disabled) {
      unitType = tc.dataset.type;
      picked = [];
      people = 0;
      if (isRoom() && durationType === "hourly" && !startTime) setDefaultHourRange();
      history.replaceState(null, "", here());
      render();
      return;
    }
    const rm = target?.closest("[data-room]");
    if (rm && !rm.disabled) {
      if (!periodOk()) return;
      inspected = rm.dataset.room;
      picked = [rm.dataset.room];
      const r = pickedRoom();
      if (people > r.capacity) people = r.capacity;
      render();
      const t = $(`[data-room="${rm.dataset.room}"]`, root);
      if (t) t.focus();
      return;
    }
    const d = target?.closest("[data-desk]");
    if (d && !d.disabled) {
      const k = d.dataset.desk;
      if (!periodOk()) return;
      inspected = k;
      togglePick(k);
      render();
      const s = $(`[data-desk="${k}"]`, root);
      if (s) s.focus();
      return;
    }
    if (target?.closest("#favBtn")) {
      try { fav = await source.toggleFavorite("space", id); } catch (error) { NX.toast(error.message, true); return; }
      render();
      NX.toast(fav ? "Saved to favourites." : "Removed from favourites.");
    }
  });
  root.addEventListener("change", (event) => {
    const c = event.target.closest && event.target.closest("[data-svc]");
    if (!c) return;
    services = c.checked ? Array.from(new Set(services.concat(c.dataset.svc))) : services.filter((k) => k !== c.dataset.svc);
    history.replaceState(null, "", here());
    const side = $("#side", root);
    if (side) side.innerHTML = cta();
  });
  root.addEventListener("input", (event) => {
    if (event.target.id !== "people") return;
    people = Math.floor(Number(event.target.value)) || 0;
    const e = $("#people-e", root);
    if (e) e.textContent = people ? peopleError() : "";
    const side = $("#side", root);
    if (side) side.innerHTML = cta();
  });
  root.addEventListener("change", async (event) => {
    if (event.target.id === "durationType") {
      durationType = event.target.value;
      picked = [];
      if (durationType === "hourly") setDefaultHourRange();
      else { startTime = ""; endTime = ""; }
      await refreshAvailability();
    } else if (event.target.id === "bookingDate") {
      date = event.target.value;
      if (durationType === "hourly") setDefaultHourRange();
      history.replaceState(null, "", here());
      await refreshAvailability();
    } else if (event.target.id === "startTime" || event.target.id === "endTime") {
      startTime = $("#startTime", root)?.value || "";
      endTime = $("#endTime", root)?.value || "";
      if (event.target.id === "startTime" && !validHourlyPeriod()) {
        const start=minutes(startTime),range=hoursRanges().find(([lo,hi])=>start>=lo&&start+30<=hi);
        endTime=range?fmtTime(Math.min(Math.floor(range[1]/30)*30,start+60)):'';
      }
      history.replaceState(null, "", here());
      await refreshAvailability();
    }
  });
  root.addEventListener("submit", event => { if(event.target.id === "workspaceSelection") { const button=event.target.querySelector("button[type=submit]"); if(button.disabled){event.preventDefault();return;} button.disabled=true; } });
  window.addEventListener("pageshow", event => { if(event.persisted) render(); });
  render();
  if(location.hash==="#workspaceServicesTitle")requestAnimationFrame(()=>document.getElementById("workspaceServicesTitle")?.scrollIntoView({block:"center"}));
  if(NX.qs("book") === "True" || NX.qs("book") === "true") requestAnimationFrame(()=>document.getElementById("spaceRoot").scrollIntoView({block:"start"}));
  } catch (error) {
    console.error("NEXUS space page failed to load:", error);
    if (root) {
      root.innerHTML = `<div class="card pad"><h2 class="h3">We couldn’t load this space</h2><p class="hint">${esc(error?.message || "Please refresh the page and try again.")}</p><a class="btn btn-primary" href="${NX.page("spaces")}">Back to spaces</a></div>`;
    }
  }
});




