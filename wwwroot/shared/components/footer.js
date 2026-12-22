/* NEXUS — shared component: footer.
   Usage: <div id="nx-footer"></div> (add data-compact="true" for the slim version).
   Must load after paths.js and before ui.js. */
(function () {
  var NX = window.NX;
  var host = document.getElementById("nx-footer");
  if (!host) return;
  var compact = host.getAttribute("data-compact") === "true";
  var P = NX.page;
  var LOGO = NX.LOGO;

  var html = `
<footer class="foot${compact ? " compact" : ""}" id="footer">
  <div class="wrap">
    <div class="foot-grid">
      <div class="foot-brand">
        <a class="brand" href="${NX.home()}" aria-label="NEXUS — home">${LOGO}<span class="wordmark">NEXUS</span></a>
        <p>Workspaces, services and experts — all in one place.</p>
        <div class="foot-social" aria-label="Contact NEXUS"><a class="foot-social-link" href="${P("contact")}" aria-label="Contact NEXUS"><svg class="i" aria-hidden="true"><use href="#i-chat" /></svg></a><a class="foot-social-link email" href="${NX.emailCompose()}" target="_blank" rel="noopener noreferrer" aria-label="Email NEXUS in Gmail" title="Write to NEXUS in Gmail"><svg class="i" aria-hidden="true"><use href="#i-mail" /></svg></a></div>
        <a class="foot-email-address" href="${NX.emailCompose()}" target="_blank" rel="noopener noreferrer" data-no-i18n>${NX.SUPPORT_EMAIL}</a>
      </div>
      <nav class="foot-col" aria-label="Explore NEXUS"><h4>Explore</h4><ul>
        <li><a href="${P("spaces")}">Browse spaces</a></li>
        <li><a href="${P("services")}">Services</a></li>
        <li><a href="${P("experts")}">Find an expert</a></li>
        <li><a href="${P("contact")}">Contact</a></li>
      </ul></nav>
      <div class="foot-news"><h4>Let’s stay connected</h4><p>Questions about a booking or your account? We’re here to help.</p><a class="foot-contact-link" href="${P("contact")}">Contact NEXUS <svg class="i" aria-hidden="true"><use href="#i-arrow-r" /></svg></a><a class="foot-help-link" href="${NX.home()}#faq">Browse frequently asked questions</a></div>
    </div>
    <div class="foot-bottom">
      <span>© 2026 NEXUS. All rights reserved.</span>
      <nav aria-label="Legal">
        <a href="${P("legal")}#privacy">Privacy</a>
        <a href="${P("legal")}#terms">Terms</a>
        <a href="${P("legal")}#cookies">Cookies</a>
      </nav>
      <button class="to-top" id="toTop" type="button">Back to top <svg class="i" aria-hidden="true"><use href="#i-arrow-up"/></svg></button>
    </div>
  </div>
  <div class="foot-mark" aria-hidden="true">NEXUS</div>
</footer>`;
  host.outerHTML = html;
})();
