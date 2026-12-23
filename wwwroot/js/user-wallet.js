/* SQL owns wallet balances. This script only mounts the shared portal and enhances forms. */
if (document.body.dataset.serverPage === 'wallet') {
  document.addEventListener('DOMContentLoaded', () => {
    const NX = window.NX;
    const page = NX.Portal.init({role:'user', page:'user-wallet', title:document.body.dataset.pageTitle, sub:document.body.dataset.pageSubtitle});
    if (!page) return;
    const content = document.getElementById('walletContent');
    page.replaceChildren(...Array.from(content.childNodes)); content.remove();
    document.body.classList.add('wallet-mounted');
    const locale = NX.i18n.rtl ? 'ar-JO-u-nu-latn' : 'en-GB';
    const formatDates = root => root.querySelectorAll('.mb-timestamp').forEach(element => {
      element.textContent = new Intl.DateTimeFormat(locale, {
        timeZone: 'Asia/Amman', dateStyle: 'short', timeStyle: 'short', hour12: false
      }).format(new Date(element.dateTime));
    });
    const formatWalletDates = root => root.querySelectorAll('.mw-date-time').forEach(element => {
      const date=new Date(element.dateTime); if(Number.isNaN(date.getTime()))return;
      element.querySelector('.mw-date').textContent=new Intl.DateTimeFormat(locale,{timeZone:'Asia/Amman',day:'2-digit',month:'short',year:'numeric'}).format(date);
      element.querySelector('.mw-time').textContent=new Intl.DateTimeFormat(locale,{timeZone:'Asia/Amman',hour:'2-digit',minute:'2-digit',hourCycle:'h23'}).format(date);
    });
    formatDates(document);formatWalletDates(document);

    // Native dialog provides keyboard focus trapping and Escape-to-close.
    const dialog = document.getElementById('mwReceiptDialog');
    const receiptBody = document.getElementById('mwReceiptBody');
    const printButton = dialog.querySelector('.mw-print');
    let receiptRequest = null;
    let receiptOpener = null;

    const openDialog = opener => {
      receiptOpener = opener;
      printButton.hidden = true;
      receiptBody.replaceChildren();
      dialog.showModal();
      document.body.classList.add('mw-dialog-open');
    };
    const showReceipt = template => {
      receiptBody.replaceChildren(template.content.cloneNode(true));
      formatDates(receiptBody);formatWalletDates(receiptBody);
      NX.i18n.walk?.(receiptBody);
      receiptBody.removeAttribute('aria-busy');
      printButton.hidden = false;
    };
    dialog.querySelectorAll('[data-close-payment-receipt]').forEach(button => {
      button.addEventListener('click', () => dialog.close());
    });
    dialog.addEventListener('close', () => {
      receiptRequest?.abort();
      document.body.classList.remove('mw-dialog-open');
      receiptBody.removeAttribute('aria-busy');
      receiptOpener?.focus({preventScroll: true});
    });
    dialog.addEventListener('click', event => {
      const rect = dialog.getBoundingClientRect();
      if (event.target === dialog && (event.clientX < rect.left || event.clientX > rect.right ||
          event.clientY < rect.top || event.clientY > rect.bottom)) dialog.close();
    });
    printButton.addEventListener('click', () => window.print());

    document.addEventListener('click', async event => {
      if (event.defaultPrevented || event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
      const opener = event.target.closest('[data-open-payment-receipt], a[data-payment-preview]');
      if (!opener || dialog.open) return;
      const localTemplate = document.getElementById('mw-receipt-template');
      if (opener.hasAttribute('data-open-payment-receipt')) {
        if (!localTemplate) return;
        openDialog(opener);
        showReceipt(localTemplate);
        return;
      }

      // Fetch the existing authorized MVC page. No payment or database changes happen here.
      const url = new URL(opener.href, location.href);
      if (url.origin !== location.origin) return;
      event.preventDefault();
      openDialog(opener);
      const loading = document.createElement('p');
      loading.textContent = NX.i18n.t('Loading payment details…');
      receiptBody.append(loading);
      receiptBody.setAttribute('aria-busy', 'true');
      receiptRequest = new AbortController();
      const request = receiptRequest;
      const timeout = setTimeout(() => request.abort(), 15000);
      try {
        const response = await fetch(url, {credentials: 'same-origin', cache: 'no-store', signal: request.signal});
        if (!response.ok) throw new Error('Payment details unavailable');
        const html = new DOMParser().parseFromString(await response.text(), 'text/html');
        const template = html.getElementById('mw-receipt-template');
        if (!template || !template.content.querySelector('[data-payment-receipt]')) throw new Error('No receipt');
        if (dialog.open && receiptRequest === request) showReceipt(template);
      } catch {
        if (!dialog.open || receiptRequest !== request) return;
        const message = document.createElement('p');
        message.textContent = NX.i18n.t("We couldn't load this receipt. Open the payment page to try again.");
        const fallback = document.createElement('a');
        fallback.href = url.href;
        fallback.className = 'btn btn-secondary';
        fallback.textContent = NX.i18n.t('Open payment page');
        receiptBody.replaceChildren(message, fallback);
        receiptBody.removeAttribute('aria-busy');
      } finally {
        clearTimeout(timeout);
      }
    });
    document.querySelectorAll('.mw-form').forEach(form => {
      let submitting = false;
      form.addEventListener('submit', event => {
        if (submitting) { event.preventDefault(); return; }
        submitting = true; form.setAttribute('aria-busy','true');
        const button = form.querySelector('button[type=submit]'); button.disabled = true;
        const label = button.querySelector('span') || button; label.textContent = NX.i18n.t('Processing…');
      });
    });
    window.addEventListener('pageshow', event => { if(event.persisted) location.reload(); });
  });
} else {
/* NEXUS — user: wallet & invoices */
document.addEventListener("DOMContentLoaded", () => {
  const NX = window.NX;
  const pg = NX.Portal.init({
    role: "user",
    page: "user-wallet",
    title: "Wallet & invoices",
    sub: "Balance, transactions and invoices.",
  });
  if (pg) NX.Wallet.mount(pg);
});

}
