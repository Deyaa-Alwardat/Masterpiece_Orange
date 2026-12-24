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

  // One clear path to the service catalogue, booking and support flow.
  const main=document.querySelector('.svc-public'),copyBlock=document.querySelector('.sv-copy');
  if(main&&copyBlock){
    const heads=[...main.querySelectorAll('.svc-public-head')],grid=main.querySelector('.svc-public-grid'),steps=main.querySelector('.svc-public-how'),cta=main.querySelector('.svc-public-cta'),actions=cta?.querySelector('.svc-public-actions');
    const ar=document.documentElement.lang.startsWith('ar')||document.documentElement.dir==='rtl';
    const tr=(en,arabic)=>ar?arabic:en;
    const safeText=(node,value)=>{if(node){node.textContent=value;node.setAttribute('data-no-i18n','');}};
    const heroDescription=copyBlock.querySelector('p');
    safeText(heroDescription,tr('Request help from the workspace team during an eligible, paid reservation.','\u0627\u0637\u0644\u0628 \u0627\u0644\u0645\u0633\u0627\u0639\u062f\u0629 \u0645\u0646 \u0641\u0631\u064a\u0642 \u0627\u0644\u0645\u0633\u0627\u062d\u0629 \u062e\u0644\u0627\u0644 \u062d\u062c\u0632 \u0645\u0624\u0647\u0644 \u0648\u0645\u062f\u0641\u0648\u0639.'));
    if(actions){
      copyBlock.append(actions);actions.classList.add('svc-hero-actions');cta.remove();
      const [browse,secondary]=actions.querySelectorAll('a');
      if(browse){browse.classList.add('svc-browse');const i=document.createElement('span');i.setAttribute('aria-hidden','true');i.innerHTML=NX.ic('arrow-r');browse.append(i);}
      if(secondary){
        const showLink=(href,label)=>{secondary.href=href;safeText(secondary,label);};
        showLink('#desk-service-how',tr('How it works','\u0643\u064a\u0641 \u062a\u0639\u0645\u0644'));
        // The member-only request endpoint must not be linked for a Company account.
        NX.Auth?.refreshPublicSession?.().then(account=>{
          if(account?.role==='user')showLink('/Users/Services',tr('My desk services','\u062e\u062f\u0645\u0627\u062a \u0645\u0643\u062a\u0628\u064a'));
          else if(account?.role==='company')showLink('/Companies/Bookings',tr('Team bookings','\u062d\u062c\u0648\u0632\u0627\u062a \u0627\u0644\u0641\u0631\u064a\u0642'));
        }).catch(()=>{});
      }
    }
    if(heads[0]&&grid){
      const catalogue=document.createElement('section');catalogue.className='svc-catalogue';
      safeText(heads[0].querySelector('h2'),tr('Services at your workspace','\u0627\u0644\u062e\u062f\u0645\u0627\u062a \u0641\u064a \u0645\u0633\u0627\u062d\u0629 \u0639\u0645\u0644\u0643'));
      safeText(heads[0].querySelector('p'),tr('Availability depends on the workspace.','\u062a\u062e\u062a\u0644\u0641 \u0627\u0644\u062e\u062f\u0645\u0627\u062a \u0627\u0644\u0645\u062a\u0627\u062d\u0629 \u062d\u0633\u0628 \u0627\u0644\u0645\u0633\u0627\u062d\u0629.'));
      heads[0].before(catalogue);catalogue.append(heads[0],grid);
    }
    if(heads[1]&&steps){
      const how=document.createElement('section');how.id='desk-service-how';how.className='svc-how-panel';
      safeText(heads[1].querySelector('h2'),tr('How it works','\u0643\u064a\u0641 \u062a\u0639\u0645\u0644 \u0627\u0644\u062e\u062f\u0645\u0627\u062a'));
      heads[1].querySelector('p')?.remove();
      heads[1].before(how);how.append(heads[1],steps);
    }
    document.body.classList.add('sv-editorial');
  }

})();
