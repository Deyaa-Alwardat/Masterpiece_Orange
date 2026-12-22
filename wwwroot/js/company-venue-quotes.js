// Event-screen labels use the site renderer without adding a global translation override.
if (window.NX?.i18n?.rtl) Object.assign(window.NX.i18n.dict, {
  "Edit request": "تعديل الطلب",
  "Edit event request": "تعديل طلب الفعالية",
  "Save changes": "حفظ التعديلات",
  "Back to request": "الرجوع إلى الطلب",
  "Update the same request before it receives its first offer.": "عدّل نفس الطلب قبل وصول أول عرض.",
  "Event request updated. The same request is still open for workspace offers.": "تم تحديث طلب الفعالية. نفس الطلب لسه مفتوح لعروض المساحات.",
  "The event brief changed. Review the latest details before editing again.": "تغيّرت تفاصيل الفعالية. راجع آخر نسخة قبل محاولة التعديل من جديد.",
  "This request has already received an offer. To protect quoted prices, it cannot be edited, even if the offer expires.": "وصل عرض لهذا الطلب. حفاظًا على السعر المقدّم، ما بقدر يتعدّل الطلب حتى لو انتهت صلاحية العرض.",
  "This request is booked. Manage the reservations from the event bookings.": "تم حجز هذا الطلب. بتقدر تدير الحجوزات من حجوزات الفعالية.",
  "This request was withdrawn and cannot be edited.": "تم سحب هذا الطلب، وما بقدر يتعدّل.",
  "Past requests cannot be edited.": "ما بتقدر تعدّل الطلبات السابقة.",
  "The company updated this event brief. Open the request again, if it still matches a workspace you own.": "الشركة حدّثت تفاصيل الفعالية. افتح الطلب من جديد إذا لسه بناسب مساحتك.",
  "Withdraw request": "سحب الطلب",
  "Confirm withdrawal": "تأكيد السحب",
  "I want to withdraw this request.": "بدي أسحب هذا الطلب.",
  "Withdrawn": "تم السحب"
});



document.addEventListener('DOMContentLoaded', () => {
  const content = document.getElementById('venueQuotesContent');
  const role = document.body.dataset.portal;
  const page = document.body.dataset.page;
  const target = window.NX?.Portal?.init({role,page,title:role === 'owner'?'Event requests':'Venue offers'});
  if (content && target) { target.replaceChildren(...content.childNodes); content.remove(); }
  for (const toggle of document.querySelectorAll('[data-vq-same-hours]')) {
    const form = toggle.form;
    const startDate = form.elements.VisitDate, endDate = form.elements.EndDate;
    const updateHours = () => {
      for (const field of form.querySelectorAll('[data-vq-time]')) {
        field.disabled = !toggle.checked; field.required = toggle.checked;
      }
    };
    const updateDates = () => {
      if (!startDate.value) return;
      endDate.min = startDate.value;
      const limit = new Date(startDate.value + 'T00:00:00Z');
      limit.setUTCDate(limit.getUTCDate() + 6);
      endDate.max = limit.toISOString().slice(0,10);
    };
    toggle.addEventListener('change',updateHours);
    startDate.addEventListener('change',updateDates);
    updateHours();updateDates();
  }
  for (const form of document.querySelectorAll('[data-vq-offer]')) {
    const update = () => {
      const base = Number(form.elements.BasePrice.value);
      const needed = Number(form.dataset.needed || 0);
      const rooms = [...form.querySelectorAll('[data-room-capacity]:checked')];
      const seats = rooms.reduce((sum,item) => sum + Number(item.dataset.roomCapacity),0);
      const status=form.querySelector('[data-vq-capacity]');
      const send=form.querySelector('[data-vq-send]');
      if (status) status.textContent = seats + ' of ' + needed + ' seats selected';
      if (send) send.disabled = seats < needed || rooms.length > 20 || base <= 0;
      const extra = [...form.querySelectorAll('[data-addon]:checked')].reduce((sum, item) => sum + Math.round(Number(item.dataset.addon) * 100), 0);
      const cents = Math.round(base * 100) + extra;
      const fee = Math.round(cents * Number(form.dataset.fee) / 100 + Number.EPSILON);
      form.querySelector('[data-vq-total]').textContent = base > 0 ? ((cents + fee) * Number(form.dataset.days || 1) / 100).toFixed(2) + ' JOD' : '—';
    };
    form.addEventListener('input', update); form.addEventListener('change', update); update();
  }
});
