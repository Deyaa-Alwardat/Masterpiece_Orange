-- NEXUS database for SQL Server (38 tables). No data is inserted: the site fills the tables.
-- Run in SSMS: New Query, paste, F5. Sections are separated by GO.
-- Order: 1 database, 2 tables, 3 indexes, 4 functions + views, 5 procedures, 6 triggers, 7 example queries.

-- 1. Database
CREATE DATABASE NexusWorkspaceDb;
GO
USE NexusWorkspaceDb;
GO

-- 2. Tables (a parent table is always created before the tables that point to it)

-- companies: A business account that books for its team and is billed by monthly invoice.
CREATE TABLE companies (
  id             INT           IDENTITY(1,1) NOT NULL,
  name           NVARCHAR(120) NOT NULL,
  contact_email  VARCHAR(150)  NULL,
  industry       NVARCHAR(60)  NULL,
  size_range     NVARCHAR(20)  NULL,
  city           NVARCHAR(60)  NULL,
  tax_id         VARCHAR(30)   NULL,
  website        VARCHAR(150)  NULL,
  monthly_budget DECIMAL(10,2) NOT NULL DEFAULT 0,
  status         NVARCHAR(20)  NOT NULL DEFAULT 'pending',
  created_at     DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME(),
  CONSTRAINT PK_companies PRIMARY KEY (id),
  CONSTRAINT CK_companies_monthly_budget_rule CHECK (monthly_budget >= 0),
  CONSTRAINT CK_companies_status CHECK (status IN ('pending', 'approved', 'suspended'))
);

-- amenities: Catalogue of amenities a space can offer (Wi-Fi, coffee, parking).
CREATE TABLE amenities (
  id    INT          IDENTITY(1,1) NOT NULL,
  code  VARCHAR(30)  NOT NULL,
  label NVARCHAR(60) NOT NULL,
  CONSTRAINT PK_amenities PRIMARY KEY (id),
  CONSTRAINT UQ_amenities_code UNIQUE (code)
);

-- services: Catalogue of add-on services and desk services (hospitality, display screen, Wi-Fi help, cleaning).
CREATE TABLE services (
  id   INT          IDENTITY(1,1) NOT NULL,
  code VARCHAR(30)  NOT NULL,
  name NVARCHAR(60) NOT NULL,
  kind NVARCHAR(15) NOT NULL DEFAULT 'addon',
  CONSTRAINT PK_services PRIMARY KEY (id),
  CONSTRAINT UQ_services_code UNIQUE (code),
  CONSTRAINT CK_services_kind CHECK (kind IN ('addon', 'desk_service'))
);

-- skills: Catalogue of skills an expert can list.
CREATE TABLE skills (
  id   INT          IDENTITY(1,1) NOT NULL,
  name NVARCHAR(60) NOT NULL,
  CONSTRAINT PK_skills PRIMARY KEY (id),
  CONSTRAINT UQ_skills_name UNIQUE (name)
);

-- settings: Platform settings as name/value pairs (commissions, cancellation hours, payment window).
CREATE TABLE settings (
  name       VARCHAR(50)   NOT NULL,
  value      NVARCHAR(200) NOT NULL,
  updated_at DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME(),
  CONSTRAINT PK_settings PRIMARY KEY (name)
);

-- users: Every person who signs in: members, experts, space owners, company admins and platform admins.
CREATE TABLE users (
  id            INT           IDENTITY(1,1) NOT NULL,
  company_id    INT           NULL,
  name          NVARCHAR(100) NOT NULL,
  email         NVARCHAR(150) NOT NULL,
  password_hash VARCHAR(255)  NOT NULL,
  role          NVARCHAR(20)  NOT NULL DEFAULT 'user',
  phone         NVARCHAR(30)  NULL,
  city          NVARCHAR(60)  NULL,
  bio           NVARCHAR(500) NULL,
  status        NVARCHAR(20)  NOT NULL DEFAULT 'active',
  created_at    DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME(),
  CONSTRAINT PK_users PRIMARY KEY (id),
  CONSTRAINT UQ_users_email UNIQUE (email),
  CONSTRAINT FK_users_company_id FOREIGN KEY (company_id) REFERENCES companies (id),
  CONSTRAINT CK_users_role CHECK (role IN ('user', 'expert', 'owner', 'company', 'admin')),
  CONSTRAINT CK_users_status CHECK (status IN ('active', 'pending', 'suspended'))
);

-- company_members: The team of a company account: who it books for. A member may or may not have their own login.
CREATE TABLE company_members (
  id         INT           IDENTITY(1,1) NOT NULL,
  company_id INT           NOT NULL,
  user_id    INT           NULL,
  name       NVARCHAR(100) NOT NULL,
  email      VARCHAR(150)  NOT NULL,
  job_title  NVARCHAR(80)  NULL,
  is_admin   BIT           NOT NULL DEFAULT 0,
  CONSTRAINT PK_company_members PRIMARY KEY (id),
  CONSTRAINT UQ_company_members_company_id_email UNIQUE (company_id, email),
  CONSTRAINT FK_company_members_company_id FOREIGN KEY (company_id) REFERENCES companies (id) ON DELETE CASCADE,
  CONSTRAINT FK_company_members_user_id FOREIGN KEY (user_id) REFERENCES users (id)
);

-- user_preferences: Per-user settings: which notifications to send and the time zone (one row per user).
CREATE TABLE user_preferences (
  user_id             INT         NOT NULL,
  email_notifications BIT         NOT NULL DEFAULT 1,
  push_notifications  BIT         NOT NULL DEFAULT 0,
  booking_alerts      BIT         NOT NULL DEFAULT 1,
  marketing_emails    BIT         NOT NULL DEFAULT 0,
  time_zone           VARCHAR(40) NOT NULL DEFAULT 'Asia/Amman',
  CONSTRAINT PK_user_preferences PRIMARY KEY (user_id),
  CONSTRAINT FK_user_preferences_user_id FOREIGN KEY (user_id) REFERENCES users (id) ON DELETE CASCADE
);

-- spaces: A coworking space listed by an owner.
CREATE TABLE spaces (
  id               INT           IDENTITY(1,1) NOT NULL,
  owner_id         INT           NOT NULL,
  name             NVARCHAR(120) NOT NULL,
  area             NVARCHAR(80)  NOT NULL,
  city             NVARCHAR(60)  NOT NULL,
  daily_price      DECIMAL(8,2)  NOT NULL,
  hourly_price     DECIMAL(8,2)  NOT NULL,
  address          NVARCHAR(200) NULL,
  opening_hours    NVARCHAR(80)  NULL,
  instant_approval BIT           NOT NULL DEFAULT 0,
  rating_avg       DECIMAL(3,2)  NULL,
  description      NVARCHAR(500) NULL,
  status           NVARCHAR(20)  NOT NULL DEFAULT 'pending',
  created_at       DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME(),
  CONSTRAINT PK_spaces PRIMARY KEY (id),
  CONSTRAINT FK_spaces_owner_id FOREIGN KEY (owner_id) REFERENCES users (id),
  CONSTRAINT CK_spaces_daily_price_rule CHECK (daily_price >= 0),
  CONSTRAINT CK_spaces_hourly_price_rule CHECK (hourly_price >= 0),
  CONSTRAINT CK_spaces_status CHECK (status IN ('pending', 'active', 'paused', 'rejected'))
);

