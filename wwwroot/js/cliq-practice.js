// LocalSandbox only. The practice controls are outside both payment forms.
(() => {
  'use strict';
  const box = document.querySelector('.cq-practice');
  const card = document.querySelector('.cq-card');
  if (!box || !card) return;
  // Local-only sample digits; no browser credential fields or payment credentials.
  const demoSamples=['4242 4242 4242 4242','246810','1357'];
  const fields=[...box.querySelectorAll('input')].map((old,i)=>{
    const field=document.createElement('input');
    field.type='text';field.inputMode='numeric';field.autocomplete='off';field.dir='ltr';
    field.setAttribute('aria-describedby','cq-hint cq-feedback');
    field.setAttribute('data-demo-field',String(i));
    field.setAttribute('data-lpignore','true');field.setAttribute('data-1p-ignore','true');
    field.maxLength=i===0?19:demoSamples[i].length;
    field.placeholder=i===0?'0000 0000 0000 0000':i===1?'000000':'0000';
    old.replaceWith(field);
    field.nextElementSibling.textContent=demoSamples[i];
    return field;
  });
  const samples=demoSamples.map(sample=>sample.replace(/\s/g,''));
  const [warning, complete] = box.querySelectorAll('#cq-feedback span');
  const [front, reverse] = card.querySelectorAll('.cq-face');
  const digits = card.querySelector('.cq-digits');
  const lengths = fields.map(() => 0);
  const ar=document.documentElement.lang==='ar',tr=(en,a)=>ar?a:en;
  const reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)');
  const groups = Array.from({length:4}, () => document.createElement('span'));
  digits.replaceChildren(...groups);
  const fieldFeedback = fields.map((field, index) => {
    const label = field.closest('label');
    const guide = document.createElement('span');
    guide.className = 'cq-field-guide';
    guide.id = 'cq-guide-' + index;
    const sample = field.nextElementSibling;
    const cue = document.createElement('span');
    cue.className = 'cq-field-cue';
    cue.dataset.noI18n = '';
    guide.append(cue, sample);
    label.append(guide);
    field.setAttribute('aria-describedby', guide.id);
    return cue;
  });
  warning.classList.add('sr');
  const localIntro=box.previousElementSibling;
  if(localIntro?.matches('p')){localIntro.textContent=tr('Review the total before confirming the sandbox transfer.','راجع الإجمالي قبل تأكيد التحويل التجريبي.');localIntro.dataset.noI18n='';}
  const hint=box.querySelector('#cq-hint');
  if(hint){hint.textContent=tr('Optional. Enter the sample digits below to try the interactive card.','اختياري. أدخل الأرقام الموضّحة أدناه لتجربة البطاقة التفاعلية.');hint.dataset.noI18n='';}
  const paymentSummary=card.parentElement;
  if(paymentSummary){
    const extra=document.createElement('details');extra.className='cq-transfer-summary';
    const label=document.createElement('summary');label.textContent=tr('Transfer details','تفاصيل التحويل');label.dataset.noI18n='';
    const fine=[...paymentSummary.querySelectorAll(':scope > p,:scope > dl,:scope > small')];
    if(fine.length){extra.append(label,...fine);paymentSummary.append(extra);}
  }
  card.classList.add('cq-bank-card');
  if(front&&paymentSummary){
    // Amount belongs to the checkout summary, not to an imitation payment card.
    const amount=front.querySelector('.cq-amount');
    if(amount){const total=document.createElement('div');total.className='cq-order-total';const label=document.createElement('span');label.textContent=tr('Total to verify','إجمالي الدفع');label.dataset.noI18n='';total.append(label,amount);card.before(total);}
    front.querySelector('.cq-row:first-child > b:last-child').textContent=tr('Demo card','بطاقة تجريبية');
    const chip=document.createElement('span');chip.className='cq-chip-row';chip.setAttribute('aria-hidden','true');chip.innerHTML='<span class="cq-chip"></span><svg viewBox="0 0 28 28" width="22" height="22" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round"><path d="M6 11q4 3 0 6M10 8q8 6 0 12M14 5q12 9 0 18"/></svg>';
    digits.before(chip);
    const details=front.querySelector('.cq-row:last-of-type');
    if (details) {
      details.firstElementChild?.remove();
      const cardName = document.createElement('b');
      cardName.className = 'cq-card-name';
      cardName.textContent = tr('NEXUS MEMBER', 'عضو NEXUS');
      cardName.dataset.noI18n = '';
      details.prepend(cardName);
      const flipLabel=details.querySelector('span > span');
      if (flipLabel) {
        flipLabel.textContent=tr('Flip card','اقلب البطاقة');
        flipLabel.dataset.noI18n='';
      }
    }
    card.setAttribute('aria-label',tr('Flip demo card','اقلب البطاقة التجريبية'));
    const reference = reverse.querySelector(':scope > bdi');
    if (reference) {
      reference.classList.add('cq-card-reference');
      if (reference.nextElementSibling?.matches('.cq-row')) reference.nextElementSibling.remove();
    }
    const stripe = document.createElement('span');
    stripe.className = 'cq-back-stripe';
    stripe.setAttribute('aria-hidden', 'true');
    reverse.prepend(stripe);
    const oldRequest=box.parentElement.querySelector(':scope > .dpay-demo');
    const summaryDetail=paymentSummary.querySelector('.cq-transfer-summary');
    if(oldRequest&&summaryDetail){
      const heading=document.createElement('h4');heading.textContent=tr('Sandbox request','طلب التحويل التجريبي');heading.dataset.noI18n='';
      summaryDetail.append(heading,...[...oldRequest.children].filter(el=>el.tagName!=='SUMMARY'));oldRequest.remove();
    }
  }
  const security=document.createElement('span');security.className='cq-security-preview';
  const codeLabel=document.createElement('span');codeLabel.textContent=tr('Demo code','\u0627\u0644\u0631\u0645\u0632 \u0627\u0644\u062a\u062c\u0631\u064a\u0628\u064a');
  const codeDots=document.createElement('b');codeDots.setAttribute('aria-hidden','true');
  const pinLabel=document.createElement('span');pinLabel.textContent=tr('Demo PIN','\u0627\u0644\u0631\u0642\u0645 \u0627\u0644\u062a\u062c\u0631\u064a\u0628\u064a');
  const pinDots=document.createElement('b');pinDots.setAttribute('aria-hidden','true');
  security.append(codeLabel,codeDots,pinLabel,pinDots);reverse.insertBefore(security,reverse.lastElementChild);
  [front, reverse].forEach(face => face.lastElementChild.classList.add('cq-card-footer'));
  const cardPreview = document.createElement('div');
  cardPreview.className = 'cq-card-preview';
  const feedback = document.createElement('div');
  feedback.className = 'cq-card-feedback';
  const caption = document.createElement('span');
  caption.className = 'cq-practice-status';
  caption.dataset.noI18n = '';
  const track = document.createElement('span');
  track.className = 'cq-progress';
  track.setAttribute('aria-hidden','true');
  const segments = fields.map(() => document.createElement('i'));
  track.append(...segments);
  feedback.append(caption, track);
  const summary = card.parentElement;
  card.before(cardPreview);
  cardPreview.append(card, feedback);
  // Keep the live preview next to the inputs when the summary stacks on small screens.
  const mobile = window.matchMedia('(max-width: 850px)');
  const positionCard = () => {
    if (mobile.matches) box.querySelector('.cq-inputs').before(cardPreview);
    else (summary.querySelector('.cq-order-total')||summary.querySelector('h2')).after(cardPreview);
  };
  mobile.addEventListener('change', positionCard);
  positionCard();
  function flip(show) {
    card.setAttribute('aria-pressed', String(show));
    front.setAttribute('aria-hidden', String(show));
    reverse.setAttribute('aria-hidden', String(!show));
  }
  card.addEventListener('click', () => flip(card.getAttribute('aria-pressed') !== 'true'));
  const normalize=value=>value.replace(/[\u0660-\u0669]/g,d=>String(d.charCodeAt(0)-0x660)).replace(/[\u06f0-\u06f9]/g,d=>String(d.charCodeAt(0)-0x6f0)).replace(/[^0-9]/g,'');
  let lastState='editing',feedbackAnimation;
  function update(activeIndex = -1) {
    const actual=normalize(fields[0].value);
    digits.dataset.numberState = fields[0].dataset.practiceState;
    // Advance for every keystroke without exposing digits outside the demo sample.
    groups.forEach((group, index) => {
      const start = index * 4;
      group.textContent = [...samples[0].slice(start, start + 4)]
        .map((digit, offset) => actual[start + offset] === digit ? digit : '•').join('');
      group.dataset.filled = String(actual.length > start);
      group.dataset.active = String(activeIndex === 0 && index === Math.min(3, Math.floor(actual.length / 4)));
    });
    fields.forEach((field, index) => {
      const status = field.dataset.practiceState;
      fieldFeedback[index].textContent = status === 'invalid'
        ? tr('Match sample','طابق المثال')
        : status === 'valid' ? tr('✓ Matched','✓ مطابق') : tr('Sample','مثال');
      fieldFeedback[index].dataset.state = status;
      segments[index].dataset.state = status;
    });
    const invalid=fields.some(field=>field.dataset.practiceState==='invalid');
    const valid=fields.every(field=>field.dataset.practiceState==='valid');
    warning.hidden=!invalid;complete.hidden=!valid;
    const state=invalid?'invalid':valid?'valid':'editing';
    card.dataset.practiceState=state;
    const matchedCount = fields.filter(field => field.dataset.practiceState === 'valid').length;
    const title=state==='invalid'?tr('Check sample digits','تحقّق من الأرقام'):state==='valid'?tr('✓ Practice complete','✓ اكتمل التدريب'):tr(matchedCount + ' of 3 matched', 'مطابق ' + matchedCount + ' من 3');
    caption.textContent = title;
    feedback.dataset.state = state;
    codeDots.textContent='\u2022'.repeat(lengths[1])+'\u25cb'.repeat(samples[1].length-lengths[1]);
    pinDots.textContent='\u2022'.repeat(lengths[2])+'\u25cb'.repeat(samples[2].length-lengths[2]);
    if (state !== lastState) {
      feedbackAnimation?.cancel();
      const numberHasShake = activeIndex === 0 && fields[0].dataset.practiceState === 'invalid';
      if (state !== 'editing' && !reducedMotion.matches && !numberHasShake) {
        const motion = state === 'invalid'
          ? [{transform:'none'},{transform:'translateX(-7px)'},{transform:'translateX(7px)'},{transform:'translateX(-4px)'},{transform:'none'}]
          : [{transform:'none'},{transform:'scale(1.018)',filter:'brightness(1.18)'},{transform:'none',filter:'brightness(1)'}];
        feedbackAnimation = card.animate(motion,{duration:state === 'invalid' ? 420 : 680,easing:'ease-in-out'});
      }
    }
    lastState=state;
  }
  fields.forEach((field,i)=>{
    field.addEventListener('focus',()=>{flip(i>0);update(i);});
    field.addEventListener('input',()=>{
      const caret=field.selectionStart??field.value.length,numberBefore=normalize(field.value.slice(0,caret)).length;
      const value=normalize(field.value).slice(0,samples[i].length);
      lengths[i]=value.length;
      const formatted=i===0?value.replace(/(.{4})(?=.)/g,'$1 '):value;
      if(field.value!==formatted){
        field.value=formatted;
        let pos=0,count=0;
        while(pos<formatted.length&&count<numberBefore){if(/[0-9]/.test(formatted[pos]))count++;pos++;}
        field.setSelectionRange(pos,pos);
      }
      const completeLength = value.length === samples[i].length;
      const state = completeLength ? (value === samples[i] ? 'valid' : 'invalid') : 'editing';
      field.dataset.practiceState=state;field.setAttribute('aria-invalid',String(state==='invalid'));
      update(i);
    });
  });
  function reset() {
    lengths.fill(0);
    fields.forEach(field => { field.value = ''; field.removeAttribute('aria-invalid');field.dataset.practiceState='editing'; });lastState='editing';feedbackAnimation?.cancel();
    warning.hidden = true;
    flip(false);
    update();
  }
  window.addEventListener('pagehide', reset);
  reset();
  box.hidden = card.hidden = false;
})();
