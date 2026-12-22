/* ==========================================================
   NEXUS — journey.js
   The homepage as a walk through the NEXUS building.
   ONE state drives everything: the page scroll position (in viewport heights) -> a stop + travel phase ->
   camera pose in the existing WebGL scene, the visible content panel, hotspot states, navbar highlight,
   progress dots, the URL hash. Hotspots, nav links and the progress dots only ever call goTo(), which scrolls the page;
   the scroll position then moves the camera, so nothing can drift out of sync.

   How to adjust it (everything is in STOPS below):
     travel / hold  scroll distance, in viewport heights, for moving INTO the stop and for reading it
     cam.eye / at   camera position and look-at target (metres, the building is 20 x 11 m, floors at y = 0 / 3.7 / 7.4, roof 11.15)
     cam.via        waypoints the camera passes through on its way in (keeps it out of walls and slabs)
     cam.shift      lens shift [x, y] in screen fractions: moves the room next to the panel without moving the camera
     cam.amb / pl   interior light gain (ambient / point lights)
     cam.m          overrides for phones
     side           which side the panel sits on ("end" = right in English, left in Arabic)
   Reads: NX.heroApi (js/hero.js -> js/hero-3d.js). Falls back to the plain stacked page when WebGL, scrolling
   or motion is not available (nothing is moved in that case).
   ========================================================== */