-- payouts: A request by a space owner or expert to withdraw earnings.
CREATE TABLE payouts (
  id           INT           IDENTITY(1,1) NOT NULL,
  user_id      INT           NOT NULL,
  amount       DECIMAL(10,2) NOT NULL,
  method       NVARCHAR(60)  NOT NULL,
  status       NVARCHAR(10)  NOT NULL DEFAULT 'requested',
  note         NVARCHAR(200) NULL,
  requested_at DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME(),
  resolved_at  DATETIME2     NULL,
  CONSTRAINT PK_payouts PRIMARY KEY (id),
  CONSTRAINT FK_payouts_user_id FOREIGN KEY (user_id) REFERENCES users (id),
  CONSTRAINT CK_payouts_amount_rule CHECK (amount > 0),
  CONSTRAINT CK_payouts_status CHECK (status IN ('requested', 'approved', 'paid', 'rejected'))
);

-- meetings: A video meeting a company schedules for its team (the invite room).
CREATE TABLE meetings (
  id               INT           IDENTITY(1,1) NOT NULL,
  company_id       INT           NOT NULL,
  created_by       INT           NOT NULL,
  title            NVARCHAR(90)  NOT NULL,
  meeting_date     DATE          NOT NULL,
  meeting_time     TIME          NOT NULL,
  duration_minutes INT           NOT NULL DEFAULT 30,
  agenda           NVARCHAR(300) NULL,
  status           NVARCHAR(10)  NOT NULL DEFAULT 'scheduled',
  created_at       DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME(),
  CONSTRAINT PK_meetings PRIMARY KEY (id),
  CONSTRAINT FK_meetings_company_id FOREIGN KEY (company_id) REFERENCES companies (id),
  CONSTRAINT FK_meetings_created_by FOREIGN KEY (created_by) REFERENCES users (id),
  CONSTRAINT CK_meetings_duration_minutes_rule CHECK (duration_minutes > 0),
  CONSTRAINT CK_meetings_status CHECK (status IN ('scheduled', 'cancelled', 'done'))
);

-- support_tickets: A question or problem sent to the NEXUS team.
CREATE TABLE support_tickets (
  id         INT            IDENTITY(1,1) NOT NULL,
  user_id    INT            NOT NULL,
  category   NVARCHAR(30)   NOT NULL,
  subject    NVARCHAR(150)  NOT NULL,
  message    NVARCHAR(2000) NOT NULL,
  status     NVARCHAR(10)   NOT NULL DEFAULT 'open',
  reply      NVARCHAR(2000) NULL,
  created_at DATETIME2      NOT NULL DEFAULT SYSUTCDATETIME(),
  CONSTRAINT PK_support_tickets PRIMARY KEY (id),
  CONSTRAINT FK_support_tickets_user_id FOREIGN KEY (user_id) REFERENCES users (id),
  CONSTRAINT CK_support_tickets_status CHECK (status IN ('open', 'answered', 'closed'))
);

-- audit_log: Append-only trail of important actions (approvals, status changes).
CREATE TABLE audit_log (
  id         INT           IDENTITY(1,1) NOT NULL,
  actor_id   INT           NULL,
  action     NVARCHAR(80)  NOT NULL,
  detail     NVARCHAR(300) NULL,
  created_at DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME(),
  CONSTRAINT PK_audit_log PRIMARY KEY (id),
  CONSTRAINT FK_audit_log_actor_id FOREIGN KEY (actor_id) REFERENCES users (id)
);

-- space_amenities: Which amenities each space offers (many-to-many).
CREATE TABLE space_amenities (
  space_id   INT NOT NULL,
  amenity_id INT NOT NULL,
  CONSTRAINT PK_space_amenities PRIMARY KEY (space_id, amenity_id),
  CONSTRAINT FK_space_amenities_space_id FOREIGN KEY (space_id) REFERENCES spaces (id) ON DELETE CASCADE,
  CONSTRAINT FK_space_amenities_amenity_id FOREIGN KEY (amenity_id) REFERENCES amenities (id) ON DELETE CASCADE
);

-- units: A bookable desk, private room or team room inside a space.
CREATE TABLE units (
  id           INT          IDENTITY(1,1) NOT NULL,
  space_id     INT          NOT NULL,
  code         VARCHAR(10)  NOT NULL,
  unit_type    NVARCHAR(10) NOT NULL DEFAULT 'desk',
  name         NVARCHAR(60) NULL,
  zone         NVARCHAR(10) NULL,
  capacity     INT          NOT NULL DEFAULT 1,
  daily_price  DECIMAL(8,2) NULL,
  hourly_price DECIMAL(8,2) NULL,
  is_blocked   BIT          NOT NULL DEFAULT 0,
  CONSTRAINT PK_units PRIMARY KEY (id),
  CONSTRAINT UQ_units_space_id_code UNIQUE (space_id, code),
  CONSTRAINT FK_units_space_id FOREIGN KEY (space_id) REFERENCES spaces (id) ON DELETE CASCADE,
  CONSTRAINT CK_units_unit_type CHECK (unit_type IN ('desk', 'private', 'team')),
  CONSTRAINT CK_units_zone CHECK (zone IN ('quiet', 'social')),
  CONSTRAINT CK_units_capacity_rule CHECK (capacity >= 1)
);

-- space_services: Price a space charges for each service it sells.
CREATE TABLE space_services (
  space_id   INT          NOT NULL,
  service_id INT          NOT NULL,
  price      DECIMAL(6,2) NOT NULL DEFAULT 0,
  CONSTRAINT PK_space_services PRIMARY KEY (space_id, service_id),
  CONSTRAINT FK_space_services_space_id FOREIGN KEY (space_id) REFERENCES spaces (id) ON DELETE CASCADE,
  CONSTRAINT FK_space_services_service_id FOREIGN KEY (service_id) REFERENCES services (id) ON DELETE CASCADE,
  CONSTRAINT CK_space_services_price_rule CHECK (price >= 0)
);

-- experts: The expert profile of a user who sells paid sessions.
CREATE TABLE experts (
  id             INT            IDENTITY(1,1) NOT NULL,
  user_id        INT            NOT NULL,
  home_space_id  INT            NULL,
  title          NVARCHAR(100)  NOT NULL,
  bio            NVARCHAR(1000) NULL,
  hourly_rate    DECIMAL(8,2)   NOT NULL,
  rating_avg     DECIMAL(3,2)   NULL,
  sessions_count INT            NOT NULL DEFAULT 0,
  status         NVARCHAR(20)   NOT NULL DEFAULT 'pending',
  CONSTRAINT PK_experts PRIMARY KEY (id),
  CONSTRAINT UQ_experts_user_id UNIQUE (user_id),
  CONSTRAINT FK_experts_user_id FOREIGN KEY (user_id) REFERENCES users (id),
  CONSTRAINT FK_experts_home_space_id FOREIGN KEY (home_space_id) REFERENCES spaces (id),
  CONSTRAINT CK_experts_hourly_rate_rule CHECK (hourly_rate >= 0),
  CONSTRAINT CK_experts_status CHECK (status IN ('pending', 'approved', 'suspended'))
);

