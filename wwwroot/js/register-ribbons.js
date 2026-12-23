/* The real account picker lights a path through the NEXUS artwork. */
(() => {
  const roles = {
    user: { color: '#A9D2D9', y: .45, icon: 'user', en: 'Your space to focus and work.', ar: 'مساحتك للشغل والتركيز.' },
    expert: { color: '#BD9BDA', y: .29, icon: 'briefcase', en: 'Your expertise opens possibilities.', ar: 'خبرتك تفتح فرصًا.' },
    owner: { color: '#EBC092', y: .60, icon: 'building', en: 'Your space brings people together.', ar: 'مساحتك تجمع الناس.' },
    company: { color: '#D99BB5', y: .79, icon: 'users', en: 'A place to bring your team together.', ar: 'مكان يجمع فريقك.' }
  };

  function create(root) {
    const art = root.querySelector('.ribbon-art');
    const auth = root.closest('.auth');
    const header = document.querySelector('.register-header');
    const tools = document.createElement('div');
    tools.className = 'register-utilities';
    header.append(tools);
    ['langBtn', 'themeBtn'].forEach(id => {
      const button = document.getElementById(id);
      if (button) tools.append(button);
    });
    tools.prepend(header.querySelector('.register-home'));
    const brand = header.querySelector('.register-brand');
    if (window.NX.LOGO) {
      brand.querySelector('img').outerHTML = window.NX.LOGO;
    }
    const emblem = art.querySelector('.ribbon-emblem');
    emblem.innerHTML = window.NX.LOGO;
    const stroke = emblem.querySelector('path');
    const outline = stroke.cloneNode(false);
    outline.setAttribute('opacity', '.65');
    stroke.before(outline);
    stroke.setAttribute('pathLength', '1');
    stroke.style.strokeDasharray = '1';
    const nodes = [...emblem.querySelectorAll('circle')];
    const canvas = root.querySelector('.ribbon-light');
    const context = canvas.getContext('2d');
    const caption = document.querySelector('.ribbon-caption');
    const group = art.querySelector('.ribbon-pass-group');
    const roleLabel = group.querySelector('.pass-role');
    const holder = group.querySelector('.pass-name');
    const address = group.querySelector('.pass-email');
    const location = group.querySelector('.pass-location');
    const governorate = location.querySelector('bdi');
    location.querySelector('.pass-pin').innerHTML = window.NX.ic('pin');
    const formRoot = document.getElementById('authRoot');
    function updateHolder() {
      const arabic = document.documentElement.lang.startsWith('ar');
      holder.textContent = document.getElementById('fName')?.value.trim() || (arabic ? 'اسمك' : 'Your name');
      address.textContent = document.getElementById('fEmail')?.value.trim() || (arabic ? 'بريدك الإلكتروني' : 'Your email address');
      const city = formRoot.querySelector('#fCity')?.value;
      location.hidden = !city;
      governorate.textContent = city ? window.NX.i18n.t(city) : '';
    }
    function onDetails(event) {
      if (event.target.id === 'fName' || event.target.id === 'fEmail' || event.target.id === 'fCity') updateHolder();
    }
    formRoot.addEventListener('input', onDetails);
    formRoot.addEventListener('change', onDetails);
    new MutationObserver(updateHolder).observe(formRoot, { childList:true });
    window.addEventListener('pageshow', updateHolder);
    const reduced = matchMedia('(prefers-reduced-motion: reduce)');
    let selected;
    let frame;
    let started = performance.now();

    for (const [role, settings] of Object.entries(roles)) {
      auth.style.setProperty('--role-' + role, settings.color);
      const symbol = document.createElement('span');
      symbol.className = 'ribbon-origin';
      symbol.dataset.role = role;
      symbol.style.setProperty('--origin-y', (settings.y * 100) + '%');
      symbol.style.setProperty('--origin-color', settings.color);
      symbol.innerHTML = window.NX.ic(settings.icon);
      symbol.setAttribute('aria-hidden', 'true');
      art.append(symbol);
    }

    function draw(now) {
      cancelAnimationFrame(frame);
      const box = art.getBoundingClientRect();
      const width = box.width;
      const height = box.height;
      if (!width || !height) return;
      const density = Math.min(devicePixelRatio || 1, 2);
      if (canvas.width !== Math.round(width * density) || canvas.height !== Math.round(height * density)) {
        canvas.width = Math.round(width * density);
        canvas.height = Math.round(height * density);
      }
      context.setTransform(density, 0, 0, density, 0, 0);
      context.clearRect(0, 0, width, height);
      const elapsed = now - started;
      const still = reduced.matches || elapsed >= 1850 || document.hidden;
      const arrival = Math.min(elapsed / 750, 1);
      const lift = Math.max(0, Math.min((elapsed - 750) / 650, 1));
      const settle = still ? 1 : Math.max(0, Math.min((elapsed - 1180) / 670, 1));
      stroke.style.strokeDashoffset = String(1 - settle);
      nodes.forEach(node => { node.style.opacity = String(still ? 1 : .8 + .2 * lift); });
      if (still) return;

      const size = emblem.offsetWidth;
      const mark = emblem.getBoundingClientRect();
      const centerX = mark.left - box.left + mark.width / 2;
      const centerY = mark.top - box.top + mark.height / 2;
      Object.entries(roles).forEach(([role, settings]) => {
        const right = role === 'user' || role === 'company';
        const bottom = role === 'user' || role === 'expert';
        const dx = (right ? 14 : -14) * size / 48;
        const dy = (bottom ? 14 : -14) * size / 48;
        // Ease into the fold, then fan out to the four brand nodes.
        const ease = arrival * arrival * (3 - 2 * arrival);
        const rise = lift * lift * (3 - 2 * lift);
        const x = width * (.08 + .47 * arrival) + (centerX + dx - width * .55) * rise;
        const y = height * (settings.y + (.52 - settings.y) * ease) +
          (centerY + dy - height * .52) * rise;
        context.globalAlpha = (1 - settle) * (role === selected ? 1 : .88);
        context.fillStyle = settings.color;
        context.shadowColor = 'rgba(45,25,65,.38)';
        context.shadowBlur = 4;
        context.beginPath();
        context.arc(x, y, 3.5 + size * .045 * rise, 0, Math.PI * 2);
        context.fill();
      });
      frame = requestAnimationFrame(draw);
    }

    new ResizeObserver(() => draw(performance.now())).observe(art);
    reduced.addEventListener('change', () => draw(performance.now()));
    document.addEventListener('visibilitychange', () => {
      if (document.hidden) cancelAnimationFrame(frame);
      else draw(performance.now());
    });

    return {
      setRole(role) {
        if (!roles[role]) return;
        if (selected !== role) started = performance.now();
        selected = role;
        const settings = roles[role];
        group.style.setProperty('--pass-color', settings.color);
        group.dir = document.documentElement.dir || 'ltr';
        roleLabel.innerHTML = window.NX.ic(settings.icon);
        roleLabel.append(document.createTextNode(window.NX.i18n.t(window.NX.ROLES[role].label)));
        updateHolder();
        art.querySelectorAll('.ribbon-origin').forEach(symbol => {
          symbol.classList.toggle('is-selected', symbol.dataset.role === role);
        });
        caption.textContent = document.documentElement.lang.startsWith('ar') ? settings.ar : settings.en;
        draw(performance.now());
      }
    };
  }
  (window.NX ||= {}).RegisterScene = { create };
})();
