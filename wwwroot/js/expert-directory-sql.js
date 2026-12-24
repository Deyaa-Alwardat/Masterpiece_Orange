/* Adapt the original expert UI to SQL. No booking or payment is saved in browser storage. */
window.NX.expertsReady = (async () => {
  const NX = window.NX;
  async function request(url, options = {}) {
    const response = await fetch(url, { credentials: 'same-origin', cache: 'no-store', ...options });
    const data = response.status === 204 ? null : await response.json().catch(() => null);
    if (!response.ok || response.redirected) throw Error(data?.error || (response.status === 429 ? 'Please wait a minute before asking AI again.' : 'This request is unavailable. Sign in again or refresh the latest details.'));
    return data;
  }
  const requestedExpertId = Number(NX.qs('expert'));
  const catalogUrl = '/AI/ExpertBooking/Catalog' + (Number.isSafeInteger(requestedExpertId) && requestedExpertId > 0 ? '?' + new URLSearchParams({ expertId: String(requestedExpertId) }) : '');
  const catalog = await request(catalogUrl);
  NX.Auth.user = () => catalog.user;
  document.body.dataset.cardRole = catalog.user?.role || 'guest';
  if (catalog.user && document.getElementById('navUser')) {
    const links = [['Dashboard', NX.page(NX.ROLES[catalog.user.role].home)], ['My profile', NX.Auth.profileUrl(catalog.user.role)], ['Log out', '/Users/Account/Logout']];
    document.getElementById('navUser').replaceChildren(...links.map(([label, href]) => {
      const a = document.createElement('a'); a.href = href; a.className = 'btn btn-ghost btn-sm'; a.textContent = NX.i18n.t(label); return a;
    }));
  }
  const headers = { 'Content-Type': 'application/json', RequestVerificationToken: catalog.token };
  const experts = catalog.experts.map(e => {
    const periods = catalog.availability.filter(a => a.expertId === e.id &&
      (a.mode === 'online' || a.mode === 'space' && catalog.spaces.some(s => s.id === a.spaceId)));
    const locations = catalog.spaces.filter(s => periods.some(p => p.mode === 'space' && p.spaceId === s.id));
    const primary = locations.find(s => s.id === e.homeSpaceId) || locations[0];
    return { ...e, publishedSkills: [...e.skills], skills: [...e.skills, ...NX.Ai.detect(e.title + ' ' + e.skills.join(' '))], rate: e.hourlyRate, rating: e.ratingAvg, n: e.sessionsCount, spaceId: primary?.id ?? null,
      modes: [...new Set(periods.map(a => a.mode))], slots: [], slotCount: 0,
      spaceName: primary?.name || '' };
  });
  NX.Api.experts = async () => experts;
  NX.Api.matchExperts = async prompt => {
    if (!catalog.user || !['user','company'].includes(catalog.user.role)) throw Error('Sign in as a member to get AI expert recommendations.');
    const result = await request('/AI/ExpertBooking/Match', { method: 'POST', headers,
      body: JSON.stringify({ prompt, language: document.documentElement.lang === 'ar' ? 'ar' : 'en' }) });
    result.matches.forEach(match => {
      const profile = match.expert, current = experts.find(e => e.id === profile.id);
      const update = { ...profile, rate: profile.hourlyRate, rating: profile.ratingAvg, n: profile.sessionsCount };
      if (current) Object.assign(current, update);
      else experts.push({ ...update, modes: [], slots: [], slotCount: 0 });
    });
    return result;
  };
  NX.Api.expert = async id => experts.find(e => e.id === Number(id));
  NX.Api.spaces = async () => catalog.spaces;
  NX.Api.bookings = async () => [];
  NX.Api.expertSlots = async (id, all, mode = 'online', locationId = null) => {
    const expert = experts.find(e => e.id === Number(id));
    const spaceId = locationId ?? expert?.spaceId;
    if (mode === 'space' && !spaceId) return [];
    const date=NX.qs('date');
    const slots = await request('/AI/ExpertBooking/Slots?' + new URLSearchParams({ id, mode, ...(mode === 'space' ? { spaceId } : {}), ...(/^\d{4}-\d{2}-\d{2}$/.test(date||'')?{date}:{}) }));
    return slots.filter(s => all || !s.taken).map(s => ({ ...s, time: s.time.slice(0, 5), label: NX.fmtDate(s.date, { weekday: 'short', day: 'numeric', month: 'short' }) + ' ' + s.time.slice(0, 5) }));
  };
  NX.Api.consultAvailability = async id => {
    const latest = await request('/AI/ExpertBooking/Catalog?' + new URLSearchParams({ expertId: String(id) }));
    const periods = latest.availability.filter(p => p.expertId === Number(id));
    const places = latest.spaces.filter(s => periods.some(p => p.mode === 'space' && p.spaceId === s.id));
    const [online, ...locations] = await Promise.all([
      periods.some(p => p.mode === 'online') ? NX.Api.expertSlots(id, false, 'online') : [],
      ...places.map(async space => ({ ...space, slots: await NX.Api.expertSlots(id, false, 'space', space.id) }))
    ]);
    return { online, locations: locations.filter(place => place.slots.length > 0) };
  };
  NX.Api.consultQuote = async id => {
    const e = experts.find(e => e.id === Number(id));
    if (!e) throw Error('This expert is unavailable.');
    const commission = Math.round(e.rate * catalog.fee) / 100;
    return { baseFee: e.rate, rate: catalog.fee, commission, fee: e.rate + commission };
  };
  NX.Api.bookConsult = async form => request('/api/v1/consultations', { method: 'POST', headers,
    body: JSON.stringify({ expertId: form.expertId, sessionDate: form.date, sessionTime: form.time + ':00', mode: form.mode,
      topic: form.topic.trim(), spaceId: form.mode === 'space' ? form.spaceId : null }) });
  NX.Api.favorites = async () => ({ spaces: [], experts: catalog.user?.role === 'user' ? (await request('/api/v1/favorites/experts')).map(e => e.id) : [] });
  NX.Api.toggleFavorite = async (kind, id, desired) => {
    const expertId=Number(id);
    if(catalog.user?.role!=='user'||!Number.isSafeInteger(expertId)||expertId<1)throw Error('Sign in as a member to save experts.');
    if(typeof desired!=='boolean'){const current=await NX.Api.favorites();desired=!current.experts.includes(expertId);}
    const url='/api/v1/favorites/experts/'+encodeURIComponent(expertId);
    await request(url,{method:desired?'POST':'DELETE',headers,keepalive:true});
    const verified=await NX.Api.favorites(),on=verified.experts.includes(expertId);
    if(on!==desired)throw Error('The change could not be confirmed. Please refresh and try again.');
    return on;
  };

  // Expose real availability in the established cards without inventing sample time slots.
  await Promise.all(experts.map(async e => {
    if (!e.modes.length) return;
    const slots = await NX.Api.expertSlots(e.id, false, e.modes[0]);
    e.slots = slots.slice(0, 4).map(s => s.label); e.slotCount = slots.length; e.nextSlot = slots[0]?.label || '';
  }));
})();
