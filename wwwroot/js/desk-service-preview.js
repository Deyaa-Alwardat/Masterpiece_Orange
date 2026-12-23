(() => {
  const NX = window.NX;
  const host = document.querySelector('.sv-head [data-scene="desk"]');
  if (!host || host.dataset.deskPreview) return;
  host.dataset.deskPreview = "1";
  function renderDeskServicePreview(preview) {
    preview.classList.replace("sv-scene", "sv-preview");
    preview.classList.remove("rb");
    preview.setAttribute("role", "region");
    preview.innerHTML = `
              <div class="sv-preview-stage">
                <img src="/assets/nexus-member-workspace-unified-20261215.png" alt="" decoding="async" width="1448" height="1086" />
                <div class="sv-preview-story"></div>
                <button class="sv-preview-playback" type="button" data-no-i18n><span aria-hidden="true"></span></button>
              </div>
              <div class="sv-preview-controls" aria-label="Preview a desk service" role="group"></div>
              <span class="sr-only sv-preview-announcement" role="status"></span>
            `;
    const story = preview.querySelector(".sv-preview-story");
    const controls = preview.querySelector(".sv-preview-controls");
    const announcement = preview.querySelector(".sv-preview-announcement");
    const copy = (en, ar) => document.documentElement.lang.startsWith("ar") ? ar : en;
    const examples = {
      hospitality: { color: "#eab876", label: ["Coffee", "قهوة"], request: ["A coffee at my desk, please.", "قهوة على مكتبي، لو سمحت."] },
      wifi: { color: "#83cbd7", label: ["Wi-Fi", "واي فاي"], request: ["I need help connecting to Wi-Fi.", "أحتاج مساعدة في الاتصال بالواي فاي."] },
      printing: { color: "#e9a2bf", label: ["Printing", "طباعة"], request: ["Two copies of my document, please.", "نسختين من الملف، لو سمحت."] },
      projector: { color: "#b49be8", label: ["Screen", "شاشة"], request: ["Could you set up a screen?", "ممكن تجهّزوا لي شاشة؟"] },
      maintenance: { color: "#8dccb5", label: ["Maintenance", "صيانة"], request: ["My desk lamp needs a check.", "مصباح مكتبي بحاجة لفحص."] },
    };
    preview.setAttribute("aria-label", copy("Desk service preview", "معاينة خدمات المكتب"));
    controls.setAttribute("aria-label", copy("Preview a desk service", "اختر خدمة لمعاينتها"));
    controls.innerHTML = Object.entries(examples).map(([key, example]) => `
      <button type="button" data-service-preview="${key}" aria-pressed="false" style="--option-color:${example.color}" data-no-i18n>
        ${NX.ic(SERVICES[key].icon)}<span>${copy(...example.label)}</span>
      </button>`).join("");
    const options = [...controls.querySelectorAll("button")];
    const playback = preview.querySelector(".sv-preview-playback");
    const reducedMotion = matchMedia("(prefers-reduced-motion: reduce)");
    let playing = !reducedMotion.matches;
    let visible = false;
    let index = 0;
    let timer;
    function show(key, announce) {
      const example = examples[key];
      options.forEach(button => button.setAttribute("aria-pressed", String(button.dataset.servicePreview === key)));
      story.style.setProperty("--service-color", example.color);
      story.innerHTML = `<div class="sv-preview-card" data-no-i18n>
        <div class="sv-preview-request">
          <span class="sv-preview-icon">${NX.ic(SERVICES[key].icon)}</span>
          <div><small>${copy("Example request", "مثال على طلب")}</small><strong>${copy(...example.request)}</strong></div>
        </div>
        <div class="sv-preview-route">
          <span>${copy("Your desk", "مكتبك")}</span>
          <span class="sv-preview-track" aria-hidden="true"></span>
          <span class="sv-preview-destination">${NX.ic("check")}${copy("Workspace team", "فريق المساحة")}</span>
        </div>
      </div>`;
      if (announce) announcement.textContent = copy(...example.request);
    }
    function schedule() {
      clearTimeout(timer);
      playback.classList.toggle("is-playing", playing);
      const label = playing ? copy("Pause automatic preview", "أوقف المعاينة التلقائية")
        : copy("Play automatic preview", "شغّل المعاينة التلقائية");
      playback.setAttribute("aria-label", label);
      playback.title = label;
      if (!playing || !visible || document.hidden || !preview.isConnected) return;
      timer = setTimeout(() => {
        if (!preview.isConnected) return;
        index = (index + 1) % options.length;
        show(options[index].dataset.servicePreview, false);
        schedule();
      }, 3000);
    }
    options.forEach((button, optionIndex) => button.addEventListener("click", () => {
      index = optionIndex;
      show(button.dataset.servicePreview, true);
      schedule();
    }));
    playback.addEventListener("click", () => {
      playing = !playing;
      schedule();
    });
    const observer = new IntersectionObserver(([entry]) => {
      visible = entry.intersectionRatio >= .25;
      schedule();
    }, { threshold: .25 });
    observer.observe(preview);
    document.addEventListener("visibilitychange", schedule);
    reducedMotion.addEventListener("change", event => {
      playing = !event.matches;
      schedule();
    });
    show(options[index].dataset.servicePreview, false);
    schedule();
  }
  renderDeskServicePreview(host);
})();
