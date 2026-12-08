/* Workspace photo galleries: local selections are separate from saved SQL images. */
document.addEventListener('DOMContentLoaded', () => {
  const t = text => window.NX.i18n.t(text);
  const viewer = document.getElementById('ownerPhotoViewer');
  const image = document.getElementById('photoViewerImage');
  let gallery = [], current = 0, opener;
  const previous = document.getElementById('photoViewerPrevious');
  const next = document.getElementById('photoViewerNext');
  const removeCurrent = document.getElementById('photoViewerRemove');
  function display(index) {
    current = (index + gallery.length) % gallery.length;
    const photo = gallery[current];
    image.src = photo.dataset.photoSrc;
    image.alt = photo.dataset.photoLabel || t('Workspace photo preview');
    document.getElementById('photoViewerCaption').textContent = photo.dataset.photoLabel || '';
    document.getElementById('photoViewerCount').textContent = (current + 1) + ' / ' + gallery.length;
    previous.disabled = next.disabled = gallery.length < 2;
    const remove = document.getElementById(photo.dataset.photoRemove);
    removeCurrent.hidden = !remove;
    removeCurrent.disabled = !remove || remove.disabled;
  }
  document.addEventListener('click', event => {
    const button = event.target.closest('[data-photo-src]');
    if (!button || !viewer) return;
    gallery = [...button.closest('[data-photo-gallery]').querySelectorAll('[data-photo-src]')];
    opener = button;
    display(gallery.indexOf(button));
    viewer.showModal();
    viewer.querySelector('[data-close-photo-viewer]').focus();
  });
  if (viewer) {
    viewer.querySelector('[data-close-photo-viewer]').addEventListener('click', () => viewer.close());
    previous.addEventListener('click', () => display(current - 1));
    next.addEventListener('click', () => display(current + 1));
    viewer.addEventListener('keydown', event => {
      if (event.key === 'ArrowRight') { event.preventDefault(); display(current + 1); }
      if (event.key === 'ArrowLeft') { event.preventDefault(); display(current - 1); }
    });
    viewer.addEventListener('close', () => { image.removeAttribute('src'); opener?.focus({ preventScroll: true }); });
    removeCurrent.addEventListener('click', () => {
      const button = document.getElementById(gallery[current].dataset.photoRemove);
      viewer.close();
      button?.click(); // Saved removals still use the protected MVC form and confirmation.
    });
  }
  document.querySelectorAll('[data-media-form]').forEach(form => {
    const input = form.querySelector('input[type=file]');
    const preview = form.querySelector('[data-file-preview]');
    const error = form.querySelector('[data-file-error]');
    const clear = form.querySelector('[data-clear-files]');
    const submit = form.querySelector('button[type=submit]');
    const locked = submit.dataset.serverDisabled === 'true';
    const count = document.createElement('p');
    count.className = 'os-selection-count'; count.setAttribute('aria-live', 'polite');
    preview.before(count);
    let urls = [], selected = [...input.files];
    function syncFiles() {
      const transfer = new DataTransfer();
      selected.forEach(file => transfer.items.add(file));
      input.files = transfer.files;
    }
    function validate() {
      const max = Number(input.dataset.maxFiles);
      let message = '';
      if (selected.length > max) message = t('Too many images selected. Check the remaining photo slots.');
      else if (selected.some(file => file.size === 0 || file.size > 3 * 1024 * 1024)) message = t('Each image must be non-empty and no larger than 3 MB.');
      else if (selected.some(file => !['image/jpeg', 'image/png', 'image/webp'].includes(file.type))) message = t('Choose JPG, PNG or WebP images.');
      input.setCustomValidity(message); error.textContent = message;
      return !message;
    }
    function render() {
      urls.forEach(url => URL.revokeObjectURL(url)); urls = [];
      preview.replaceChildren(); clear.hidden = selected.length === 0;
      const valid = validate();
      submit.disabled = locked || !valid || selected.length === 0;
      count.textContent = selected.length ? t('Selected images — not saved yet:') + ' ' + selected.length : '';
      count.hidden = !selected.length;
      selected.forEach((file, index) => {
        const figure = document.createElement('figure'); figure.className = 'os-photo-card';
        const open = document.createElement('button'); open.type = 'button'; open.className = 'os-photo-open';
        const caption = document.createElement('figcaption'), name = document.createElement('span');
        name.className = 'os-photo-name'; name.textContent = file.name; name.title = file.name;
        const remove = document.createElement('button'); remove.type = 'button'; remove.className = 'btn btn-ghost os-photo-remove';
        remove.id = 'pending-' + input.id + '-' + index; remove.textContent = t('Remove photo');
        remove.setAttribute('aria-label', t('Remove photo') + ': ' + file.name);
        remove.addEventListener('click', () => { selected.splice(index, 1); syncFiles(); render(); });
        if (['image/jpeg', 'image/png', 'image/webp'].includes(file.type) && file.size > 0 && file.size <= 3 * 1024 * 1024) {
          const url = URL.createObjectURL(file); urls.push(url);
          const img = document.createElement('img'), label = document.createElement('span');
          img.src = url; img.alt = file.name; label.textContent = t('View full photo ↗');
          open.dataset.photoSrc = url; open.dataset.photoLabel = file.name; open.dataset.photoRemove = remove.id;
          open.setAttribute('aria-label', t('View full photo') + ': ' + file.name);
          open.append(img, label);
        } else { open.disabled = true; open.textContent = t('Unsupported image'); }
        caption.append(name, remove); figure.append(open, caption); preview.append(figure);
      });
    }
    input.addEventListener('change', () => {
      const incoming = [...input.files];
      if (input.multiple) {
        for (const file of incoming) if (!selected.some(old => old.name === file.name && old.size === file.size && old.lastModified === file.lastModified)) selected.push(file);
      } else selected = incoming;
      syncFiles(); render();
    });
    clear.addEventListener('click', () => { selected = []; syncFiles(); render(); input.focus(); });
    form.addEventListener('submit', event => {
      if (!validate()) { event.preventDefault(); input.reportValidity(); }
    }, true);
    window.addEventListener('pagehide', () => { if(viewer?.open)viewer.close(); urls.forEach(url => URL.revokeObjectURL(url)); });
    window.addEventListener('pageshow', render);
    render();
  });
});