-- offers: A discount campaign (public code, member-only, or a reward bought with points), set by NEXUS or by a space owner.
CREATE TABLE offers (
  id                     INT           IDENTITY(1,1) NOT NULL,
  space_id               INT           NULL,
  code                   VARCHAR(30)   NULL,
  title                  NVARCHAR(100) NOT NULL,
  description            NVARCHAR(300) NULL,
  audience               NVARCHAR(10)  NOT NULL DEFAULT 'public',
  discount_type          NVARCHAR(10)  NOT NULL,
  discount_value         DECIMAL(8,2)  NOT NULL,
  max_discount           DECIMAL(8,2)  NOT NULL DEFAULT 0,
  min_spend              DECIMAL(8,2)  NOT NULL DEFAULT 0,
  applies_to             NVARCHAR(15)  NOT NULL DEFAULT 'any',
  provider_type          NVARCHAR(10)  NOT NULL DEFAULT 'nexus',
  points_cost            INT           NULL,
  per_user_limit         INT           NOT NULL DEFAULT 1,
  total_limit            INT           NOT NULL DEFAULT 0,
  min_completed_bookings INT           NOT NULL DEFAULT 0,
  is_active              BIT           NOT NULL DEFAULT 1,
  expires_at             DATE          NULL,
  CONSTRAINT PK_offers PRIMARY KEY (id),
  CONSTRAINT FK_offers_space_id FOREIGN KEY (space_id) REFERENCES spaces (id),
  CONSTRAINT CK_offers_audience CHECK (audience IN ('public', 'member', 'reward')),
  CONSTRAINT CK_offers_discount_type CHECK (discount_type IN ('percent', 'fixed')),
  CONSTRAINT CK_offers_discount_value_rule CHECK (discount_value > 0),
  CONSTRAINT CK_offers_applies_to CHECK (applies_to IN ('space', 'consultation', 'any')),
  CONSTRAINT CK_offers_provider_type CHECK (provider_type IN ('nexus', 'owner'))
);

-- threads: A conversation between two or more people, optionally about a space.
CREATE TABLE threads (
  id         INT           IDENTITY(1,1) NOT NULL,
  space_id   INT           NULL,
  subject    NVARCHAR(150) NOT NULL,
  created_at DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME(),
  CONSTRAINT PK_threads PRIMARY KEY (id),
  CONSTRAINT FK_threads_space_id FOREIGN KEY (space_id) REFERENCES spaces (id)
);

-- favorite_spaces: Spaces a user has saved.
CREATE TABLE favorite_spaces (
  user_id  INT       NOT NULL,
  space_id INT       NOT NULL,
  saved_at DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
  CONSTRAINT PK_favorite_spaces PRIMARY KEY (user_id, space_id),
  CONSTRAINT FK_favorite_spaces_user_id FOREIGN KEY (user_id) REFERENCES users (id) ON DELETE CASCADE,
  CONSTRAINT FK_favorite_spaces_space_id FOREIGN KEY (space_id) REFERENCES spaces (id) ON DELETE CASCADE
);

-- meeting_attendees: Who is invited to a meeting (many-to-many with an email, so guests can be invited too).
CREATE TABLE meeting_attendees (
  meeting_id INT          NOT NULL,
  email      VARCHAR(150) NOT NULL,
  CONSTRAINT PK_meeting_attendees PRIMARY KEY (meeting_id, email),
  CONSTRAINT FK_meeting_attendees_meeting_id FOREIGN KEY (meeting_id) REFERENCES meetings (id) ON DELETE CASCADE
);

-- expert_skills: Which skills each expert has (many-to-many).
CREATE TABLE expert_skills (
  expert_id INT NOT NULL,
  skill_id  INT NOT NULL,
  CONSTRAINT PK_expert_skills PRIMARY KEY (expert_id, skill_id),
  CONSTRAINT FK_expert_skills_expert_id FOREIGN KEY (expert_id) REFERENCES experts (id) ON DELETE CASCADE,
  CONSTRAINT FK_expert_skills_skill_id FOREIGN KEY (skill_id) REFERENCES skills (id) ON DELETE CASCADE
);

-- expert_availability: Weekly time windows when an expert accepts sessions, and where.
CREATE TABLE expert_availability (
  id         INT          IDENTITY(1,1) NOT NULL,
  expert_id  INT          NOT NULL,
  space_id   INT          NULL,
  weekday    TINYINT      NOT NULL,
  start_time TIME         NOT NULL,
  end_time   TIME         NOT NULL,
  mode       NVARCHAR(10) NOT NULL DEFAULT 'space',
  CONSTRAINT PK_expert_availability PRIMARY KEY (id),
  CONSTRAINT FK_expert_availability_expert_id FOREIGN KEY (expert_id) REFERENCES experts (id) ON DELETE CASCADE,
  CONSTRAINT FK_expert_availability_space_id FOREIGN KEY (space_id) REFERENCES spaces (id),
  CONSTRAINT CK_expert_availability_weekday_rule CHECK (weekday BETWEEN 0 AND 6),
  CONSTRAINT CK_expert_availability_mode CHECK (mode IN ('space', 'online')),
  CONSTRAINT CK_expert_availability_end_after_start CHECK (end_time > start_time)
);

-- coupons: A coupon a member holds: a use of an offer, issued to one member (redeemed with points or claimed by code).
CREATE TABLE coupons (
  id         INT          IDENTITY(1,1) NOT NULL,
  user_id    INT          NOT NULL,
  offer_id   INT          NOT NULL,
  code       VARCHAR(30)  NOT NULL,
  status     NVARCHAR(10) NOT NULL DEFAULT 'unused',
  expires_at DATE         NULL,
  used_at    DATETIME2    NULL,
  created_at DATETIME2    NOT NULL DEFAULT SYSUTCDATETIME(),
  CONSTRAINT PK_coupons PRIMARY KEY (id),
  CONSTRAINT UQ_coupons_code UNIQUE (code),
  CONSTRAINT FK_coupons_user_id FOREIGN KEY (user_id) REFERENCES users (id),
  CONSTRAINT FK_coupons_offer_id FOREIGN KEY (offer_id) REFERENCES offers (id),
  CONSTRAINT CK_coupons_status CHECK (status IN ('unused', 'used', 'expired', 'void'))
);

-- thread_participants: Who takes part in a thread and when they last read it (many-to-many).
CREATE TABLE thread_participants (
  thread_id    INT       NOT NULL,
  user_id      INT       NOT NULL,
  last_read_at DATETIME2 NULL,
  CONSTRAINT PK_thread_participants PRIMARY KEY (thread_id, user_id),
  CONSTRAINT FK_thread_participants_thread_id FOREIGN KEY (thread_id) REFERENCES threads (id) ON DELETE CASCADE,
  CONSTRAINT FK_thread_participants_user_id FOREIGN KEY (user_id) REFERENCES users (id)
);

-- messages: One message inside a thread.
CREATE TABLE messages (
  id        INT            IDENTITY(1,1) NOT NULL,
  thread_id INT            NOT NULL,
  sender_id INT            NOT NULL,
  body      NVARCHAR(2000) NOT NULL,
  sent_at   DATETIME2      NOT NULL DEFAULT SYSUTCDATETIME(),
  CONSTRAINT PK_messages PRIMARY KEY (id),
  CONSTRAINT FK_messages_thread_id FOREIGN KEY (thread_id) REFERENCES threads (id),
  CONSTRAINT FK_messages_sender_id FOREIGN KEY (sender_id) REFERENCES users (id)
);

-- favorite_experts: Experts a user has saved.
CREATE TABLE favorite_experts (
  user_id   INT       NOT NULL,
  expert_id INT       NOT NULL,
  saved_at  DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
  CONSTRAINT PK_favorite_experts PRIMARY KEY (user_id, expert_id),
  CONSTRAINT FK_favorite_experts_user_id FOREIGN KEY (user_id) REFERENCES users (id) ON DELETE CASCADE,
  CONSTRAINT FK_favorite_experts_expert_id FOREIGN KEY (expert_id) REFERENCES experts (id) ON DELETE CASCADE
);

