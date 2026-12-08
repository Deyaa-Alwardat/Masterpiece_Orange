// Change the story photo and caption to match the selected NEXUS use case.
(function () {
  "use strict";

  // Reveal page sections once as they enter view; keep all content visible without JS.
  document.body.classList.add("about-motion-ready");
  var heroMedia = document.querySelector(".about-hero-media");
  var heroVideo = heroMedia && heroMedia.querySelector("video");
  if (heroVideo) {
    var reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)");
    if (reduceMotion.matches) {
      heroVideo.pause();
    } else {
      heroVideo.playbackRate = 0.9;
      heroVideo.addEventListener("playing", function () { heroMedia.classList.add("is-playing"); }, { once: true });
      heroVideo.addEventListener("error", function () { heroMedia.classList.remove("is-playing"); });
      var playAttempt = heroVideo.play();
      if (playAttempt && playAttempt.catch) playAttempt.catch(function () { heroMedia.classList.remove("is-playing"); });
    }
  }
  var revealItems = Array.from(document.querySelectorAll(
    ".about-stories-heading, .about-story-list, .about-story-visual, .about-roles-section .about-flow-heading, .about-role-grid article, .about-cta-card"
  ));
  if ("IntersectionObserver" in window) {
    revealItems.forEach(function (item) { item.classList.add("about-reveal"); });
    var revealObserver = new IntersectionObserver(function (entries, observer) {
      entries.forEach(function (entry) {
        if (!entry.isIntersecting) return;
        entry.target.classList.add("is-in");
        observer.unobserve(entry.target);
      });
    }, { threshold: 0.12, rootMargin: "0px 0px -36px 0px" });
    revealItems.forEach(function (item) { revealObserver.observe(item); });
  }

  var image = document.getElementById("aboutFeatureImage");
  var title = document.getElementById("aboutFeatureImageTitle");
  var description = document.getElementById("aboutFeatureDescription");
  var link = document.getElementById("aboutFeatureLink");
  var linkLabel = document.getElementById("aboutFeatureLinkLabel");
  var count = document.getElementById("aboutFeatureCount");
  var buttons = Array.from(document.querySelectorAll("[data-about-feature]"));
  if (!image || !title || !description || !link || !linkLabel || !count || !buttons.length) return;

  var features = {
    solo: {
      image: "../assets/about/solo-booking.jpg",
      alt: "A student working alone at a reserved desk in a modern Amman workspace.",
      title: "Book a desk for yourself",
      description: "Find a comfortable desk for a study session, a focused workday or a change of scenery.",
      linkText: "Browse workspaces",
      href: "../pages/spaces.html",
      count: "01 / 04 · THE MEMBER",
    },
    expert: {
      image: "../assets/about/expert-session.jpg",
      alt: "A client discussing a project with a modestly dressed expert wearing a hijab.",
      title: "Connect with an expert",
      description: "Explore specialist profiles by their listed skills, then request a session with the person who fits your needs.",
      linkText: "Find an expert",
      href: "../pages/experts.html",
      count: "02 / 04 · THE EXPERT",
    },
    team: {
      image: "../assets/about/team-meeting.jpg",
      alt: "A team meeting in a modern room; the women wear hijabs and modest professional clothing.",
      title: "Plan a day with your team",
      description: "Give colleagues a shared place to meet, exchange ideas and make progress together.",
      linkText: "Explore company accounts",
      href: "../pages/register.html?role=company",
      count: "03 / 04 · THE TEAM",
    },
    space: {
      image: "../assets/about/empty-workspace.jpg",
      alt: "A bright, empty coworking space in Amman ready for guests to book.",
      title: "Choose the right workspace",
      description: "Compare locations, amenities and available desks or rooms before you decide where to work.",
      linkText: "Browse available spaces",
      href: "../pages/spaces.html",
      count: "04 / 04 · THE SPACE",
    },
  };

  var translate = function (text) {
    var nexus = window.NX;
    return nexus && nexus.i18n && nexus.i18n.t ? nexus.i18n.t(text) : text;
  };
  var latestLoad = 0;

  function selectFeature(button) {
    var feature = features[button.dataset.aboutFeature];
    if (!feature) return;

    buttons.forEach(function (item) {
      var active = item === button;
      item.classList.toggle("is-active", active);
      item.setAttribute("aria-pressed", String(active));
    });

    // Keep the previous image visible until the newly selected image is ready.
    var loadNumber = ++latestLoad;
    var nextImage = new Image();
    image.classList.add("is-changing");
    nextImage.onload = function () {
      if (loadNumber !== latestLoad) return;
      image.src = nextImage.src;
      image.alt = translate(feature.alt);
      title.textContent = translate(feature.title);
      description.textContent = translate(feature.description);
      linkLabel.textContent = translate(feature.linkText);
      link.href = feature.href;
      count.textContent = feature.count;
      requestAnimationFrame(function () { image.classList.remove("is-changing"); });
    };
    nextImage.onerror = function () {
      if (loadNumber === latestLoad) image.classList.remove("is-changing");
    };
    nextImage.src = feature.image;
  }

  buttons.forEach(function (button) {
    button.addEventListener("click", function () { selectFeature(button); });
    button.addEventListener("focus", function () { selectFeature(button); });
  });
})();
