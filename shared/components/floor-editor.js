/* NEXUS — floor editor for space owners.
   Drag every desk and room to where it really is, over an optional picture of the floor plan.
   NX.floorEditor(host, { desks:[{id,zone}], rooms:[{id,type,name,capacity}], layout }) → { get(), auto() }
   get() returns { w, d, plan, desks:{id:[u,v]}, rooms:{id:[u,v]} } with u,v between 0 and 1 (what the 3D map reads). */
(function () {
  "use strict";
  const NX = window.NX;
  const esc = NX.esc;
  /* footprint of each thing in metres (matches the 3D map) */
  const SIZE = { desk: [2.1, 2.4], private: [3.7, 3.7], team: [4.9, 4.3] };
  const T = (x) => (NX.i18n && NX.i18n.t ? NX.i18n.t(x) : x);

  function shrink(file, side, q) {
    return new Promise((res, rej) => {
      const r = new FileReader();
      r.onerror = () => rej(new Error("Could not read that file."));
      r.onload = () => {
        const im = new Image();
        im.onerror = () => rej(new Error("That file is not a picture we can open."));
        im.onload = () => {
          const k = Math.min(1, side / Math.max(im.width, im.height));
          const c = document.createElement("canvas");
          c.width = Math.round(im.width * k); c.height = Math.round(im.height * k);
          const x = c.getContext("2d"); x.fillStyle = "#fff"; x.fillRect(0, 0, c.width, c.height); x.drawImage(im, 0, 0, c.width, c.height);
          res({ url: c.toDataURL("image/jpeg", q), w: c.width, h: c.height });
        };
        im.src = r.result;
      };
      r.readAsDataURL(file);
    });
  }

  NX.floorEditor = function (host, o) {
    const items = [];
    (o.desks || []).forEach((d) => items.push({ id: d.id, kind: "desk", sz: SIZE.desk, tag: d.zone, label: String(+String(d.id).replace(/\D/g, "") || d.id) }));
    (o.rooms || []).forEach((r) => items.push({ id: r.id, kind: "room", sz: SIZE[r.type] || SIZE.private, tag: r.type, label: r.name || r.id, cap: r.capacity }));
    const L = o.layout || {};
    let W = +L.w >= 12 ? Math.min(60, +L.w) : 0, D = +L.d >= 8 ? Math.min(40, +L.d) : 0;
    let plan = L.plan || "";
    const pos = {}; /* id → [x, z] top-left, metres */

    const autoFill = () => {
      /* quiet desks, social desks, then rooms — in tidy rows, same idea as the 3D default */
      const order = [
        items.filter((i) => i.kind === "desk" && i.tag === "quiet"), items.filter((i) => i.kind === "desk" && i.tag !== "quiet"),
        items.filter((i) => i.kind === "room" && i.tag === "private"), items.filter((i) => i.kind === "room" && i.tag !== "private"),
      ];
      let z = 1, maxW = 0;
      const rows = [];
      order.forEach((grp) => {
        if (!grp.length) return;
        let x = 1, rowH = 0;
        grp.forEach((it) => {
          if (x + it.sz[0] > W - 0.5 && x > 1) { z += rowH + 0.8; x = 1; rowH = 0; }
          pos[it.id] = [x, z]; x += it.sz[0] + 0.7; rowH = Math.max(rowH, it.sz[1]); maxW = Math.max(maxW, x);
        });
        z += rowH + 1.6;
      });
      return z;
    };
    /* sensible floor size when the owner has not set one */
    if (!W || !D) {
      const area = items.reduce((a, i) => a + (i.sz[0] + 0.7) * (i.sz[1] + 0.8), 0) * 1.35;
      W = Math.max(18, Math.min(48, Math.round(Math.sqrt(area * 1.7)))); D = Math.max(12, Math.min(40, Math.round(area / W) + 4));
    }
    /* make the floor deep enough for every row */
    const fitDepth = () => { const z = autoFill(); D = Math.max(D, Math.min(40, Math.ceil(z - 1))); return z; };
    const has = L.desks || L.rooms;
    if (has) items.forEach((it) => { const m = (it.kind === "desk" ? L.desks : L.rooms) || {}; if (m[it.id]) pos[it.id] = [m[it.id][0] * W - it.sz[0] / 2, m[it.id][1] * D - it.sz[1] / 2]; });
    if (items.some((i) => !pos[i.id])) { const keep = {}; items.forEach((i) => { if (pos[i.id]) keep[i.id] = pos[i.id]; }); fitDepth(); Object.assign(pos, keep); }
    const clamp = (it) => { const p = pos[it.id]; p[0] = Math.max(0.2, Math.min(W - it.sz[0] - 0.2, p[0])); p[1] = Math.max(0.2, Math.min(D - it.sz[1] - 0.2, p[1])); };
    items.forEach(clamp);

    const overlap = (a, b) => {
      const pa = pos[a.id], pb = pos[b.id];
      return pa[0] < pb[0] + b.sz[0] - 0.05 && pa[0] + a.sz[0] > pb[0] + 0.05 && pa[1] < pb[1] + b.sz[1] - 0.05 && pa[1] + a.sz[1] > pb[1] + 0.05;
    };
    const clashes = () => { const bad = new Set(); for (let i = 0; i < items.length; i++) for (let j = i + 1; j < items.length; j++) if (overlap(items[i], items[j])) { bad.add(items[i].id); bad.add(items[j].id); } return bad; };

    host.classList.add("fe");
    host.innerHTML = `<div class="fe-bar">
        <label class="fe-num"><span>${T("Width")} (m)</span><input id="feW" type="number" min="12" max="60" step="1" value="${W}"></label>
        <label class="fe-num"><span>${T("Depth")} (m)</span><input id="feD" type="number" min="8" max="40" step="1" value="${D}"></label>
        <label class="btn btn-ghost btn-sm fe-up" for="fePlan">${NX.ic("upload")}<span>${T("Floor plan picture")}</span></label><input id="fePlan" class="sr-only" type="file" accept="image/*">
        <button class="btn btn-ghost btn-sm" id="feClr" type="button" ${plan ? "" : "hidden"}>${NX.ic("close")}<span>${T("Remove picture")}</span></button>
        <button class="btn btn-ghost btn-sm" id="feAuto" type="button">${NX.ic("sparkle") || ""}<span>${T("Arrange automatically")}</span></button>
      </div>
      <div class="fe-wrap"><div class="fe-stage" id="feStage" role="application" aria-label="${T("Floor editor. Drag desks and rooms, or focus one and use the arrow keys.")}"></div></div>
      <p class="fe-msg" id="feMsg" role="status"></p>
      <div class="fe-key"><span><i class="q"></i>${T("Quiet desk")}</span><span><i class="s"></i>${T("Social desk")}</span><span><i class="p"></i>${T("Private room")}</span><span><i class="t"></i>${T("Team room")}</span></div>`;
    const stage = host.querySelector("#feStage"), msg = host.querySelector("#feMsg");

    const sizeStage = () => { stage.style.aspectRatio = W + " / " + D; stage.style.backgroundImage = plan ? `url(${plan})` : ""; stage.classList.toggle("has-plan", !!plan); host.querySelector("#feClr").hidden = !plan; };
    const place = (el, it) => {
      const p = pos[it.id];
      el.style.left = (p[0] / W) * 100 + "%"; el.style.top = (p[1] / D) * 100 + "%";
      el.style.width = (it.sz[0] / W) * 100 + "%"; el.style.height = (it.sz[1] / D) * 100 + "%";
    };
    const draw = () => {
      sizeStage();
      const bad = clashes();
      stage.innerHTML = items.map((it) => `<button type="button" class="fe-it fe-${it.kind} t-${it.tag}${bad.has(it.id) ? " bad" : ""}" data-id="${esc(it.id)}" aria-label="${esc(it.kind === "desk" ? "Desk " + it.label : it.label)}">${it.kind === "desk" ? `<b>${esc(it.label)}</b>` : `<b>${esc(it.id)}</b><small>${it.cap || ""} ${NX.ic("users")}</small>`}</button>`).join("");
      stage.querySelectorAll(".fe-it").forEach((el) => place(el, items.find((i) => i.id === el.dataset.id)));
      msg.textContent = bad.size ? T("Some items overlap. Move the red ones apart before saving.") : "";
      msg.classList.toggle("err", !!bad.size);
    };

    let drag = null;
    stage.addEventListener("pointerdown", (e) => {
      const el = e.target.closest(".fe-it"); if (!el) return;
      const it = items.find((i) => i.id === el.dataset.id), r = stage.getBoundingClientRect();
      drag = { it, el, r, dx: (e.clientX - r.left) / r.width * W - pos[it.id][0], dz: (e.clientY - r.top) / r.height * D - pos[it.id][1] };
      el.setPointerCapture(e.pointerId); el.classList.add("drag"); e.preventDefault();
    });
    stage.addEventListener("pointermove", (e) => {
      if (!drag) return;
      const x = (e.clientX - drag.r.left) / drag.r.width * W - drag.dx, z = (e.clientY - drag.r.top) / drag.r.height * D - drag.dz;
      pos[drag.it.id] = [Math.round(x * 2) / 2, Math.round(z * 2) / 2]; clamp(drag.it); place(drag.el, drag.it);
    });
    const end = () => { if (!drag) return; drag.el.classList.remove("drag"); drag = null; draw(); };
    stage.addEventListener("pointerup", end); stage.addEventListener("pointercancel", end);
    stage.addEventListener("keydown", (e) => {
      const el = e.target.closest(".fe-it"); if (!el) return;
      const it = items.find((i) => i.id === el.dataset.id), step = e.shiftKey ? 2 : 0.5, k = { ArrowLeft: [-step, 0], ArrowRight: [step, 0], ArrowUp: [0, -step], ArrowDown: [0, step] }[e.key];
      if (!k) return; e.preventDefault();
      pos[it.id][0] += k[0]; pos[it.id][1] += k[1]; clamp(it); draw();
      const again = stage.querySelector(`[data-id="${CSS.escape(it.id)}"]`); if (again) again.focus();
    });

    host.querySelector("#feW").addEventListener("change", (e) => { W = Math.max(12, Math.min(60, +e.target.value || W)); e.target.value = W; items.forEach(clamp); draw(); });
    host.querySelector("#feD").addEventListener("change", (e) => { D = Math.max(8, Math.min(40, +e.target.value || D)); e.target.value = D; items.forEach(clamp); draw(); });
    host.querySelector("#feAuto").addEventListener("click", () => { fitDepth(); host.querySelector("#feD").value = D; items.forEach(clamp); draw(); });
    host.querySelector("#feClr").addEventListener("click", () => { plan = ""; draw(); });
    host.querySelector("#fePlan").addEventListener("change", async (e) => {
      const f = e.target.files && e.target.files[0]; if (!f) return;
      if (!/^image\//.test(f.type)) { msg.textContent = T("Only picture files are accepted."); msg.classList.add("err"); return; }
      try {
        const r = await shrink(f, 1400, 0.72);
        plan = r.url;
        /* keep the picture's proportions and make the floor big enough for every desk and room */
        const ratio = r.h / r.w;
        for (let w = Math.max(W, 12); w <= 60; w += 2) {
          W = w; D = Math.max(8, Math.min(40, Math.round(W * ratio)));
          if (autoFill() - 1 <= D) break;
        }
        host.querySelector("#feW").value = W; host.querySelector("#feD").value = D; items.forEach(clamp); draw();
      } catch (x) { msg.textContent = x.message; msg.classList.add("err"); }
    });
    draw();

    return {
      get() {
        const desks = {}, rooms = {};
        items.forEach((it) => { const p = pos[it.id], uv = [(p[0] + it.sz[0] / 2) / W, (p[1] + it.sz[1] / 2) / D]; (it.kind === "desk" ? desks : rooms)[it.id] = uv; });
        return { w: W, d: D, plan, desks, rooms };
      },
      ok() { return clashes().size === 0; },
      auto() { fitDepth(); items.forEach(clamp); draw(); },
    };
  };
})();