-- approval_requests: Something the NEXUS admin must approve: a new space, an expert profile, a company, or uploaded verification documents.
CREATE TABLE approval_requests (
  id           INT           IDENTITY(1,1) NOT NULL,
  submitted_by INT           NOT NULL,
  decided_by   INT           NULL,
  space_id     INT           NULL,
  expert_id    INT           NULL,
  company_id   INT           NULL,
  kind         NVARCHAR(15)  NOT NULL,
  doc_type     NVARCHAR(60)  NULL,
  status       NVARCHAR(10)  NOT NULL DEFAULT 'pending',
  note         NVARCHAR(300) NULL,
  submitted_at DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME(),
  decided_at   DATETIME2     NULL,
  CONSTRAINT PK_approval_requests PRIMARY KEY (id),
  CONSTRAINT FK_approval_requests_submitted_by FOREIGN KEY (submitted_by) REFERENCES users (id),
  CONSTRAINT FK_approval_requests_decided_by FOREIGN KEY (decided_by) REFERENCES users (id),
  CONSTRAINT FK_approval_requests_space_id FOREIGN KEY (space_id) REFERENCES spaces (id),
  CONSTRAINT FK_approval_requests_expert_id FOREIGN KEY (expert_id) REFERENCES experts (id),
  CONSTRAINT FK_approval_requests_company_id FOREIGN KEY (company_id) REFERENCES companies (id),
  CONSTRAINT CK_approval_requests_kind CHECK (kind IN ('space', 'expert', 'company', 'verification')),
  CONSTRAINT CK_approval_requests_status CHECK (status IN ('pending', 'approved', 'rejected')),
  CONSTRAINT CK_approval_requests_one_target CHECK ((CASE WHEN space_id IS NULL THEN 0 ELSE 1 END + CASE WHEN expert_id IS NULL THEN 0 ELSE 1 END + CASE WHEN company_id IS NULL THEN 0 ELSE 1 END) <= 1)
);

-- bookings: A request to reserve desks or rooms. It is approved by the owner first, then paid by the member.
CREATE TABLE bookings (
  id               INT           IDENTITY(1,1) NOT NULL,
  user_id          INT           NOT NULL,
  company_id       INT           NULL,
  booked_by        NVARCHAR(100) NULL,
  payer            NVARCHAR(10)  NOT NULL DEFAULT 'user',
  coupon_id        INT           NULL,
  discount_amount  DECIMAL(10,2) NOT NULL DEFAULT 0,
  space_id         INT           NOT NULL,
  booking_date     DATE          NOT NULL,
  duration_type    NVARCHAR(10)  NOT NULL DEFAULT 'daily',
  start_time       TIME          NULL,
  end_time         TIME          NULL,
  people           INT           NULL,
  status           NVARCHAR(15)  NOT NULL DEFAULT 'pending',
  base_fee         DECIMAL(10,2) NOT NULL,
  service_fee      DECIMAL(10,2) NOT NULL,
  addons_fee       DECIMAL(10,2) NOT NULL DEFAULT 0,
  total_fee        DECIMAL(10,2) NOT NULL,
  owner_commission DECIMAL(10,2) NOT NULL DEFAULT 0,
  payment_status   NVARCHAR(10)  NOT NULL DEFAULT 'unpaid',
  payment_method   NVARCHAR(10)  NULL,
  cancel_penalty   DECIMAL(10,2) NOT NULL DEFAULT 0,
  approved_at      DATETIME2     NULL,
  pay_by           DATETIME2     NULL,
  paid_at          DATETIME2     NULL,
  created_at       DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME(),
  CONSTRAINT PK_bookings PRIMARY KEY (id),
  CONSTRAINT FK_bookings_user_id FOREIGN KEY (user_id) REFERENCES users (id),
  CONSTRAINT FK_bookings_company_id FOREIGN KEY (company_id) REFERENCES companies (id),
  CONSTRAINT FK_bookings_space_id FOREIGN KEY (space_id) REFERENCES spaces (id),
  CONSTRAINT FK_bookings_coupon_id FOREIGN KEY (coupon_id) REFERENCES coupons (id),
  CONSTRAINT CK_bookings_payer CHECK (payer IN ('user', 'company')),
  CONSTRAINT CK_bookings_discount_amount_rule CHECK (discount_amount >= 0),
  CONSTRAINT CK_bookings_duration_type CHECK (duration_type IN ('daily', 'hourly')),
  CONSTRAINT CK_bookings_status CHECK (status IN ('pending', 'approved', 'confirmed', 'completed', 'cancelled')),
  CONSTRAINT CK_bookings_base_fee_rule CHECK (base_fee >= 0),
  CONSTRAINT CK_bookings_service_fee_rule CHECK (service_fee >= 0),
  CONSTRAINT CK_bookings_addons_fee_rule CHECK (addons_fee >= 0),
  CONSTRAINT CK_bookings_total_fee_rule CHECK (total_fee >= 0),
  CONSTRAINT CK_bookings_payment_status CHECK (payment_status IN ('unpaid', 'paid', 'invoiced', 'refunded')),
  CONSTRAINT CK_bookings_payment_method CHECK (payment_method IN ('wallet', 'invoice')),
  CONSTRAINT CK_bookings_end_after_start CHECK (end_time IS NULL OR end_time > start_time),
  CONSTRAINT CK_bookings_company_bills_by_invoice CHECK (company_id IS NULL OR payment_method IS NULL OR payment_method = 'invoice')
);

-- consultations: A paid session with an expert. Same lifecycle as a booking: request, approval, payment, session. A pending, approved or confirmed session holds its time slot.
CREATE TABLE consultations (
  id                INT           IDENTITY(1,1) NOT NULL,
  user_id           INT           NOT NULL,
  company_id        INT           NULL,
  booked_by         NVARCHAR(100) NULL,
  payer             NVARCHAR(10)  NOT NULL DEFAULT 'user',
  coupon_id         INT           NULL,
  discount_amount   DECIMAL(10,2) NOT NULL DEFAULT 0,
  expert_id         INT           NOT NULL,
  space_id          INT           NULL,
  session_date      DATE          NOT NULL,
  session_time      TIME          NOT NULL,
  mode              NVARCHAR(10)  NOT NULL DEFAULT 'online',
  topic             NVARCHAR(300) NOT NULL,
  status            NVARCHAR(15)  NOT NULL DEFAULT 'requested',
  base_fee          DECIMAL(10,2) NOT NULL,
  service_fee       DECIMAL(10,2) NOT NULL DEFAULT 0,
  expert_commission DECIMAL(10,2) NOT NULL DEFAULT 0,
  total_fee         DECIMAL(10,2) NOT NULL,
  payment_status    NVARCHAR(10)  NOT NULL DEFAULT 'unpaid',
  payment_method    NVARCHAR(10)  NULL,
  approved_at       DATETIME2     NULL,
  pay_by            DATETIME2     NULL,
  paid_at           DATETIME2     NULL,
  created_at        DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME(),
  CONSTRAINT PK_consultations PRIMARY KEY (id),
  CONSTRAINT FK_consultations_user_id FOREIGN KEY (user_id) REFERENCES users (id),
  CONSTRAINT FK_consultations_company_id FOREIGN KEY (company_id) REFERENCES companies (id),
  CONSTRAINT FK_consultations_expert_id FOREIGN KEY (expert_id) REFERENCES experts (id),
  CONSTRAINT FK_consultations_space_id FOREIGN KEY (space_id) REFERENCES spaces (id),
  CONSTRAINT FK_consultations_coupon_id FOREIGN KEY (coupon_id) REFERENCES coupons (id),
  CONSTRAINT CK_consultations_payer CHECK (payer IN ('user', 'company')),
  CONSTRAINT CK_consultations_discount_amount_rule CHECK (discount_amount >= 0),
  CONSTRAINT CK_consultations_mode CHECK (mode IN ('space', 'online')),
  CONSTRAINT CK_consultations_status CHECK (status IN ('requested', 'approved', 'confirmed', 'completed', 'declined', 'cancelled')),
  CONSTRAINT CK_consultations_base_fee_rule CHECK (base_fee >= 0),
  CONSTRAINT CK_consultations_total_fee_rule CHECK (total_fee >= 0),
  CONSTRAINT CK_consultations_payment_status CHECK (payment_status IN ('unpaid', 'paid', 'invoiced', 'refunded')),
  CONSTRAINT CK_consultations_payment_method CHECK (payment_method IN ('wallet', 'invoice')),
  CONSTRAINT CK_consultations_company_bills_by_invoice CHECK (company_id IS NULL OR payment_method IS NULL OR payment_method = 'invoice')
);

