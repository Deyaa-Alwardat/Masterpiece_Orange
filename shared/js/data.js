/* NEXUS — static catalogue data: amenities, services, expert specialties, base spaces and experts.
   The seed (shared/js/seed.js) builds users, bookings, wallets etc. on top of this. */
window.NX = window.NX || {};

const AMENITIES = {
  wifi: "Fast Wi‑Fi",
  coffee: "Coffee & snacks",
  meeting: "Meeting room",
  print: "Printing",
  parking: "Parking",
  h24: "24/7 access",
};

const SERVICES = {
  wifi: { en: "Wi‑Fi", icon: "wifi", eta: "~2 min", hint: "Connection drops or slow speed", price: 0, commissionable: false },
  projector: {
    en: "Display screen",
    icon: "screen",
    eta: "~5 min",
    hint: "Bring a screen or projector",
    price: 0,
    commissionable: false,
  },
  maintenance: {
    en: "Maintenance",
    icon: "tools",
    eta: "~10 min",
    hint: "Chair, lighting, A/C or power",
    price: 0,
    commissionable: false,
  },
  hospitality: {
    en: "Hospitality",
    icon: "coffee",
    eta: "~4 min",
    hint: "Coffee, tea, water or snacks",
    price: 0,
    commissionable: false,
  },
  printing: { en: "Printing", icon: "printer", eta: "~3 min", hint: "Print or scan documents", price: 0, commissionable: false },
};
const MODES = {
  online: { en: "Online", icon: "video" },
  inperson: { en: "In person", icon: "user" },
  space: { en: "At the space", icon: "building" },
};

/* Needs the AI Expert Matchmaker can detect (keywords are matched as word prefixes) */
const NEEDS = {
  marketing: {
    en: "Marketing",
    kw: [
      "marketing",
      "sales",
      "ads",
      "advertis",
      "campaign",
      "social media",
      "audience",
      "promot",
      "customers",
      "seo",
      "brand",
      "leads",
      "conversion",
      "funnel",
    ],
  },
  strategy: {
    en: "Business strategy",
    kw: [
      "strategy",
      "business plan",
      "growth",
      "pricing",
      "price",
      "business model",
      "startup",
      "competitor",
      "profit",
      "expand",
      "partner",
      "product market fit",
      "scale",
    ],
  },
  ecommerce: {
    en: "E‑commerce",
    kw: [
      "e-commerce",
      "ecommerce",
      "online store",
      "store",
      "shop",
      "shopify",
      "cart",
      "checkout",
      "product page",
      "shipping",
      "dropship",
      "orders",
      "payment",
      "store sales",
    ],
  },
  software: {
    en: "Software engineering",
    kw: [
      "software",
      "app",
      "application",
      "system",
      "code",
      "backend",
      "frontend",
      "api",
      "architecture",
      ".net",
      "c#",
      "react",
      "website",
      "web app",
      "mobile app",
      "bug",
      "performance",
      "developer",
    ],
  },
  database: {
    en: "Databases",
    kw: [
      "database",
      "sql",
      "query",
      "queries",
      "tables",
      "index",
      "schema",
      "data model",
      "erd",
      "postgres",
      "mysql",
    ],
  },
  design: {
    en: "UX & brand design",
    kw: [
      "design",
      "ui",
      "ux",
      "interface",
      "identity",
      "logo",
      "figma",
      "user experience",
      "branding",
      "mockup",
      "prototype",
    ],
  },
  legal: {
    en: "Legal advice",
    kw: [
      "contract",
      "agreement",
      "legal",
      "law",
      "lawyer",
      "license",
      "copyright",
      "trademark",
      "company registration",
      "terms",
      "clause",
      "nda",
      "partnership",
    ],
  },
  finance: {
    en: "Finance & accounting",
    kw: [
      "tax",
      "accounting",
      "accountant",
      "budget",
      "funding",
      "cash flow",
      "investment",
      "invoice",
      "financial",
      "finance",
      "expenses",
      "payroll",
      "valuation",
    ],
  },
  data: {
    en: "Data analytics",
    kw: [
      "analytics",
      "report",
      "dashboard",
      "power bi",
      "excel",
      "machine learning",
      "data analysis",
      "kpi",
      "metrics",
      "insights",
    ],
  },
  cloud: {
    en: "Cloud & DevOps",
    kw: [
      "server",
      "hosting",
      "azure",
      "aws",
      "docker",
      "deploy",
      "devops",
      "cloud",
      "cloud security",
      "scaling",
      "kubernetes",
      "uptime",
    ],
  },
  content: {
    en: "Content creation",
    kw: [
      "content",
      "writing",
      "video",
      "photography",
      "blog",
      "podcast",
      "copywriting",
      "newsletter",
      "social posts",
    ],
  },
};

