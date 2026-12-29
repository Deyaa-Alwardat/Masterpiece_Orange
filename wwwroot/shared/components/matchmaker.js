/* NEXUS — shared component: AI Expert Matchmaker + expert directory + consultation booking.
   Used by the public Experts page, the member portal (AI matchmaking) and the company booking page.
   SQL expert pages use Ollama recommendations; static legacy pages retain the keyword preview.
   NX.Matchmaker.mount(root, { compact, onBooked, showUpcomingSessions }) */
(function () {
  "use strict";
  const NX = window.NX;
  const esc = NX.esc;
  const ic = NX.ic;

  NX.Matchmaker = {
    async mount(root, opts) {
      opts = opts || {};
      const [experts, spaces] = await Promise.all([NX.Api.experts(), NX.Api.spaces(NX.todayISO)]);
      const user = NX.Auth.user();
      const canBook = !!user && (user.role === "user" || user.role === "company");
      let favs = { experts: [] };
      if (canBook) favs = await NX.Api.favorites();
      const sname = (id) => (spaces.find((s) => s.id === id) || { name: "" }).name;
      let problem = "";
      let token = 0;

      root.innerHTML = `
        <div id="bookingNotice" class="booking-notice" role="status" aria-live="polite" tabindex="-1" hidden></div>
        <div class="ai-panel card" id="aiPanel">
          <div class="ai-glow" aria-hidden="true"></div>
          <label class="sr" for="mtIn">Describe your problem</label>
          <textarea id="mtIn" rows="3" maxlength="1200" placeholder="e.g. My online store gets visitors but very few orders, and I don't know why…"></textarea>
          <div class="ai-bar">
            <div class="pills" id="examples">
              <button type="button" class="pill" data-example="My online store has lots of traffic but weak sales and I don't know why.">Weak store sales</button>
              <button type="button" class="pill" data-example="Our database queries are slow and the app lags when many users log in.">Slow database</button>
              <button type="button" class="pill" data-example="I need someone to review a partnership agreement before I sign it.">Contract review</button>
              <button type="button" class="pill" data-example="I want a pricing strategy for my new startup and a clear growth plan.">Pricing strategy</button>
            </div>
            <button class="btn btn-primary" id="mtGo" type="button">${ic("zap")} Find my expert<kbd>Ctrl ↵</kbd></button>
          </div>
          <div id="mtOut" class="mt-out" aria-live="polite"></div>
        </div>
        <div id="consBox"></div>
        <section class="ex-market">
          <div class="section-head" ><h2>Browse all experts</h2><p class="muted">Filter by name or specialty and book a session directly.</p></div>
          <div class="tools-row">
            <div class="field grow"><label class="sr" for="eQ">Search</label><input id="eQ" type="search" placeholder="Search by name or title…"></div>
            <div class="field"><label class="sr" for="eNeed">Specialty</label><select id="eNeed"></select></div>
            <div class="field"><label class="sr" for="eCity">City</label><select id="eCity"></select></div>
            <div class="field"><label class="sr" for="eWhere">Where</label><select id="eWhere"></select></div>
            <label class="chk ex-open"><input type="checkbox" id="eOpen"> Open times only</label>
            <span class="count" id="exCount"></span>
          </div>
          <div class="ex-list" id="exList"></div>
        </section>`;

      const $ = (s) => NX.$(s, root);
      const ta = $("#mtIn"),
        out = $("#mtOut"),
        btn = $("#mtGo");
      const rate = (r) => (r ? `<span class="rate">${ic("star")}${r}</span>` : "");
      const modeTags = (e) =>
        e.modes.map((m) => `<span class="tag">${esc(MODES[m].en)}</span>`).join("");
      const heart = (e) =>
        canBook
          ? `<button class="fav${favs.experts.includes(e.id) ? " on" : ""}" data-fav="${e.id}" type="button" aria-label="Save ${esc(e.name)}" aria-pressed="${favs.experts.includes(e.id)}">${ic("heart")}<svg class="i nx-heart-filled" viewBox="0 0 24 24" aria-hidden="true"><path fill="currentColor" stroke="none" d="M12 21.35 10.55 20.03C5.4 15.36 2 12.28 2 8.5 2 5.42 4.42 3 7.5 3c1.74 0 3.41.81 4.5 2.09A5.99 5.99 0 0 1 16.5 3C19.58 3 22 5.42 22 8.5c0 3.78-3.4 6.86-8.55 11.54Z"/></svg></button>`
          : "";

      /* where + when an expert is available (shown on every expert card) */
      const where = (e) => {
        const bits = [];
        if (e.modes.includes("space") && e.spaceName) bits.push(`<span class="wh">${ic("building")}<span>${esc(e.spaceName)}</span></span>`);
        if (e.modes.includes("online")) bits.push(`<span class="wh">${ic("video")}<span>Online</span></span>`);
        if (e.modes.includes("inperson")) bits.push(`<span class="wh">${ic("user")}<span>In person</span></span>`);
        return bits.join("");
      };
      const when = (e) =>
        e.slotCount
          ? `<span class="av on">${ic("clock")}<span>Next: ${esc(e.nextSlot)}</span><small>${e.slotCount} open this week</small></span>`
          : `<span class="av off">${ic("clock")}<span>No open times this week</span></span>`;
      const availRow = (e) => `<div class="ex-avail"><div class="ex-where">${where(e)}</div>${when(e)}</div>`;

      /* ---------- AI panel ---------- */
      const needLabel = (id) => (NEEDS[id] && NEEDS[id].en) || id;
      const matchCard = (m, i) => `<article class="match" data-expert-id="${esc(m.e.id)}" style="--n:${i}">${NX.userAvatar ? NX.userAvatar(m.e) : NX.avatar(m.e.name)}
        <div><div style="display:flex;gap:.7rem;align-items:center;flex-wrap:wrap"><h3>${esc(m.e.name)}</h3>${rate(m.e.rating)}</div><div class="sub">${esc(m.e.title || "")}</div></div>
        <div class="ring" style="--p:0" data-p="${m.pct}" aria-label="${m.pct}% match"><span>${m.pct}%</span></div>
        <p class="why"><b>Why this expert?</b> Listed specialties include ${esc(m.cov.map(needLabel).join(" and "))}. ${esc(m.e.why || "")}${m.here ? " Currently at your space." : ""}</p>
        ${availRow(m.e)}
        <div class="m-foot"><div class="pills">${modeTags(m.e)}<a class="tag" href="${NX.page("experts", { expert: m.e.id })}">View profile</a></div><button class="btn btn-primary btn-sm" data-consult="${m.e.id}" type="button">Book a consultation</button></div></article>`;

      async function run() {
        if (btn.disabled) return;
        const text = ta.value.trim();
        problem = text;
        const my = ++token;
        if (text.length < 12 || text.length > 1200) {
          out.innerHTML =
            '<div class="note">Write a sentence or two: what are you trying to achieve and where are you stuck?</div>';
          ta.focus();
          return;
        }
        if (typeof NX.Api.matchExperts === "function") {
          btn.disabled = true;
          out.setAttribute('aria-busy', 'true');
          out.innerHTML = `<div class="think" role="status"><div class="st on"><span class="d"></span><span>AI is comparing specialties, ratings and public profiles…</span></div></div>`;
          NX.i18n.walk?.(out);
          try {
            const result = await NX.Api.matchExperts(text);
            if (my !== token) return;
            out.innerHTML = `<div class="recommended-heading"><span class="matchmaking-kicker">AI recommendations</span><h2>Your expert shortlist</h2><p>Specialty fit first, then review reliability and completed sessions. Up to 3 experts; you decide.</p></div>` +
              (result.matches.length ? result.matches.map(match => {
                const e = experts.find(expert => expert.id === match.expert.id);
                return `<article class="match match-real-ai no-tilt" data-expert-id="${esc(e.id)}">${NX.userAvatar ? NX.userAvatar(e) : NX.avatar(e.name)}<div><h3>${esc(e.name)}</h3><div class="sub">${esc(e.title)}</div></div><span class="mt-ai-rank">#${match.rank}</span><div class="mt-ai-facts">${e.rating ? rate(e.rating) : '<span>Not rated yet</span>'}<span>${esc(match.reviewCount ?? 0)} <span>reviews</span></span><span>${esc(e.n)} <span>completed sessions</span></span><b>${NX.jod(e.rate)} <span>/ session</span></b></div><span class="mt-ai-fit">${match.fit === "direct" ? "Direct specialty fit" : "Related specialty — review the scope"}</span><p class="why"><b>Why this expert?</b> <span data-no-i18n>${esc(match.reason)}</span></p><details class="mt-ai-evidence"><summary>Evidence from the public profile</summary>${(match.evidence || []).map(quote => `<q data-no-i18n>${esc(quote)}</q>`).join("")}<small>Profile statements are self-described, not independently verified credentials.</small></details><div class="pills">${e.skills.slice(0,5).map(skill => `<span class="tag">${esc(skill)}</span>`).join('')}</div>${availRow(e)}<div class="m-foot"><span class="muted">You choose. Nothing is booked automatically.</span><button class="btn btn-primary btn-sm" data-consult="${esc(e.id)}" type="button">Review expert & session</button></div></article>`;
              }).join('') : `<div class="note">${esc(result.outcome === 'clarify' ? 'Tell us the specialty, task or problem you need help with.' : 'No suitable approved expert was found. Try clarifying the specialty or browse the directory below.')}</div>`);
          } catch (error) {
            out.innerHTML = `<div class="note" role="alert">${esc(error.message || 'Matching failed. Try again or browse the directory below.')}</div>`;
          } finally {
            btn.disabled = false; out.setAttribute('aria-busy','false'); NX.i18n.walk?.(out);
          }
          return;
        }
        if (!NX.Ai || typeof NX.Ai.detect !== "function") {
          out.innerHTML =
            '<div class="note">The local matchmaker could not load. Refresh the page and try again.</div>';
          return;
        }
        btn.disabled = true;
        const steps = [
          "Reading your problem",
          "Detecting the fields involved",
          "Ranking experts by fit",
        ];
        out.innerHTML = `<div class="think">${steps.map((s) => `<div class="st"><span class="d"></span>${s}…</div>`).join("")}</div>`;
        try {
          const rows = NX.$$(".st", out);
          for (let i = 0; i < rows.length; i++) {
            rows[i].classList.add("on");
            await NX.sleep(NX.reduced ? 0 : 450);
            if (my !== token) return;
            rows[i].classList.replace("on", "ok");
          }
          const needs = NX.Ai.detect(text);
          if (!needs.length) {
            out.innerHTML =
              '<div class="note">No specialty keywords matched this description. Add the area, tool or goal — or browse experts below. This is local keyword matching, not an external AI model.</div><button class="btn btn-ghost btn-sm" type="button" id="mtRefine">Refine search</button>';
            NX.$("#mtRefine", out)?.addEventListener("click", () => ta.focus());
            return;
          }
          let mine = [];
          try {
            if (canBook) mine = (await NX.Api.bookings()).map((b) => b.spaceId);
          } catch (e) {}
          if (my !== token) return;
          const res = NX.Ai.match(needs, experts, mine);
          out.innerHTML = `<div class="needs"><b class="muted">Likely needs</b>${needs.map((n) => `<span class="tag acc">${esc(needLabel(n))}</span>`).join("")}</div>${
            res.length
              ? res.map(matchCard).join("")
              : '<div class="note">No approved expert covers this field yet. Try describing it differently.</div><button class="btn btn-ghost btn-sm" type="button" id="mtRefine">Refine search</button>'
          }<p class="muted" style="font-size:var(--text-sm)">Local keyword matching on listed specialties and ratings — not an external AI service. Suggestions only; you choose.</p>`;
          NX.$("#mtRefine", out)?.addEventListener("click", () => ta.focus());
          requestAnimationFrame(() =>
            NX.$$(".ring", out).forEach((r) => {
              r.style.transition = "none";
              let p = 0;
              const t = +r.dataset.p;
              const f = () => {
                p = Math.min(t, p + 3);
                r.style.setProperty("--p", p);
                if (p < t) requestAnimationFrame(f);
              };
              NX.reduced ? r.style.setProperty("--p", t) : f();
            }),
          );
        } catch (error) {
          out.innerHTML = `<div class="note">${esc(error.message || "Matching failed. Try again or browse the directory below.")}</div>`;
        } finally {
          if (my === token) btn.disabled = false;
        }
      }
      btn.addEventListener("click", run);
      ta.addEventListener("keydown", (e) => {
        if (e.key === "Enter" && (e.ctrlKey || e.metaKey)) run();
      });
      NX.$$("[data-example]", root).forEach((b) =>
        b.addEventListener("click", () => {
          ta.value = b.dataset.example;
          ta.focus();
        }),
      );

      /* ---------- directory ---------- */
      const fq = $("#eQ"),
        fn = $("#eNeed"),
        list = $("#exList"),
        count = $("#exCount"),
        fw = $("#eWhere"),
        fc = $("#eCity"),
        fo = $("#eOpen");
      /* Directory filters use published profile data, including all Jordanian governorates. */
      const publicDirectory=opts.publicDirectory===true;
      const ar=NX.i18n.rtl;
      const normSearch=v=>String(v??"").normalize("NFKD").replace(/[\u064B-\u065F\u0670\u0640]/g,"").replace(/[أإآٱ]/g,"ا").replace(/ى/g,"ي").toLowerCase().replace(/[’'`]/g,"").replace(/[\s_\-]+/g," ").trim();
      const governorates=[
        ["Amman","عمّان","عمان"],["Irbid","إربد","اربد"],["Zarqa","الزرقاء","زرقاء"],
        ["Balqa","البلقاء","السلط","Salt","بلقاء"],["Madaba","مادبا"],["Karak","الكرك","كرك"],
        ["Tafilah","الطفيلة","Tafila","طفيلة"],["Ma'an","معان","Maan","Ma-an"],
        ["Aqaba","العقبة","عقبة"],["Mafraq","المفرق","مفرق"],["Jerash","جرش","Jarash"],["Ajloun","عجلون"]
      ];
      const govOf=city=>governorates.find(g=>g.some(alias=>normSearch(alias)===normSearch(city)));
      const cityKey=city=>publicDirectory?(govOf(city)?.[0]||city):city;
      const myCity=cityKey((user&&user.city)||"");
      const cityCount={};
      experts.forEach(e=>{const key=cityKey(e.city);if(key)cityCount[key]=(cityCount[key]||0)+1;});
      const nearN = myCity ? cityCount[myCity] || 0 : 0;
      if(publicDirectory){
        const ordered=[...governorates.map(g=>g[0]),...Object.keys(cityCount).filter(c=>!govOf(c)).sort()];
        const display=c=>ar?(govOf(c)?.[1]||c):c;
        fc.replaceChildren(new Option(ar?"كل المحافظات":"All governorates",""));
        if(myCity)fc.append(new Option((ar?"محافظتي":"My governorate")+" · "+display(myCity)+" ("+nearN+")","near"));
        for(const c of ordered)fc.append(new Option(display(c)+" ("+(cityCount[c]||0)+")",c));
        for(const option of fc.options){const g=govOf(option.value==="near"?myCity:option.value);if(g)option.dataset.searchText=g.join(" ");} fc.value="";
      }else{
        fc.innerHTML='<option value="">All cities</option>'+(nearN?`<option value="near">Near me · ${esc(myCity)} (${nearN})</option>`:"")+Object.keys(cityCount).sort().map(c=>`<option value="${esc(c)}">${esc(c)} (${cityCount[c]})</option>`).join("");
        if(nearN)fc.value="near";
      }
      // Restore directory filters from compatible legacy URLs without changing ordinary browsing.
      const initialSearch = publicDirectory ? (NX.qs("search") || "").trim() : "";
      if (initialSearch) fq.value = initialSearch;
      const initialCity = publicDirectory ? (NX.qs("city") || "").trim() : "";
      if (initialCity) {
        const selectedCity = cityKey(initialCity);
        if (![...fc.options].some(option => option.value === selectedCity)) fc.append(new Option(initialCity, selectedCity));
        fc.value = selectedCity;
      }
      const rawMaxPrice = publicDirectory ? NX.qs("maxPrice") : null;
      let maxPrice = rawMaxPrice != null && String(rawMaxPrice).trim() !== "" && Number.isFinite(Number(rawMaxPrice)) ? Number(rawMaxPrice) : null;
      if (maxPrice !== null) {
        const priceFilter = document.createElement("button");
        priceFilter.type = "button";
        priceFilter.className = "pill";
        const label = ar ? "الحد الأعلى للسعر" : "Maximum price";
        priceFilter.textContent = label + ": " + NX.jod(maxPrice) + " ×";
        priceFilter.setAttribute("aria-label", (ar ? "إزالة فلتر السعر" : "Clear maximum price filter") + ": " + NX.jod(maxPrice));
        count.before(priceFilter);
        priceFilter.addEventListener("click", () => {
          maxPrice = null;
          priceFilter.remove();
          const url = new URL(location.href);
          url.searchParams.delete("maxPrice");
          history.replaceState(history.state, "", url.pathname + url.search + url.hash);
          renderList();
        });
      }
      const sameCity=e=>!!myCity&&cityKey(e.city)===myCity;

      const cityChip = (e) => (e.city ? `<span class="ex-city${sameCity(e) ? " near" : ""}">${ic("pin")}${esc(e.city)}${sameCity(e) ? " · near you" : ""}</span>` : "");
      const places = [...new Map(experts.filter((e) => e.modes.includes("space") && e.spaceName).map((e) => [e.spaceId, e.spaceName])).entries()];
      fw.innerHTML =
        '<option value="">Any place</option><option value="online">Online</option><option value="inperson">In person</option>' +
        places.map(([id, n]) => `<option value="space:${id}">At ${esc(n)}</option>`).join("");
      fn.innerHTML =
        '<option value="">All specialties</option>' +
        Object.entries(NEEDS)
          .map(([k, n]) => `<option value="${k}">${n.en}</option>`)
          .join("");
      if(publicDirectory){
        const actualSkills=[...new Set(experts.flatMap(e=>Array.isArray(e.skills)?e.skills:[]))].filter(s=>typeof s==="string"&&s.trim()&&!NEEDS[s]).sort((a,b)=>a.localeCompare(b));
        for(const skill of actualSkills)fn.append(new Option(skill,"skill:"+skill));
      }
      const arabicSpecialty={
        marketing:"تسويق مبيعات اعلانات",strategy:"ادارة الاعمال استراتيجية الاعمال ريادة الاعمال",
        ecommerce:"تجارة الكترونية متجر الكتروني",software:"هندسة البرمجيات برمجة تطوير الويب مطور برمجيات تطبيقات",
        database:"قواعد البيانات قواعد بيانات اس كيو ال",design:"تصميم واجهات تجربة المستخدم تصميم الهوية",
        legal:"استشارات قانونية قانون",finance:"مالية محاسبة تمويل",data:"تحليل البيانات تحليلات بيانات",
        cloud:"حوسبة سحابية ديف اوبس",content:"صناعة المحتوى كتابة المحتوى"
      };
      if(publicDirectory)for(const option of fn.options){if(NEEDS[option.value])option.dataset.searchText=[NEEDS[option.value].en,arabicSpecialty[option.value]||""].join(" ");}
      function searchText(e){
        const g=govOf(e.city);
        const profileSkills=Array.isArray(e.skills)?e.skills:[];
        const terms=profileSkills.flatMap(s=>NEEDS[s]?[s,NEEDS[s].en,arabicSpecialty[s]||"",NX.i18n.t(NEEDS[s].en)]:[s]);
        return normSearch([e.name,e.title,e.bio,e.city,...(g||[]),...(g?["محافظة","governorate"]:[]),...terms].join(" "));
      }
      function searchMatches(e,value){
        if(!publicDirectory)return !value||NX.norm(e.name+" "+e.title).includes(value);
        return !value||value.split(" ").every(word=>searchText(e).includes(word));
      }
      function specialtyMatches(e,value){
        if(!value)return true;
        const skills=Array.isArray(e.skills)?e.skills:[];
        if(publicDirectory&&value.startsWith("skill:"))return skills.some(s=>normSearch(s)===normSearch(value.slice(6)));
        return skills.includes(value);
      }

      const card = (
        e,
      ) => `<article class="card ex-card no-tilt" data-spot><div class="ex-head">${NX.userAvatar ? NX.userAvatar(e) : NX.avatar(e.name)}<div><h3>${esc(e.name)}</h3><span class="tag acc">${esc(needLabel(e.skills && e.skills[0]))}</span>${cityChip(e)}</div>${user?.role === "company" ? "" : heart(e)}</div>
        <div class="row2">${rate(e.rating)}<span class="muted" style="font-size:var(--text-sm)">${e.n ? e.n + " sessions" : "New expert"}</span></div>
        ${availRow(e)}
        <div class="ex-foot"><div><b>${NX.jod(e.rate)}</b><span>/ session</span></div><button class="btn btn-ghost btn-sm" data-consult="${e.id}" type="button">Book session</button></div></article>`;
      function renderList() {
        const t = publicDirectory?normSearch(fq.value):NX.norm(fq.value.trim());
        const l = experts
          .filter(
            (e) =>
              searchMatches(e,t) &&
              (maxPrice === null || Number(e.rate) <= maxPrice) &&
              specialtyMatches(e,fn.value) &&
              (!fc.value || (fc.value === "near" ? sameCity(e) : cityKey(e.city) === fc.value)) &&
              (!fw.value || (fw.value.indexOf("space:") === 0 ? e.modes.includes("space") && String(e.spaceId) === fw.value.slice(6) : e.modes.includes(fw.value))) &&
              (!fo.checked || e.slotCount > 0),
          )
          .sort((a, b) => sameCity(b) - sameCity(a) || (b.slotCount > 0) - (a.slotCount > 0) || (b.rating || 4) - (a.rating || 4));
        count.textContent = l.length + (NX.i18n.rtl ? (l.length === 1 ? " خبير" : " خبراء") : (l.length === 1 ? " expert" : " experts"));
        list.innerHTML = l.length
          ? l.map(card).join("")
          : `<div style="grid-column:1/-1"><div class="empty">${ic("search")}<h3>${experts.length ? NX.i18n.t("No experts match") : (NX.i18n.rtl ? "لا يوجد خبراء متاحون الآن" : "No experts available right now")}</h3><p>${experts.length ? NX.i18n.t("Try another specialty, or describe your problem above.") : (NX.i18n.rtl ? "سيظهر الخبراء هنا بعد نشر ملفاتهم." : "Published experts will appear here.")}</p></div></div>`;
      }
      fq.addEventListener("input", renderList);
      fn.addEventListener("change", renderList);
      fw.addEventListener("change", renderList);
      fc.addEventListener("change", renderList);
      fo.addEventListener("change", renderList);
      renderList();

      async function renderConsults() {
        const box = $("#consBox");
        if (!canBook || opts.showUpcomingSessions === false) {
          box.innerHTML = "";
          return;
        }
        const l = (await NX.Api.consults())
          .filter((c) => ["requested", "confirmed"].includes(c.status))
          .sort((a, b) => (a.date + a.time > b.date + b.time ? 1 : -1));
        box.innerHTML = l.length
          ? `<div class="card"><h2 class="h3">Your upcoming sessions</h2>${l
              .map(
                (x) =>
                  `<div class="cons-i">${NX.avatar(x.expertName)}<div><b>${esc(x.expertName)}</b><div class="muted" style="font-size:var(--text-sm)">${NX.fmtDate(x.date, { weekday: "short", day: "numeric", month: "short" })} · ${esc(x.time)} — ${esc(MODES[x.mode].en)}</div></div>${NX.status(x.status)}</div>`,
              )
              .join("")}</div>`
          : "";
      }

      /* favourites: reflect the confirmed SQL result, including after re-render or filtering. */
      const favoritePending=new Set();
      root.addEventListener("click", async (ev) => {
        const f=ev.target.closest("[data-fav]");
        if(!f)return;ev.preventDefault();
        const id=Number(f.dataset.fav);if(!id||favoritePending.has(id))return;
        favoritePending.add(id);
        const before=f.getAttribute('aria-pressed')==='true';
        const controls=()=>[...root.querySelectorAll('[data-fav]')].filter(b=>Number(b.dataset.fav)===id);
        controls().forEach(b=>{b.disabled=true;b.setAttribute('aria-busy','true');});
        try{
          const on=await NX.Api.toggleFavorite("expert",id,!before);
          favs.experts=favs.experts.filter(x=>Number(x)!==id);if(on)favs.experts.push(id);
          controls().forEach(b=>{b.classList.toggle('on',on);b.setAttribute('aria-pressed',String(on));});
          NX.toast(on?"Saved to favourites.":"Removed from favourites.");
        }catch(error){
          NX.toast(error?.message||"Could not save this expert. Please try again.",true);
        }finally{
          favoritePending.delete(id);controls().forEach(b=>{b.disabled=false;b.removeAttribute('aria-busy');});
        }
      });

      /* ---------- booking dialog ---------- */
      let bookingOpening = false;
      let submitting = false;
      root.addEventListener("click", (ev) => {
        const b = ev.target.closest("[data-consult]");
        if (!b) return;
        const e = experts.find((x) => String(x.id) === b.dataset.consult);
        if (!e) return;
        if (!user) {
          NX.dlg.open(
            `${NX.dlg.head("Sign in to book", "Create a free account or sign in to book " + esc(e.name) + ".")}<div class="dlg-b"><a class="btn btn-primary btn-block" href="${NX.Auth.registerUrl("experts.html")}">Create a free account</a><a class="btn btn-ghost btn-block" href="${NX.page("login", { role: "user", next: "experts.html" })}">I already have an account</a><a class="btn btn-ghost btn-block" href="${NX.page("register", { role: "company", next: "company-booking.html" })}">I book for a company</a></div>`,
          );
          return;
        }
        if (!canBook) {
          NX.toast("Switch to a member or company account to book sessions.", true);
          return;
        }
        if (user.role === "company") {
          if(publicDirectory)openCompanyBooking(e,b).catch(error=>NX.toast(error.message,true)); else location.assign("/Companies/Experts/Expert?" + new URLSearchParams({id:String(e.id),full:"true"}));
          return;
        }
        openBooking(e, b).catch(error => NX.toast(error.message || 'Could not load available times.', true));
      });


      // Company bookings stay on the shared public directory. The server-rendered
      // company request form supplies its own signed quote/slot and antiforgery token.
      async function openCompanyBooking(e,trigger,firstOffer=""){
        if(bookingOpening)return;
        bookingOpening=true;
        const t=v=>NX.i18n.t(v), ar=NX.i18n.rtl;
        const tr=(en,a)=>ar?a:en;

        const baseUrl=new URL(location.href);
        baseUrl.searchParams.delete("expert");baseUrl.searchParams.delete("offer");
        const previous=history.state||{};
        if(String(previous.nxExpertBooking?.id||"")!==String(e.id)){
          history.replaceState({...previous,nxExpertBooking:null},"",baseUrl.pathname+baseUrl.search+baseUrl.hash);
          const bookingUrl=new URL(baseUrl);bookingUrl.searchParams.set("expert",String(e.id));
          if(firstOffer)bookingUrl.searchParams.set("offer",firstOffer);
          history.pushState({...previous,nxExpertBooking:{id:e.id,offer:firstOffer}},"",bookingUrl.pathname+bookingUrl.search+bookingUrl.hash);
        }

        const dlg=NX.dlg.el(), previousOverflow=document.body.style.overflow;
        let pending=null, active=true;
        NX.dlg.open(NX.dlg.head(t("Book a consultation"),esc(e.name))+'<div class="dlg-b ce-public-body" aria-live="polite"></div>');
        dlg.classList.add("consult-dialog","ce-public-dialog");document.body.style.overflow="hidden";

        const back=dlg.querySelector(".dlg-h [data-close]");
        if(back){back.className="btn btn-ghost ce-back-experts";back.setAttribute("aria-label",tr("Back to experts","الرجوع للخبراء"));back.innerHTML=ic("arrow-back")+'<span>'+esc(tr("Back to experts","الرجوع للخبراء"))+'</span>';}

        const body=dlg.querySelector(".ce-public-body");
        const clean=()=>{
          active=false;pending?.abort();bookingOpening=false;dlg.classList.remove("ce-public-dialog","consult-dialog");
          document.body.style.overflow=previousOverflow;trigger?.focus({preventScroll:true});

          const marker=history.state?.nxExpertBooking;
          if(String(marker?.id||"")===String(e.id))history.back();
          if(!trigger)requestAnimationFrame(()=>root.querySelector(".ex-market")?.scrollIntoView({block:"start",behavior:"instant"}));

        };
        dlg.addEventListener("close",clean,{once:true});
        const make=cls=>{const n=document.createElement("div");n.className=cls;return n;};
        function layout(expert){
          const children=[...expert.children],price=expert.querySelector(":scope > dl"),heads=children.filter(n=>n.tagName==="H3"),promo=expert.querySelector("#companyExpertOffer")?.form;
          if(!price||heads.length<2||!promo)return null;
          const save=children.find(n=>n.tagName==="FORM"&&n.querySelector('input[name="kind"][value="experts"]'));
          const header=make("ce-modal-profile"),info=make("ce-modal-info"),actions=make("ce-modal-actions"),grid=make("ce-modal-grid"),summary=make("ce-modal-price"),booking=make("ce-modal-booking");
          const title=document.createElement("h3");title.textContent=tr("Price summary","ملخص السعر");title.setAttribute("data-no-i18n","");
          const rows=price.querySelectorAll(":scope > div");if(rows.length>3)rows[rows.length-2].classList.add("ce-modal-discount");
          for(const n of children.slice(0,children.indexOf(price)))info.append(n);
          if(save)actions.append(save);header.append(info,actions);
          summary.append(title,price,promo);promo.classList.add("ce-modal-promo");
          const error=children.find(n=>n.getAttribute("role")==="alert"&&n.classList.contains("mb-notice"));if(error)summary.append(error);
          const requestTitle=heads[1];for(const n of children.slice(children.indexOf(requestTitle)))booking.append(n);
          const note=booking.querySelector(":scope > p");if(note)note.textContent=tr("One-hour online session · Amman time. After expert approval, your company receives an invoice.","جلسة أونلاين لمدة ساعة بتوقيت عمّان. تُصدر فاتورة الشركة بعد موافقة الخبير.");
          grid.append(summary,booking);expert.replaceChildren(header,grid);
          return {promo,save,request:booking.querySelector("form")};
        }
        async function load(code="",draft=null){
          pending?.abort();const controller=new AbortController();pending=controller;
          body.setAttribute("aria-busy","true");body.textContent=tr("Loading available times…","جاري تحميل المواعيد…");
          try{
            const params=new URLSearchParams({id:String(e.id)});if(code.trim())params.set("offer",code.trim());
            const response=await fetch("/Companies/Experts/Expert?"+params,{credentials:"same-origin",cache:"no-store",signal:controller.signal});
            if(response.redirected||!response.ok)throw Error(response.status===403?tr("Your company must be approved before booking.","يجب اعتماد الشركة قبل الحجز."):tr("This expert or session is unavailable. Please try again.","لا يمكن تحميل الخبير أو المواعيد الآن. حاول مجدداً."));
            const expert=new DOMParser().parseFromString(await response.text(),"text/html").querySelector(".mt-expert");
            if(!active||pending!==controller)return;
            if(!expert)throw Error(tr("Expert details unavailable.","تفاصيل الخبير غير متاحة."));
            const controls=layout(expert);if(!controls)throw Error(tr("Booking details unavailable.","تفاصيل الحجز غير متاحة."));
            body.replaceChildren(expert);NX.i18n.walk?.(body);
            const topic=expert.querySelector("#expertTopic"),slot=expert.querySelector("#expertSlot");
            if(topic)topic.value=draft?.topic??(problem||ta.value.trim()).slice(0,300);
            if(slot&&draft?.slotLabel){const option=[...slot.options].find(o=>o.textContent.trim()===draft.slotLabel);if(option)slot.value=option.value;}
            const currentDraft=()=>({topic:topic?.value||"",slotLabel:slot?.selectedOptions[0]?.textContent.trim()||""});
            const refreshPromo=(value)=>load(value,currentDraft());
            controls.promo.addEventListener("submit",ev=>{ev.preventDefault();refreshPromo(controls.promo.querySelector("[name=offer]").value);});
            controls.promo.querySelector("a")?.addEventListener("click",ev=>{ev.preventDefault();refreshPromo("");});
            if(controls.save)controls.save.addEventListener("submit",async ev=>{
              ev.preventDefault();const b=controls.save.querySelector("button");if(b.disabled)return;b.disabled=true;
              try{
                const result=await fetch(controls.save.action,{method:"POST",credentials:"same-origin",headers:{"X-Nexus-Partial":"company-saved"},body:new FormData(controls.save)});
                const data=await result.json().catch(()=>null);
                if(!result.ok||!data?.saved)throw Error(data?.error||tr("Could not save this expert.","تعذر حفظ الخبير."));
                b.textContent=tr("Saved","تم الحفظ");NX.toast(tr("Added to your saved experts.","تمت الإضافة للخبراء المحفوظين."));
              }catch(error){b.disabled=false;NX.toast(error.message,true);}
            });
            if(controls.request)controls.request.addEventListener("submit",ev=>{
              const b=controls.request.querySelector("button[type=submit]");if(b.disabled){ev.preventDefault();return;}
              if(!controls.request.checkValidity()){ev.preventDefault();controls.request.reportValidity();return;}b.disabled=true;b.textContent=tr("Sending…","جاري الإرسال…");
            });
          }catch(error){
            if(active&&pending===controller&&error.name!=="AbortError"){const notice=document.createElement("p");notice.className="ce-modal-error";notice.setAttribute("role","alert");notice.textContent=error.message;body.replaceChildren(notice);}
          }finally{if(active&&pending===controller)body.removeAttribute("aria-busy");}
        }
        try{await load(firstOffer);}finally{bookingOpening=false;}
      }


      if(publicDirectory&&user?.role==="company"){
        window.addEventListener("popstate",event=>{
          const marker=event.state?.nxExpertBooking,dlg=NX.dlg.el();
          if(!marker){if(dlg?.open&&dlg.classList.contains("ce-public-dialog"))NX.dlg.close();return;}
          if(!dlg?.open){const expert=experts.find(x=>String(x.id)===String(marker.id));if(expert)openCompanyBooking(expert,null,marker.offer||"").catch(error=>NX.toast(error.message,true));}
        });
      }

      async function openBooking(e, trigger) {
        if (bookingOpening) return;
        bookingOpening = true;
        const t = value => NX.i18n?.t(value) ?? value;
        const readAvailability = async () => {
          if (NX.Api.consultAvailability) return NX.Api.consultAvailability(e.id);
          const [online, onsite] = await Promise.all([
            e.modes.includes("online") ? NX.Api.expertSlots(e.id, false, "online") : [],
            e.modes.includes("space") ? NX.Api.expertSlots(e.id, false, "space") : []
          ]);
          return { online, locations: onsite.length ? [{ id: e.spaceId, name: sname(e.spaceId), slots: onsite }] : [] };
        };
        let quote, availability, co;
        try {
          [quote, availability, co] = await Promise.all([NX.Api.consultQuote(e.id), readAvailability(), user.role === "company" ? NX.Api.myCompany() : null]);
        } finally { bookingOpening = false; }
        const c = { mode: null, spaceId: null, slot: null };
        NX.dlg.open(`${NX.dlg.head("Book a consultation", esc(e.name) + " — " + esc(e.title))}
          <form class="dlg-b" id="cForm" novalidate>
            ${e.bio || (e.publishedSkills || []).length ? `<details class="field"><summary>Expert profile</summary>${e.bio ? `<p>${esc(e.bio)}</p>` : ""}${(e.publishedSkills || []).length ? `<div class="pills">${e.publishedSkills.map(skill=>`<span class="tag">${esc(skill)}</span>`).join("")}</div>` : ""}</details>` : ""}
            ${co && co.status !== "approved" ? `<div class="banner">${ic("alert")}<span>Your company account is waiting for admin approval. You can browse, but booking unlocks after approval.</span></div>` : ""}
            <div class="field"><span class="lb">Session type</span><div class="c-mode-options" id="cMode" role="group" aria-label="Session type">
              <div><button type="button" class="pill" data-mode="online" aria-pressed="false" aria-describedby="cOnlineState">Online</button><small id="cOnlineState"></small></div>
              <div><button type="button" class="pill" data-mode="space" aria-pressed="false" aria-describedby="cInPersonState">In person</button><small id="cInPersonState"></small></div>
            </div><div class="err" id="cModeErr" role="alert"></div></div>
            <div class="field c-location-field" id="cLocation" hidden><label for="cPlace">Workspace</label><select id="cPlace"></select></div>
            <div class="field"><span class="lb" id="cSlotLabel">Choose a time</span><div class="pills c-slot-list" id="cSlot" role="group" aria-labelledby="cSlotLabel"></div><div class="err" id="cErr" role="alert"></div><p class="hint">Availability is checked again when you submit. Your selected time is not guaranteed until your booking is confirmed.</p><p class="hint c-demo-note">Limitation: time slots cannot be locked across separate browsers.</p></div>
            ${co ? `<div class="field"><label for="cWho">Booked for</label><select id="cWho">${co.team.map((m) => `<option>${esc(m.name)}</option>`).join("")}</select></div>` : ""}
            <div class="field"><label for="cNote">What would you like to discuss?</label><textarea id="cNote" rows="3" maxlength="300">${esc((problem || ta.value.trim()).slice(0,300))}</textarea><div class="err" id="cNote-e" role="alert"></div></div>
            <div class="row"><span class="muted">Base session price</span><b>${NX.jod(quote.baseFee)}</b></div>
            <div class="row"><span class="muted">Service fee (${quote.rate}%)</span><b>${NX.jod(quote.commission)}</b></div>
            <div class="row"><span>Total · payment after approval</span><b>${NX.jod(quote.fee)}</b></div>
            <p class="hint">A ${quote.rate}% service fee is added to the base session price. No payment is taken now. If approved, the saved total is paid from My Bookings.</p>
            <button class="btn btn-primary btn-lg btn-block" type="submit"${co && co.status !== "approved" ? " disabled" : ""}>Request session</button>
          </form>`);
        const dlg = NX.dlg.el();
        let requestSucceeded = false;
        const htmlStyle = document.documentElement.style;
        const bodyStyle = document.body.style;
        const previousHtmlOverflow = htmlStyle.overflow;
        const previousBodyOverflow = bodyStyle.overflow;
        const previousBodyPaddingRight = bodyStyle.paddingRight;
        const scrollY = window.scrollY;
        const scrollbarWidth = window.innerWidth - document.documentElement.clientWidth;
        const bodyPaddingRight = parseFloat(getComputedStyle(document.body).paddingRight) || 0;
        const closeOnEscape = (event) => {
          if (event.key === "Escape" && dlg.open) {
            event.preventDefault();
            NX.dlg.close();
          }
        };
        htmlStyle.overflow = "hidden";
        bodyStyle.overflow = "hidden";
        if (scrollbarWidth > 0) bodyStyle.paddingRight = `${bodyPaddingRight + scrollbarWidth}px`;
        dlg.classList.add("consult-dialog");
        document.addEventListener("keydown", closeOnEscape);
        dlg.addEventListener(
          "close",
          () => {
            document.removeEventListener("keydown", closeOnEscape);
            dlg.classList.remove("consult-dialog");
            htmlStyle.overflow = previousHtmlOverflow;
            bodyStyle.overflow = previousBodyOverflow;
            bodyStyle.paddingRight = previousBodyPaddingRight;
            window.scrollTo(0, scrollY);
            if (!requestSucceeded && trigger && trigger.isConnected) trigger.focus();
          },
          { once: true },
        );
        const f = NX.$("#cForm");
        if (NX.expertsReady) {
          f.querySelector('.c-demo-note')?.remove();
          f.querySelector('#cNote').maxLength = 300;
        }
        const slotBox = NX.$("#cSlot", f);
        const modeBox = NX.$("#cMode", f);
        const location = NX.$("#cLocation", f);
        const place = NX.$("#cPlace", f);
        const submitButton = NX.$('button[type="submit"]', f);
        const canSubmit = () => !!c.slot && !!c.mode && !submitting && !(co && co.status !== "approved");
        const chosenPlace = () => availability.locations.find(entry => String(entry.id) === String(c.spaceId));
        function showSlots() {
          const slots = (c.mode === "online" ? availability.online : c.mode === "space" ? chosenPlace()?.slots ?? [] : []).filter(s => !s.taken);
          if (c.slot && !slots.some(s => s.date === c.slot.date && s.time === c.slot.time)) c.slot = null;
          slotBox.innerHTML = slots.length ? slots.map(s =>
            `<button type="button" class="pill" data-date="${esc(s.date)}" data-time="${esc(s.time)}" aria-pressed="${!!c.slot && c.slot.date === s.date && c.slot.time === s.time}">${esc(s.label)}</button>`
          ).join("") : `<p class="note">${esc(t("No available times for this selection."))}</p>`;
          submitButton.disabled = !canSubmit();
          return slots;
        }
        function chooseMode(mode) {
          c.mode = mode;
          c.slot = null;
          c.spaceId = mode === "space" ? availability.locations[0]?.id ?? null : null;
          location.hidden = mode !== "space";
          place.disabled = mode !== "space";
          place.replaceChildren(...availability.locations.map(s => new Option(s.name + (s.city ? " · " + s.city : ""), s.id)));
          NX.$$("button", modeBox).forEach(btn => btn.setAttribute("aria-pressed", String(btn.dataset.mode === mode)));
          NX.$("#cModeErr", f).textContent = "";
          NX.$("#cErr", f).textContent = "";
          return showSlots();
        }
        function applyAvailability(preferred) {
          const online = availability.online.some(s => !s.taken), onsite = availability.locations.some(s => s.slots.some(x => !x.taken));
          NX.$('[data-mode="online"]', modeBox).disabled = !online;
          NX.$('[data-mode="space"]', modeBox).disabled = !onsite;
          NX.$("#cOnlineState", f).textContent = online ? "" : t("No online times available");
          NX.$("#cInPersonState", f).textContent = onsite ? "" : t("No in-person times available");
          return chooseMode(preferred === "space" && onsite ? "space" : online ? "online" : onsite ? "space" : null);
        }
        const visibleSlots = applyAvailability();
        if(NX.expertsReady && NX.qs('expert')===String(e.id)){
          const topic=NX.qs('topic');if(topic)NX.$('#cNote',f).value=topic.slice(0,300);
          const suggested=visibleSlots.find(s=>s.date===NX.qs('date')&&s.time===NX.qs('time'));
          if(suggested&&c.mode==="online"){
            c.slot={date:suggested.date,time:suggested.time};showSlots();
          }
        }
        place.addEventListener("change", ()=>{
          if (submitting || c.mode !== "space") return;
          c.spaceId = Number(place.value); c.slot = null; NX.$("#cErr",f).textContent=""; showSlots();
        });
        f.addEventListener("click", (ev) => {
          if (submitting) return;
          const mode = ev.target.closest("#cMode [data-mode]");
          const slot = ev.target.closest("#cSlot [data-date][data-time]");
          if (mode && !mode.disabled) chooseMode(mode.dataset.mode);
          if (slot && !slot.disabled) {
            c.slot = { date: slot.dataset.date, time: slot.dataset.time };
            NX.$$("button", slotBox).forEach(btn=>btn.setAttribute("aria-pressed",String(btn===slot)));
            NX.$("#cErr", f).textContent="";
            submitButton.disabled = !canSubmit();
          }
        });

        f.addEventListener("submit", async (ev) => {
          ev.preventDefault();
          const note = NX.$("#cNote");
          const okS = !!c.slot;
          NX.$("#cErr").textContent = okS ? "" : "Choose a time for the session.";
          const okM = !!c.mode;
          NX.$("#cModeErr").textContent = okM ? "" : "Choose a session type.";
          const okN = NX.fieldErr(
            note,
            note.value.trim().length < 5 ? "Describe what you need help with." : "",
          );
          if (!okS || !okM || !okN || submitting) return;
          submitting = true;
          const submit = ev.submitter || NX.$('button[type="submit"]', f);
          const original = submit.textContent;
          submit.disabled = true;
          submit.textContent = "Sending…";
          try {
            const rec = await NX.Api.bookConsult({
              expertId: e.id,
              mode: c.mode,
              date: c.slot.date,
              time: c.slot.time,
              topic: note.value,
              bookedBy: NX.$("#cWho") ? NX.$("#cWho").value : undefined,
              spaceId: c.mode === "space" ? c.spaceId : null,
            });
            requestSucceeded = true;
            NX.dlg.close();
            const notice = $("#bookingNotice");
            notice.innerHTML = `<b>Request submitted successfully</b><span>Your consultation request has been sent to the expert. You’ll be notified when the expert responds. No payment has been made yet.</span>`;
            notice.hidden = false;
            requestAnimationFrame(() => {
              notice.focus({ preventScroll: true });
              notice.scrollIntoView({
                behavior: NX.reduced ? "auto" : "smooth",
                block: "center",
              });
            });
            renderConsults().catch((error) =>
              NX.toast(error.message || "Your upcoming sessions could not be refreshed.", true),
            );
            if (opts.onBooked) opts.onBooked(rec);
          } catch (error) {
            if (/time slot|no longer available|not available at that time|just booked|opening hours|workspace is unavailable/i.test(error.message || "")) {
              const preferred = c.mode;
              c.slot = null; showSlots();
              try { availability = await readAvailability(); applyAvailability(preferred); }
              catch (refreshError) { NX.toast(refreshError.message || "Available times could not be refreshed.", true); }
              NX.$("#cErr", f).textContent = t("That time is no longer available. Please select another time.");
            } else {
              NX.toast(error.message || "Your request could not be submitted. Please try again.", true);
            }
          } finally {
            submitting = false;
            if (submit.isConnected) {
              submit.disabled = !canSubmit();
              submit.textContent = original;
            }
          }
        });
      }

      await renderConsults();
      const q = NX.qs("q");
      if (q) {
        ta.value = q;
        run();
      }
      // A public profile preview uses only the approved catalog data and read-only slot API.
      // Booking is still available exclusively through the existing member/company flow.
      async function openPublicProfile(e) {
        const t = value => NX.i18n?.t(value) ?? value;
        const date = NX.qs("date");
        const next = NX.page("experts", { expert: e.id, ...(/^\d{4}-\d{2}-\d{2}$/.test(date || "") ? { date } : {}) });
        const modeList = [...new Set(e.modes || [])].map(mode => mode === "online" ? t("Online") : t("In person"));
        const skills = Array.isArray(e.publishedSkills) ? e.publishedSkills : e.skills || [];
        let slots = [], slotsUnavailable = false;
        if ((e.modes || []).includes("online")) {
          try { slots = await NX.Api.expertSlots(e.id, false, "online"); }
          catch { slotsUnavailable = true; }
        }
        const availability = slotsUnavailable ? t("Availability is temporarily unavailable. Please try again.")
          : slots.length ? "" : t("No upcoming online times are listed for this week.");
        const slotMarkup = slots.length ? '<div class="pills">' + slots.slice(0, 12).map(slot => '<span class="tag">' + esc((slot.label || slot.date || "") + " · " + (slot.time || "")) + '</span>').join("") + '</div>' : '<p class="hint">' + esc(availability) + '</p>';
        const actions = !user
          ? '<div class="stack"><a class="btn btn-primary btn-block" href="' + esc(NX.Auth.registerUrl(next)) + '">' + esc(t("Create a free account")) + '</a><a class="btn btn-ghost btn-block" href="' + esc(NX.page("login", { role: "user", next })) + '">' + esc(t("I already have an account")) + '</a><a class="btn btn-ghost btn-block" href="' + esc(NX.page("login", { role: "company", next })) + '">' + esc(t("I book for a company")) + '</a></div>'
          : '<p class="hint">' + esc(t("Switch to a member or company account to book sessions.")) + '</p>';
        NX.dlg.open(NX.dlg.head(esc(t("Expert profile")), esc(e.name)) + '<div class="dlg-b"><h3>' + esc(e.title || "") + '</h3>'
          + (e.city ? '<p class="muted">' + esc(e.city) + '</p>' : '') + (e.bio ? '<p>' + esc(e.bio) + '</p>' : '')
          + (skills.length ? '<div class="pills">' + skills.map(skill => '<span class="tag">' + esc(skill) + '</span>').join("") + '</div>' : '')
          + '<div class="row"><span>' + esc(t("Base session price")) + '</span><b>' + esc(NX.jod(e.rate)) + '</b></div>'
          + (modeList.length ? '<p class="muted">' + modeList.map(esc).join(' · ') + '</p>' : '')
          + '<h3>' + esc(t("Available online times")) + '</h3>' + slotMarkup + actions + '</div>');
      }
      const pre = NX.qs("expert");
      if (pre) {
        const e = experts.find((x) => String(x.id) === pre);
        if (e) {
          if (canBook) {
            const request = user.role === "company" && publicDirectory ? openCompanyBooking(e, null, NX.qs("offer") || "") : openBooking(e);
            request.catch(error => NX.toast(error.message || "Could not load available times.", true));
          } else if (publicDirectory) {
            openPublicProfile(e).catch(error => NX.toast(error.message || "Could not load expert profile.", true));
          }
        }
      }
    },
  };
})();