-- approval_documents: The files uploaded with an approval request (ID, deed, certificate, commercial registration).
CREATE TABLE approval_documents (
  id          INT          IDENTITY(1,1) NOT NULL,
  approval_id INT          NOT NULL,
  file_name   NVARCHAR(80) NOT NULL,
  mime_type   VARCHAR(60)  NULL,
  size_bytes  INT          NULL,
  storage_url VARCHAR(300) NULL,
  CONSTRAINT PK_approval_documents PRIMARY KEY (id),
  CONSTRAINT FK_approval_documents_approval_id FOREIGN KEY (approval_id) REFERENCES approval_requests (id) ON DELETE CASCADE
);

-- booking_units: The desks or rooms reserved by a booking (many-to-many).
CREATE TABLE booking_units (
  booking_id INT NOT NULL,
  unit_id    INT NOT NULL,
  CONSTRAINT PK_booking_units PRIMARY KEY (booking_id, unit_id),
  CONSTRAINT FK_booking_units_booking_id FOREIGN KEY (booking_id) REFERENCES bookings (id) ON DELETE CASCADE,
  CONSTRAINT FK_booking_units_unit_id FOREIGN KEY (unit_id) REFERENCES units (id)
);

-- booking_services: Add-on services chosen for a booking, with the price at that time.
CREATE TABLE booking_services (
  booking_id INT          NOT NULL,
  service_id INT          NOT NULL,
  price      DECIMAL(6,2) NOT NULL DEFAULT 0,
  CONSTRAINT PK_booking_services PRIMARY KEY (booking_id, service_id),
  CONSTRAINT FK_booking_services_booking_id FOREIGN KEY (booking_id) REFERENCES bookings (id) ON DELETE CASCADE,
  CONSTRAINT FK_booking_services_service_id FOREIGN KEY (service_id) REFERENCES services (id)
);

-- wallet_transactions: Every movement of money in a member's wallet. The balance is the sum of the amounts. Company accounts have no wallet: they are billed on the month-end invoice, so no row here belongs to a company user.
CREATE TABLE wallet_transactions (
  id              INT           IDENTITY(1,1) NOT NULL,
  user_id         INT           NOT NULL,
  booking_id      INT           NULL,
  consultation_id INT           NULL,
  type            NVARCHAR(15)  NOT NULL,
  amount          DECIMAL(10,2) NOT NULL,
  method          NVARCHAR(10)  NULL,
  description     NVARCHAR(200) NULL,
  created_at      DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME(),
  CONSTRAINT PK_wallet_transactions PRIMARY KEY NONCLUSTERED (id),
  CONSTRAINT FK_wallet_transactions_user_id FOREIGN KEY (user_id) REFERENCES users (id),
  CONSTRAINT FK_wallet_transactions_booking_id FOREIGN KEY (booking_id) REFERENCES bookings (id),
  CONSTRAINT FK_wallet_transactions_consultation_id FOREIGN KEY (consultation_id) REFERENCES consultations (id),
  CONSTRAINT CK_wallet_transactions_type CHECK (type IN ('topup', 'booking', 'consultation', 'refund', 'payout', 'adjustment')),
  CONSTRAINT CK_wallet_transactions_method CHECK (method IN ('wallet', 'transfer', 'card'))
);
CREATE CLUSTERED INDEX CIX_wallet_transactions ON wallet_transactions (user_id, created_at);

-- points_ledger: NEXUS points a member earns (10 per JOD spent) and spends on rewards. The balance is the sum of the points.
CREATE TABLE points_ledger (
  id              INT          IDENTITY(1,1) NOT NULL,
  user_id         INT          NOT NULL,
  booking_id      INT          NULL,
  consultation_id INT          NULL,
  offer_id        INT          NULL,
  points          INT          NOT NULL,
  reason          NVARCHAR(10) NOT NULL,
  created_at      DATETIME2    NOT NULL DEFAULT SYSUTCDATETIME(),
  CONSTRAINT PK_points_ledger PRIMARY KEY (id),
  CONSTRAINT FK_points_ledger_user_id FOREIGN KEY (user_id) REFERENCES users (id),
  CONSTRAINT FK_points_ledger_booking_id FOREIGN KEY (booking_id) REFERENCES bookings (id),
  CONSTRAINT FK_points_ledger_consultation_id FOREIGN KEY (consultation_id) REFERENCES consultations (id),
  CONSTRAINT FK_points_ledger_offer_id FOREIGN KEY (offer_id) REFERENCES offers (id),
  CONSTRAINT CK_points_ledger_reason CHECK (reason IN ('earn', 'redeem', 'expire', 'adjust'))
);

-- reviews: A rating and comment for one booking or one session.
CREATE TABLE reviews (
  id              INT            IDENTITY(1,1) NOT NULL,
  author_id       INT            NOT NULL,
  booking_id      INT            NULL,
  consultation_id INT            NULL,
  rating          TINYINT        NOT NULL,
  tags            NVARCHAR(200)  NULL,
  comment         NVARCHAR(1000) NULL,
  created_at      DATETIME2      NOT NULL DEFAULT SYSUTCDATETIME(),
  CONSTRAINT PK_reviews PRIMARY KEY (id),
  CONSTRAINT FK_reviews_author_id FOREIGN KEY (author_id) REFERENCES users (id),
  CONSTRAINT FK_reviews_booking_id FOREIGN KEY (booking_id) REFERENCES bookings (id),
  CONSTRAINT FK_reviews_consultation_id FOREIGN KEY (consultation_id) REFERENCES consultations (id),
  CONSTRAINT CK_reviews_rating_rule CHECK (rating BETWEEN 1 AND 5),
  CONSTRAINT CK_reviews_one_target CHECK ((booking_id IS NULL AND consultation_id IS NOT NULL) OR (booking_id IS NOT NULL AND consultation_id IS NULL))
);

-- notifications: In-app notifications such as "approved, pay to confirm".
CREATE TABLE notifications (
  id              INT           IDENTITY(1,1) NOT NULL,
  user_id         INT           NOT NULL,
  booking_id      INT           NULL,
  consultation_id INT           NULL,
  type            NVARCHAR(15)  NOT NULL,
  title           NVARCHAR(120) NOT NULL,
  body            NVARCHAR(400) NOT NULL,
  href            VARCHAR(200)  NULL,
  is_read         BIT           NOT NULL DEFAULT 0,
  created_at      DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME(),
  CONSTRAINT PK_notifications PRIMARY KEY (id),
  CONSTRAINT FK_notifications_user_id FOREIGN KEY (user_id) REFERENCES users (id) ON DELETE CASCADE,
  CONSTRAINT FK_notifications_booking_id FOREIGN KEY (booking_id) REFERENCES bookings (id),
  CONSTRAINT FK_notifications_consultation_id FOREIGN KEY (consultation_id) REFERENCES consultations (id),
  CONSTRAINT CK_notifications_type CHECK (type IN ('request', 'approved', 'declined', 'paid', 'cancelled', 'expired'))
);

