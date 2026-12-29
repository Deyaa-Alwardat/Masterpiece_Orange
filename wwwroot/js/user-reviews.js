document.addEventListener('DOMContentLoaded', () => {
  const NX = window.NX;
  const page = NX.Portal.init({
    role: 'user', page: 'user-feedback', title: 'My reviews',
    sub: 'Share your experience after a completed booking or expert session.'
  });
  const content = document.getElementById('reviewsContent');
  if (!page || !content) return;
  page.replaceChildren(...content.childNodes);
  content.remove();

  const tr = (en, ar) => NX.i18n.rtl ? ar : en;
  const el = (tag, className, text) => {
    const node = document.createElement(tag);
    if (className) node.className = className;
    if (text != null) {
      node.textContent = text;
      node.dataset.noI18n = '';
    }
    return node;
  };
  const icon = name => {
    const wrapper = el('span', 'mr-icon');
    wrapper.setAttribute('aria-hidden', 'true');
    wrapper.innerHTML = NX.ic(name);
    return wrapper;
  };
  const starRow = (rating = 0) => {
    const row = el('span', 'mr-rating-stars');
    row.setAttribute('aria-hidden', 'true');
    for (let value = 1; value <= 5; value++) {
      const star = el('span', 'mr-star');
      star.dataset.filled = String(value <= rating);
      row.append(star);
    }
    return row;
  };

  const ready = page.querySelector('.mr-ready');
  const heading = page.querySelector('.mr-heading');
  const published = page.querySelector('.mr-grid');
  if (!ready || !heading || !published) return;

  const form = document.getElementById('reviewForm');
  const select = document.getElementById('reviewTarget');
  const targets = Array.from(select?.options ?? []).filter(option => option.value);
  const notice = page.querySelector('.mb-notice.success');
  const error = page.querySelector('.mb-notice.error');
  const pager = published.nextElementSibling?.matches('.mb-pagination') ? published.nextElementSibling : null;
  const empty = heading.nextElementSibling?.matches('.mb-empty') ? heading.nextElementSibling : null;
  const pendingNote = ready.nextElementSibling?.matches('.mr-note') ? ready.nextElementSibling : null;
  const tabs = el('nav', 'mr-control-tabs');
  tabs.setAttribute('role', 'tablist');
  tabs.setAttribute('aria-label', tr('Review sections', 'أقسام التقييمات'));
  const panels = [el('section', 'mr-tab-panel'), el('section', 'mr-tab-panel')];
  const intro = page.querySelector('.mr-intro');
  // The portal already provides the page title and context. Keep just the booking shortcut here.
  intro?.querySelector('div')?.remove();
  const toolbar = el('div', 'mr-toolbar');
  ready.before(toolbar, ...panels);
  toolbar.append(tabs);
  if (intro) toolbar.append(intro);
  panels[0].append(ready);
  if (pendingNote) panels[0].append(pendingNote);
  if (notice) panels[1].append(notice);
  panels[1].append(heading);
  if (empty) {
    empty.querySelector('h2').textContent = tr('No published reviews yet', 'لا توجد تقييمات منشورة بعد');
    empty.querySelector('p').textContent = tr('Your reviews will appear here after you publish them.', 'ستظهر تقييماتك هنا بعد نشرها.');
    panels[1].append(empty);
  } else {
    panels[1].append(published);
  }
  if (pager) panels[1].append(pager);

  const labels = [tr('Ready to review', 'جاهز للتقييم'), tr('Published reviews', 'التقييمات المنشورة')];
  const counts = [targets.length, published.querySelectorAll('.mr-card').length];
  const buttons = labels.map((label, index) => {
    const button = el('button');
    button.type = 'button';
    button.id = 'mr-tab-' + index;
    button.setAttribute('role', 'tab');
    const panel = panels[index];
    panel.id = 'mr-panel-' + index;
    panel.setAttribute('role', 'tabpanel');
    panel.setAttribute('aria-labelledby', button.id);
    button.setAttribute('aria-controls', panel.id);
    button.append(icon(index ? 'star' : 'edit'), el('span', '', label));
    if (!index || !pager) button.append(el('b', 'mr-tab-count', String(counts[index])));
    tabs.append(button);
    return button;
  });
  function activate(index) {
    buttons.forEach((button, current) => {
      button.setAttribute('aria-selected', String(current === index));
      button.tabIndex = current === index ? 0 : -1;
      panels[current].hidden = current !== index;
    });
  }
  buttons.forEach((button, index) => {
    button.addEventListener('click', () => activate(index));
    button.addEventListener('keydown', event => {
      if (!['ArrowLeft', 'ArrowRight', 'Home', 'End'].includes(event.key)) return;
      event.preventDefault();
      const next = event.key === 'Home' ? 0 : event.key === 'End' ? 1 : 1 - index;
      activate(next);
      buttons[next].focus();
    });
  });
  const pageNumber = Number(new URLSearchParams(location.search).get('page') || '1');
  activate(!error && (notice || pageNumber > 1 || !targets.length) ? 1 : 0);

  for (const card of published.querySelectorAll('.mr-card')) {
    const header = card.querySelector('header');
    const name = card.querySelector('h3');
    const rating = card.querySelector('.mr-rating');
    const score = Number(rating?.querySelector('span')?.textContent.match(/\d+/)?.[0]);
    const date = card.querySelector('.mr-time');
    const link = card.querySelector('.mr-link');
    const comment = card.querySelector('.mr-comment');
    const isWorkspace = new URL(link.href).searchParams.get('kind') === 'spaces';
    card.dataset.kind = isWorkspace ? 'space' : 'expert';
    const meta = el('div', 'mr-card-meta');
    meta.append(header.querySelector('.mb-badge'), name);
    header.prepend(icon(isWorkspace ? 'building' : 'briefcase'), meta);
    if (date && !Number.isNaN(Date.parse(date.dateTime))) {
      date.textContent = new Intl.DateTimeFormat(NX.i18n.rtl ? 'ar-JO-u-nu-latn' : 'en-GB', {
        timeZone: 'Asia/Amman', dateStyle: 'medium'
      }).format(new Date(date.dateTime));
      date.dataset.noI18n = '';
    }
    if (rating && Number.isInteger(score) && score >= 1 && score <= 5) {
      rating.replaceChildren(starRow(score), el('span', 'mr-rating-number', score + ' / 5'));
    }
    if (comment && !comment.hasAttribute('data-no-i18n')) comment.classList.add('mr-rating-only');
    link.append(icon(NX.i18n.rtl ? 'arrow-l' : 'arrow-r'));
    const footer = el('footer', 'mr-card-footer');
    footer.append(link);
    card.append(footer);
  }
  if (!targets.length) {
    ready.hidden = true;
    document.getElementById('reviewFormHost')?.setAttribute('hidden', '');
    if (pendingNote) pendingNote.classList.add('mr-empty-note');
    return;
  }

  const host = document.getElementById('reviewFormHost');
  const editor = host?.querySelector('.mr-editor');
  if (!editor || !form || !select) return;
  const dialog = typeof HTMLDialogElement === 'function' && typeof HTMLDialogElement.prototype.showModal === 'function'
    ? el('dialog', 'mr-dialog') : null;
  const close = document.getElementById('reviewClose');
  const title = document.getElementById('reviewFormTitle');
  const bookingInput = document.getElementById('reviewBooking');
  const sessionInput = document.getElementById('reviewSession');
  const commentInput = document.getElementById('reviewComment');
  const submit = form.querySelector('button[type=submit]');
  const radios = Array.from(form.querySelectorAll('input[name=Rating]'));
  const editorHead = editor.querySelector('.mr-editor-head');
  const publicNote = form.querySelector('.mr-note');
  const preview = el('aside', 'mr-preview');
  const previewName = el('strong', 'mr-preview-name');
  previewName.dir = 'auto';
  previewName.dataset.noI18n = '';
  const previewScore = el('p', 'mr-preview-score');
  const previewComment = el('p', 'mr-preview-comment');
  previewComment.dir = 'auto';
  previewComment.dataset.noI18n = '';
  preview.append(el('h3', '', tr('Review preview', 'معاينة التقييم')), previewName, previewScore, previewComment);
  const counter = el('span', 'mr-counter');
  counter.id = 'reviewCommentCount';
  commentInput.setAttribute('aria-describedby', counter.id);
  commentInput.after(counter);
  publicNote.id = 'reviewPublicNote';
  form.setAttribute('aria-describedby', publicNote.id);
  const actions = el('div', 'mr-editor-actions');
  const cancel = el('button', 'btn btn-ghost', tr('Cancel', 'إلغاء'));
  cancel.type = 'button';
  cancel.hidden = !dialog;
  actions.append(cancel, submit);
  form.append(actions);
  const composer = el('div', 'mr-composer');
  composer.append(form, preview);
  editor.append(composer);
  if (error) editorHead.after(error);
  if (dialog) {
    dialog.setAttribute('aria-labelledby', title.id);
    dialog.append(editor);
    host.remove();
    document.body.append(dialog);
    close.hidden = false;
    close.textContent = '×';
    close.addEventListener('click', () => dialog.close());
    cancel.addEventListener('click', () => dialog.close());
  }

  function sync() {
    const [kind, id] = select.value.split(':');
    bookingInput.disabled = kind !== 'spaces';
    sessionInput.disabled = kind !== 'sessions';
    bookingInput.value = kind === 'spaces' ? id : '';
    sessionInput.value = kind === 'sessions' ? id : '';
    const score = Number(radios.find(radio => radio.checked)?.value ?? 0);
    previewName.textContent = select.value
      ? select.selectedOptions[0].textContent.replace(/ · [BS]-\d+\s*$/, '')
      : tr('Choose a reservation', 'اختر حجزًا');
    previewScore.replaceChildren(starRow(score), el('span', '', score ? score + ' / 5' : tr('Choose a rating', 'اختر تقييمًا')));
    previewComment.textContent = commentInput.value.trim() || tr('No comment added', 'لا يوجد تعليق');
    counter.textContent = commentInput.value.length + ' / ' + commentInput.maxLength;
  }
  form.addEventListener('input', sync);
  form.addEventListener('change', sync);
  form.addEventListener('submit', event => {
    if (submit.disabled) {
      event.preventDefault();
      return;
    }
    sync();
    submit.disabled = true;
    submit.querySelector('span').textContent = tr('Publishing…', 'جارٍ النشر…');
  });
  window.addEventListener('pageshow', () => {
    submit.disabled = false;
    submit.querySelector('span').textContent = tr('Publish review', 'نشر التقييم');
  });
  let trigger;
  function openReview(option, button) {
    if (option) {
      select.value = option.value;
      // Keep the shared member select control in sync when a reservation card opens the editor.
      select.dispatchEvent(new Event('change', {bubbles:true}));
    } else {
      sync();
    }
    trigger = button;
    if (!dialog) {
      editor.scrollIntoView({block:'nearest'});
      select.focus({preventScroll:true});
      return;
    }
    if (!dialog.open) dialog.showModal();
    document.body.classList.add('mr-open');
    (error || radios[0]).focus({preventScroll:true});
  }
  dialog?.addEventListener('close', () => {
    document.body.classList.remove('mr-open');
    (trigger || buttons[0]).focus({preventScroll:true});
    trigger = null;
  });
  const list = el('div', 'mr-reservation-grid');
  for (const option of targets) {
    const isWorkspace = option.value.startsWith('spaces:');
    const [name, reference] = option.textContent.trim().split(/ · (?=[BS]-\d+$)/);
    const card = el('article', 'mr-reservation');
    card.dataset.kind = isWorkspace ? 'space' : 'expert';
    const meta = el('div', 'mr-reservation-top');
    meta.append(icon(isWorkspace ? 'building' : 'briefcase'),
      el('span', 'mr-reservation-kind', isWorkspace ? tr('Workspace', 'مساحة عمل') : tr('Expert session', 'جلسة خبير')));
    if (reference) meta.append(el('bdi', 'mr-reservation-ref', reference));
    const button = el('button', 'btn btn-primary mr-reservation-action', tr('Write a review', 'كتابة تقييم'));
    button.type = 'button';
    button.setAttribute('aria-label', tr('Write a review for ', 'كتابة تقييم لـ ') + name);
    button.addEventListener('click', () => openReview(option, button));
    card.append(meta, el('h3', '', name), button);
    list.append(card);
  }
  ready.before(list);
  ready.hidden = true;
  sync();
  if (error) {
    error.tabIndex = -1;
    if (dialog) openReview();
  }
});
