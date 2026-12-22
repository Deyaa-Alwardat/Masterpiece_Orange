(() => {
  'use strict';
  document.querySelectorAll('details[data-workspace-map]').forEach((details) => {
    const map = details.querySelector('iframe[data-src]');
    if (!map) return;
    const openMap = () => {
      if (!details.open || map.hasAttribute('src')) return;
      const url = new URL(map.dataset.src, location.href);
      if (url.origin === 'https://www.openstreetmap.org' && url.pathname === '/export/embed.html') map.src = url.href;
    };
    details.addEventListener('toggle', openMap);
    openMap();
  });
})();