/* s1 is the space managed by the "space owner" account */
const SPACES = [
  {
    id: "s1",
    name: "Jubeiha Station",
    area: "Jubeiha",
    city: "Amman",
    price: 7,
    hourlyPrice: 1.5,
    desks: 12,
    quiet: 0.5,
    rating: 4.8,
    hue: 262,
    am: ["wifi", "coffee", "meeting", "print"],
    owner: true,
    busyIds: ["T01", "T03", "T04", "T07", "T08"],
  },
  {
    id: "s2",
    name: "Idea House",
    area: "Shmeisani",
    city: "Amman",
    price: 9,
    hourlyPrice: 2,
    desks: 10,
    quiet: 0.4,
    rating: 4.9,
    hue: 300,
    am: ["wifi", "coffee", "meeting", "parking"],
    load: 0.5,
  },
  {
    id: "s3",
    name: "Sweifieh Hive",
    area: "Sweifieh",
    city: "Amman",
    price: 6,
    hourlyPrice: 1.25,
    desks: 14,
    quiet: 0.35,
    rating: 4.6,
    hue: 198,
    am: ["wifi", "print", "h24"],
    load: 0.6,
  },
  {
    id: "s4",
    name: "Abdoun Corner",
    area: "Abdoun",
    city: "Amman",
    price: 8,
    hourlyPrice: 1.75,
    desks: 8,
    quiet: 0.75,
    rating: 4.7,
    hue: 235,
    am: ["wifi", "coffee", "parking"],
    load: 0.4,
  },
  {
    id: "s5",
    name: "Irbid Workshop",
    area: "University St.",
    city: "Irbid",
    price: 5,
    hourlyPrice: 1,
    desks: 16,
    quiet: 0.4,
    rating: 4.5,
    hue: 165,
    am: ["wifi", "meeting", "print", "coffee"],
    load: 0.35,
  },
  {
    id: "s6",
    name: "Aqaba Gate",
    area: "South Beach",
    city: "Aqaba",
    price: 10,
    hourlyPrice: 2.5,
    desks: 10,
    quiet: 0.3,
    rating: 4.8,
    hue: 186,
    am: ["wifi", "coffee", "meeting", "h24"],
    load: 0.3,
  },
];
function seededRandom(seed) {
  let s = seed;
  return () => (s = (s * 9301 + 49297) % 233280) / 233280;
}
function buildPlan(sp, seed) {
  const rnd = seededRandom(seed * 17 + 5);
  const q = Math.round(sp.desks * (sp.quiet == null ? 0.5 : sp.quiet));
  sp.plan = [];
  for (let k = 0; k < sp.desks; k++) {
    const id = "T" + String(k + 1).padStart(2, "0");
    sp.plan.push({
      id,
      zone: k < q ? "quiet" : "social",
      base: sp.busyIds ? sp.busyIds.includes(id) : rnd() < (sp.load == null ? 0.4 : sp.load),
    });
  }
}
/* Booking unit types: a desk is a seat in the shared floor; rooms are whole units with a fixed capacity.
   Room prices are values derived from the space's own desk prices — the owner can edit them. */
