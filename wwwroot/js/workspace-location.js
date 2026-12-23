/* Location presentation keeps the server's published pin and directions links. */
(() => {
  'use strict';
  const NX=window.NX,t=text=>NX?.i18n?.t(text)||text;
  const card=document.querySelector('.ws-location-card');
  if(card&&NX){
    const title=card.querySelector('h2');
    if(title){const icon=document.createElement('span');icon.className='ws-location-symbol';icon.innerHTML=NX.ic('pin');icon.setAttribute('aria-hidden','true');title.before(icon);}
    const link=card.querySelector('.ws-location-copy>a');
    if(link){link.classList.add('ws-location-action');link.insertAdjacentHTML('beforeend',NX.ic('external'));}
    if(!card.querySelector('.ws-location-map')){
      const visual=document.createElement('aside');visual.className='ws-area-status';
      const icon=document.createElement('span');icon.className='ws-area-pin';icon.setAttribute('aria-hidden','true');icon.innerHTML=NX.ic('pin');
      const heading=document.createElement('h3');heading.textContent=t('Area location');
      const note=document.createElement('p');note.textContent=t('Exact entrance not published');
      visual.append(icon,heading,note);card.append(visual);
    }
  }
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
