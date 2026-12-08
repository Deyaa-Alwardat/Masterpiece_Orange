/* Notifications only. This worker never intercepts or caches pages, forms or private account data. */
'use strict';
self.addEventListener('push', event => {
  let data;
  try { data = event.data?.json(); } catch (_) { return; }
  if (!data || typeof data.body !== 'string') return;
  const url = typeof data.url === 'string' && /^\/(?:Users|Experts|Owners|Companies)\/Settings(?:\?notice=[0-9]+|#browser-notifications)?$/.test(data.url)
    ? data.url : '/Users/Settings';
  event.waitUntil(self.registration.showNotification('NEXUS', {
    body: data.body.slice(0, 180), icon: '/assets/email/nexus-mark.png',
    tag: String(data.tag || 'nexus-update').slice(0, 80), renotify: false,
    data: { url }, timestamp: Date.now()
  }));
});
self.addEventListener('notificationclick', event => {
  event.notification.close();
  const path = event.notification.data?.url;
  const url = new URL(typeof path === 'string' && /^\/(?:Users|Experts|Owners|Companies)\/Settings(?:\?notice=[0-9]+|#browser-notifications)?$/.test(path) ? path : '/Users/Settings', self.location.origin);
  event.waitUntil(clients.matchAll({ type: 'window', includeUncontrolled: true }).then(async windows => {
    // Avoid navigating a tab with an unsaved form. Open the update separately.
    const existing = windows.find(window => window.url === url.href);
    if (existing) return existing.focus();
    return clients.openWindow(url.href);
  }));
});
