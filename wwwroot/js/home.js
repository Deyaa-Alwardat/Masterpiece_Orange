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
  } else if (video || videoButton) {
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
    const previewUnavailable = () => {
      const box = room.closest('.room-showcase'); if(box){box.hidden=true;box.setAttribute('aria-busy','false');}
      const fallback = $('#roomFallback'); if(fallback)fallback.hidden=false;
    };
    const boot = async (sample = false) => {
      let sp = sample ? NX.HomeDemo.preview : null;
      try {
        if (!sample) {
        const response = await fetch("/Home/WorkspacePreview", { credentials: "same-origin", cache: "no-store", signal: AbortSignal.timeout(10000) });
        if (response.ok) sp = await response.json();
        if (!sp && response.status === 404) sp = NX.HomeDemo.preview;
        }
        NX.HomeDemo.mark("preview",!!sp?.demo);
      } catch (e) { sp = null; }
      if (!sp || !(sp.desks || []).length || !NX.Room3D) { previewUnavailable(); return; }
      const rooms = sp.rooms || [];
      const gone = (d) => Boolean(d.busy || d.blocked);
      const unit = (id) => sp.desks.find((x) => x.id === id) || rooms.find((x) => x.id === id);
      const free = sp.desks.filter((d) => !gone(d));
      const mapped = free.filter(d => !sp.layout?.unplaced?.includes(d.id));
      let pick = (mapped.find(d => d.zone === "quiet") || mapped[0] || free[0] || sp.desks[0]).id, map = null;
      const show = () => {
        const d = unit(pick), isRoom = !sp.desks.includes(d);
        const z = isRoom ? [d.type === "team" ? "Team room" : "Private room", "Fits up to " + d.capacity + " people."] : ZONE[d.zone] || ["", ""];
        $t("#roomSpaceName",sp.name);
        $t("#roomLayoutCaption",T(sp.layout ? "Owner layout" : "Automatic layout"));
        $t("#roomTitle", d.name || T(num(d)));
        $t("#roomZone", T(z[0])); const zb = $("#roomZone"); if (zb) zb.hidden = !z[0];
        $t("#roomDesc", T(z[1]) + (sp.layout?.unplaced?.includes(d.id) ? " · " + T("Location not set; open details to choose from the list.") : ""));
        $t("#roomStatusTxt", sp.demo ? T(gone(d) ? "Example: unavailable desk" : "Example: available desk") : T(gone(d) ? "Unavailable" : "Available") + " · " + new Intl.DateTimeFormat(NX.i18n?.rtl ? "ar-JO-u-nu-latn" : "en-GB", {day:"numeric",month:"short",timeZone:"Asia/Amman"}).format(new Date(sp.date+"T12:00:00+03:00")));
        const st = $("#roomStatus"); if (st) st.classList.toggle("is-busy", gone(d));
        $("#roomRatingStat").hidden = !sp.rating;
        $t("#roomRate", sp.rating ? sp.rating + " ★" : "");
        $t("#roomPrice", NX.jod ? NX.jod(d.price) : "");
        $t("#roomFree", free.length + "/" + sp.desks.length);
        const capacity = $("#roomCapacity");
        capacity.max = sp.desks.length;
        capacity.value = free.length;
        const open = $("#roomOpen");
        if (open) {
          open.href = sp.demo ? "/Spaces/Spaces" : sp.detailsUrl;
          if (sp.demo) open.firstChild.textContent = T("Browse all spaces") + " ";
        }
        const reserve = $("#reserveDesk");
        $("#roomBookingExample").hidden = !sp.demo;
        if (sp.demo) {
          const visitDate = new Intl.DateTimeFormat(NX.i18n?.rtl ? "ar-JO" : "en-GB", {
            dateStyle: "long", timeZone: "Asia/Amman"
          }).format(new Date(sp.date + "T12:00:00+03:00"));
          $t("#exampleDate", visitDate);
          $("#exampleDate").dateTime = sp.date;
        }
        if (reserve) {
          reserve.hidden = !!sp.demo;
          reserve.disabled = gone(d) || !!sp.demo;
          reserve.textContent = T(isRoom ? "Choose this room" : "Choose this desk");
        }
        if (map) map.set(sp.desks, rooms, [pick]);
      };
      try {
        map = NX.Room3D.mount(room, {
          desks: sp.desks, rooms: rooms, picked: [pick], layout: sp.layout, label: "3D floor map of " + sp.name,
          onPick: (id) => {
            const d = unit(id);
            if (!d) return;
            if (gone(d)) { if (NX.toast) NX.toast(T("That unit is unavailable for this date. Choose another."), true); return; }
            pick = id; show();
          }
        });
      } catch (e) { previewUnavailable(); return; }
      show();
      room.closest(".room-showcase")?.setAttribute("aria-busy","false");
      const reserve = $("#reserveDesk");
      if (reserve) reserve.addEventListener("click", () => {
        const selected = unit(pick);
        if (selected && !gone(selected) && !sp.demo && selected.chooseUrl) location.assign(selected.chooseUrl);
      });
    };
    // Wait for the published inventory before requesting a floor plan.
    document.addEventListener("nx:inventory", ({detail}) => {
      if(detail) boot(detail.previewDemo === true || detail.desks === 0);
      else previewUnavailable();
    }, {once:true});

  }

  /* ---------- Decorative mini desk plan ---------- */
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
