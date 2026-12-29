(() => {
  "use strict";
  const colors = ["#7c5cff", "#3e8bff", "#23a997"];
  const svgNS = "http://www.w3.org/2000/svg";
  const queryReduced = matchMedia("(prefers-reduced-motion: reduce)");
  const number = (n, precision = 0) => Number(n).toLocaleString("en", { maximumFractionDigits: precision, minimumFractionDigits: precision });
  const arabic = {
    "Paid and invoiced services": "الخدمات المدفوعة والمفوترة",
    "Platform overview": "نظرة عامة على المنصة",
    "Review approvals": "مراجعة الموافقات",
    "Financial report": "التقرير المالي",
    "Support tickets": "تذاكر الدعم",
    "Open support tickets": "تذاكر الدعم المفتوحة",
    "Approval requests": "طلبات الموافقة",
    "Payout requests": "طلبات السحب",
    "Manage users": "إدارة المستخدمين",
    "Platform revenue": "إيرادات المنصة",
    "Platform community": "مجتمع المنصة",
    "Stored account and workspace totals": "إجمالي الحسابات ومساحات العمل",
    "Recent administration activity": "أحدث إجراءات الإدارة",
    "Latest actions recorded on the platform": "آخر الإجراءات المسجّلة على المنصة",
    "Review platform payments": "مراجعة مدفوعات المنصة",
    "Review open support requests": "مراجعة طلبات الدعم المفتوحة",
    "Review provider payouts": "مراجعة طلبات سحب مقدّمي الخدمة",
    "Workspaces, experts and companies": "مساحات العمل والخبراء والشركات",
    "Needs attention": "بانتظار المراجعة",
    "Paid volume": "إجمالي المدفوعات",
    "Workspace bookings": "حجوزات مساحات العمل",
    "Snapshot updated": "آخر تحديث",
    "Status": "الحالة",
    "Month": "الشهر",
    "approved": "تمت الموافقة",
    "cancelled": "ملغى",
    "completed": "مكتمل",
    "confirmed": "مؤكّد",
    "requested": "طلب جديد",
    "pending": "قيد الانتظار",
    "expired": "منتهي الصلاحية",
    "rejected": "مرفوض",
    "declined": "مرفوض",
    "no show": "عدم حضور",
    "no show grace": "مهلة عدم الحضور",
    "refunded": "مسترد",
    "paid": "مدفوع",
    "Quick access": "وصول سريع",
    "Find a workspace": "ابحث عن مساحة عمل",
    "Plan my day": "خطّط ليومي",
    "My spaces": "مساحاتي",
    "Desk service requests": "طلبات خدمات المكتب",
    "Calendar": "التقويم",
    "Sessions": "الجلسات",
    "Next session": "الجلسة القادمة",
    "No confirmed sessions": "لا توجد جلسات مؤكّدة",
    "No paid bookings today": "لا توجد حجوزات مدفوعة اليوم",
    "No upcoming bookings": "لا توجد حجوزات قادمة",
    "No confirmed team reservations": "لا توجد حجوزات مؤكّدة للفريق",
    "Confirmed reservation": "حجز مؤكّد",
    "Confirmed booking": "حجز مؤكّد",
    "Team schedule": "جدول الفريق",
    "Open invoices": "الفواتير المفتوحة",
    "Team bookings": "حجوزات الفريق",
    "Team members": "أعضاء الفريق",
    "Review invoices": "مراجعة الفواتير",
    "Manage your team": "إدارة فريقك",
    "Find a workspace or an expert": "ابحث عن مساحة عمل أو خبير",
    "Review outstanding billing": "مراجعة الفواتير المستحقة",
    "View your team members": "عرض أعضاء فريقك",
    "Book for the team": "احجز لفريقك",
    "View upcoming reservations": "عرض الحجوزات القادمة",
    "JOD": "د.أ",
    "Full day": "يوم كامل",
    "Choose period": "اختر الفترة",
    "Reviews": "مراجعات",
    "Review": "مراجعة",
    "No reviews yet": "لا توجد مراجعات بعد",
    "Confirmed": "مؤكّد",
    "Paid": "مدفوع",
    "Pending": "قيد الانتظار",
    "Awaiting approval": "بانتظار الموافقة",
    "Awaiting payment": "بانتظار الدفع",
    "View booking": "عرض الحجز",
    "View reports": "عرض التقارير",
    "Review payment": "مراجعة الدفع",
    "Workspace": "مساحة عمل",
    "Reviews you have written": "المراجعات التي كتبتها",
    "Review bookings awaiting payment": "مراجعة الحجوزات بانتظار الدفع",
    "Completed this month": "المكتمل هذا الشهر",
    "Upcoming net income": "صافي الدخل المتوقع",
    "Awaiting provider approval": "بانتظار موافقة مقدّم الخدمة",
    "Reviews to give": "مراجعات بانتظار كتابتها",
    "Over budget by": "تجاوز الميزانية بمقدار",
    "Invoices in other currencies": "فواتير بعملات أخرى",
    "Excluded from JOD totals": "خارج إجمالي الدينار الأردني",
    "Billing by urgency": "الفواتير حسب الأولوية",
    "Records": "سجلات",
    "My bookings": "حجوزاتي",
    "Issued": "صادرة",
    "Overdue": "متأخرة",
    "View requests": "عرض الطلبات",
    "Open wallet": "افتح المحفظة",
    "Late cancellation": "إلغاء متأخر",
    "Review requests": "مراجعة الطلبات",
    "Earnings": "الأرباح",
    "Today’s arrivals": "الوصول اليوم",
    "Booking and payment details": "تفاصيل الحجز والدفع",
    "Completed paid bookings": "الحجوزات المكتملة والمدفوعة",
    "Manage incoming reservations": "إدارة الحجوزات الواردة",
    "Update your workspace inventory": "تحديث المساحات والمكاتب",
    "Track open service requests": "متابعة طلبات الخدمة المفتوحة",
    "Account details": "تفاصيل الحساب",
    "Confirmed consultation": "استشارة مؤكدة",
    "Incoming requests": "الطلبات الواردة",
    "Confirmed appointments": "المواعيد المؤكدة",
    "Completed consultations": "الاستشارات المكتملة",
    "Respond to session requests": "الرد على طلبات الجلسات",
    "Manage your availability": "إدارة أوقات التفرغ",
    "See all consultations": "عرض جميع الاستشارات",
    "Member feedback": "تقييمات الأعضاء",
    "View feedback": "عرض التقييمات",
    "Show more": "عرض المزيد",
    "Payment reminders": "تذكيرات الدفع",
    "Consult an expert": "استشر خبيرًا",
  "Member overview": "نظرة عامة للعضو",
  "Owner overview": "نظرة عامة للمالك",
  "Expert overview": "نظرة عامة للخبير",
  "Company overview": "نظرة عامة للشركة",
  "Administration overview": "نظرة عامة للإدارة",
  "Your bookings, workspace activity and account, at a glance.": "حجوزاتك ونشاطك وحسابك بنظرة واحدة.",
  "Workspace performance, requests and upcoming arrivals.": "أداء المساحات وطلبات الحجز والوصول القادم.",
  "Your sessions, availability and earnings.": "جلساتك ومواعيدك المتاحة وأرباحك.",
  "Team bookings, commitments and billing at a glance.": "حجوزات الفريق والتزاماته وفواتيره بنظرة واحدة.",
  "Bookings, financial activity and review queues.": "الحجوزات والنشاط المالي وقوائم المراجعة.",
  "Monthly bookings": "حجوزات الشهر",
  "Monthly mix": "توزيع حجوزات الشهر",
  "Your booking types": "أنواع حجوزاتك",
  "3 months": "٣ أشهر",
  "6 months": "٦ أشهر",
  "Workspace bookings and expert consultations over time": "حجوزات المساحات وجلسات الخبراء حسب الشهر",
  "Chart data": "بيانات الرسم",
  "Next booking": "الحجز القادم",
  "Next team booking": "حجز الفريق القادم",
  "Account & upcoming schedule": "الحساب والمواعيد القادمة",
  "Latest wallet activity and upcoming reservations": "آخر حركات المحفظة والحجوزات القادمة",
  "Useful links for your workday": "روابط سريعة ليوم عملك",
  "Full dashboard details": "كل تفاصيل لوحة التحكم",
  "Discover desks & meeting rooms": "تصفّح المكاتب وغرف الاجتماعات",
  "Book a session": "احجز جلسة",
  "Organize your bookings": "رتّب حجوزاتك",
  "View wallet": "عرض المحفظة",
  "Open your inbox": "عرض الرسائل",
  "No activity to show": "لا يوجد نشاط لعرضه",
  "No records to show": "لا توجد سجلات لعرضها",
  "Monthly activity is temporarily unavailable.": "النشاط الشهري غير متاح حاليًا.",
  "Loading monthly activity...": "جارٍ تحميل النشاط الشهري…",
  "Net earnings": "صافي الأرباح",
  "Completed paid bookings · JOD": "الحجوزات المكتملة والمدفوعة · د.أ",
  "Completed consultations · JOD": "الجلسات المكتملة · د.أ",
  "Bookable desks and rooms": "المكاتب والغرف القابلة للحجز",
  "Occupancy right now": "الإشغال الحالي",
  "Occupied": "مشغولة",
  "Available": "متاحة",
  "Units": "وحدات",
  "Today's guests": "ضيوف اليوم",
  "Requests & today's guests": "الطلبات وضيوف اليوم",
  "Review bookings and see confirmed arrivals": "راجع الحجوزات واعرض أوقات الوصول المؤكدة",
  "Session formats": "أنواع الجلسات",
  "Confirmed sessions by format": "الجلسات المؤكدة حسب النوع",
  "Requests & upcoming sessions": "الطلبات والجلسات القادمة",
  "Review incoming requests and confirmed sessions": "راجع الطلبات الجديدة والجلسات المؤكدة",
  "Monthly commitments": "الالتزامات الشهرية",
  "Paid and invoiced services · JOD": "الخدمات المدفوعة والمفوترة · د.أ",
  "Commitments": "الالتزامات",
  "Monthly budget": "الميزانية الشهرية",
  "Committed and remaining": "المبلغ الملتزم به والمتبقي",
  "Committed": "الملتزم به",
  "Remaining": "المتبقي",
  "Billing & upcoming schedule": "الفواتير والمواعيد القادمة",
  "Open invoices and confirmed team bookings": "الفواتير المفتوحة وحجوزات الفريق المؤكدة",
  "Open review queues": "قوائم المراجعة المفتوحة",
  "Items awaiting action": "عناصر بانتظار إجراء",
  "Items": "عناصر",
  "Review queue": "قائمة المراجعة",
  "Queues & recent activity": "قوائم المراجعة والنشاط الأخير",
  "Review requests and administration activity": "طلبات المراجعة ونشاط الإدارة",
  "Total reservations by recorded status": "الحجوزات حسب الحالة المسجّلة",
  "Other open invoices": "فواتير مفتوحة أخرى"
};
  const tr = text => document.documentElement.lang === "ar"
    ? (arabic[text] ?? window.NX?.i18n?.t(text) ?? text) : text;
  const arabicLocale = "ar-JO-u-nu-latn";
  const monthNames = ["Jan","Feb","Mar","Apr","May","Jun","Jul","Aug","Sep","Oct","Nov","Dec"];
  const weekdays = ["Sun","Mon","Tue","Wed","Thu","Fri","Sat"];
  const monthFormat = new Intl.DateTimeFormat(arabicLocale, { month:"short", timeZone:"UTC" });
  const weekdayFormat = new Intl.DateTimeFormat(arabicLocale, { weekday:"short", timeZone:"UTC" });

  function localizeDateLabel(label, includeYear = true) {
    const monthYear = /^(\w{3}) (\d{4})$/.exec(label);
    if (monthYear && monthNames.includes(monthYear[1])) {
      return monthFormat.format(new Date(Date.UTC(2000, monthNames.indexOf(monthYear[1]), 1))) + (includeYear ? " " + monthYear[2] : "");
    }
    const dayMonth = /^(?:(\w{3}), )?(\d{1,2}) (\w{3})$/.exec(label);
    if (dayMonth && monthNames.includes(dayMonth[3])) {
      const day = dayMonth[2] + " " + monthFormat.format(new Date(Date.UTC(2000, monthNames.indexOf(dayMonth[3]), 1)));
      const weekday = weekdays.indexOf(dayMonth[1]);
      return weekday >= 0 ? weekdayFormat.format(new Date(Date.UTC(2020, 0, 5 + weekday))) + "، " + day : day;
    }
    return tr(label);
  }

  function localizeLabels(shell) {
    if (document.documentElement.lang !== "ar") return;
    const selectors = [
      "[data-nxm-label]", ".nxm-eyebrow span:first-child", ".nxm-heading p", ".nxm-head h2", ".nxm-head p",
      ".nxm-metric small", ".nxm-note", ".nxm-toggle button", ".nxm-empty", ".nxm-list-label",
      ".nxm-chart-table summary", ".nxm-native-requests summary", ".nxm-details summary", ".nxm-inline-more summary", ".nxm-rating h3",
      ".nxm-rating a", ".nxm-rating p", ".nxm-rating small span", ".nxm-primary span",
      ".nxm-minilink", ".nxm-cta", ".nxm-badge", ".nxm-feature-empty span", ".nxm-review-copy > *",
      ".nxm-legend span", ".nxm-community dt", ".nxm-slice-list dt", ".nxm-capacity small",
      ".nxm-budget-value small", ".nxm-team-link span", ".nxm-metric sub",
      "[data-nxm-region=quick] .nxm-row-copy > *"
    ].join(",");
    for (const element of shell.querySelectorAll(selectors)) {
      if (element.closest("[data-no-i18n]") || element.getAttribute("aria-hidden") === "true") continue;
      for (const node of element.childNodes) {
        if (node.nodeType !== Node.TEXT_NODE || !node.textContent.trim()) continue;
        node.textContent = node.textContent.replace(/\S(?:.*\S)?/, value => value.split(" · ").map(tr).join(" · "));
      }
    }
    for (const element of shell.querySelectorAll(".nxm-stamp, .nxm-native-requests :is(.od-date,.ed-date) span, [data-nxm-date-label=yes], [data-nxm-date-label=after-name]")) {
      const parts = element.textContent.split(" · ");
      element.textContent = parts.map((part, index) =>
        element.dataset.nxmDateLabel === "after-name" && index === 0 ? part : localizeDateLabel(part)).join(" · ");
    }
    for (const title of shell.querySelectorAll("[data-nxm-static-title=yes]")) {
      const target = title.querySelector("a") ?? title;
      target.textContent = tr(target.textContent.trim());
    }
    for (const element of shell.querySelectorAll(".nxm-toggle[aria-label], .nxm-minilink[aria-label]")) {
      element.setAttribute("aria-label", tr(element.getAttribute("aria-label")));
    }
  }

  function svg(tag, attributes = {}, text = "") {
    const el = document.createElementNS(svgNS, tag);
    for (const [name, value] of Object.entries(attributes)) el.setAttribute(name, value);
    if (text) el.textContent = text;
    return el;
  }
  function html(tag, className, text) {
    const el = document.createElement(tag);
    if (className) el.className = className;
    if (text != null) el.textContent = text;
    return el;
  }
  function countUp(el, index = 0) {
    const raw = el.dataset.num;
    const target = Number(raw);
    if (!raw || !Number.isFinite(target)) return;
    const decimalPlaces = raw.includes(".") ? raw.split(".")[1].length : 0;
    el.setAttribute("data-no-i18n", "");
    const finish = () => { el.textContent = number(target, decimalPlaces); el.removeAttribute("aria-label"); };
    if (queryReduced.matches || target === 0) { finish(); return; }
    el.setAttribute("aria-label", number(target, decimalPlaces));
    el.textContent = number(0, decimalPlaces);
    setTimeout(() => {
      let start;
      function frame(now) {
        start ??= now;
        const progress = Math.min((now - start) / 1000, 1);
        el.textContent = number(target * (1 - (1 - progress) ** 3), decimalPlaces);
        if (progress < 1 && !queryReduced.matches) requestAnimationFrame(frame);
        else finish();
      }
      requestAnimationFrame(frame);
    }, 450 + index * 90);
  }

  function steps(values) {
    const min = Math.min(0, ...values), max = Math.max(1, ...values);
    const suggested = (max - min) / 4;
    const power = 10 ** Math.floor(Math.log10(suggested));
    const step = Math.max(1, ([1, 2, 2.5, 5, 10].find(x => x >= suggested / power) ?? 10) * power);
    const low = Math.floor(min / step) * step;
    return {low, high: low + Math.max(4, Math.ceil((max - low) / step)) * step, step};
  }
  function smooth(points) {
    return points.reduce((path, [x,y], i) => {
      if (!i) return "M " + x + " " + y;
      const [px,py] = points[i - 1], middle = (px + x) / 2;
      return path + " C " + middle + " " + py + " " + middle + " " + y + " " + x + " " + y;
    }, "");
  }
  const seriesValue = (point, i) => i === 0 ? point.first : point.second;
  function chart(shell, points, labels, discrete, animateAgain = false) {
    const plot = shell.querySelector("[data-nxm-plot]");
    const table = shell.querySelector("[data-nxm-table]");
    plot.replaceChildren();
    table.replaceChildren();
    if (!points.length) { plot.append(html("p", "nxm-empty", tr("No activity to show"))); return; }
    const dataTable = html("table");
    const header = html("tr");
    [discrete ? "Status" : "Month", ...labels].forEach(label => header.append(html("th", "", tr(label))));
    const head = html("thead"); head.append(header); dataTable.append(head);
    const body = html("tbody");
    for (const point of points) {
      const row = html("tr");
      row.append(html("th", "", discrete ? tr(point.label) : document.documentElement.lang === "ar" ? localizeDateLabel(point.label) : point.label));
      labels.forEach((_, i) => row.append(html("td", "", number(seriesValue(point, i), Number.isInteger(seriesValue(point,i)) ? 0 : 2))));
      body.append(row);
    }
    dataTable.append(body); table.append(dataTable);

    if (discrete) {
      const max = Math.max(1, ...points.map(point => point.first + point.second));
      const bars = html("ul", "nxm-status-bars");
      bars.setAttribute("aria-hidden", "true");
      for (const point of points) {
        const row = html("li");
        const track = html("div", "nxm-status-track");
        [point.first, point.second].forEach((value, index) => {
          const fill = html("span", "nxm-tone-" + index);
          fill.style.width = value / max * 100 + "%";
          track.append(fill);
        });
        row.append(html("span", "", tr(point.label)), track, html("strong", "", number(point.first + point.second)));
        bars.append(row);
      }
      plot.append(bars);
      return;
    }
    const columns = shell.dataset.role === "company";
    const picture = svg("svg", { viewBox: "0 0 560 174", class: "nxm-chart-area", preserveAspectRatio: "none", direction:"ltr", "aria-hidden": "true" });
    const axis = steps(points.flatMap(point => labels.map((_,i) => seriesValue(point,i))));
    const x0 = 41, x1 = 548, y0 = 20, y1 = 148;
    const y = value => y1 - (value - axis.low) / (axis.high - axis.low) * (y1 - y0);
    const x = i => x0 + (x1 - x0) * (columns ? (i + .5) / points.length : points.length === 1 ? .5 : i / (points.length - 1));
    for (let tick = axis.low; tick <= axis.high + axis.step / 10; tick += axis.step) {
      const pos = y(tick);
      picture.append(svg("path", { d: "M"+x0+" "+pos+"H"+x1, class: "nxm-gridline", fill: "none" }));
      picture.append(svg("text", { x: 29, y: pos + 3, "text-anchor": "end" }, Intl.NumberFormat("en", {notation:"compact",maximumFractionDigits:1}).format(tick)));
    }
    const definitions = svg("defs"); picture.append(definitions);
    labels.forEach((_,i) => {
      const color = colors[i];
      if (columns) {
        const width = Math.min(46, (x1 - x0) / points.length / (labels.length + 1));
        points.forEach((point,j) => {
          const value = seriesValue(point,i);
          if (value !== 0) picture.append(svg("rect", {x:x(j)+(i-(labels.length/2))*width, y:Math.min(y(value),y(0)),
            width:width-2, height:Math.abs(y(0)-y(value)),rx:5,fill:color,class:"nxm-area"}));
        });
        return;
      }
      const id = "nxm-plot-fill-" + i;
      const gradient = svg("linearGradient", {id, x1:0, y1:0, x2:0, y2:1});
      gradient.append(svg("stop", {"stop-color": color, "stop-opacity": .52}), svg("stop", {offset: 1, "stop-color": color, "stop-opacity": .015}));
      definitions.append(gradient);
      const trace = points.map((point,j) => [x(j), y(seriesValue(point,i))]);
      const line = smooth(trace);
      const first = trace[0], last = trace.at(-1);
      if (trace.length > 1) {
        picture.append(svg("path", {d:line+" L "+last[0]+" "+y(0)+" H "+first[0]+" Z",fill:"url(#"+id+")",class:"nxm-area"}));
        const stroke = svg("path", {d:line,fill:"none",stroke:color,"stroke-width":i === 0 ? 2.7 : 2.5,"stroke-linecap":"round",class:"nxm-path-line"});
        if (animateAgain && !queryReduced.matches) stroke.style.animation = "nxm-draw .85s ease forwards";
        picture.append(stroke);
      }
      if (i === 0 || trace.length === 1) picture.append(svg("circle", {cx:last[0],cy:last[1],r:4.5,fill:color,stroke:"#fff","stroke-width":1.5,class:"nxm-pulse"}));
    });
    const labelStep = Math.max(1, Math.ceil(points.length / 6));
    points.forEach((point,i) => {
      if (i % labelStep !== 0) return;
      const label = document.documentElement.lang === "ar" ? localizeDateLabel(point.label, false) : point.label;
      const shown = label.length > 12 ? label.slice(0,11) + "…" : label;
      picture.append(svg("text", {x:x(i),y:171,"text-anchor":i === points.length - 1 && !discrete ? "end" : "middle"}, shown));
    });
    plot.append(picture);
  }

  function ring(shell, slices, unit) {
    const target = shell.querySelector("[data-nxm-ring]"), split = shell.querySelector("[data-nxm-split]");
    if (!target || !split) return;
    target.replaceChildren(); split.replaceChildren();
    const total = slices.reduce((sum, part) => sum + Math.max(0, part.value), 0);
    const picture = svg("svg", {viewBox:"0 0 160 150","aria-hidden":"true"});
    picture.append(svg("circle", {cx:80,cy:71,r:47,stroke:"var(--edge)",fill:"none","stroke-width":14}));
    const circumference = 2 * Math.PI * 47;
    let offset = 0;
    slices.forEach((slice,i) => {
      const color = colors[i % colors.length];
      const share = total ? Math.max(0,slice.value) / total * circumference : 0;
      if (share > 0) {
        const segment = svg("circle",{cx:80,cy:71,r:47,stroke:color,fill:"none","stroke-width":14,
          "stroke-dasharray":share+" 300","stroke-dashoffset":-offset,transform:"rotate(-90 80 71)","stroke-linecap":"round",class:"nxm-ring-segment"});
        segment.style.setProperty("--nxm-segment", share);
        picture.append(segment); offset += share;
      }
      const key = html("span");
      key.append(html("i","nxm-dot nxm-tone-"+(i % colors.length)), document.createTextNode(tr(slice.label)));
      key.append(html("b","",number(slice.value, unit === "JOD" ? 2 : 0)));
      split.append(key);
    });
    const value = html("div","nxm-value");
    const totalLabel = html("strong","",slices.length ? number(total, unit === "JOD" ? 2 : 0) : "–");
    if(slices.length) totalLabel.dataset.num = total.toFixed(unit === "JOD" ? 2 : 0);
    value.append(totalLabel,html("small","",tr(unit)));
    target.append(picture,value);
    if (slices.length) countUp(totalLabel,4);
  }

  function compose(shell) {
    const page = shell.closest("#pg"), portal = shell.closest(".portal");
    if (!page || !portal) return;
    const supplements = shell.querySelector("[data-nxm-supplements]");
    for (const part of page.querySelectorAll("[data-nxm-keep]")) {
      const kind = part.dataset.nxmKeep;
      if (kind === "notice") { shell.querySelector(".nxm-content").before(part); continue; }
      if (kind === "requests") {
        part.classList.remove("panel", "card");
        part.classList.add("nxm-native-requests");
        part.querySelector(".panel-h")?.remove();
        const slot = shell.querySelector("[data-nxm-request-slot]");
        const requests = [...part.querySelectorAll("article")];
        if (requests.length > 1) {
          const more = html("details", "nxm-inline-more");
          more.append(html("summary", "", tr("Show more")), ...requests.slice(1));
          requests[0].after(more);
        }
        slot?.append(part);
        continue;
      }
      const title = part.querySelector("h2")?.textContent;
      if (!title) continue;
      const disclosure = html("details", "nxm-details-native");
      disclosure.append(html("summary", "", tr(title)));
      part.querySelector("h2")?.remove();
      part.classList.remove("panel", "card");
      disclosure.append(part);
      supplements.append(disclosure);
    }
    for (const node of [...page.childNodes]) {
      if (node !== shell && !(node instanceof HTMLElement && node.matches(".od-notice,.ed-notice,link[rel=stylesheet][href*=dashboard-motion]"))) node.remove();
    }
    localizeLabels(shell);
    const locale = document.documentElement.lang === "ar" ? "ar-JO-u-nu-latn" : "en-GB";
    const date = shell.querySelector("[data-nxm-date]");
    if (date) date.textContent = new Intl.DateTimeFormat(locale,{weekday:"long",month:"short",day:"numeric",timeZone:"Asia/Amman"})
      .format(new Date(date.dateTime + "T12:00:00Z"));
    const greeting = shell.querySelector("[data-nxm-greeting]");
    if (greeting) {
      const hour = Number(new Intl.DateTimeFormat("en-GB", {hour:"numeric",hourCycle:"h23",timeZone:"Asia/Amman"}).format(new Date()));
      greeting.textContent = document.documentElement.lang === "ar"
        ? (hour < 12 ? "صباح الخير،" : "مساء الخير،")
        : (hour < 12 ? "Good morning," : hour < 18 ? "Good afternoon," : "Good evening,");
    }
    shell.querySelectorAll("[data-num]").forEach(countUp);
    const data = JSON.parse(shell.querySelector("[data-nxm-data]").textContent);
    const toggles = [...shell.querySelectorAll("[data-period]")];
    function present(points, slices, latestMonth) {
      chart(shell, points, data.series, data.discrete);
      ring(shell, slices, data.ringUnit);
      if (latestMonth) shell.querySelector("[data-nxm-ring-period]").textContent = latestMonth;
      toggles.forEach(button => {
        button.hidden = points.length <= 3;
        button.addEventListener("click", () => {
          toggles.forEach(candidate => {
            candidate.setAttribute("aria-pressed", String(candidate === button));
            candidate.classList.toggle("nxm-on", candidate === button);
          });
          chart(shell, points.slice(-Number(button.dataset.period)), data.series, data.discrete, true);
        });
      });
    }
    if (!data.endpoint) { present(data.points, data.slices); return; }
    const plot = shell.querySelector("[data-nxm-plot]");
    plot.append(html("p","nxm-empty",tr("Loading monthly activity...")));
    toggles.forEach(button => button.disabled = true);
    fetch(data.endpoint, {credentials:"same-origin",cache:"no-store",headers:{Accept:"application/json"}})
      .then(response => {
        if (!response.ok || !response.headers.get("content-type")?.includes("application/json")) throw Error("Activity unavailable");
        return response.json();
      }).then(({months}) => {
        if (!Array.isArray(months) || !months.length || months.some(m => !/^\d{4}-\d{2}$/.test(m.month) ||
          ![m.spaces,m.sessions].every(n => Number.isSafeInteger(n) && n >= 0))) throw Error("Invalid monthly activity");
        const format = new Intl.DateTimeFormat(locale,{month:"short",timeZone:"UTC"});
        const points = months.map(m=>({label:format.format(new Date(m.month+"-01T12:00:00Z")),first:m.spaces,second:m.sessions}));
        const latest = points.at(-1);
        present(points,[{label:data.series[0],value:latest.first},{label:data.series[1],value:latest.second}],latest.label);
        toggles.forEach(button => button.disabled = false);
        const monthTotal = shell.querySelector("[data-nxm-month-total=true]");
        monthTotal.dataset.num = String(latest.first + latest.second);
        countUp(monthTotal,3);
      }).catch(() => {
        plot.replaceChildren(html("p","nxm-empty",tr("Monthly activity is temporarily unavailable.")));
        ring(shell,[],data.ringUnit);
      });
  }

  function mount() {
    const shell = document.querySelector("[data-nxm-dashboard]");
    if (!shell) return;
    // The existing role loader moves the Razor content into the portal first.
    if (shell.closest("#pg")) compose(shell);
    else {
      const monitor = new MutationObserver(() => {
        if (!shell.closest("#pg")) return;
        monitor.disconnect();
        compose(shell);
      });
      monitor.observe(document.body,{childList:true,subtree:true});
      setTimeout(()=>monitor.disconnect(),5000);
    }
  }
  if (document.readyState === "loading") document.addEventListener("DOMContentLoaded", mount, {once:true});
  else mount();
})();

