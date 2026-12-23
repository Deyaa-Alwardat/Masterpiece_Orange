/* NEXUS — shared AI match studio presentation for member and public expert pages. */
(function () {
  "use strict";
  const NX = window.NX;

  function animateMatchingIllustration(visual) {
    const heading = visual.querySelector('.ms-request-copy strong');
    const phrase = NX.i18n.t('Where do I go next?');
    const characters = Array.from(phrase);
    const reducedMotion = matchMedia('(prefers-reduced-motion: reduce)');
    let timer;
    let observer;
    let index = 0;

    function finish() {
      clearTimeout(timer);
      observer?.disconnect();
      heading.textContent = phrase;
      visual.dataset.phase = 'complete';
    }

    function typeNextCharacter() {
      if (!visual.isConnected) return;
      heading.textContent = characters.slice(0, ++index).join('');
      if (index < characters.length) {
        timer = setTimeout(typeNextCharacter, 70);
        return;
      }
      timer = setTimeout(() => {
        visual.dataset.phase = 'searching';
        timer = setTimeout(finish, 1700);
      }, 350);
    }

    function start() {
      observer?.disconnect();
      timer = setTimeout(typeNextCharacter, 350);
    }

    if (reducedMotion.matches) {
      finish();
      return;
    }
    heading.dataset.noI18n = '';
    heading.textContent = '';
    visual.classList.add('ms-sequence');
    visual.dataset.phase = 'typing';
    reducedMotion.addEventListener('change', event => {
      if (event.matches) finish();
    });
    if ('IntersectionObserver' in window) {
      observer = new IntersectionObserver(entries => {
        if (entries.some(entry => entry.isIntersecting)) start();
      }, { threshold: 0.25 });
      observer.observe(visual);
    } else {
      start();
    }
  }

  NX.MatchStudio = {
    async decorate(root) {
      document.body.classList.add("match-studio-public");
      const panel = NX.$("#aiPanel", root);
      const input = NX.$("#mtIn", root);
      const output = NX.$("#mtOut", root);
      const button = NX.$("#mtGo", root);
      let submittedPrompt = input?.value.trim() || "";

      if (panel && input && output && button) {
        panel.insertAdjacentHTML(
          "afterbegin",
          '<div class="matchmaking-intro"><div class="matchmaking-copy"><span class="matchmaking-kicker">NEXUS · AI match studio <span class="matchmaking-demo">Prototype model</span></span><h2>Meet the mind behind your next breakthrough.</h2><p>Tell us what you’re working through. The match studio connects your challenge to relevant expertise, then gives you the final say.</p><div class="matchmaking-truth"><span class="matchmaking-live-dot"></span>Transparent matching · You stay in control</div></div><div class="matchmaking-radar mm-scene" data-scene="network" data-label="Skills and people connected into one expert network"></div></div>',
        );
        if (document.body.dataset.page === 'experts') {
          const visual = panel.querySelector('.matchmaking-radar');
          visual.removeAttribute('data-scene');
          visual.removeAttribute('data-label');
          visual.className = 'ms-match-visual';
          visual.setAttribute('aria-hidden', 'true');
          visual.innerHTML = `
            <div class="ms-request">
              <span class="ms-symbol">${NX.ic('chat')}</span>
              <div class="ms-request-copy"><small>Your challenge</small><strong>Where do I go next?</strong></div>
              <span class="ms-request-dot"></span>
            </div>
            <div class="ms-connection"><i></i></div>
            <div class="ms-match-signals"><span>${NX.ic('briefcase')}</span><span class="ms-matching-node">${NX.ic('search')}</span><span>${NX.ic('users')}</span></div>
            <div class="ms-connection ms-connection-result"><i></i></div>
            <div class="ms-expertise">
              <span class="ms-expert-avatar">${NX.ic('user')}</span>
              <div class="ms-expert-copy">
                <strong>Relevant expertise</strong>
                <span class="ms-expert-detail">${NX.i18n.t("Skills and experience")}</span>
              </div>
              <span class="ms-match-check">${NX.ic('check')}</span>
            </div>
          `;
          animateMatchingIllustration(visual);
          panel.querySelector('.matchmaking-copy>p').textContent =
            NX.i18n.t('Describe your challenge. Compare relevant experts and choose who to work with.');
       }
        if (typeof NX.Api.matchExperts === 'function') {
          panel.querySelector('.matchmaking-demo').textContent = 'Local Ollama AI';
        }
        input.insertAdjacentHTML(
          "beforebegin",
          '<div class="matchmaking-flow" aria-label="How the match studio works"><div class="matchmaking-flow-step"><span>01</span><div><b>Describe</b><small>Put your challenge into words.</small></div></div><i aria-hidden="true"></i><div class="matchmaking-flow-step"><span>02</span><div><b>Discover</b><small>See the skills that stand out.</small></div></div><i aria-hidden="true"></i><div class="matchmaking-flow-step"><span>03</span><div><b>Choose</b><small>Review experts and decide.</small></div></div></div><div class="matchmaking-prompt-head"><label for="mtIn">What are you working through?</label><span><span class="matchmaking-live-dot"></span>Ready when you are</span></div>',
        );
        input.placeholder = "What are you trying to solve? Share the context, what you’ve tried, and the outcome you need…";
        input.setAttribute("aria-describedby", "matchmaking-input-help");
        input.insertAdjacentHTML(
          "afterend",
          '<p id="matchmaking-input-help" class="matchmaking-input-help">A sentence or two gives the matchmaker more context. Your examples below can be edited before you search.</p>',
        );
        output.setAttribute("aria-atomic", "true");
        button.setAttribute("aria-controls", "mtOut");
        const shortcut = button.querySelector("kbd");
        if (shortcut) shortcut.textContent = "Ctrl / ⌘ + Enter";
        button.addEventListener(
          "click",
          () => {
            submittedPrompt = input.value.trim();
          },
          true,
        );
        input.addEventListener(
          "keydown",
          (event) => {
            if (event.key === "Enter" && (event.ctrlKey || event.metaKey)) {
              submittedPrompt = input.value.trim();
            }
          },
          true,
        );
      }

      const experts = await NX.Api.experts();
      const expertByName = new Map(experts.map((expert) => [expert.name, expert]));
      const readSignals = (text) => {
        const normalized = NX.norm(text);
        return NX.Ai.detect(text).map((key) => {
          const field = NEEDS[key];
          const terms = field.kw
            .filter((_, index) => field.re[index][0].test(normalized))
            .slice(0, 3);
          return { key, label: field.en, terms };
        });
      };
      const decorateResults = () => {
        if (!output) return;
        const analyzing = button.disabled;
        panel.classList.toggle("is-analyzing", analyzing);
        output.setAttribute("aria-busy", String(analyzing));
        // Keep real model reasons intact; the legacy keyword decorator must not rewrite them.
        if (typeof NX.Api.matchExperts === 'function') return;
        if (analyzing || NX.$(".think", output)) return;

        const prompt = submittedPrompt;
        if (prompt.length < 12) return;
        const signals = readSignals(prompt);
        if (!NX.$(".analysis-card", output)) {
          const promptSnippet = [...prompt].slice(0, 180).join("");
          const specialties = signals.length
            ? signals
                .map((signal) => `<span class="tag acc">${NX.esc(signal.label)}</span>`)
                .join("")
            : '<span class="analysis-no-signal">No known specialty keywords detected yet</span>';
          const evidence = signals.flatMap((signal) =>
            signal.terms.map((term) => ({ term, label: signal.label })),
          );
          const evidenceMarkup = evidence.length
            ? evidence
                .slice(0, 6)
                .map(
                  (item) =>
                    `<span class="analysis-token"><b>“${NX.esc(item.term)}”</b><small>${NX.esc(item.label)}</small></span>`,
                )
                .join("")
            : '<span class="analysis-no-signal">Try a more specific phrase, such as the tool, goal, or type of problem.</span>';
          const analysis = `<section class="analysis-card" aria-labelledby="analysis-heading"><div class="analysis-copy"><span class="matchmaking-kicker">Prompt analysis</span><h3 id="analysis-heading">Here’s what we picked up</h3><blockquote>“${NX.esc(promptSnippet)}${[...prompt].length > 180 ? "…" : ""}”</blockquote><p>${signals.length ? `Your description contains signals associated with ${signals.map((signal) => NX.esc(signal.label)).join(", ")}.` : "The current keyword model did not recognize a specialty yet."} This preview uses known terms, not contextual AI reasoning.</p><div class="analysis-specialties">${specialties}</div></div><div class="analysis-evidence"><span class="analysis-label">Matched wording</span><div class="analysis-tokens">${evidenceMarkup}</div><span class="analysis-label">How matching ranks</span><p>Skill overlap, profile rating, and relevant workspace bookings.</p></div></section>`;
          const needs = NX.$(".needs", output);
          if (needs) needs.insertAdjacentHTML("beforebegin", analysis);
          else output.insertAdjacentHTML("afterbegin", analysis);
        }

        const cards = NX.$$(".match", output).slice(0, 3);
        if (!cards.length) return;

        if (!NX.$(".recommended-heading", output)) {
          output.insertAdjacentHTML(
            "afterbegin",
            '<div class="recommended-heading"><span class="matchmaking-kicker">Recommendations</span><h2>Your recommended experts</h2><p>Keyword-based suggestions, ranked using specialties, profile ratings, and relevant workspace bookings. Review each expert and choose what suits you.</p></div>',
          );
        }

        cards.forEach((card) => {
          const name = NX.$("h3", card)?.textContent.trim();
          const expert = expertByName.get(name);
          const why = NX.$(".why", card);
          if (expert && why && !why.dataset.promptLinked) {
            const matchingFields = NX.Ai.detect(prompt).filter((key) => expert.skills.includes(key));
            const linkedTerms = signals
              .filter((signal) => matchingFields.includes(signal.key))
              .flatMap((signal) => signal.terms)
              .slice(0, 3);
            const specialtyNames = matchingFields.map((key) => NEEDS[key].en);
            const locationRelevant = why.textContent.includes("Currently at your space.");
            const evidenceText = linkedTerms.length
              ? `Your wording includes ${linkedTerms.map((term) => `“${NX.esc(term)}”`).join(" / ")} and points to ${specialtyNames.map((label) => NX.esc(label)).join(" and ")}.`
              : `Your prompt maps to ${specialtyNames.map((label) => NX.esc(label)).join(" and ")}, which overlaps with this expert’s listed specialties.`;
            why.innerHTML = `<b>Why this expert?</b> ${evidenceText} ${NX.esc(expert.why || "Their listed specialties match your request.")}${locationRelevant ? " Currently at your space." : ""}`;
            why.dataset.promptLinked = "true";
          }
          const ring = NX.$(".ring", card);
          if (ring && !NX.$(".match-fit-label", card)) {
            ring.setAttribute("aria-label", `Compatibility score: ${ring.dataset.p}%`);
            ring.insertAdjacentHTML("afterend", '<small class="match-fit-label">Fit</small>');
          }
          if (expert && !NX.$(".match-facts", card)) {
            const facts = document.createElement("p");
            facts.className = "match-facts";
            facts.textContent = `${NX.jod(expert.rate)} / session${expert.n ? ` · ${expert.n} sessions` : " · New expert"}`;
            if (why) why.before(facts);
          }
          const bookButton = NX.$("[data-consult]", card);
          if (bookButton && !bookButton.dataset.msLabel) {
            bookButton.dataset.msLabel = "1"; /* once per button: comparing text loops forever once the label is translated */
            bookButton.textContent = "Book session";
          }
        });
      };

      if (output) {
        new MutationObserver(decorateResults).observe(output, { childList: true, subtree: true });
        new MutationObserver(decorateResults).observe(button, {
          attributes: true,
          attributeFilter: ["disabled"],
        });
        decorateResults();
      }

      const market = NX.$(".ex-market", root);
      if (market) market.id = "browse-experts";
    },
  };
})();
