/* NEXUS — spaces.js (browse & filter spaces) */
document.addEventListener("DOMContentLoaded", async () => {
  const NX = window.NX,
    $ = NX.$,
    esc = NX.esc,
    ic = NX.ic;
  const all = await NX.Api.spaces(NX.todayISO),
    st = { q: NX.qs("q") || "", city: "", vibe: "", sort: "rating" };
  const governorates = [
    { id: "amman", name: "Amman", cities: ["amman"] },
    { id: "irbid", name: "Irbid", cities: ["irbid"] },
    { id: "zarqa", name: "Zarqa", cities: ["zarqa"] },
    { id: "balqa", name: "Balqa", cities: ["balqa", "salt"] },
    { id: "madaba", name: "Madaba", cities: ["madaba"] },
    { id: "karak", name: "Karak", cities: ["karak"] },
    { id: "tafilah", name: "Tafilah", cities: ["tafilah"] },
    { id: "ma-an", name: "Ma'an", cities: ["ma'an", "maan"] },
    { id: "aqaba", name: "Aqaba", cities: ["aqaba"] },
    { id: "mafraq", name: "Mafraq", cities: ["mafraq"] },
    { id: "jerash", name: "Jerash", cities: ["jerash"] },
    { id: "ajloun", name: "Ajloun", cities: ["ajloun"] },
  ];
  { const c = NX.qs("city"); if (governorates.some((g) => g.id === c)) st.city = c; }
  const governorateOf = (city) => {
    const normalizedCity = NX.norm(city);
    return governorates.find((g) => g.cities.includes(normalizedCity));
  };
  const governorateDropdown = $("#governorateDropdown"),
    governorateOptions = $("#governorateOptions"),
    governorateValue = $("#governorateValue"),
    vibeDropdown = $("#vibeDropdown"),
    vibeOptions = $("#vibeOptions"),
    vibeValue = $("#vibeValue"),
    sortDropdown = $("#sortDropdown"),
    sortOptions = $("#sortOptions"),
    sortValue = $("#sortValue"),
    list = $("#spList"),
    count = $("#spCount");
  const free = (sp) => sp.desks.filter((d) => !d.busy && !d.blocked).length;
  const governorateCounts = new Map(governorates.map((g) => [g.id, 0]));
  all.forEach((space) => {
    const governorate = governorateOf(space.city);
    if (governorate) governorateCounts.set(governorate.id, governorateCounts.get(governorate.id) + 1);
  });
  const governorateChoices = [
    { id: "", label: `All governorates (${all.length} spaces)` },
    ...governorates.map((g) => {
      const total = governorateCounts.get(g.id);
      return {
        id: g.id,
        label: `${g.name} (${total} ${total === 1 ? "space" : "spaces"})`,
        disabled: total === 0,
      };
    }),
  ];
  const vibeChoices = [
    { id: "", label: "Any vibe" },
    { id: "quiet", label: "Quiet" },
    { id: "social", label: "Social" },
  ];
  const sortChoices = [
    { id: "rating", label: "Top rated" },
    { id: "price", label: "Lowest price" },
    { id: "free", label: "Most available" },
  ];
  const renderChoices = (container, choices, selected) => {
    container.innerHTML = choices
      .map(
        (choice) =>
          `<button type="button" class="dropdown-option" data-value="${esc(choice.id)}" aria-pressed="${choice.id === selected}"${choice.disabled ? " disabled" : ""}>${esc(choice.label)}</button>`,
      )
      .join("");
  };
  renderChoices(governorateOptions, governorateChoices, st.city);
  governorateValue.textContent = (governorateChoices.find((c) => c.id === st.city) || governorateChoices[0]).label;
  renderChoices(vibeOptions, vibeChoices, st.vibe);
  renderChoices(sortOptions, sortChoices, st.sort);

  /* live radar: every governorate is a blip; the ones with spaces light up with their free desks, the rest say "soon" */
  const map = $("#radarMap");
  if (map) {
    const T = (x) => (NX.i18n && NX.i18n.t ? NX.i18n.t(x) : x);
    const GOV = [["Irbid", 44, 10], ["Ajloun", 22, 24], ["Jerash", 64, 21], ["Mafraq", 84, 33], ["Balqa", 17, 44], ["Zarqa", 70, 42], ["Amman", 46, 38], ["Madaba", 30, 57], ["Karak", 27, 72], ["Tafilah", 52, 80], ["Ma'an", 76, 66], ["Aqaba", 50, 92]];
    const stat = {}; all.forEach((sp) => { const c = (stat[sp.city] = stat[sp.city] || { free: 0 }); c.free += free(sp); });
    map.innerHTML = GOV.map((g, i) => { const on = stat[g[0]], hue = NX.hue(g[0]), ang = Math.atan2(g[2] - 50, g[1] - 50) * 180 / Math.PI + 90, dl = ((ang + 360) % 360) / 360 * 5;
      return `<div class="pin ${on ? "on" : "off"}" style="left:${g[1]}%;top:${g[2]}%;--c:hsl(${hue},90%,62%);--bl:${dl.toFixed(2)}s"><i></i><span>${esc(T(g[0]))}${on ? ` · <b>${on.free}</b>` : ""}</span>${on ? "" : `<small>${esc(T("Soon"))}</small>`}</div>`; }).join("") + `<div class="pin you" style="left:50%;top:50%"><i></i></div>`;
    const legend = document.createElement("div"); legend.className = "radar-cap"; legend.innerHTML = `<i></i>${esc(T("Free desks right now, by governorate"))}`;
    map.closest(".radar").append(legend);
  }

  /* same day-pass ticket as Home · 03 Workspaces (shared/css/space-card.css) */
  const card = (sp, n) => {
    const f = free(sp),
      nd = Math.min(18, sp.desks.length),
      sorted = sp.desks.slice().sort((a, b) => a.busy - b.busy).slice(0, nd),
      dots = sorted.map((d, k) => `<i class="${d.busy ? "bz" : ""}" style="--k:${k}"></i>`).join(""),
      cols = Math.min(9, Math.ceil(nd / 2)),
      rooms = sp.rooms || [],
      pr = rooms.filter((r) => r.type === "private").length,
      tm = rooms.filter((r) => r.type === "team").length,
      chips = sp.am.slice(0, 3).map((a) => `<span>${esc(AMENITIES[a] || a)}</span>`)
        .concat(pr ? [`<span>${pr} private</span>`] : [], tm ? [`<span>${tm} team room${tm > 1 ? "s" : ""}</span>`] : []).join("");
    return `<a class="sp-card" style="--h:${sp.hue};--d:${n * 0.06}s" href="${NX.page("space", { id: sp.id })}">
      <div class="tk"><div class="sp-plan"><span class="sp-no">Day pass · ${String(n + 1).padStart(2, "0")}</span><div class="sp-dots" style="--cols:${cols}" aria-hidden="true">${dots}</div><span class="sp-tag">${f} of ${sp.desks.length} desks free</span></div>
      <div class="sp-info"><h3>${esc(sp.name)}</h3><span class="loc">${esc(sp.area)} · ${esc(sp.city)}</span><div class="sp-am">${chips}</div>
      <div class="sp-meta"><span><b>${sp.price.toFixed(2)}</b> <small>JOD / day · ${sp.hourlyPrice.toFixed(2)} / hour</small></span><span class="stars">${sp.rating ? "★ " + sp.rating : "New"}</span></div><span class="sp-cta">View space<svg class="i" aria-hidden="true"><use href="#i-arrow-r"/></svg></span></div></div></a>`;
  };
  function render() {
    const t = NX.norm(st.q.trim());
    const l = all.filter(
      (sp) =>
        (!t || NX.norm(sp.name + " " + sp.area + " " + sp.city).includes(t)) &&
        (!st.city || governorateOf(sp.city)?.id === st.city) &&
        (!st.vibe || sp.desks.some((d) => !d.busy && d.zone === st.vibe)),
    );
    l.sort((a, b) =>
      st.sort === "price"
        ? a.price - b.price
        : st.sort === "free"
          ? free(b) - free(a)
          : (b.rating || 0) - (a.rating || 0),
    );
    count.textContent = l.length + (l.length === 1 ? " space" : " spaces");
    list.innerHTML = l.length
      ? l.map(card).join("")
      : `<div style="grid-column:1/-1"><div class="empty">${ic("search")}<h3>No spaces match</h3><p>Try another city or vibe.</p></div></div>`;
    if (NX.spot) NX.spot();
  }
  governorateOptions.addEventListener("click", (e) => {
    const option = e.target.closest("button[data-value]");
    if (!option || option.disabled) return;
    st.city = option.dataset.value;
    governorateValue.textContent = governorateChoices.find((choice) => choice.id === st.city).label;
    renderChoices(governorateOptions, governorateChoices, st.city);
    governorateDropdown.open = false;
    render();
  });
  vibeOptions.addEventListener("click", (e) => {
    const option = e.target.closest("button[data-value]");
    if (!option || option.disabled) return;
    st.vibe = option.dataset.value;
    vibeValue.textContent = vibeChoices.find((choice) => choice.id === st.vibe).label;
    renderChoices(vibeOptions, vibeChoices, st.vibe);
    vibeDropdown.open = false;
    render();
  });
  sortOptions.addEventListener("click", (e) => {
    const option = e.target.closest("button[data-value]");
    if (!option || option.disabled) return;
    st.sort = option.dataset.value;
    sortValue.textContent = sortChoices.find((choice) => choice.id === st.sort).label;
    renderChoices(sortOptions, sortChoices, st.sort);
    sortDropdown.open = false;
    render();
  });
  [governorateDropdown, vibeDropdown, sortDropdown].forEach((dropdown) => {
    dropdown.addEventListener("toggle", () => {
      if (!dropdown.open) return;
      [governorateDropdown, vibeDropdown, sortDropdown].forEach((other) => {
        if (other !== dropdown) other.open = false;
      });
    });
  });
  $("#fQ").value = st.q;
  $("#fQ").addEventListener("input", (e) => {
    st.q = e.target.value;
    render();
  });
  render();
});
