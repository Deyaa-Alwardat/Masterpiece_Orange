(() => {
  'use strict';

  const init = () => {
    const form = document.querySelector('[data-demo-provider]');
    const field = (n) => form?.elements.namedItem(n) || form?.querySelector('[data-demo-field="' + n + '"]');
    if (form?.dataset.demoProvider === 'card') form.querySelector('[data-demo-details-submit]')?.removeAttribute('disabled');

    document.querySelectorAll('[data-demo-fill]').forEach((b) =>
      b.addEventListener('click', () => {
        if (!form) return;
        const kind = b.dataset.demoFill;
        if (form.dataset.demoProvider === 'card') {
          field('Cardholder').value = 'NEXUS Demo';
          field('CardNumber').value =
            kind === 'visa'
              ? '4242 4242 4242 4242'
              : kind === 'mastercard'
                ? '5555 5555 5555 4444'
                : '4000 0000 0000 0002';
          field('Expiry').value = '12/34';
          field('Cvv').value = '123';
        } else {
          field('WalletNumber').value =
            form.dataset.demoProvider === 'cliq'
              ? kind === 'wallet-declined'
                ? 'nexus.decline'
                : 'nexus.demo'
              : kind === 'wallet-declined'
                ? '0770000001'
                : '0770000000';
          field('DemoPin').value = '1234';
        }
        form.querySelector('input:not([type=hidden])')?.focus();
      })
    );

    // Format card number in groups of 4 digits
    field('CardNumber')?.addEventListener('input', (e) => {
      e.target.value = e.target.value
        .replace(/[^0-9]/g, '')
        .slice(0, 16)
        .replace(/(.{4})/g, '$1 ')
        .trim();
    });

    // Auto-format Expiry as MM/YY
    field('Expiry')?.addEventListener('input', (e) => {
      const digits = e.target.value.replace(/[^0-9]/g, '').slice(0, 4);
      e.target.value = digits.length >= 3 ? digits.slice(0, 2) + '/' + digits.slice(2) : digits;
    });

    // Restrict CVV to digits only
    field('Cvv')?.addEventListener('input', (e) => {
      e.target.value = e.target.value.replace(/[^0-9]/g, '').slice(0, 3);
    });

    document.querySelector('[data-use-demo-code]')?.addEventListener('click', () => {
      const input = document.getElementById('demoCode');
      input.value = document.querySelector('[data-demo-code]').textContent.trim();
      input.focus();
    });

    document.querySelectorAll('.dpay-form').forEach((f) =>
      f.addEventListener('submit', (e) => {
        if (f === form) {
          const provider = form.dataset.demoProvider;
          const error = form.querySelector('[role=alert]');
          const showError = (msg) => {
            e.preventDefault();
            error.hidden = false;
            error.textContent = msg;
          };

          if (provider === 'card') {
            const holder = (field('Cardholder')?.value || '').trim();
            const digits = (field('CardNumber')?.value || '').replace(/ /g, '');
            const expiry = (field('Expiry')?.value || '').trim();
            const cvv = (field('Cvv')?.value || '').trim();

            field('DemoCardScenario').value = '';
            if (holder.length < 2 || holder.length > 70) return showError('Enter a valid demo cardholder name.');
            if (!['4242424242424242', '5555555555554444', '4000000000000002'].includes(digits)) {
              for (const name of ['CardNumber', 'Cvv']) if (field(name)) field(name).value = '';
              return showError('Sandbox / Demo only: use one of the supplied test card numbers (4242..., 5555..., or 4000...). Real cards are not accepted.');
            }
            const m = /^(\d{2})\/(\d{2})$/.exec(expiry);
            if (!m) return showError('Enter expiration date in MM/YY format.');
            const mm = parseInt(m[1], 10);
            const yy = 2000 + parseInt(m[2], 10);
            const now = new Date();
            if (mm < 1 || mm > 12 || yy > now.getFullYear() + 15 || yy < now.getFullYear() || (yy === now.getFullYear() && mm < now.getMonth() + 1)) {
              return showError('Card expiration date must be in the future.');
            }
            if (cvv !== '123') {
              field('Cvv').value = '';
              return showError('Sandbox / Demo only: enter demo CVV 123. Never enter a real CVV.');
            }
            field('DemoCardScenario').value = ({'4242424242424242':'visa','5555555555554444':'mastercard','4000000000000002':'declined'})[digits];
          } else {
            const ok = (provider === 'cliq' ? ['nexus.demo', 'nexus.decline'] : ['0770000000', '0770000001']).includes(
              field('WalletNumber').value
            );
            if (!ok) {
              for (const name of ['WalletNumber', 'DemoPin']) if (field(name)) field(name).value = '';
              return showError('Use the supplied demo accounts only. Real payment details are not accepted.');
            }
          }
        }

        if (!f.reportValidity()) {
          e.preventDefault();
          return;
        }
        f.dataset.submitting = 'true';
        f.querySelectorAll('button[type=submit]').forEach((b) => {
          b.disabled = true;
          b.textContent = 'Processing…';
        });
      })
    );

    const tick = () => {
      const countdown = document.querySelector('[data-code-countdown]');
      if (countdown) {
        const left = Math.max(0, Math.ceil((Date.parse(countdown.dataset.codeCountdown) - Date.now()) / 1000));
        countdown.textContent = left
          ? 'Code expires in ' + Math.floor(left / 60) + ':' + String(left % 60).padStart(2, '0')
          : 'Code expired. Request another code.';
        if (!left) document.querySelector('[data-verify-button]')?.setAttribute('disabled', '');
      }
      const resend = document.querySelector('[data-resend-at]');
      if (resend && resend.dataset.resends !== '0' && resend.closest('form').dataset.submitting !== 'true') {
        const left = Math.max(0, Math.ceil((Date.parse(resend.dataset.resendAt) - Date.now()) / 1000));
        resend.disabled = left > 0;
        resend.textContent = left ? 'Request another code (' + left + 's)' : 'Request another code';
      }
    };
    tick();
    if (document.querySelector('[data-code-countdown]')) setInterval(tick, 1000);
  };

  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init);
  else init();
})();
