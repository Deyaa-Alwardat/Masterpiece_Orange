/* NEXUS — home.js (landing page behaviour) */
document.addEventListener("DOMContentLoaded", () => {
  const NX = window.NX;
  if (!NX) {
    console.error("NEXUS landing page utilities are unavailable.");
    return;
  }

  const $ = NX.$;
  const $$ = NX.$$;
  const reducedMotion = NX.reduced;

  /* ---------- Background video: play/pause, save battery off-screen ---------- */
  const video = $("#heroVideo");
  const videoButton = $("#vidBtn");
  const hero = $("#top");

  if (video && videoButton && hero) {
    const media = video.closest(".hero-media");
    let userPaused = reducedMotion;
    let videoFailed = false;

    video.muted = true;
    video.loop = true;
    video.playsInline = true;

    const syncVideoButton = () => {
      const paused = video.paused;
      videoButton.classList.toggle("paused", paused);
      videoButton.setAttribute(
        "aria-label",
        paused ? "Play background video" : "Pause background video"
      );
      videoButton.setAttribute("aria-pressed", String(paused));
    };

    const playVideo = async (reason) => {
      try {
        await video.play();
      } catch (error) {
        if (error.name !== "AbortError") {
          console.warn(`Hero video ${reason} could not start:`, error);
        }
        syncVideoButton();
      }
    };

    const showPosterFallback = () => {
      if (videoFailed) return;
      videoFailed = true;
      if (media) media.classList.add("video-unavailable");
      console.error("Hero background video failed to load; using the poster fallback.", video.error);
      syncVideoButton();
    };

    video.addEventListener("play", syncVideoButton);
    video.addEventListener("pause", syncVideoButton);
    video.addEventListener("ended", syncVideoButton);
    video.addEventListener("error", showPosterFallback);
    video.addEventListener("loadeddata", () => {
      videoFailed = false;
      if (media) media.classList.remove("video-unavailable");
    });

    videoButton.addEventListener("click", () => {
      if (video.paused) {
        userPaused = false;
        playVideo("playback");
      } else {
        userPaused = true;
        video.pause();
      }
      syncVideoButton();
    });

    if (window.innerWidth <= 760) {
      let sourceChanged = false;
      video.querySelectorAll("source").forEach((source) => {
        if (source.type === "video/mp4") {
          source.src = "assets/video/hero-720.mp4";
          sourceChanged = true;
        } else if (source.type === "video/webm") {
          source.src = "assets/video/hero-720.webm";
          sourceChanged = true;
        }
      });

      if (sourceChanged) video.load();
    }

    if (reducedMotion) video.pause();

    if ("IntersectionObserver" in window) {
      const observer = new IntersectionObserver(
        (entries) => {
          if (userPaused) return;

          if (entries[0].isIntersecting) {
            playVideo("autoplay");
          } else {
            video.pause();
          }
        },
        { threshold: 0.05 }
      );
      observer.observe(hero);
    } else if (!userPaused) {
      playVideo("autoplay");
    }

    if (video.error) showPosterFallback();
    syncVideoButton();
  } else {
    console.error("Hero video elements are missing:", {
      video: !!video,
      button: !!videoButton,
      hero: !!hero
    });
  }

  /* ---------- Desk preview: the same 3D floor map as the booking page ---------- */
  const room = $("#room3d");
  if (room) {
    const T = (v) => (NX.i18n && NX.i18n.t ? NX.i18n.t(v) : v);
    const $t = (id, v) => { const el = $(id); if (el) el.textContent = v; };
    const ZONE = {
      quiet: ["Quiet zone", "A calm desk for focused work, no calls."],
      social: ["Social zone", "A desk where talking and collaborating is welcome."]
    };
    const num = (d) => "Desk " + (+String(d.id).replace(/\D/g, ""));
    const boot = async () => {
      let sp = null;
      try {
        const response = await fetch("/Home/WorkspacePreview", { credentials: "same-origin", cache: "no-store", signal: AbortSignal.timeout(10000) });
        if (response.ok) sp = await response.json();
      } catch (e) { sp = null; }
      if (!sp || !(sp.desks || []).length || !NX.Room3D) { const box = room.closest(".room-showcase"); if (box) box.hidden = true; return; }
      const rooms = sp.rooms || [];
      const gone = (d) => d.busy || d.blocked;
      const unit = (id) => sp.desks.find((x) => x.id === id) || rooms.find((x) => x.id === id);
      const free = sp.desks.filter((d) => !gone(d));
      const mapped = free.filter(d => !sp.layout?.unplaced?.includes(d.id));
      let pick = (mapped.find(d => d.zone === "quiet") || mapped[0] || free[0] || sp.desks[0]).id, map = null;
      const show = () => {
        const d = unit(pick), isRoom = !sp.desks.includes(d);
        const z = isRoom ? [d.type === "team" ? "Team room" : "Private room", "Fits up to " + d.capacity + " people."] : ZONE[d.zone] || ["", ""];
        $t("#roomTitle", d.name || T(num(d)));
        $t("#roomZone", T(z[0])); const zb = $("#roomZone"); if (zb) zb.hidden = !z[0];
        $t("#roomDesc", sp.name + " · " + T(z[1]) + (sp.layout ? " · " + (sp.layout.unplaced?.includes(d.id) ? T("Location not set; open details to choose from the list.") : T("Owner floor plan")) : ""));
        $t("#roomStatusTxt", T(gone(d) ? "Unavailable" : "Available") + " · " + sp.date);
        const st = $("#roomStatus"); if (st) st.classList.toggle("is-busy", gone(d));
        $t("#roomRate", sp.rating ? sp.rating + "★" : "—");
        $t("#roomPrice", NX.jod ? NX.jod(d.price) : "");
        $t("#roomFree", free.length + "/" + sp.desks.length);
        const open = $("#roomOpen"); if (open) open.href = sp.detailsUrl;
        const reserve = $("#reserveDesk");
        if (reserve) { reserve.disabled = gone(d); reserve.textContent = T(isRoom ? "Choose this room" : "Choose this desk"); }
        if (map) map.set(sp.desks, rooms, [pick]);
      };
      try {
        map = NX.Room3D.mount(room, {
          desks: sp.desks, rooms: rooms, picked: [pick], layout: sp.layout, label: "3D floor map of " + sp.name,
          onPick: (id) => {
            const d = unit(id);
            if (!d) return;
            if (gone(d)) { if (NX.toast) NX.toast(T("That one is taken today. Pick a green one."), true); return; }
            pick = id; show();
          }
        });
      } catch (e) { const box = room.closest(".room-showcase"); if (box) box.hidden = true; return; }
      show();
      const reserve = $("#reserveDesk");
      if (reserve) reserve.addEventListener("click", () => {
        const selected = unit(pick);
        if (selected && !gone(selected)) location.assign(selected.chooseUrl);
      });
    };
    boot();
  }

  /* ---------- Bento: AI demo (typing → tags → result) + mini plan ---------- */
  const miniPlan = $("#miniPlan");
  if (miniPlan) {
    const availableDesks = [];
    for (let index = 0; index < 12; index++) {
      const desk = document.createElement("i");
      if ([1, 4, 5, 9].includes(index)) desk.className = "busy";
      else availableDesks.push(desk);
      miniPlan.append(desk);
    }

    if (!reducedMotion) {
      let selectedDesk = 0;
      setInterval(() => {
        availableDesks.forEach((desk) => desk.classList.remove("pick"));
        selectedDesk = (selectedDesk + 1) % availableDesks.length;
        availableDesks[selectedDesk].classList.add("pick");
      }, 1100);
    } else if (availableDesks[2]) {
      availableDesks[2].classList.add("pick");
    }
  }

  const demoSection = $(".bento-ai");
  const typeElement = $("#demoType");
  const tagsElement = $("#demoTags");
  const result = $("#demoRes");

  if (demoSection && typeElement && tagsElement && result) {
    const phrase = "Our database is slow and the app keeps lagging";

    async function runDemo() {
      for (;;) {
        typeElement.textContent = "";
        tagsElement.innerHTML = "";
        result.classList.remove("show");
        for (const character of phrase) {
          typeElement.textContent += character;
          await NX.sleep(reducedMotion ? 0 : 38);
        }
        await NX.sleep(reducedMotion ? 0 : 500);
        for (const tag of ["Databases", "Software engineering"]) {
          tagsElement.insertAdjacentHTML("beforeend", `<span class="tag acc">${tag}</span>`);
          await NX.sleep(reducedMotion ? 0 : 380);
        }
        await NX.sleep(reducedMotion ? 0 : 350);
        result.classList.add("show");
        if (reducedMotion) return;
        await NX.sleep(4200);
      }
    }

    if ("IntersectionObserver" in window) {
      const demoObserver = new IntersectionObserver(
        (entries) => {
          if (!entries[0].isIntersecting) return;
          demoObserver.disconnect();
          runDemo();
        },
        { threshold: 0.3 }
      );
      demoObserver.observe(demoSection);
    } else {
      runDemo();
    }
  }

  /* ---------- FAQ: one open at a time ---------- */
  const faqList = $("#faqList");
  if (faqList) {
    faqList.addEventListener(
      "toggle",
      (event) => {
        if (event.target.open) {
          $$("#faqList details").forEach((detail) => {
            if (detail !== event.target) detail.open = false;
          });
        }
      },
      true
    );
  }
});
