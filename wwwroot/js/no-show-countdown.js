/* NEXUS — Live countdown for the 24-hour no-show renewal window (LTR & RTL safe). */
(() => {
  'use strict';

  function formatRemaining(ms, isRtl) {
    if (ms <= 0) return isRtl ? 'انتهت المهلة — جاري المعالجة' : 'Window expired — processing';
    const totalMinutes = Math.ceil(ms / 60000);
    const hours = Math.floor(totalMinutes / 60);
    const minutes = totalMinutes % 60;
    if (isRtl) {
      return hours > 0 ? `متبقي ${hours} س ${minutes} د` : `متبقي ${minutes} دقيقة`;
    }
    return hours > 0 ? `${hours}h ${minutes}m remaining` : `${minutes}m remaining`;
  }

  function tick() {
    const isRtl = document.documentElement.dir === 'rtl' || Boolean(window.NX?.i18n?.rtl);
    const now = Date.now();
    document.querySelectorAll('[data-ns-countdown]').forEach((el) => {
      const target = Date.parse(el.getAttribute('data-ns-countdown') || '');
      if (Number.isNaN(target)) return;
      el.textContent = formatRemaining(target - now, isRtl);
    });
  }

  function start() {
    tick();
    window.setInterval(tick, 30000);
  }

  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', start);
  else start();
  // Also re-tick when partial dialogs (like Company Bookings modal) are injected.
  document.addEventListener('click', () => window.setTimeout(tick, 450), { passive: true });
})();