(function () {
  "use strict";
  var NX = window.NX || (window.NX = {});
  var doc = document;
  var $ = function (s, r) { return (r || doc).querySelector(s); };
  var $$ = function (s, r) { return [].slice.call((r || doc).querySelectorAll(s)); };
  var T = function (s) { return NX.i18n && NX.i18n.t ? NX.i18n.t(s) : s; };

  /* ---------------------------------------------------------- the route */
  /* A short tour that lives only inside the first screen: the camera glides through four rooms, each with a small caption.
     When it ends the normal page carries on below. Edit the cams, the timings (travel / hold, in screen heights) and the captions here. */
  var STOPS = [
    { id: "top", label: "Building", tag: "", zones: ["roof", "hot", "lounge", "offices", "team", "experts", "lobby", "services"], hold: 0.7, travel: 0,
      cam: { shift: [0.45, 0], amb: 1, pl: 1, m: { shift: [0, -0.44] } } },
    { id: "t-lobby", label: "Lobby", tag: "Lobby · Ground floor", zones: ["lobby", "services"], side: "end", w: "25rem", travel: 1.0, hold: 0.9,
      cap: { h: "Start at the front desk", p: "Book a desk across Jordan, then request services right from your seat.", href: "#how", a: "How it works" },
      cam: { eye: [-4.4, 2.3, 4.75], at: [-8.0, 1.3, -3.2], fov: 0.8, shift: [-0.34, 0], amb: 0.9, pl: 1.1, via: [[1.5, 5, 26], [0.12, 1.8, 11], [0, 1.72, 5.65], [-1.8, 2.15, 4.3]], m: { shift: [0, 0.2], fov: 0.9 } } },
    { id: "t-services", label: "Desk services", tag: "Desk services · Ground floor", zones: ["services"], side: "start", w: "25rem", travel: 0.8, hold: 0.9,
      cap: { h: "Ask for help from your seat", p: "Coffee, printing, Wi-Fi or maintenance, delivered to your desk.", href: "pages/services.html", a: "View services" },
      cam: { eye: [1.85, 1.87, 1.35], at: [0.45, 1.48, -3.35], fov: 0.82, shift: [0.34, 0], amb: 0.9, pl: 1.1, m: { at: [-0.12, 1.48, -3.35], shift: [0, 0.2], fov: 1.02 } } },
    { id: "t-work", label: "Workspaces", tag: "Private offices & team table · Floor 1", zones: ["offices", "team", "hot", "lounge"], side: "end", w: "25rem", travel: 1.0, hold: 0.9,
      cap: { h: "Pick your space on a live floor plan", p: "Desks, private offices and team rooms, each one bookable.", href: "pages/spaces.html", a: "Explore workspaces" },
      cam: { eye: [2.9, 6.0, 4.86], at: [-0.2, 4.3, -1.6], fov: 0.82, shift: [-0.4, 0], amb: 0.9, pl: 1.1, via: [[0.4, 1.8, 8.5], [1.3, 5.4, 9.2]], m: { shift: [0, 0.2], fov: 0.9 } } },
    { id: "t-experts", label: "Experts", tag: "Expert room · Floor 1", zones: ["experts"], side: "start", w: "25rem", travel: 0.8, hold: 0.9,
      cap: { h: "Bring in a vetted expert", p: "Describe what you need and meet the right person.", href: "pages/experts.html", a: "Find an expert" },
      cam: { eye: [7.02, 5.48, 0.85], at: [8.61, 4.94, -3.45], fov: 0.86, shift: [0.3, 0], amb: 0.9, pl: 1.1, m: { shift: [0, 0.2], fov: 0.9 } } },
    { id: "t-roof", label: "Roof terrace", tag: "Roof terrace · NEXUS sign", zones: ["roof"], side: "start", w: "25rem", travel: 1.0, hold: 0.9,
      cap: { h: "Ready when you are", p: "Create an account and book your first desk.", href: "pages/login.html", a: "Get started" },
      cam: { eye: [4.5, 14.8, 15.2], at: [0.5, 12.3, -2.8], via: [[6.9, 5.75, 5.1], [5.8, 7.2, 10.8], [5.1, 11.5, 14]], fov: 0.74, shift: [0.3, 0], amb: 1, pl: 1, m: { shift: [0, 0.22], fov: 0.75, eye: [3, 15.5, 30], at: [0, 12.8, -3.6] } } },
  ];
  var ZONE_STOP = { lobby: "t-lobby", services: "t-services", offices: "t-work", team: "t-work", hot: "t-work", lounge: "t-work", experts: "t-experts", roof: "t-roof" };
  /* navbar links on this page that have a stop (every other link keeps going to its own page) */
  var NAV_STOP = {};

  /* ---------------------------------------------------------- guards */
  var scene = $("#heroScene"), hero = $("#top");
  var api = NX.heroApi;
  var reduced = !!NX.reduced || (window.matchMedia && matchMedia("(prefers-reduced-motion: reduce)").matches);
  if (!scene || !hero || !api || reduced || !window.requestAnimationFrame) return; /* the stacked page stays exactly as it was */
  if (doc.documentElement.classList.contains("no-journey")) return;

  var moved = []; /* [node, parent, nextSibling] so a failed start can put everything back */
  function mv(node, parent, before) { if (!node) return; moved.push([node, node.parentNode, node.nextSibling]); parent.insertBefore(node, before || null); }
  function restore() {
    moved.reverse().forEach(function (m) { try { m[1].insertBefore(m[0], m[2]); } catch (e) {} });
    moved = [];
    doc.documentElement.classList.remove("jy-on"); scene.classList.remove("jy");
    if (api.J) api.J.on = false;
    var j = $("#journey"); if (j) j.remove();
    try { api.setJourney(false); } catch (e) {}
  }

  try { init(); } catch (err) { if (window.console) console.warn("journey:", err); restore(); }

  function init() {
    var rtl = !!(NX.i18n && NX.i18n.rtl), dirm = rtl ? -1 : 1;
    var mq = window.matchMedia("(max-width: 760px)"), mobile = mq.matches;
    var nav = $(".nav");

    /* ---------- DOM: one pinned stage, panels are the existing sections ---------- */
    var main = $("#main");
    var journey = doc.createElement("div"); journey.className = "journey"; journey.id = "journey";
    var stage = doc.createElement("div"); stage.className = "jy-stage";
    journey.appendChild(stage);
    main.insertBefore(journey, main.firstChild);
    var media = $(".hero-media", hero);
    if (media) mv(media, stage);
    mv(scene, stage);
    scene.classList.add("jy");
    var skip = doc.createElement("a"); skip.className = "jy-skip"; skip.href = "#spaces"; skip.textContent = rtl ? "\u062a\u062e\u0637\u064a \u0627\u0644\u062c\u0648\u0644\u0629" : "Skip tour";
    stage.appendChild(skip);

    var panels = {}; /* id -> element */
    function panelFor(id, el, tag, side, w) {
      var p = doc.createElement("div"); p.className = "jy-panel"; p.dataset.stop = id; p.dataset.side = side || "start"; if (w) p.style.setProperty("--w", w);
      var scroller = doc.createElement("div"); scroller.className = "jy-scroll";
      if (tag) { var t = doc.createElement("p"); t.className = "jy-tag"; t.innerHTML = "<i></i><span></span><em></em>"; t.children[1].textContent = T(tag); scroller.appendChild(t); }
      mv(el, scroller); p.appendChild(scroller); stage.appendChild(p); panels[id] = p; return p;
    }
    var heroPanel = panelFor("top", hero, "", "start"); heroPanel.classList.add("jy-hero"); /* the hero section keeps its own markup and classes */
    var cta = $(".cta-sec"); if (cta && !cta.id) cta.id = "start";
    STOPS.forEach(function (s, i) {
      if (!i) return;
      var el = doc.createElement("div"); el.className = "jy-cap";
      var h = doc.createElement("h2"), p = doc.createElement("p"), a = doc.createElement("a");
      h.textContent = T(s.cap.h); p.textContent = T(s.cap.p); a.className = "btn btn-primary"; a.href = s.cap.href; a.textContent = T(s.cap.a);
      el.appendChild(h); el.appendChild(p); el.appendChild(a);
      panelFor(s.id, el, s.tag, s.side, s.w);
    });
    journey.setAttribute("aria-label", T("NEXUS building tour"));
    journey.setAttribute("role", "region");
    /* step counter inside each tag */
    $$(".jy-tag em", stage).forEach(function (em, k) { em.textContent = (k + 2) + " / " + STOPS.length; });

    /* hotspots: descriptive labels (the chips already live inside the scene element) */
    var chips = $$(".hs-chip", scene);
    chips.forEach(function (c) {
      var sid = ZONE_STOP[c.dataset.zone], st = STOPS.filter(function (s) { return s.id === sid; })[0];
      var nm = $("span", c).textContent;
      c.setAttribute("aria-label", T("Go to") + " " + nm + (st ? " — " + T(st.label) : ""));
      c.removeAttribute("title");
    });
    var hint = $(".hs-hint", scene); if (hint) hint.hidden = true;
    var info = $("#heroInfo"); if (info) info.hidden = true;

    /* progress dots */
    journey.dataset.stop = "top";
    var prog = doc.createElement("nav"); prog.className = "jy-progress"; prog.setAttribute("aria-label", T("Building tour"));
    prog.innerHTML = "<ol>" + STOPS.map(function (s, i) { return '<li><button type="button" data-i="' + i + '" aria-label="' + (i + 1) + " / " + STOPS.length + ": " + T(s.label) + '"><i></i><span>' + T(s.label) + "</span></button></li>"; }).join("") + '</ol><b class="jy-now" aria-hidden="true"></b>';
    stage.appendChild(prog);
    var dots = $$("button", prog), nowEl = $(".jy-now", prog);
    /* back to the building */
    var back = doc.createElement("button"); back.type = "button"; back.className = "jy-back";
    back.innerHTML = '<svg class="i" aria-hidden="true"><use href="#i-arrow-l"/></svg><span>' + T("Back to building") + "</span>";
    stage.appendChild(back);
    /* scroll cue under the hero copy */
    var cue = doc.createElement("button"); cue.type = "button"; cue.className = "jy-cue";
    cue.innerHTML = "<span>" + T("Scroll to enter") + '</span><i aria-hidden="true"></i>';
    heroPanel.firstChild.appendChild(cue);

    /* ---------- timeline (scroll distance in viewport heights) ---------- */
    var L = [], total = 0, vh = 1, top0 = 0;
    function layout() {
      var tm = mobile ? 0.72 : 0.88, hm = mobile ? 0.78 : 0.82; /* phones: shorter travel, a little more reading time */
      L = []; var t = 0;
      STOPS.forEach(function (s, i) { var tr = i ? s.travel * tm : 0, ho = s.hold * hm; L.push({ a: t, b: t + tr, c: t + tr + ho }); t += tr + ho; });
      total = t;
      vh = stage.offsetHeight || window.innerHeight;
      journey.style.height = Math.round((total + 1) * vh) + "px";
      back.querySelector("span").textContent = T(mobile ? "Building" : "Back to building");
      var navH = nav ? nav.offsetHeight : 0;
      doc.documentElement.style.setProperty("--jy-nav", navH + "px");
      journey.style.marginTop = -navH + "px";
      top0 = journey.getBoundingClientRect().top + window.pageYOffset;
    }
    layout();

    /* ---------- state ---------- */
    var S = { p: 0, ps: 0, active: 0, dest: -1, lastP: -1 };
    function readScroll() { return (window.pageYOffset - top0) / vh; }
    var ease = function (t) { t = Math.max(0, Math.min(1, t)); return t * t * (3 - 2 * t); };
    var lerp = function (a, b, t) { return a + (b - a) * t; };
    var lerpV = function (a, b, t) { return [lerp(a[0], b[0], t), lerp(a[1], b[1], t), lerp(a[2], b[2], t)]; };
    function camFor(i) {
      var s = STOPS[i], c = s.cam, o = mobile && c.m ? c.m : {};
      var sh = o.shift || c.shift || [0, 0];
      if (mobile && i === 0 && vh < 750) sh = [0,-0.51];
      return { eye: o.eye || c.eye, at: o.at || c.at, via: o.via || c.via, fov: o.fov || c.fov || 0.52, sx: sh[0] * dirm, sy: sh[1], amb: c.amb || 1, pl: c.pl || 1 };
    }
    function sample(p) {
      p = Math.max(0, Math.min(total, p));
      for (var i = 0; i < L.length; i++) {
        if (p <= L[i].c || i === L.length - 1) {
          if (i > 0 && p < L[i].b) return { i: i, from: i - 1, travel: true, u: (p - L[i].a) / Math.max(1e-6, L[i].b - L[i].a) };
          return { i: i, travel: false, u: i === 0 ? p / Math.max(1e-6, L[0].c) : (p - L[i].b) / Math.max(1e-6, L[i].c - L[i].b) };
        }
      }
    }
    function catmull(pts, t) {
      var n = pts.length - 1, f = Math.min(n - 1e-6, Math.max(0, t * n)), k = Math.floor(f), u = f - k;
      var p0 = pts[Math.max(0, k - 1)], p1 = pts[k], p2 = pts[k + 1], p3 = pts[Math.min(n, k + 2)], o = [0, 0, 0];
      for (var d = 0; d < 3; d++) {
        var a = p0[d], b = p1[d], c = p2[d], e = p3[d];
        o[d] = 0.5 * (2 * b + (-a + c) * u + (2 * a - 5 * b + 4 * c - e) * u * u + (-a + 3 * b - 3 * c + e) * u * u * u);
      }
      return o;
    }
    function poseOf(i, ow) { /* a stop's pose; the overview is the live orbit camera */
      var c = camFor(i);
      if (i === 0) { var o = api.orbitPose(ow); return { eye: o.eye, at: o.at, fov: 0.52, sx: c.sx, sy: c.sy, amb: 1, pl: 1 }; }
      return { eye: c.eye, at: c.at, fov: c.fov, sx: c.sx, sy: c.sy, amb: c.amb, pl: c.pl };
    }
    function pose(seg) {
      if (!seg.travel) return poseOf(seg.i, seg.i === 0 ? 1 : 0);
      var t = ease(seg.u), a = poseOf(seg.from, seg.from === 0 ? Math.max(0, 1 - seg.u * 4) : 0), b = poseOf(seg.i, 0), via = camFor(seg.i).via || [];
      return {
        eye: catmull([a.eye].concat(via, [b.eye]), t), at: seg.i === 1 ? catmull([a.at, [0, 1.65, -2], b.at], t) : lerpV(a.at, b.at, t), fov: lerp(a.fov, b.fov, t),
        sx: lerp(a.sx, b.sx, t), sy: lerp(a.sy, b.sy, t), amb: lerp(a.amb, b.amb, t), pl: lerp(a.pl, b.pl, t),
      };
    }

    /* ---------- DOM state from the same sample ---------- */
    var last = [];
    // Keep captions readable if scrolling pauses between rooms. CSS owns the fade.
    function panelVisible(i, seg) {
      if (S.dest >= 0 && i !== S.dest) return false;
      if (!seg.travel) return i === seg.i;
      if (i === seg.from) return seg.u < (i === 0 ? 0.055 : 0.12);
      return i === seg.i && seg.u > 0.84;
    }
    function applyDom(seg) {
      journey.classList.toggle("is-travelling", seg.travel);
      var activeI = seg.travel ? (seg.u > 0.5 ? seg.i : seg.from) : seg.i;
      STOPS.forEach(function (s, i) {
        var show = panelVisible(i, seg), el = panels[s.id];
        if (last[i] === show) return;
        last[i] = show;
        el.style.opacity = show ? "1" : "0";
        el.style.transform = show ? "none" : "translateY(10px)";
        el.style.visibility = show ? "visible" : "hidden";
        if ("inert" in el) el.inert = !show;
      });
      if (activeI !== S.active) {
        S.active = activeI;
        dots.forEach(function (d, i) { if (i === activeI) d.setAttribute("aria-current", "step"); else d.removeAttribute("aria-current"); d.classList.toggle("done", i < activeI); });
        nowEl.textContent = T(STOPS[activeI].label) + " · " + (activeI + 1) + "/" + STOPS.length;
        back.classList.toggle("on", activeI > 0);
        journey.dataset.stop = STOPS[activeI].id;
        syncNav(activeI);
        var vid = $("#heroVideo"); if (vid && vid.pause && activeI > 0) vid.pause();
      }
      prog.style.setProperty("--pf", (STOPS.length > 1 ? Math.max(0, Math.min(1, (activeI + (seg.travel ? 0 : 0)) / (STOPS.length - 1))) : 0).toFixed(3));
      /* hotspots: the overview shows all of them; a stop shows only its own room's hotspot */
      var settled = !seg.travel, st = STOPS[activeI], map = {};
      if (seg.i === 0 && !seg.travel) st.zones.forEach(function (z) { map[z] = "show"; });
      else if (settled && seg.i > 0) STOPS[seg.i].zones.forEach(function (z) { map[z] = "on"; });
      api.J.chips = map;
      api.J.anchors = seg.i > 0 || seg.travel ? (seg.travel && seg.from === 0 && seg.u < 0.6 ? "out" : "in") : "out";
    }

    /* ---------- the render-loop hook (no second animation loop) ---------- */
    var curSeg = sample(0);
    var tPrev = performance.now();
    api.J.hook = function () {
      var now = performance.now(), dt = Math.min(0.25, (now - tPrev) / 1000); tPrev = now; /* real elapsed time, so a slow device still catches up in the same wall-clock time */
      var k = 1 - Math.exp(-dt * 5.2), d = S.p - S.ps;
      S.ps = Math.abs(d) < 0.0006 ? S.p : S.ps + d * k;
      curSeg = sample(S.ps);
      applyDom(curSeg);
      return pose(curSeg);
    };
    api.J.canDrag = function () { return curSeg.i === 0 && !curSeg.travel && S.dest < 0; };
    api.J.onChip = function (zone) {
      var sid = ZONE_STOP[zone];
      if (STOPS[S.active].zones.indexOf(zone) > -1 && S.active > 0) goTo(0); else goTo(sid);
    };
    api.J.distMul = mobile ? 1.27 : 1.7;
    api.setJourney(true);
    doc.documentElement.classList.add("jy-on");

    /* ---------- scrolling is the only input ---------- */
    var pending = false;
    function onScroll() {
      S.p = readScroll();
      if (!pending) { pending = true; requestAnimationFrame(function () { pending = false; if (!api.J.on) return; curSeg = sample(S.ps); applyDom(curSeg); hashSoon(); }); }
    }
    window.addEventListener("scroll", onScroll, { passive: true });
    S.p = S.ps = readScroll(); curSeg = sample(S.ps); applyDom(curSeg);

    var anim = 0;
    function jump(y) { window.scrollTo({ top: y, left: 0, behavior: "instant" }); } /* the page has scroll-behavior: smooth; the journey drives its own easing */
    function stopAnim() { if (anim) { cancelAnimationFrame(anim); anim = 0; } S.dest = -1; curSeg = sample(S.ps); applyDom(curSeg); }
    function scrollToP(p, instant) {
      var y = Math.round(top0 + p * vh);
      cancelAnimationFrame(anim); anim = 0;
      if (instant || reduced) { jump(y); S.p = S.ps = readScroll(); S.dest = -1; curSeg = sample(S.ps); applyDom(curSeg); return; }
      var y0 = window.pageYOffset, dist = y - y0, dur = Math.min(2600, 700 + Math.abs(dist / vh) * 330), t0 = performance.now();
      var tick = function (now) {
        var u = Math.min(1, (now - t0) / dur), e = u * u * (3 - 2 * u);
        jump(y0 + dist * e);
        if (u < 1) anim = requestAnimationFrame(tick); else { anim = 0; S.dest = -1; curSeg = sample(S.ps); applyDom(curSeg); }
      };
      anim = requestAnimationFrame(tick);
    }
    ["wheel", "touchstart", "keydown", "mousedown"].forEach(function (ev) { window.addEventListener(ev, function () { if (anim) stopAnim(); }, { passive: true }); });

    function indexOf(id) { for (var i = 0; i < STOPS.length; i++) if (STOPS[i].id === id) return i; return -1; }
    function goTo(id, instant) {
      var i = typeof id === "number" ? id : indexOf(id);
      if (i < 0) return;
      /* land a little inside the reading segment so the panel is fully visible */
      var p = i === 0 ? 0 : L[i].b + Math.min(0.3, (L[i].c - L[i].b) * 0.2);
      S.dest = i;
      scrollToP(p, instant);
    }

    /* ---------- controls ---------- */
    skip.addEventListener("click", function (event) {
      var spaces = doc.getElementById("spaces");
      if (!spaces || event.ctrlKey || event.metaKey || event.shiftKey) return;
      event.preventDefault();
      stopAnim();
      jump(window.pageYOffset + spaces.getBoundingClientRect().top - (nav ? nav.offsetHeight : 0));
      S.ps = S.p = readScroll();
      var heading = spaces.querySelector("h2");
      if (heading) {
        heading.tabIndex = -1;
        heading.focus({preventScroll:true});
      }
    });
    dots.forEach(function (d) { d.addEventListener("click", function () { goTo(+d.dataset.i); }); });
    back.addEventListener("click", function () { goTo(0); });
    cue.addEventListener("click", function () { goTo(1); });
    var primary = $(".hero-primary-btn", heroPanel);
    /* "Explore workspaces" keeps going to the spaces page */
    var logo = $(".brand");
    if (logo) logo.addEventListener("click", function (e) { if (e.metaKey || e.ctrlKey || e.shiftKey || e.button) return; e.preventDefault(); goTo(0); });
    function syncNav(i) {
      $$("#navLinks a").forEach(function (a) {
        var key = navKey(a), on = key && indexOf(key) === i;
        if (key) { if (on) a.setAttribute("aria-current", "location"); else if (a.getAttribute("aria-current") === "location") a.removeAttribute("aria-current"); }
      });
    }
    function navKey(a) { var f = (a.getAttribute("href") || "").split("?")[0].split("/").pop(); return NAV_STOP[f] || ""; }
    $$("#navLinks a").forEach(function (a) {
      var key = navKey(a); if (!key) return;
      a.addEventListener("click", function (e) { if (e.metaKey || e.ctrlKey || e.shiftKey || e.button) return; e.preventDefault(); goTo(key); var m = $("#navLinks"); if (m && m.classList.contains("open")) { var mb = $("#menuBtn"); if (mb) mb.click(); } });
    });
    /* in-page links to a section (#spaces ...) */
    doc.addEventListener("click", function (e) {
      var a = e.target.closest && e.target.closest('a[href^="#"]'); if (!a || e.metaKey || e.ctrlKey || e.shiftKey) return;
      var id = a.getAttribute("href").slice(1); if (indexOf(id) < 0) return;
      e.preventDefault(); goTo(id);
    });
    /* section URLs */
    var hashTimer = 0;
    function hashSoon() {
      clearTimeout(hashTimer);
      hashTimer = setTimeout(function () {
        if (S.dest >= 0 || curSeg.travel) return;
        var id = STOPS[curSeg.i].id, want = "";
        if (/^#t-/.test(location.hash || "")) { try { history.replaceState(null, "", location.pathname + location.search + want); } catch (e) {} }
      }, 450);
    }
    function fromHash(instant) {
      var id = decodeURIComponent((location.hash || "").slice(1)); var i = indexOf(id);
      if (i > 0) goTo(i, instant);
    }
    window.addEventListener("hashchange", function () { fromHash(false); });
    if (location.hash) requestAnimationFrame(function () { fromHash(true); });

    /* ---------- resize / phone <-> desktop: keep the visitor's place ---------- */
    var rz = 0;
    function relayout() {
      var keep = S.p, below = keep > total + 0.9;
      var distanceBelow = window.pageYOffset - top0 - (total + 1) * vh;
      mobile = mq.matches;
      layout(); last = [];
      if (S.dest < 0 && !anim) { jump(Math.round(top0 + (below ? (total + 1) * vh + distanceBelow : Math.min(keep, total) * vh))); S.p = S.ps = readScroll(); }
      curSeg = sample(S.ps); applyDom(curSeg); api.J.distMul = mobile ? 1.27 : 1.7; api.resize();
    }
    new ResizeObserver(function () { clearTimeout(rz); rz = setTimeout(function () { if (Math.abs(stage.offsetHeight - vh) > 1 || mq.matches !== mobile) relayout(); }, 120); }).observe(stage);
    window.addEventListener("load", function () { layout(); S.p = S.ps = readScroll(); });

    /* a lost GL context would leave a blank stage: drop back to the plain page */
    var cv = scene.querySelector("canvas");
    if (cv) cv.addEventListener("webglcontextlost", function (e) { e.preventDefault(); restore(); }, false);

    NX.journey = { goTo: goTo, stops: STOPS, state: S, sample: function () { return curSeg; }, total: function () { return total; } };
    doc.dispatchEvent(new CustomEvent("nx:journey", { detail: NX.journey }));
  }
})();
