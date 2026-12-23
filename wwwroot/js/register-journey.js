/* Registration progress controls a real, silent architectural video. */
(() => {
  function create(root) {
    const video = root.querySelector('video');
    const control = root.querySelector('[data-journey-control]');
    const reduced = matchMedia('(prefers-reduced-motion: reduce)');
    const translate = value => {
      const arabic = {
        'Play animation': 'تشغيل الحركة',
        'Pause animation': 'إيقاف الحركة',
        'Replay animation': 'إعادة تشغيل الحركة'
      };
      return document.documentElement.lang.startsWith('ar')
        ? arabic[value]
        : value;
    };
    let target = 1.2;
    let role;
    let manuallyPaused = false;
    let frame;

    function updateControl() {
      const paused = video.paused;
      const finished = Number.isFinite(video.duration) && video.currentTime >= video.duration - 0.2;
      control.textContent = translate(paused
        ? (finished ? 'Replay animation' : 'Play animation')
        : 'Pause animation');
      control.setAttribute('aria-label', control.textContent);
      control.setAttribute('aria-pressed', String(!paused));
    }

    function watchProgress() {
      cancelAnimationFrame(frame);
      if (video.currentTime >= target) {
        video.pause();
        return;
      }
      if (!video.paused) frame = requestAnimationFrame(watchProgress);
    }

    function advance() {
      if (!Number.isFinite(video.duration)) return;
      target = Math.min(target, video.duration - 0.12);
      if (reduced.matches) {
        video.pause();
        video.currentTime = target;
        return;
      }
      if (manuallyPaused || document.hidden || video.currentTime >= target) return;
      video.play().then(watchProgress).catch(updateControl);
    }

    video.addEventListener('loadeddata', () => {
      root.classList.add('journey-ready');
      control.hidden = false;
      advance();
    });
    video.addEventListener('play', updateControl);
    video.addEventListener('pause', () => {
      cancelAnimationFrame(frame);
      updateControl();
    });
    video.addEventListener('error', () => {
      root.classList.remove('journey-ready');
      control.hidden = true;
    });
    control.addEventListener('click', () => {
      manuallyPaused = !video.paused;
      if (manuallyPaused) video.pause();
      else {
        if (video.currentTime >= video.duration - 0.2) video.currentTime = 0;
        if (video.currentTime >= target || target >= video.duration - 0.2) {
          target = video.duration - 0.12;
        }
        video.play().then(watchProgress).catch(updateControl);
      }
    });
    document.addEventListener('nx:registration-step', event => {
      target = event.detail.step === 1 ? 1.2 : event.detail.step === 2 ? 6 : 7.9;
      if (video.currentTime > target) video.currentTime = target;
      advance();
    });
    document.addEventListener('visibilitychange', () => {
      if (document.hidden) video.pause();
      else advance();
    });
    reduced.addEventListener('change', advance);
    video.muted = true;
    video.playbackRate = 0.8;
    updateControl();
    if (video.readyState >= 2) {
      root.classList.add('journey-ready');
      control.hidden = false;
      advance();
    }

    return {
      setRole(nextRole) {
        if (role === nextRole) return;
        role = nextRole;
        target = 1.2;
        if (video.readyState >= 1) video.currentTime = 0;
        advance();
      }
    };
  }
  (window.NX ||= {}).RegisterScene = {create};
})();