const UNIT_TYPES = {
  desk: { label: "Individual desk", short: "Desk", icon: "desk", note: "One seat in the shared floor" },
  private: { label: "Private room", short: "Private room", icon: "lock", note: "A closed room for focused work", min: 1 },
  team: { label: "Team meeting room", short: "Team room", icon: "users", note: "A room for meetings and team days", min: 2 },
};
const half = (n) => Math.round(n * 2) / 2;
function buildRooms(sp) {
  const meeting = (sp.am || []).includes("meeting");
  const room = (id, type, name, capacity, dayMul, hourMul) => ({
    id,
    type,
    name,
    capacity,
    price: half((sp.price || 0) * dayMul),
    hourlyPrice: Math.round((sp.hourlyPrice || (sp.price || 0) / 6) * hourMul * 4) / 4,
    base: false,
  });
  sp.rooms = [
    room("P1", "private", "Private room 1", 2, 2.5, 2.5),
    room("P2", "private", "Private room 2", 4, 4, 4),
    room("M1", "team", "Team room 1", meeting ? 8 : 6, 6, 6),
  ];
  if (meeting) sp.rooms.push(room("M2", "team", "Team room 2", 12, 9, 9));
}
NX.UNIT_TYPES = UNIT_TYPES;
NX.unitLabel = (b) => (UNIT_TYPES[(b && b.unitType) || "desk"] || UNIT_TYPES.desk).label;
/* Add-on services a member can request with a booking (free in the demo; no price is invented).
   A service is only offered when the space has what it needs. */
NX.bookableServices = (sp, unitType) => {
  const am = (sp && sp.am) || [];
  const out = [];
  if (am.includes("coffee")) out.push("hospitality");
  if (am.includes("print")) out.push("printing");
  if (am.includes("meeting") || (unitType && unitType !== "desk")) out.push("projector");
  return out;
};
/* Owner-set price of an add-on service at a space (JOD, flat per booking). 0 = included for free. */
NX.servicePrice = (sp, k) => Math.max(0, Number(((sp && sp.servicePrices) || {})[k]) || 0);
NX.priceTag = (sp, k) => (NX.servicePrice(sp, k) > 0 ? "+" + NX.servicePrice(sp, k).toFixed(2) + " JOD" : "Included");
NX.serviceNames = (list) => (list || []).map((k) => (SERVICES[k] || { en: k }).en);
/* short text for lists: "2 desks · T01, T02" or "Private room · P2 · 3 of 4 people" */
NX.unitText = (b) => {
  const ids = (b.deskIds || []).join(", ");
  const extra = b.services && b.services.length ? " · + " + NX.serviceNames(b.services).join(", ") : "";
  if (b.unitType && b.unitType !== "desk") return NX.unitLabel(b) + " · " + ids + (b.people ? " · " + b.people + " of " + b.capacity + " people" : "") + extra;
  const n = (b.deskIds || []).length;
  return n + " desk" + (n === 1 ? "" : "s") + " · " + ids + extra;
};
SPACES.forEach((sp, i) => {
  buildPlan(sp, i);
  buildRooms(sp);
});
NX.buildRooms = buildRooms;
/* prices set by the owners of two spaces; every other space offers its services for free */
SPACES.forEach((sp) => {
  if (sp.id === "s1") sp.servicePrices = { hospitality: 1.5, printing: 0.5, projector: 3 };
  if (sp.id === "s2") sp.servicePrices = { hospitality: 2, projector: 4 };
});

