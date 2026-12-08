/* A browser subscription is saved through authenticated MVC actions, with CSRF protection. */
window.NX = window.NX || {};
NX.BrowserPush = {
  mount({ canReload, reload }) {
    const panel = document.getElementById('browser-notifications');
    if (!panel) return;
    const config = JSON.parse(document.getElementById('nx-browser-push').textContent);
    const enable = document.getElementById('enablePush'), disable = document.getElementById('disablePush');
    const test = document.getElementById('testPush'), status = document.getElementById('pushState');
    const feedback = document.getElementById('pushFeedback'), form = document.getElementById('preferencesForm');
    const t = value => NX.i18n.t(value);
    const supported = window.isSecureContext && 'Notification' in window && 'serviceWorker' in navigator && 'PushManager' in window;
    let busy = false, connected = config.enabled;
    function say(text, error = false) { feedback.textContent = t(text); feedback.classList.toggle('is-error', error); }
    function render() {
      enable.hidden = connected; enable.disabled = busy || !supported || !config.configured || Notification.permission === 'denied';
      disable.hidden = !config.enabled; disable.disabled = busy;
      test.hidden = !connected; test.disabled = busy || !supported || !config.configured;
      status.textContent = t(connected ? 'Enabled on this device' : 'Off on this device');
      status.classList.toggle('is-on', connected); panel.setAttribute('aria-busy', String(busy));
    }
    function publicKey(value) {
      const base64 = value.replace(/-/g, '+').replace(/_/g, '/');
      return Uint8Array.from(atob(base64 + '='.repeat((4 - base64.length % 4) % 4)), char => char.charCodeAt(0));
    }
    async function deadline(task) {
      let timer;
      try { return await Promise.race([task, new Promise((_, reject) => { timer = setTimeout(() => reject(new DOMException('Notification service timed out.', 'TimeoutError')), 20000); })]); }
      finally { clearTimeout(timer); }
    }
    async function post(action, fields = {}) {
      const data = new FormData();
      data.append('__RequestVerificationToken', form.querySelector('[name="__RequestVerificationToken"]').value);
      for (const [name, value] of Object.entries(fields)) data.append(name, value);
      const response = await fetch((document.body.dataset.browserPushBase || '/Users/BrowserPush') + '/' + action, { method: 'POST', body: data, credentials: 'same-origin', cache: 'no-store', signal: AbortSignal.timeout(20000) });
      if (response.status === 401 || response.status === 403) throw new Error('Your session ended. Sign in again and retry.');
      const result = await response.json().catch(() => ({}));
      if (!response.ok) throw new Error(result.message || 'Browser notifications could not be updated. Reload the page and try again.');
      return result;
    }
    async function run(action, changesSettings, operation) {
      if (busy) return;
      if (changesSettings && !canReload()) { say('Save or clear your unsaved changes before changing browser notifications.', true); return; }
      busy = true; render(); say(action);
      // Keep a new draft from being entered while enrollment saves and reloads the page.
      const locked = changesSettings ? [...document.querySelectorAll('#preferencesForm input,#preferencesForm select,#preferencesForm textarea,#preferencesForm button:not(#enablePush):not(#testPush):not(#disablePush),#supportForm input,#supportForm select,#supportForm textarea,#supportForm button,#expertPasswordForm input,#expertPasswordForm button')].map(element => ({ element, disabled: element.disabled })) : [];
      locked.forEach(({ element }) => { element.disabled = true; });
      try { await operation(); }
      catch (error) {
        const text = error.name === 'NotAllowedError' ? 'Notifications are blocked. Allow notifications in your browser site settings, then try again.'
          : error.name === 'AbortError' || error.name === 'TimeoutError' ? 'The request timed out. Reload the page to check its status before retrying.'
          : error.name === 'Error' ? error.message : 'Could not connect to the browser notification service. Please try again.';
        say(text, true);
      }
      finally { locked.forEach(({ element, disabled }) => { element.disabled = disabled; }); busy = false; render(); }
    }
    enable.addEventListener('click', () => run('Enabling notifications…', true, async () => {
      // Ask directly from the user's click; never request permission automatically on page load.
      const permission = await Notification.requestPermission();
      if (permission !== 'granted') { say('Notifications were not enabled. You can allow them later in your browser site settings.', true); return; }
      const registration = await deadline(navigator.serviceWorker.register('/nexus-push-sw.js', { scope: '/', updateViaCache: 'none' }));
      await deadline(navigator.serviceWorker.ready);
      let subscription = await deadline(registration.pushManager.getSubscription());
      const key = publicKey(config.publicKey);
      if (subscription && subscription.options.applicationServerKey && !Array.from(new Uint8Array(subscription.options.applicationServerKey)).every((byte, index) => byte === key[index])) {
        await subscription.unsubscribe(); subscription = null;
      }
      if (!subscription) subscription = await deadline(registration.pushManager.subscribe({ userVisibleOnly: true, applicationServerKey: key }));
      const json = subscription.toJSON();
      await post('Enable', { Endpoint: json.endpoint, P256dh: json.keys.p256dh, Auth: json.keys.auth, Locale: NX.i18n.rtl ? 'ar' : 'en', Version: form.querySelector('[name="Edit.Version"]').value });
      reload();
    }));
    disable.addEventListener('click', () => run('Turning notifications off…', true, async () => {
      // Stop server delivery first. Unsubscribing alone would leave stale account preferences.
      await post('Disable');
      try { const registration = await navigator.serviceWorker.getRegistration('/'); await (await registration?.pushManager.getSubscription())?.unsubscribe(); } catch (_) { /* Server delivery is already disabled. */ }
      reload();
    }));
    test.addEventListener('click', () => run('Sending a test notification…', false, async () => { const result = await post('Test'); say(result.message); }));
    async function check() {
      if (!supported) { connected = false; say('This browser does not support push notifications here. Use a supported browser over HTTPS.', true); render(); return; }
      if (!config.configured) { say('Browser notifications are temporarily unavailable. Please try again later.', true); render(); return; }
      if (Notification.permission === 'denied') { connected = false; say('Notifications are blocked. Allow notifications in your browser site settings, then try again.', true); render(); return; }
      try {
        if (config.enabled) {
          const registration = await navigator.serviceWorker.getRegistration('/');
          connected = Notification.permission === 'granted' && !!(await registration?.pushManager.getSubscription());
        }
        say(connected ? 'Account updates will appear on this device. Use Send test to check delivery.' : 'Enable notifications and allow them when your browser asks.');
      } catch (_) { connected = false; say('Could not check your browser subscription. Reload the page and try again.', true); }
      render();
    }
    check();
  }
};