-- service_requests: A member asks for a desk service (Wi-Fi help, cleaning) during a confirmed booking.
CREATE TABLE service_requests (
  id         INT           IDENTITY(1,1) NOT NULL,
  booking_id INT           NOT NULL,
  unit_id    INT           NOT NULL,
  service_id INT           NOT NULL,
  note       NVARCHAR(300) NULL,
  status     NVARCHAR(10)  NOT NULL DEFAULT 'open',
  created_at DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME(),
  CONSTRAINT PK_service_requests PRIMARY KEY (id),
  CONSTRAINT FK_service_requests_booking_id FOREIGN KEY (booking_id) REFERENCES bookings (id),
  CONSTRAINT FK_service_requests_unit_id FOREIGN KEY (unit_id) REFERENCES units (id),
  CONSTRAINT FK_service_requests_service_id FOREIGN KEY (service_id) REFERENCES services (id),
  CONSTRAINT CK_service_requests_status CHECK (status IN ('open', 'progress', 'done'))
);


GO

-- 3. Indexes (faster searches)
CREATE UNIQUE NONCLUSTERED INDEX UQ_companies_tax_id ON companies (tax_id) WHERE tax_id IS NOT NULL;
CREATE UNIQUE NONCLUSTERED INDEX UQ_offers_code ON offers (code) WHERE code IS NOT NULL;
CREATE UNIQUE NONCLUSTERED INDEX UQ_reviews_booking_id ON reviews (booking_id) WHERE booking_id IS NOT NULL;
CREATE UNIQUE NONCLUSTERED INDEX UQ_reviews_consultation_id ON reviews (consultation_id) WHERE consultation_id IS NOT NULL;
-- One session per expert time slot. A pending, approved or confirmed request holds the slot so nobody else can book it; declined or cancelled releases it.
CREATE UNIQUE NONCLUSTERED INDEX UX_consultations_expert_slot ON consultations (expert_id, session_date, session_time)
  WHERE status IN ('requested','approved','confirmed','completed');
-- A member's points balance and history.
CREATE NONCLUSTERED INDEX IX_points_user ON points_ledger (user_id, created_at);
-- The admin approvals queue.
CREATE NONCLUSTERED INDEX IX_approval_status ON approval_requests (status, submitted_at);
-- Finding which desks are taken on a day.
CREATE NONCLUSTERED INDEX IX_bookings_space_date ON bookings (space_id, booking_date)
  INCLUDE (status);
-- My bookings page, filtered by status.
CREATE NONCLUSTERED INDEX IX_bookings_user_status ON bookings (user_id, status);
-- The job that expires unpaid approved requests.
CREATE NONCLUSTERED INDEX IX_bookings_payby ON bookings (pay_by)
  WHERE status = 'approved';
-- Expert calendar.
CREATE NONCLUSTERED INDEX IX_consultations_expert_date ON consultations (expert_id, session_date);
-- The bell: unread first.
CREATE NONCLUSTERED INDEX IX_notifications_user_unread ON notifications (user_id, is_read, created_at);
-- Reading a conversation in order.
CREATE NONCLUSTERED INDEX IX_messages_thread_sent ON messages (thread_id, sent_at);
-- Browse active spaces by city.
CREATE NONCLUSTERED INDEX IX_spaces_city_status ON spaces (city, status);
GO
GO

-- 4. Functions and views
-- fn_wallet_balance: wallet balance = sum of the user's transactions.
-- fn_free_units: free desks/rooms of a space on a day.
CREATE FUNCTION fn_wallet_balance (@user_id INT)
RETURNS DECIMAL(10,2)
AS
BEGIN
  RETURN (SELECT COALESCE(SUM(amount), 0) FROM wallet_transactions WHERE user_id = @user_id);
END;
GO

CREATE FUNCTION fn_free_units (@space_id INT, @day DATE)
RETURNS TABLE
AS
RETURN (
  SELECT u.id, u.code, u.unit_type, u.zone
  FROM units u
  WHERE u.space_id = @space_id
    AND NOT EXISTS (
      SELECT 1
      FROM booking_units bu
      JOIN bookings b ON b.id = bu.booking_id
      WHERE bu.unit_id = u.id AND b.booking_date = @day
        AND b.status IN ('pending', 'approved', 'confirmed')
    )
);
GO

-- Views: vw_booking_details (booking with member and space names), vw_space_revenue (income per space)
CREATE VIEW vw_booking_details AS
SELECT b.id, b.booking_date, b.status, b.total_fee,
       u.name AS member, s.name AS space, s.city
FROM bookings b
JOIN users  u ON u.id = b.user_id
JOIN spaces s ON s.id = b.space_id;
GO

CREATE VIEW vw_space_revenue AS
SELECT s.id AS space_id, s.name,
       COUNT(b.id)                   AS paid_bookings,
       COALESCE(SUM(b.total_fee), 0) AS fees_total
FROM spaces s
LEFT JOIN bookings b ON b.space_id = s.id AND b.status IN ('confirmed', 'completed')
GROUP BY s.id, s.name;
GO
GO

-- 5. Stored procedures
-- Booking flow: request -> approve -> pay -> (cancel).
CREATE PROCEDURE usp_request_booking
  @user_id INT, @space_id INT, @unit_id INT, @day DATE, @base_fee DECIMAL(10,2)
AS
BEGIN
  SET NOCOUNT ON;
  BEGIN TRY
    BEGIN TRAN;
    IF NOT EXISTS (SELECT 1 FROM fn_free_units(@space_id, @day) WHERE id = @unit_id)
      THROW 50001, 'That desk is already taken for this day.', 1;

    DECLARE @instant BIT = (SELECT instant_approval FROM spaces WHERE id = @space_id);
    DECLARE @fee DECIMAL(10,2) = ROUND(@base_fee * 0.06, 2);   -- member service fee, 6%

    INSERT INTO bookings (user_id, space_id, booking_date, status, base_fee, service_fee, total_fee, approved_at, pay_by)
    VALUES (@user_id, @space_id, @day,
            CASE WHEN @instant = 1 THEN 'approved' ELSE 'pending' END,
            @base_fee, @fee, @base_fee + @fee,
            CASE WHEN @instant = 1 THEN SYSUTCDATETIME() END,
            CASE WHEN @instant = 1 THEN DATEADD(HOUR, 24, SYSUTCDATETIME()) END);

    DECLARE @booking_id INT = SCOPE_IDENTITY();
    INSERT INTO booking_units (booking_id, unit_id) VALUES (@booking_id, @unit_id);
    COMMIT;
    SELECT @booking_id AS booking_id;
  END TRY
  BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK;
    THROW;
  END CATCH
END;
GO

CREATE PROCEDURE usp_approve_booking @booking_id INT
AS
BEGIN
  SET NOCOUNT ON;
  UPDATE bookings
  SET status = 'approved', approved_at = SYSUTCDATETIME(),
      pay_by = DATEADD(HOUR, (SELECT CAST(value AS INT) FROM settings WHERE name = 'pay_hours'), SYSUTCDATETIME())
  WHERE id = @booking_id AND status = 'pending';
END;
GO

CREATE PROCEDURE usp_pay_booking @booking_id INT
AS
BEGIN
  SET NOCOUNT ON;
  BEGIN TRY
    BEGIN TRAN;
    DECLARE @user INT, @fee DECIMAL(10,2);
    SELECT @user = user_id, @fee = total_fee FROM bookings WHERE id = @booking_id AND status = 'approved';
    IF @user IS NULL THROW 50002, 'The owner has not approved this request.', 1;
    IF dbo.fn_wallet_balance(@user) < @fee THROW 50003, 'Not enough money in the wallet.', 1;

    INSERT INTO wallet_transactions (user_id, booking_id, type, amount, description)
    VALUES (@user, @booking_id, 'booking', -@fee, N'Booking fees');
    UPDATE bookings SET status = 'confirmed', payment_status = 'paid', payment_method = 'wallet', paid_at = SYSUTCDATETIME()
    WHERE id = @booking_id;
    COMMIT;
  END TRY
  BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK;
    THROW;
  END CATCH
END;
GO