const EXPERTS = [
  {
    id: "e1",
    name: "Ahmad Al‑Khatib",
    title: "Database & .NET systems expert",
    skills: ["database", "software"],
    rating: 4.8,
    n: 41,
    rate: 25,
    modes: ["space", "online"],
    spaceId: "s1",
    slots: ["Today 16:00", "Today 17:30", "Tomorrow 11:00"],
    why: "Hands-on experience designing databases and building .NET systems",
  },
  {
    id: "e2",
    name: "Layan Al‑Masri",
    title: "Software & distributed systems architect",
    skills: ["software", "cloud"],
    rating: 4.9,
    n: 58,
    rate: 35,
    modes: ["online", "inperson"],
    slots: ["Today 17:00", "Tomorrow 10:00"],
    why: "Has helped many teams simplify the architecture of their systems",
  },
  {
    id: "e3",
    name: "Mohammad Al‑Abbadi",
    title: "Digital marketing for online stores",
    skills: ["marketing", "ecommerce"],
    rating: 4.7,
    n: 33,
    rate: 20,
    modes: ["online"],
    slots: ["Today 15:00", "Today 18:00"],
    why: "Proven track record lifting sales for new online stores",
  },
  {
    id: "e4",
    name: "Rana Al‑Hijjawi",
    title: "Business strategy & product pricing",
    skills: ["strategy", "finance"],
    rating: 4.9,
    n: 47,
    rate: 40,
    modes: ["inperson", "online"],
    slots: ["Tomorrow 12:00", "In 2 days 10:00"],
    why: "Works with early-stage startups on growth and pricing",
  },
  {
    id: "e5",
    name: "Omar Al‑Saadi",
    title: "UX design & visual identity",
    skills: ["design", "content"],
    rating: 4.6,
    n: 29,
    rate: 22,
    modes: ["space", "online"],
    spaceId: "s2",
    slots: ["Today 16:30", "Tomorrow 09:30"],
    why: "Has built visual identities for local startups",
  },
  {
    id: "e6",
    name: "Dana Al‑Qasem",
    title: "Startup & contracts lawyer",
    skills: ["legal", "strategy"],
    rating: 4.8,
    n: 36,
    rate: 45,
    modes: ["online", "inperson"],
    slots: ["Tomorrow 11:30", "Tomorrow 14:00"],
    why: "Reviews contracts and partnership agreements for small companies",
  },
  {
    id: "e7",
    name: "Khaled Al‑Nimri",
    title: "Accountant & tax advisor",
    skills: ["finance"],
    rating: 4.7,
    n: 25,
    rate: 30,
    modes: ["space", "inperson"],
    spaceId: "s3",
    slots: ["Today 15:30", "Tomorrow 10:00"],
    why: "Organises accounts and cash flow for small businesses",
  },
  {
    id: "e8",
    name: "Tala Al‑Zoubi",
    title: "Data analytics & Power BI dashboards",
    skills: ["data", "database"],
    rating: 4.8,
    n: 31,
    rate: 28,
    modes: ["online"],
    slots: ["Today 19:00", "Tomorrow 13:00"],
    why: "Turns raw data into reports that support decisions",
  },
  {
    id: "e9",
    name: "Yazan Al‑Shawabkeh",
    title: "DevOps & cloud security",
    skills: ["cloud", "software"],
    rating: 4.5,
    n: 18,
    rate: 30,
    modes: ["online"],
    slots: ["Today 20:00", "Tomorrow 15:00"],
    why: "Deploys and secures systems in the cloud",
  },
  {
    id: "e10",
    name: "Salma Dana",
    title: "Content & brand strategy",
    skills: ["content", "marketing", "design"],
    rating: 4.6,
    n: 22,
    rate: 20,
    modes: ["space", "online"],
    spaceId: "s1",
    slots: ["Today 16:00", "Tomorrow 12:00"],
    why: "Builds content plans that attract the right customers",
  },
  {
    id: "e11",
    name: "Hadi Al‑Azzam",
    title: "E‑commerce growth",
    skills: ["ecommerce", "marketing", "strategy"],
    rating: 4.9,
    n: 52,
    rate: 35,
    modes: ["inperson", "online"],
    slots: ["Tomorrow 09:00", "Tomorrow 16:00"],
    why: "Led the growth of several stores from launch to steady revenue",
  },
  {
    id: "e12",
    name: "Maha Al‑Rifai",
    title: "Small business growth advisor",
    skills: ["strategy", "ecommerce"],
    rating: 4.7,
    n: 27,
    rate: 25,
    modes: ["space", "online"],
    spaceId: "s2",
    slots: ["Today 17:00", "Tomorrow 11:00"],
    why: "Helps small businesses put together a clear growth plan",
  },
];

NX.AMENITIES = AMENITIES;
NX.SERVICES = SERVICES;
NX.MODES = MODES;
NX.NEEDS = NEEDS;
NX.EXPERTS = EXPERTS;

/* NEXUS Pass — loyalty rules, kept in ONE place. These are defaults, not business decisions:
   - pointsPerJod: points earned per 1 JOD of the BASE price (commission and priced services do not earn).
   - Points are awarded once, only when a booking/session is completed AND paid; cancelled, declined, refunded,
     pending or unpaid items earn nothing, and points already earned are reversed once if the item is later cancelled/refunded.
   - Points do not expire (the platform has no expiry support). There is no points-to-JOD conversion: rewards have their own point cost. */
NX.PASS = { rules: { pointsPerJod: 10, expireDays: 0 } };
