/* NEXUS — hero: 3D building (a dot on every room, tap one to step inside) + a gentle parallax on the background video */
(() => {
  const T = (s) => (window.NX && NX.i18n && NX.i18n.t ? NX.i18n.t(s) : s);
  const hero = document.getElementById("top");
  const media = hero && hero.querySelector(".hero-media");
  if (hero && media && !(window.NX && NX.reduced)) {
    let raf = 0;
    hero.addEventListener("pointermove", (e) => {
      if (raf) return;
      raf = requestAnimationFrame(() => {
        raf = 0;
        const r = hero.getBoundingClientRect();
        media.style.setProperty("--px", (((e.clientX - r.left) / r.width - 0.5) * -18).toFixed(1) + "px");
        media.style.setProperty("--py", (((e.clientY - r.top) / r.height - 0.5) * -12).toFixed(1) + "px");
      });
    });
  }
  const vid = document.getElementById("heroVideo");
  if (vid) { vid.muted = true; const p = vid.play(); if (p && p.catch) p.catch(() => {}); }

  const scene = document.getElementById("heroScene");
  if (scene && window.NX && NX.Hero3D) {
    const NOTES = {
      offices: "Private glass offices for freelancers and students — a desk, a door and quiet, by the day.",
      hot: "Hot desks along the window. Drop in, plug in and work.",
      team: "A shared table for up to eight — built for squads, sprints and workshops.",
      experts: "Book a vetted consultant by the hour and walk through your problem on a screen.",
      services: "Coffee, printing, IT help and cleaning — ordered from your desk and delivered to it.",
      lounge: "Sofas and soft corners for breaks and casual meetings.",
      lobby: "Reception and a workshop floor on the ground level.",
      roof: "A roof terrace under the NEXUS sign — take your laptop outside.",
    };
    const info = document.getElementById("heroInfo"), zone = document.getElementById("heroZone"), note = document.getElementById("heroNote");
    let cur = null;
    const api = NX.Hero3D.mount(scene);
    if (!api) return;
    NX.heroApi = api; /* js/journey.js takes over the camera from here when scrolling is available */
    scene.addEventListener("zone", (e) => {
      if (scene.classList.contains("jy")) return;
      cur = e.detail && e.detail !== "fly" ? e.detail : null;
      info.hidden = !cur;
      scene.classList.toggle("zoomed", !!cur);
      if (cur) {
        const chip = scene.querySelector(`button[data-zone="${cur}"] span`);
        zone.textContent = chip ? chip.textContent : "";
        note.textContent = T(NOTES[cur]);
      }
    });
    document.getElementById("heroBack").addEventListener("click", () => { if (!scene.classList.contains("jy") && cur) api.focus(cur); });
  }
})();
