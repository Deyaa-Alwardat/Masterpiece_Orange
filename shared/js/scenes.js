/* NEXUS — named 3D scenes for public pages. Usage: <div data-scene="campus" data-label="…"></div>
   Built from CSS-3D cubes (see charts.css .sc3d); no WebGL, so they are cheap and work everywhere. */
(function () {
  "use strict";
  const NX = window.NX;
  const V = "#7c5cff", C = "#29d6f0", A = "#ffc24b", P = "#ff5e9c", M = "#34d6a0", D = "#232b63";
  const strip = (x, y, w, d, c, z) => ({ x, y, w, d, h: 0.06, z: z == null ? 0.25 : z, c, glow: true });
  const SCENES = {
    /* About: one platform joining a place, practical support and expertise */
    campus: {
      S: 8,
      cubes: [
        { x: 0, y: 0, w: 8, d: 8, h: 0.25, c: D, plate: true },
        strip(1.45, 2.5, 0.16, 1.5, C), strip(1.45, 3.9, 1.55, 0.16, C),
        strip(1.45, 5.0, 0.16, 0.9, A), strip(1.45, 4.85, 1.55, 0.16, A),
        strip(3.92, 5, 0.16, 0.95, P), strip(3.92, 5.85, 1, 0.16, P),
        { x: 3, y: 3, w: 2, d: 2, h: 2.8, z: 0.25, c: V },
        { x: 3.35, y: 3.35, w: 1.3, d: 1.3, h: 0.5, z: 3.05, c: "#b6a6ff" },
        { x: 0.5, y: 0.5, w: 2.2, d: 2, h: 1, z: 0.25, c: C },
        { x: 0.8, y: 0.8, w: 0.55, d: 0.55, h: 0.22, z: 1.25, c: "#e9fbff" }, { x: 1.7, y: 0.8, w: 0.55, d: 0.55, h: 0.22, z: 1.25, c: "#e9fbff" },
        { x: 0.8, y: 1.6, w: 0.55, d: 0.55, h: 0.22, z: 1.25, c: "#e9fbff" }, { x: 1.7, y: 1.6, w: 0.55, d: 0.55, h: 0.22, z: 1.25, c: "#e9fbff" },
        { x: 0.5, y: 5.3, w: 2, d: 2, h: 1.5, z: 0.25, c: A },
        { x: 0.9, y: 5.7, w: 1.2, d: 1.2, h: 0.35, z: 1.75, c: "#fff0c8" },
        { x: 4.8, y: 5.1, w: 2.4, d: 2.2, h: 2.4, z: 0.25, c: P },
        { x: 5.2, y: 5.5, w: 1.6, d: 1.4, h: 0.4, z: 2.65, c: "#ffd1e3" },
      ],
      labels: [{ t: "Space", s: "A place to focus", l: 2, tp: 22, c: C }, { t: "Support", s: "Help at your desk", l: 8, tp: 76, c: A }, { t: "Expertise", s: "Guidance that fits", l: 70, tp: 8, c: P }, { t: "NEXUS", s: "One connected workday", l: 40, tp: 2, c: V }],
    },
    /* Services: what arrives at your desk */
    desk: {
      S: 7,
      cubes: [
        { x: 0, y: 0, w: 7, d: 7, h: 0.25, c: D, plate: true },
        { x: 1, y: 2.4, w: 4.2, d: 2.4, h: 0.12, z: 1.0, c: "#e8d9b8" },
        { x: 1.15, y: 2.5, w: 0.22, d: 0.22, h: 1, z: 0.25, c: "#6b7399" }, { x: 4.8, y: 2.5, w: 0.22, d: 0.22, h: 1, z: 0.25, c: "#6b7399" },
        { x: 1.15, y: 4.4, w: 0.22, d: 0.22, h: 1, z: 0.25, c: "#6b7399" }, { x: 4.8, y: 4.4, w: 0.22, d: 0.22, h: 1, z: 0.25, c: "#6b7399" },
        { x: 2.4, y: 3, w: 1.5, d: 0.12, h: 0.9, z: 1.12, c: "#11163a", glow: true }, { x: 2.9, y: 3.1, w: 0.5, d: 0.4, h: 0.1, z: 1.12, c: "#11163a" },
        { x: 2.3, y: 3.7, w: 1.4, d: 0.8, h: 0.06, z: 1.12, c: "#c9d0f5" },
        { x: 4.3, y: 3.2, w: 0.45, d: 0.45, h: 0.38, z: 1.12, c: A }, { x: 1.4, y: 3.3, w: 0.8, d: 0.7, h: 0.4, z: 1.12, c: P },
        { x: 5.7, y: 0.7, w: 0.55, d: 0.55, h: 3, z: 0.25, c: C, glow: true }, { x: 5.55, y: 0.55, w: 0.85, d: 0.85, h: 0.3, z: 3.25, c: "#b9f3fb" },
        { x: 0.6, y: 0.6, w: 1.1, d: 1.1, h: 0.7, z: 0.25, c: M },
      ],
      labels: [{ t: "Wi-Fi", s: "Fast & stable", l: 64, tp: 6, c: C }, { t: "Coffee", s: "Brought to you", l: 58, tp: 52, c: A }, { t: "Printing", s: "At your desk", l: 6, tp: 54, c: P }, { t: "Support", s: "On request", l: 2, tp: 14, c: M }],
    },
    /* Experts: people and skills joined into one network */
    network: {
      S: 7,
      cubes: [
        { x: 0, y: 0, w: 7, d: 7, h: 0.25, c: D, plate: true },
        strip(1.1, 3.45, 4.9, 0.12, V), strip(3.45, 1.1, 0.12, 4.9, V),
        { x: 2.9, y: 2.9, w: 1.2, d: 1.2, h: 2.6, z: 0.25, c: V },
        { x: 0.7, y: 0.7, w: 1, d: 1, h: 1.2, z: 0.25, c: C }, { x: 5.3, y: 0.7, w: 1, d: 1, h: 1.9, z: 0.25, c: A },
        { x: 0.7, y: 5.3, w: 1, d: 1, h: 2.1, z: 0.25, c: P }, { x: 5.3, y: 5.3, w: 1, d: 1, h: 1.5, z: 0.25, c: M },
        { x: 3.05, y: 0.7, w: 0.9, d: 0.9, h: 0.8, z: 0.25, c: "#8f9bb8" }, { x: 3.05, y: 5.4, w: 0.9, d: 0.9, h: 0.8, z: 0.25, c: "#8f9bb8" },
      ],
      labels: [{ t: "Engineering", s: "Systems & data", l: 6, tp: 18, c: C }, { t: "Design", s: "Product & brand", l: 62, tp: 10, c: A }, { t: "Strategy", s: "Business & legal", l: 4, tp: 74, c: P }, { t: "Finance", s: "Plans & funding", l: 66, tp: 70, c: M }],
    },
    /* Contact: where to find us */
    pin: {
      S: 6,
      cubes: [
        { x: 0, y: 0, w: 6, d: 6, h: 0.25, c: D, plate: true },
        strip(0.4, 2.9, 5.2, 0.14, "#8f9bb8", 0.25), strip(2.9, 0.4, 0.14, 5.2, "#8f9bb8", 0.25),
        { x: 0.6, y: 0.6, w: 1.6, d: 1.6, h: 0.9, z: 0.25, c: C }, { x: 3.7, y: 0.6, w: 1.6, d: 1.2, h: 0.6, z: 0.25, c: A },
        { x: 0.6, y: 3.9, w: 1.4, d: 1.5, h: 0.7, z: 0.25, c: M }, { x: 4.1, y: 4, w: 1.1, d: 1.1, h: 1.3, z: 0.25, c: P },
        { x: 2.6, y: 2.6, w: 0.8, d: 0.8, h: 2.2, z: 0.25, c: V, glow: true }, { x: 2.45, y: 2.45, w: 1.1, d: 1.1, h: 0.45, z: 2.45, c: "#b6a6ff" },
      ],
      labels: [{ t: "Amman, Jordan", s: "We reply within a day", l: 58, tp: 6, c: V }, { t: "hello@nexus.jo", s: "Write to us", l: 4, tp: 70, c: C }],
    },
  };
  /* v14: bespoke, meaningful stories (HTML/CSS, one per page) replace the cube scenes.
     Each item fades in on a shared loop; with reduced motion everything is simply shown. */
  const I = (n) => NX.ic(n);
  const it = (i, cls, html, extra) => `<div class="st-i ${cls || ""}" style="--i:${i}${extra || ""}">${html}</div>`;
  const STORIES = {
    /* About: one connected workday — place, support and expertise on one timeline */
    campus: (label) => `<div class="story st-day" role="img" aria-label="${NX.esc(label || "")}"><div class="st-top"><b>One connected workday</b><span class="st-live"><i></i>Live</span></div>
      <div class="st-rail"><i class="st-dot"></i></div>
      ${it(0, "c-c", `<span class="st-ic">${I("building")}</span><div><b>09:00 · Desk booked</b><small>Sweifieh Hive · desk A-12</small></div><em>Space</em>`)}
      ${it(1, "c-a", `<span class="st-ic">${I("zap")}</span><div><b>11:30 · Coffee at your desk</b><small>Requested in one tap</small></div><em>Support</em>`)}
      ${it(2, "c-p", `<span class="st-ic">${I("users")}</span><div><b>14:00 · Expert session</b><small>Matched to your challenge</small></div><em>Expertise</em>`)}
      ${it(3, "c-m", `<span class="st-ic">${I("wallet")}</span><div><b>17:00 · One receipt</b><small>Everything in your wallet</small></div><em>Done</em>`)}</div>`,
    /* Services: a desk request, from tap to done */
    desk: (label) => `<div class="story st-req" role="img" aria-label="${NX.esc(label || "")}"><div class="st-top"><b>Desk A-12</b><span class="st-live"><i></i>Service request</span></div>
      <div class="st-swap">${["Wi‑Fi is slow|wifi|c-c|~2 min", "Two coffees, please|zap|c-a|~4 min", "Print 12 pages|inbox|c-p|~3 min"].map((x, k) => { const [t, ic, c, eta] = x.split("|"); return `<div class="st-card ${c}" style="--k:${k}"><span class="st-ic">${I(ic)}</span><div><b>${t}</b><small>Arrives in ${eta}</small></div></div>`; }).join("")}</div>
      <ol class="st-steps">${["Requested", "Accepted", "On the way", "Done"].map((t, k) => `<li style="--j:${k}"><i></i><span>${t}</span></li>`).join("")}</ol>
      <div class="st-bar"><i></i></div></div>`,
    /* Experts: your challenge is matched to people, ranked by fit */
    network: (label) => `<div class="story st-match" role="img" aria-label="${NX.esc(label || "")}"><div class="st-top"><b>Your challenge</b><span class="st-live"><i></i>Matching</span></div>
      <div class="st-q">“I need help with pricing for my new store”</div>
      <div class="st-scan"><i></i></div>
      ${[["Rana K.", "Growth & pricing", 94, "c-c"], ["Omar S.", "E‑commerce", 81, "c-a"], ["Lina H.", "Marketing", 67, "c-p"]].map((x, k) => it(k, "st-ex " + x[3], `<span class="st-av">${x[0][0]}</span><div><b>${x[0]}</b><small>${x[1]}</small><span class="st-m"><i style="--w:${x[2]}%"></i></span></div><em>${x[2]}%</em>`)).join("")}</div>`,
    /* Contact: a message goes out and a reply comes back */
    pin: (label) => `<div class="story st-chat" role="img" aria-label="${NX.esc(label || "")}"><div class="st-top"><b>NEXUS · Amman</b><span class="st-live"><i></i>Replies within a day</span></div>
      ${it(0, "bub me", "Hi! Can I get a private room for a team of six?")}
      ${it(1, "bub typing", "<i></i><i></i><i></i>")}
      ${it(2, "bub", "Yes — Jubeiha Station has a 6‑seat room. Want us to hold it for Sunday?")}
      ${it(3, "st-ok", `${I("shield")}<span>Message received · hello@nexus.jo</span>`)}</div>`,
  };
  NX.STORIES = STORIES;
  NX.SCENES = SCENES;
  const mount = () => document.querySelectorAll("[data-scene]").forEach((el) => { if (el.firstChild) return; const k = el.dataset.scene; if (STORIES[k]) el.innerHTML = STORIES[k](el.dataset.label); else if (SCENES[k]) el.innerHTML = NX.scene(SCENES[k], el.dataset.label); });
  NX.mountScenes = mount;
  document.readyState === "loading" ? document.addEventListener("DOMContentLoaded", mount) : mount();
  /* scenes inside content that scripts render later */
  let t = 0;
  new MutationObserver(() => { clearTimeout(t); t = setTimeout(mount, 60); }).observe(document.documentElement, { childList: true, subtree: true });
})();
