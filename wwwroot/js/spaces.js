/* NEXUS — spaces.js (browse & filter spaces) */
document.addEventListener("DOMContentLoaded", async () => {
  const NX = window.NX,
    $ = NX.$,
    esc = NX.esc,
    ic = NX.ic;
  const all = await NX.Api.spaces(NX.todayISO),
    st = { q: NX.qs("q") || "", city: "", vibe: "", sort: "rating" };
  const governorates = [
    { id: "amman", name: "Amman", cities: ["amman"], lat: 31.671, lon: 36.447, labelX: 39, labelY: 45 },
    { id: "irbid", name: "Irbid", cities: ["irbid"], lat: 32.475, lon: 35.814, mapX: 20, mapY: 18, labelY: 25 },
    { id: "zarqa", name: "Zarqa", cities: ["zarqa"], lat: 31.858, lon: 36.842, labelX: 48, labelY: 37 },
    { id: "balqa", name: "Balqa", cities: ["balqa", "salt"], lat: 31.954, lon: 35.704, labelX: 14, labelY: 40 },
    { id: "madaba", name: "Madaba", cities: ["madaba"], lat: 31.624, lon: 35.671, labelX: 22, labelY: 52 },
    { id: "karak", name: "Karak", cities: ["karak"], lat: 31.119, lon: 35.795, labelX: 21, labelY: 66 },
    { id: "tafilah", name: "Tafilah", cities: ["tafilah"], lat: 30.803, lon: 35.656, labelX: 20, labelY: 76 },
    { id: "ma-an", name: "Ma'an", svgName: "Ma`an", cities: ["ma'an", "maan"], lat: 30.229, lon: 36.653, labelX: 40, labelY: 82 },
    { id: "aqaba", name: "Aqaba", cities: ["aqaba"], lat: 29.976, lon: 35.347, labelX: 10, labelY: 92 },
    { id: "mafraq", name: "Mafraq", cities: ["mafraq"], lat: 32.54, lon: 37.616, labelX: 63, labelY: 20 },
    { id: "jerash", name: "Jerash", svgName: "Jarash", cities: ["jerash"], lat: 32.242, lon: 35.834, mapX: 27, mapY: 29, labelX: 30, labelY: 24 },
    { id: "ajloun", name: "Ajloun", cities: ["ajloun"], lat: 32.294, lon: 35.744, mapX: 14, mapY: 28, labelX: 9, labelY: 31 },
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

  /* Put one clickable marker for each space near its governorate centre. */
  const map = $("#governorateMap");
  const mapLabels = $("#governorateLabels");
  const mapSvg = $("#jordanGovernorateSvg");
  const mapArt = $(".gov-map-art");
  const mapPopover = $("#govSpacePopover");
  const T = (x) => (NX.i18n && NX.i18n.t ? NX.i18n.t(x) : x);
  async function loadGovernorateSvg() {
    if (!mapSvg || mapSvg.querySelector("svg")) return;
    try {
      const response = await fetch(mapSvg.dataset.src);
      if (!response.ok) return;
      const source = await response.text();
      const parsed = new DOMParser().parseFromString(source, "image/svg+xml");
      const svg = parsed.documentElement;
      if (parsed.querySelector("parsererror") || svg.localName !== "svg") return;
      mapSvg.replaceChildren(document.importNode(svg, true));
      applyMapTheme();
      connectGovernorateShapes();
      updateSelectedMapShape();
    } catch { /* Keep the rest of the spaces page usable if the map asset is unavailable. */ }
  }
  function applyMapTheme() {
    const root = mapSvg?.querySelector("svg");
    if (!root) return;
    root.classList.toggle("theme-dark", document.documentElement.getAttribute("data-theme") !== "light");
    root.style.background = "transparent";
  }
  function renderGovernorateMap() {
    if (!map) return;
    const groups = new Map(governorates.map((g) => [g.id, []]));
    all.forEach((space) => {
      const governorate = governorateOf(space.city);
      if (governorate) groups.get(governorate.id).push(space);
    });
    const mercator = (lat) => Math.log(Math.tan(Math.PI / 4 + (lat * Math.PI) / 360));
    const north = mercator(33.4), south = mercator(29.1);
    const markers = [];
    governorates.forEach((g) => {
      if (st.city !== g.id) return;
      const spaces = groups.get(g.id);
      const centerX = g.mapX ?? ((g.lon - 34.9) / (39.4 - 34.9)) * 100;
      const centerY = g.mapY ?? ((north - mercator(g.lat)) / (north - south)) * 100;
      spaces.forEach((space, index) => {
        // Spread nearby spaces around the city centre so every location can be selected.
        const angle = index * 2.39996 - Math.PI / 2;
        const radius = spaces.length > 1 ? Math.min(9, 3.4 + spaces.length * 0.7) : 0;
        const x = Math.max(3, Math.min(97, centerX + Math.cos(angle) * radius));
        const y = Math.max(4, Math.min(96, centerY + Math.sin(angle) * radius * 0.82));
        const freeCount = free(space);
        const description = `${space.name} · ${space.area}, ${g.name} · ${freeCount} ${T("free desks")}`;
        markers.push(`<button class="gov-pin${st.city && st.city !== g.id ? " map-filtered" : ""}" type="button" data-space-id="${esc(space.id)}" data-governorate="${g.id}" data-x="${x.toFixed(2)}" data-y="${y.toFixed(2)}" style="--x:${x.toFixed(2)}%;--y:${y.toFixed(2)}%;--i:${markers.length}" aria-label="${esc(description)}" aria-expanded="false" title="${esc(description)}"><span class="gov-pin-icon">${ic("building")}</span></button>`);
      });
    });
    map.innerHTML = markers.join("");
  }
  function renderGovernorateLabels() {
    if (!mapLabels) return;
    const mercator = (lat) => Math.log(Math.tan(Math.PI / 4 + (lat * Math.PI) / 360));
    const north = mercator(33.4), south = mercator(29.1);
    mapLabels.innerHTML = governorates.map((g) => {
      const x = g.mapX ?? ((g.lon - 34.9) / (39.4 - 34.9)) * 100;
      const y = g.mapY ?? ((north - mercator(g.lat)) / (north - south)) * 100;
      const labelX = g.labelX ?? x;
      const count = governorateCounts.get(g.id) || 0;
      const labelY = g.labelY ?? Math.min(96, y + (count === 1 ? 5 : 0));
      const selected = st.city === g.id;
      const label = esc(T(g.name));
      const description = esc(`${T("Show spaces in")} ${T(g.name)}`);
      if (!count) return `<span class="gov-region-label inactive" style="--x:${labelX.toFixed(2)}%;--y:${labelY.toFixed(2)}%">${label}</span>`;
      return `<button class="gov-region-label${selected ? " selected" : ""}${st.city && !selected ? " filtered" : ""}" type="button" data-governorate="${g.id}" style="--x:${labelX.toFixed(2)}%;--y:${labelY.toFixed(2)}%" aria-pressed="${selected}" title="${description}">${label}</button>`;
    }).join("");
  }
  function connectGovernorateShapes() {
    const svg = mapSvg?.querySelector("svg");
    if (!svg) return;
    svg.querySelectorAll("#features path[name]").forEach((shape) => {
      const governorate = governorates.find((item) => NX.norm(item.svgName || item.name) === NX.norm(shape.getAttribute("name")));
      if (!governorate || shape.dataset.nexusReady) return;
      shape.dataset.nexusReady = "true";
      if (!governorateCounts.get(governorate.id)) {
        shape.classList.add("gov-area-empty");
        return;
      }
      shape.setAttribute("tabindex", "0");
      shape.setAttribute("role", "button");
      shape.setAttribute("aria-label", `${T("Show spaces in")} ${T(governorate.name)}`);
      shape.classList.add("gov-area");
      shape.addEventListener("click", () => selectGovernorate(governorate.id, true));
      shape.addEventListener("keydown", (event) => {
        if (event.key === "Enter" || event.key === " ") {
          event.preventDefault();
          selectGovernorate(governorate.id, true);
        }
      });
    });
  }
  function updateSelectedMapShape() {
    const svg = mapSvg?.querySelector("svg");
    svg?.querySelectorAll("#features path.gov-area").forEach((shape) => {
      const governorate = governorates.find((item) => NX.norm(item.svgName || item.name) === NX.norm(shape.getAttribute("name")));
      const selected = governorate?.id === st.city;
      shape.classList.toggle("gov-selected", Boolean(selected));
      shape.setAttribute("aria-pressed", String(Boolean(selected)));
    });
  }
  renderGovernorateMap();
  renderGovernorateLabels();
  new MutationObserver(applyMapTheme).observe(document.documentElement, { attributes: true, attributeFilter: ["data-theme"] });
  loadGovernorateSvg();
  applyMapTheme();
  connectGovernorateShapes();
  function updateMapCaption() {
    const selected = governorates.find((item) => item.id === st.city);
    $(".gov-map-caption span:last-child").textContent = T(selected ? "Select a workspace marker for details" : "Choose a governorate to see its spaces");
  }
  updateMapCaption();

  function closeMapPopover() {
    if (!mapPopover) return;
    mapPopover.hidden = true;
    mapPopover.innerHTML = "";
    map.querySelectorAll(".gov-pin[aria-expanded='true']").forEach((pin) => pin.setAttribute("aria-expanded", "false"));
  }
  function openMapPopover(pin) {
    const space = all.find((item) => String(item.id) === pin.dataset.spaceId);
    if (!space || !mapPopover) return;
    const governorate = governorateOf(space.city);
    const freeCount = free(space);
    const top = Number(pin.dataset.y);
    const left = Math.max(34, Math.min(66, Number(pin.dataset.x)));
    mapPopover.classList.toggle("below", top < 35);
    mapPopover.style.setProperty("--popup-x", `${left}%`);
    mapPopover.style.setProperty("--popup-y", `${top}%`);
    mapPopover.innerHTML = `<button class="gov-popup-close" type="button" aria-label="${esc(T("Close"))}">${ic("close")}</button><span class="gov-popup-kicker">${esc(T(governorate?.name || space.city))}</span><h3>${esc(space.name)}</h3><p class="gov-popup-area">${esc(space.area)} · ${esc(space.city)}</p><div class="gov-popup-meta"><span>${freeCount} ${esc(T("free desks"))}</span><span>${Number(space.price || 0).toFixed(2)} JOD / ${esc(T("day"))}</span></div><a class="gov-popup-link" href="${NX.page("space", { id: space.id })}">${esc(T("View space"))}${ic("arrow-r")}</a>`;
    mapPopover.hidden = false;
    map.querySelectorAll(".gov-pin[aria-expanded='true']").forEach((item) => item.setAttribute("aria-expanded", "false"));
    pin.setAttribute("aria-expanded", "true");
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
  function selectGovernorate(id, toggleSelected = false) {
    if (toggleSelected && st.city === id) id = "";
    const choice = governorateChoices.find((item) => item.id === id);
    if (!choice || choice.disabled) return;
    closeMapPopover();
    st.city = id;
    governorateValue.textContent = choice.label;
    renderChoices(governorateOptions, governorateChoices, st.city);
    governorateDropdown.open = false;
    renderGovernorateMap();
    renderGovernorateLabels();
    updateSelectedMapShape();
    updateMapCaption();
    render();
  }
  map?.addEventListener("click", (e) => {
    const pin = e.target.closest("button[data-space-id]");
    if (pin) {
      if (pin.getAttribute("aria-expanded") === "true") closeMapPopover();
      else openMapPopover(pin);
    }
  });
  mapLabels?.addEventListener("click", (e) => {
    const label = e.target.closest("button[data-governorate]");
    if (label) selectGovernorate(label.dataset.governorate, true);
  });
  mapPopover?.addEventListener("click", (e) => {
    if (e.target.closest(".gov-popup-close")) closeMapPopover();
  });
  mapArt?.addEventListener("click", (e) => {
    if (!e.target.closest(".gov-pin, .gov-space-popover")) closeMapPopover();
  });
  document.addEventListener("keydown", (e) => {
    if (e.key === "Escape") closeMapPopover();
  });
  governorateOptions.addEventListener("click", (e) => {
    const option = e.target.closest("button[data-value]");
    if (!option || option.disabled) return;
    selectGovernorate(option.dataset.value);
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
