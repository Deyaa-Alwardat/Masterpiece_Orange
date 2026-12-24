/* PayPal owns the payment UI; ASP.NET creates and verifies every order. */
document.addEventListener('DOMContentLoaded', () => {
  const root = document.getElementById('nxPayPalCheckout');
  if (!root) return;
  const message = document.getElementById('nxPayPalMessage');
  const retry = document.getElementById('nxPayPalRetry');
  const t = value => window.NX?.i18n?.t(value) || value;
  const say = text => { message.textContent = t(text); };
  const id = root.dataset.payment;
  const basePath = root.dataset.paypalArea === 'company' ? '/Companies/PayPal/' : '/Users/PayPal/';
  const token = root.querySelector('input[name="__RequestVerificationToken"]').value;
  let buttons, loading = false;
  async function post(action) {
    const response = await fetch(basePath + action, {method:'POST', credentials:'same-origin',
      headers:{'Content-Type':'application/x-www-form-urlencoded'}, body:new URLSearchParams({id, __RequestVerificationToken:token})});
    let result; try { result = await response.json(); } catch { throw Error(t('Payment could not be verified. Check payment status before trying again.')); }
    if (!response.ok) {
      const error = Error(t(result.error || 'Payment could not be verified. Check payment status before trying again.'));
      error.retryFunding = result.retryFunding === true;
      throw error;
    }
    return result;
  }
  async function load() {
    if (loading) return;
    loading = true; retry.hidden = true; say('Loading PayPal…');
    try {
      if (!window.paypal) await new Promise((resolve,reject) => {
        const script = document.createElement('script');
        const timeout = setTimeout(() => { script.remove(); reject(Error(t('PayPal could not load. Check your connection and retry.'))); }, 20000);
        const url = new URL('https://www.paypal.com/sdk/js');
        url.search = new URLSearchParams({'client-id':root.dataset.clientId, currency:'USD', components:'buttons', intent:'capture', 'disable-funding':'paylater,venmo,card,credit', locale:document.documentElement.lang==='ar'?'ar_EG':'en_US'});
        script.src = url.href; script.onload = () => { clearTimeout(timeout); resolve(); }; script.onerror = () => { clearTimeout(timeout); script.remove(); reject(Error(t('PayPal could not load. Check your connection and retry.'))); };
        document.head.append(script);
      });
      buttons = window.paypal.Buttons({
        fundingSource: window.paypal.FUNDING.PAYPAL,
        style:{shape:'rect', color:'gold', layout:'vertical', label:'paypal'},
        createOrder:async () => { say('Preparing your secure payment…'); return (await post('CreateOrder')).orderId; },
        onApprove:async (_data, actions) => {
          say('Verifying payment with PayPal…');
          try { const result = await post('Capture'); location.assign(result.url); }
          catch (error) {
            say(error.message);
            if (error.retryFunding && typeof actions?.restart === 'function') {
              try { await actions.restart(); } catch { say(error.message); }
            }
          }
        },
        onCancel:() => say('The PayPal window was closed. Check payment status before trying again.'),
        onError:() => say('PayPal could not complete checkout. Check payment status before trying again.')
      });
      if (!buttons.isEligible()) throw Error(t('PayPal is unavailable for this account.'));
      await buttons.render('#nxPayPalButtons');
      say(root.dataset.sandbox === 'true' ? (root.dataset.paypalArea === 'company' ? '' : 'Use a PayPal Sandbox buyer account.') : 'PayPal total: ' + root.dataset.usd + ' USD');
    } catch (error) { say(error.message); retry.hidden = false; }
    finally { loading = false; }
  }
  retry.addEventListener('click', async () => { await buttons?.close(); load(); });
  load();
});