CREATE PROCEDURE usp_cancel_booking @booking_id INT
AS
BEGIN
  SET NOCOUNT ON;
  BEGIN TRY
    BEGIN TRAN;
    DECLARE @user INT, @fee DECIMAL(10,2), @paid NVARCHAR(10), @day DATE;
    SELECT @user = user_id, @fee = total_fee, @paid = payment_status, @day = booking_date
    FROM bookings WHERE id = @booking_id AND status IN ('pending', 'approved', 'confirmed');
    IF @user IS NULL THROW 50004, 'This booking cannot be cancelled.', 1;

    DECLARE @hours INT = (SELECT CAST(value AS INT) FROM settings WHERE name = 'cancel_hours');
    DECLARE @late BIT = CASE WHEN DATEDIFF(HOUR, SYSUTCDATETIME(), CAST(@day AS DATETIME2)) < @hours THEN 1 ELSE 0 END;
    DECLARE @keep DECIMAL(10,2) = CASE WHEN @paid = 'paid' AND @late = 1 THEN ROUND(@fee * 0.5, 2) ELSE 0 END;

    IF @paid = 'paid'   -- nothing was charged before payment, so only paid bookings are refunded
      INSERT INTO wallet_transactions (user_id, booking_id, type, amount, description)
      VALUES (@user, @booking_id, 'refund', @fee - @keep, N'Cancellation refund');

    UPDATE bookings SET status = 'cancelled', cancel_penalty = @keep,
           payment_status = CASE WHEN @paid = 'paid' THEN 'refunded' ELSE payment_status END
    WHERE id = @booking_id;
    COMMIT;
  END TRY
  BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK;
    THROW;
  END CATCH
END;
GO

-- Everyday site actions: register, login, profile, wallet, expert sessions, reviews, messages, notifications, favorites, support
GO
-- Sign up: save a new account. @password_hash is the already-hashed password.
CREATE PROCEDURE usp_register_user
  @name NVARCHAR(100), @email VARCHAR(150), @password_hash VARCHAR(255), @role NVARCHAR(10) = 'user'
AS
BEGIN
  SET NOCOUNT ON;
  IF EXISTS (SELECT 1 FROM users WHERE email = @email)
    THROW 50010, 'This email is already registered.', 1;

  INSERT INTO users (name, email, password_hash, role)
  VALUES (@name, @email, @password_hash, @role);

  DECLARE @user_id INT = SCOPE_IDENTITY();
  INSERT INTO user_preferences (user_id) VALUES (@user_id);   -- default settings
  SELECT @user_id AS user_id;
END;
GO

-- Log in: look the account up by email. The caller compares the password hash.
CREATE PROCEDURE usp_get_user_for_login @email VARCHAR(150)
AS
BEGIN
  SET NOCOUNT ON;
  SELECT id, name, email, password_hash, role, status, company_id
  FROM users
  WHERE email = @email;
END;
GO

-- Edit profile
CREATE PROCEDURE usp_update_profile
  @user_id INT, @name NVARCHAR(100), @phone VARCHAR(30) = NULL, @city NVARCHAR(60) = NULL, @bio NVARCHAR(500) = NULL
AS
BEGIN
  SET NOCOUNT ON;
  UPDATE users SET name = @name, phone = @phone, city = @city, bio = @bio WHERE id = @user_id;
END;
GO

-- Wallet top-up (members only: the trigger rejects company accounts)
CREATE PROCEDURE usp_top_up_wallet @user_id INT, @amount DECIMAL(10,2), @method NVARCHAR(10) = 'card'
AS
BEGIN
  SET NOCOUNT ON;
  IF @amount <= 0 THROW 50011, 'Amount must be more than zero.', 1;
  INSERT INTO wallet_transactions (user_id, type, amount, method, description)
  VALUES (@user_id, 'topup', @amount, @method, N'Wallet top-up');
  SELECT dbo.fn_wallet_balance(@user_id) AS balance;
END;
GO

-- Ask an expert for a session. The unique slot index stops a second request for the same time.
CREATE PROCEDURE usp_request_consultation
  @user_id INT, @expert_id INT, @session_date DATE, @session_time TIME, @topic NVARCHAR(300),
  @mode NVARCHAR(10) = 'online', @space_id INT = NULL
AS
BEGIN
  SET NOCOUNT ON;
  DECLARE @rate DECIMAL(8,2) = (SELECT hourly_rate FROM experts WHERE id = @expert_id);
  IF @rate IS NULL THROW 50012, 'Expert not found.', 1;
  DECLARE @service DECIMAL(10,2) = ROUND(@rate * 0.05, 2);          -- member service fee 5%
  DECLARE @commission DECIMAL(10,2) = ROUND(@rate * 0.10, 2);       -- expert commission 10%

  INSERT INTO consultations
    (user_id, expert_id, space_id, session_date, session_time, mode, topic, status,
     base_fee, service_fee, expert_commission, total_fee)
  VALUES
    (@user_id, @expert_id, @space_id, @session_date, @session_time, @mode, @topic, 'requested',
     @rate, @service, @commission, @rate + @service);
  SELECT SCOPE_IDENTITY() AS consultation_id;
END;
GO

-- The expert answers: approve or decline. Declined frees the time slot.
CREATE PROCEDURE usp_respond_consultation @consultation_id INT, @approve BIT
AS
BEGIN
  SET NOCOUNT ON;
  UPDATE consultations
  SET status  = CASE WHEN @approve = 1 THEN 'approved' ELSE 'declined' END,
      approved_at = CASE WHEN @approve = 1 THEN SYSUTCDATETIME() END,
      pay_by  = CASE WHEN @approve = 1 THEN DATEADD(HOUR, 24, SYSUTCDATETIME()) END
  WHERE id = @consultation_id AND status = 'requested';
END;
GO

-- The member pays for an approved session from the wallet
CREATE PROCEDURE usp_pay_consultation @consultation_id INT
AS
BEGIN
  SET NOCOUNT ON;
  BEGIN TRY
    BEGIN TRAN;
    DECLARE @user INT, @fee DECIMAL(10,2);
    SELECT @user = user_id, @fee = total_fee
    FROM consultations WHERE id = @consultation_id AND status = 'approved';
    IF @user IS NULL THROW 50013, 'The expert has not approved this request.', 1;
    IF dbo.fn_wallet_balance(@user) < @fee THROW 50014, 'Not enough money in the wallet.', 1;

    INSERT INTO wallet_transactions (user_id, consultation_id, type, amount, description)
    VALUES (@user, @consultation_id, 'consultation', -@fee, N'Session fees');
    UPDATE consultations
    SET status = 'confirmed', payment_status = 'paid', payment_method = 'wallet', paid_at = SYSUTCDATETIME()
    WHERE id = @consultation_id;
    COMMIT;
  END TRY
  BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK;
    THROW;
  END CATCH
END;
GO

-- Cancel a session: frees the time slot and refunds a paid one
CREATE PROCEDURE usp_cancel_consultation @consultation_id INT
AS
BEGIN
  SET NOCOUNT ON;
  BEGIN TRY
    BEGIN TRAN;
    DECLARE @user INT, @fee DECIMAL(10,2), @paid NVARCHAR(10);
    SELECT @user = user_id, @fee = total_fee, @paid = payment_status
    FROM consultations WHERE id = @consultation_id AND status IN ('requested','approved','confirmed');
    IF @user IS NULL THROW 50015, 'This session cannot be cancelled.', 1;

    IF @paid = 'paid'
      INSERT INTO wallet_transactions (user_id, consultation_id, type, amount, description)
      VALUES (@user, @consultation_id, 'refund', @fee, N'Session cancellation refund');

    UPDATE consultations
    SET status = 'cancelled', payment_status = CASE WHEN @paid = 'paid' THEN 'refunded' ELSE payment_status END
    WHERE id = @consultation_id;
    COMMIT;
  END TRY
  BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK;
    THROW;
  END CATCH
