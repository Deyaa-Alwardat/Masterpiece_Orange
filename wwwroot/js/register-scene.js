/* NEXUS signup journey. Identity-preserving photographic layers derived from the
   existing About-page images with built-in imagegen. Animation stays within the scene. */
(function () {
  'use strict';
  function create(root) {
    if (!document.body.classList.contains('register-arranged')) return null;
    const text = value => NX.esc(NX.i18n.t(value));
    const scene = document.createElement('div');
    scene.className = 'reg-open-journey';
    scene.setAttribute('aria-hidden', 'true');
    scene.innerHTML = `
      <div class="journey-member"><canvas class="member-motion" width="480" height="600"></canvas>
      <div class="journey-calendar">
        <div class="calendar-rings"><i></i><i></i><i></i><i></i></div>
        <strong>NEXUS</strong>
        <div class="calendar-dates">${Array.from({length:12},(_,i)=>`<span class="${i===10?'calendar-selected':''}">${i+1}</span>`).join('')}</div>
        <span class="calendar-confirm"><svg viewBox="0 0 24 24" fill="none"><path d="m5 12 4 4L19 6"/></svg></span>
      </div>
      <svg class="journey-print-detail" viewBox="0 0 1448 1086" fill="none">
        <defs><clipPath id="signupPrintPage"><path d="m1114 784 176 11-43 65-172-10Z"/></clipPath></defs>
        <g clip-path="url(#signupPrintPage)" class="journey-printed-lines" stroke="#71658b" stroke-width="2" opacity=".6">
          <path d="m1128 802 117 8"/><path d="m1120 813 116 8"/><path d="m1112 824 114 8"/><path d="m1104 835 76 5"/>
        </g>
        <circle class="journey-printer-light" cx="1349" cy="710" r="5" fill="#7ce4d7"/>
      </svg></div>
      <div class="journey-experts"><canvas class="expert-motion" width="480" height="640"></canvas>
        <span class="journey-conversation"><i></i><i></i><i></i></span>
      </div>
      <span class="journey-caption journey-caption-space">${text('Workspace')}</span>
      <span class="journey-caption journey-caption-service">${text('Desk services')}</span>
      <span class="journey-caption journey-caption-expert">${text('Expert sessions')}</span>`;
    root.classList.add('has-register-open-journey');
    root.append(scene);
    // One native animation clock keeps the three story stages in sequence.
    // CSS pauses with scene visibility; hidden browser tabs pause explicitly too.
    const clock = () => (scene.querySelector('.journey-caption-space').getAnimations()[0]?.currentTime || 0) / 1000;
    document.addEventListener('visibilitychange', () => {
      scene.classList.toggle('journey-tab-hidden', document.hidden);
    });
    NX.PortraitMotion.mount(scene.querySelector('.member-motion'), {src:'/assets/nexus-member-workspace-unified-20261215.png',kind:'member',clock});
    NX.PortraitMotion.mount(scene.querySelector('.expert-motion'), {src:'/assets/nexus-about-expert-frames-20261215.png',columns:4,kind:'expert',clock});
    return { setRole(role) { root.dataset.journeyRole = role; }, draw() {} };
  }
  (window.NX = window.NX || {}).RegisterScene = { create };
})();