END;
GO

-- Write a review for a finished booking (the trigger updates the space rating)
CREATE PROCEDURE usp_add_review @author_id INT, @booking_id INT, @rating TINYINT, @comment NVARCHAR(1000) = NULL
AS
BEGIN
  SET NOCOUNT ON;
  INSERT INTO reviews (author_id, booking_id, rating, comment)
  VALUES (@author_id, @booking_id, @rating, @comment);
END;
GO

-- Start a conversation and add its two people
CREATE PROCEDURE usp_start_thread @from_user INT, @to_user INT, @subject NVARCHAR(150), @space_id INT = NULL
AS
BEGIN
  SET NOCOUNT ON;
  INSERT INTO threads (space_id, subject) VALUES (@space_id, @subject);
  DECLARE @thread_id INT = SCOPE_IDENTITY();
  INSERT INTO thread_participants (thread_id, user_id) VALUES (@thread_id, @from_user), (@thread_id, @to_user);
  SELECT @thread_id AS thread_id;
END;
GO

-- Send a message
CREATE PROCEDURE usp_send_message @thread_id INT, @sender_id INT, @body NVARCHAR(2000)
AS
BEGIN
  SET NOCOUNT ON;
  INSERT INTO messages (thread_id, sender_id, body) VALUES (@thread_id, @sender_id, @body);
END;
GO

-- Bell: unread notifications of a user, and mark one as read
CREATE PROCEDURE usp_get_unread_notifications @user_id INT
AS
BEGIN
  SET NOCOUNT ON;
  SELECT id, type, title, body, href, created_at
  FROM notifications WHERE user_id = @user_id AND is_read = 0
  ORDER BY created_at DESC;
END;
GO

CREATE PROCEDURE usp_mark_notification_read @notification_id INT
AS
BEGIN
  SET NOCOUNT ON;
  UPDATE notifications SET is_read = 1 WHERE id = @notification_id;
END;
GO

-- Heart button on a space: save it, or remove it if it is already saved
CREATE PROCEDURE usp_toggle_favorite_space @user_id INT, @space_id INT
AS
BEGIN
  SET NOCOUNT ON;
  IF EXISTS (SELECT 1 FROM favorite_spaces WHERE user_id = @user_id AND space_id = @space_id)
    DELETE FROM favorite_spaces WHERE user_id = @user_id AND space_id = @space_id;
  ELSE
    INSERT INTO favorite_spaces (user_id, space_id) VALUES (@user_id, @space_id);
END;
GO

-- Send a message to NEXUS support
CREATE PROCEDURE usp_create_support_ticket @user_id INT, @category NVARCHAR(30), @subject NVARCHAR(150), @message NVARCHAR(2000)
AS
BEGIN
  SET NOCOUNT ON;
  INSERT INTO support_tickets (user_id, category, subject, message) VALUES (@user_id, @category, @subject, @message);
END;
GO

-- 6. Triggers (run by themselves after INSERT/UPDATE)
-- trg_reviews_refresh_rating: updates the space rating after a review.
-- trg_wallet_members_only: company accounts cannot have wallet rows.
-- trg_bookings_audit: writes booking status changes to audit_log.
CREATE TRIGGER trg_reviews_refresh_rating
ON reviews AFTER INSERT
AS
BEGIN
  SET NOCOUNT ON;
  UPDATE s
  SET s.rating_avg = (
    SELECT CAST(AVG(CAST(r.rating AS DECIMAL(4,2))) AS DECIMAL(3,2))
    FROM reviews r JOIN bookings b2 ON b2.id = r.booking_id
    WHERE b2.space_id = s.id)
  FROM spaces s
  WHERE s.id IN (SELECT b.space_id FROM inserted i JOIN bookings b ON b.id = i.booking_id);
END;
GO

CREATE TRIGGER trg_wallet_members_only
ON wallet_transactions AFTER INSERT
AS
BEGIN
  SET NOCOUNT ON;
  IF EXISTS (SELECT 1 FROM inserted i JOIN users u ON u.id = i.user_id WHERE u.role = 'company')
  BEGIN
    RAISERROR(N'Company accounts have no wallet. They are billed on the month-end invoice.', 16, 1);
    ROLLBACK TRANSACTION;
  END
END;
GO

CREATE TRIGGER trg_bookings_audit
ON bookings AFTER UPDATE
AS
BEGIN
  SET NOCOUNT ON;
  IF NOT UPDATE(status) RETURN;
  INSERT INTO audit_log (actor_id, action, detail)
  SELECT NULL, N'Booking status changed',
         CONCAT(N'Booking ', i.id, N': ', d.status, N' -> ', i.status)
  FROM inserted i JOIN deleted d ON d.id = i.id
  WHERE i.status <> d.status;
END;
GO

-- 7. Example queries (all tables start empty, so results fill in as the site is used)

-- SELECT with filter and sort
SELECT id, name, city, daily_price FROM spaces WHERE status = 'active' AND daily_price <= 10 ORDER BY daily_price;

-- Aggregates
SELECT COUNT(*) AS bookings_total, SUM(total_fee) AS fees_total, AVG(total_fee) AS fee_average
FROM bookings WHERE status IN ('confirmed', 'completed');

-- INNER JOIN: only matching rows
SELECT u.name, b.id AS booking_id, b.total_fee
FROM users u INNER JOIN bookings b ON b.user_id = u.id;

-- LEFT JOIN: all users, even without bookings
SELECT u.name, b.id AS booking_id
FROM users u LEFT JOIN bookings b ON b.user_id = u.id;

-- Users who never booked
SELECT u.name FROM users u LEFT JOIN bookings b ON b.user_id = u.id WHERE b.id IS NULL;

-- RIGHT JOIN: all spaces, even without bookings
SELECT s.name AS space, b.id AS booking_id
FROM bookings b RIGHT JOIN spaces s ON s.id = b.space_id;

-- FULL JOIN: all companies and all users
SELECT c.name AS company, u.name AS member
FROM companies c FULL JOIN users u ON u.company_id = c.id;

-- One-to-many: bookings per space
SELECT s.name AS space, COUNT(b.id) AS bookings_count
FROM spaces s LEFT JOIN bookings b ON b.space_id = s.id GROUP BY s.name;

-- Many-to-many through booking_units: desks of each booking
SELECT b.id AS booking_id, u.code AS unit, s.name AS space
FROM bookings b
JOIN booking_units bu ON bu.booking_id = b.id
JOIN units u ON u.id = bu.unit_id
JOIN spaces s ON s.id = u.space_id;

-- GROUP BY + HAVING: members who spent more than 20
SELECT u.name, SUM(b.total_fee) AS spent
FROM bookings b JOIN users u ON u.id = b.user_id
WHERE b.status <> 'cancelled'
GROUP BY u.name
HAVING SUM(b.total_fee) > 20;

-- Subqueries
SELECT name FROM users WHERE id IN (SELECT user_id FROM bookings);
SELECT id, total_fee FROM bookings WHERE total_fee > (SELECT AVG(total_fee) FROM bookings);
SELECT name FROM spaces WHERE id NOT IN (SELECT space_id FROM bookings);

-- Using the views, functions and procedures
SELECT * FROM vw_booking_details WHERE status = 'confirmed';
SELECT * FROM vw_space_revenue ORDER BY fees_total DESC;
SELECT dbo.fn_wallet_balance(1) AS balance;
SELECT * FROM fn_free_units(1, '2026-11-12');
-- EXEC usp_approve_booking @booking_id = 1;
-- EXEC usp_pay_booking @booking_id = 1;
