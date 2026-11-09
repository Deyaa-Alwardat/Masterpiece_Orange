-- NEXUS · SQL Server schema


CREATE DATABASE NEXUSDb;
GO
USE NEXUSDb;
GO

-- companies: A business account that books for its team and is billed by monthly invoice.
CREATE TABLE dbo.companies (
  id             INT           IDENTITY(1,1) NOT NULL,
  name           NVARCHAR(120) NOT NULL,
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
CREATE TABLE dbo.amenities (
  id    INT          IDENTITY(1,1) NOT NULL,
  code  VARCHAR(30)  NOT NULL,
  label NVARCHAR(60) NOT NULL,
  CONSTRAINT PK_amenities PRIMARY KEY (id),
  CONSTRAINT UQ_amenities_code UNIQUE (code)
);

-- services: Catalogue of add-on services and desk services (hospitality, display screen, Wi-Fi help, cleaning).
CREATE TABLE dbo.services (
  id   INT          IDENTITY(1,1) NOT NULL,
  code VARCHAR(30)  NOT NULL,
  name NVARCHAR(60) NOT NULL,
  kind NVARCHAR(15) NOT NULL DEFAULT 'addon',
  CONSTRAINT PK_services PRIMARY KEY (id),
  CONSTRAINT UQ_services_code UNIQUE (code),
  CONSTRAINT CK_services_kind CHECK (kind IN ('addon', 'desk_service'))
);

-- skills: Catalogue of skills an expert can list.
CREATE TABLE dbo.skills (
  id   INT          IDENTITY(1,1) NOT NULL,
  name NVARCHAR(60) NOT NULL,
  CONSTRAINT PK_skills PRIMARY KEY (id),
  CONSTRAINT UQ_skills_name UNIQUE (name)
);

-- settings: Platform settings as name/value pairs (commissions, cancellation hours, payment window).
CREATE TABLE dbo.settings (
  name       VARCHAR(50)   NOT NULL,
  value      NVARCHAR(200) NOT NULL,
  updated_at DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME(),
  CONSTRAINT PK_settings PRIMARY KEY (name)
);

-- users: Every person who signs in: members, experts, space owners, company admins and platform admins.
CREATE TABLE dbo.users (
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
  CONSTRAINT FK_users_company_id FOREIGN KEY (company_id) REFERENCES dbo.companies (id),
  CONSTRAINT CK_users_role CHECK (role IN ('user', 'expert', 'owner', 'company', 'admin')),
  CONSTRAINT CK_users_status CHECK (status IN ('active', 'pending', 'suspended'))
);

-- spaces: A coworking space listed by an owner.
CREATE TABLE dbo.spaces (
  id               INT           IDENTITY(1,1) NOT NULL,
  owner_id         INT           NOT NULL,
  name             NVARCHAR(120) NOT NULL,
  area             NVARCHAR(80)  NOT NULL,
  city             NVARCHAR(60)  NOT NULL,
  daily_price      DECIMAL(8,2)  NOT NULL,
  hourly_price     DECIMAL(8,2)  NOT NULL,
  instant_approval BIT           NOT NULL DEFAULT 0,
  rating_avg       DECIMAL(3,2)  NULL,
  description      NVARCHAR(500) NULL,
  status           NVARCHAR(20)  NOT NULL DEFAULT 'pending',
  created_at       DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME(),
  CONSTRAINT PK_spaces PRIMARY KEY (id),
  CONSTRAINT FK_spaces_owner_id FOREIGN KEY (owner_id) REFERENCES dbo.users (id),
  CONSTRAINT CK_spaces_daily_price_rule CHECK (daily_price >= 0),
  CONSTRAINT CK_spaces_hourly_price_rule CHECK (hourly_price >= 0),
  CONSTRAINT CK_spaces_status CHECK (status IN ('pending', 'active', 'paused', 'rejected'))
);

-- coupons: Discount codes, shared or issued to one user.
CREATE TABLE dbo.coupons (
  id             INT          IDENTITY(1,1) NOT NULL,
  user_id        INT          NULL,
  code           VARCHAR(30)  NOT NULL,
  title          NVARCHAR(80) NOT NULL,
  discount_type  NVARCHAR(10) NOT NULL,
  discount_value DECIMAL(8,2) NOT NULL,
  applies_to     NVARCHAR(15) NOT NULL DEFAULT 'any',
  expires_at     DATE         NULL,
  used_at        DATETIME2    NULL,
  CONSTRAINT PK_coupons PRIMARY KEY (id),
  CONSTRAINT UQ_coupons_code UNIQUE (code),
  CONSTRAINT FK_coupons_user_id FOREIGN KEY (user_id) REFERENCES dbo.users (id),
  CONSTRAINT CK_coupons_discount_type CHECK (discount_type IN ('percent', 'fixed')),
  CONSTRAINT CK_coupons_discount_value_rule CHECK (discount_value > 0),
  CONSTRAINT CK_coupons_applies_to CHECK (applies_to IN ('space', 'consultation', 'any'))
);

-- payouts: A request by a space owner or expert to withdraw earnings.
CREATE TABLE dbo.payouts (
  id           INT           IDENTITY(1,1) NOT NULL,
  user_id      INT           NOT NULL,
  amount       DECIMAL(10,2) NOT NULL,
  method       NVARCHAR(60)  NOT NULL,
  status       NVARCHAR(10)  NOT NULL DEFAULT 'requested',
  note         NVARCHAR(200) NULL,
  requested_at DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME(),
  resolved_at  DATETIME2     NULL,
  CONSTRAINT PK_payouts PRIMARY KEY (id),
  CONSTRAINT FK_payouts_user_id FOREIGN KEY (user_id) REFERENCES dbo.users (id),
  CONSTRAINT CK_payouts_amount_rule CHECK (amount > 0),
  CONSTRAINT CK_payouts_status CHECK (status IN ('requested', 'approved', 'paid', 'rejected'))
);

-- support_tickets: A question or problem sent to the NEXUS team.
CREATE TABLE dbo.support_tickets (
  id         INT            IDENTITY(1,1) NOT NULL,
  user_id    INT            NOT NULL,
  category   NVARCHAR(30)   NOT NULL,
  subject    NVARCHAR(150)  NOT NULL,
  message    NVARCHAR(2000) NOT NULL,
  status     NVARCHAR(10)   NOT NULL DEFAULT 'open',
  reply      NVARCHAR(2000) NULL,
  created_at DATETIME2      NOT NULL DEFAULT SYSUTCDATETIME(),
  CONSTRAINT PK_support_tickets PRIMARY KEY (id),
  CONSTRAINT FK_support_tickets_user_id FOREIGN KEY (user_id) REFERENCES dbo.users (id),
  CONSTRAINT CK_support_tickets_status CHECK (status IN ('open', 'answered', 'closed'))
);

-- audit_log: Append-only trail of important actions (approvals, status changes).
CREATE TABLE dbo.audit_log (
  id         INT           IDENTITY(1,1) NOT NULL,
  actor_id   INT           NULL,
  action     NVARCHAR(80)  NOT NULL,
  detail     NVARCHAR(300) NULL,
  created_at DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME(),
  CONSTRAINT PK_audit_log PRIMARY KEY (id),
  CONSTRAINT FK_audit_log_actor_id FOREIGN KEY (actor_id) REFERENCES dbo.users (id)
);

-- space_amenities: Which amenities each space offers (many-to-many).
CREATE TABLE dbo.space_amenities (
  space_id   INT NOT NULL,
  amenity_id INT NOT NULL,
  CONSTRAINT PK_space_amenities PRIMARY KEY (space_id, amenity_id),
  CONSTRAINT FK_space_amenities_space_id FOREIGN KEY (space_id) REFERENCES dbo.spaces (id) ON DELETE CASCADE,
  CONSTRAINT FK_space_amenities_amenity_id FOREIGN KEY (amenity_id) REFERENCES dbo.amenities (id) ON DELETE CASCADE
);

-- units: A bookable desk, private room or team room inside a space.
CREATE TABLE dbo.units (
  id        INT          IDENTITY(1,1) NOT NULL,
  space_id  INT          NOT NULL,
  code      VARCHAR(10)  NOT NULL,
  unit_type NVARCHAR(10) NOT NULL DEFAULT 'desk',
  zone      NVARCHAR(10) NULL,
  capacity  INT          NOT NULL DEFAULT 1,
  CONSTRAINT PK_units PRIMARY KEY (id),
  CONSTRAINT UQ_units_space_id_code UNIQUE (space_id, code),
  CONSTRAINT FK_units_space_id FOREIGN KEY (space_id) REFERENCES dbo.spaces (id) ON DELETE CASCADE,
  CONSTRAINT CK_units_unit_type CHECK (unit_type IN ('desk', 'private', 'team')),
  CONSTRAINT CK_units_zone CHECK (zone IN ('quiet', 'social')),
  CONSTRAINT CK_units_capacity_rule CHECK (capacity >= 1)
);

-- space_services: Price a space charges for each service it sells.
CREATE TABLE dbo.space_services (
  space_id   INT          NOT NULL,
  service_id INT          NOT NULL,
  price      DECIMAL(6,2) NOT NULL DEFAULT 0,
  CONSTRAINT PK_space_services PRIMARY KEY (space_id, service_id),
  CONSTRAINT FK_space_services_space_id FOREIGN KEY (space_id) REFERENCES dbo.spaces (id) ON DELETE CASCADE,
  CONSTRAINT FK_space_services_service_id FOREIGN KEY (service_id) REFERENCES dbo.services (id) ON DELETE CASCADE,
  CONSTRAINT CK_space_services_price_rule CHECK (price >= 0)
);

-- experts: The expert profile of a user who sells paid sessions.
CREATE TABLE dbo.experts (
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
  CONSTRAINT FK_experts_user_id FOREIGN KEY (user_id) REFERENCES dbo.users (id),
  CONSTRAINT FK_experts_home_space_id FOREIGN KEY (home_space_id) REFERENCES dbo.spaces (id),
  CONSTRAINT CK_experts_hourly_rate_rule CHECK (hourly_rate >= 0),
  CONSTRAINT CK_experts_status CHECK (status IN ('pending', 'approved', 'suspended'))
);

-- bookings: A request to reserve desks or rooms. It is approved by the owner first, then paid by the member.
CREATE TABLE dbo.bookings (
  id               INT           IDENTITY(1,1) NOT NULL,
  user_id          INT           NOT NULL,
  company_id       INT           NULL,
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
  CONSTRAINT FK_bookings_user_id FOREIGN KEY (user_id) REFERENCES dbo.users (id),
  CONSTRAINT FK_bookings_company_id FOREIGN KEY (company_id) REFERENCES dbo.companies (id),
  CONSTRAINT FK_bookings_space_id FOREIGN KEY (space_id) REFERENCES dbo.spaces (id),
  CONSTRAINT CK_bookings_duration_type CHECK (duration_type IN ('daily', 'hourly')),
  CONSTRAINT CK_bookings_status CHECK (status IN ('pending', 'approved', 'confirmed', 'completed', 'cancelled')),
  CONSTRAINT CK_bookings_base_fee_rule CHECK (base_fee >= 0),
  CONSTRAINT CK_bookings_service_fee_rule CHECK (service_fee >= 0),
  CONSTRAINT CK_bookings_addons_fee_rule CHECK (addons_fee >= 0),
  CONSTRAINT CK_bookings_total_fee_rule CHECK (total_fee >= 0),
  CONSTRAINT CK_bookings_payment_status CHECK (payment_status IN ('unpaid', 'paid', 'invoiced', 'refunded')),
  CONSTRAINT CK_bookings_payment_method CHECK (payment_method IN ('wallet', 'invoice')),
  CONSTRAINT CK_bookings_end_after_start CHECK (end_time IS NULL OR end_time > start_time)
);

-- threads: A conversation between two or more people, optionally about a space.
CREATE TABLE dbo.threads (
  id         INT           IDENTITY(1,1) NOT NULL,
  space_id   INT           NULL,
  subject    NVARCHAR(150) NOT NULL,
  created_at DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME(),
  CONSTRAINT PK_threads PRIMARY KEY (id),
  CONSTRAINT FK_threads_space_id FOREIGN KEY (space_id) REFERENCES dbo.spaces (id)
);

-- favorite_spaces: Spaces a user has saved.
CREATE TABLE dbo.favorite_spaces (
  user_id  INT       NOT NULL,
  space_id INT       NOT NULL,
  saved_at DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
  CONSTRAINT PK_favorite_spaces PRIMARY KEY (user_id, space_id),
  CONSTRAINT FK_favorite_spaces_user_id FOREIGN KEY (user_id) REFERENCES dbo.users (id) ON DELETE CASCADE,
  CONSTRAINT FK_favorite_spaces_space_id FOREIGN KEY (space_id) REFERENCES dbo.spaces (id) ON DELETE CASCADE
);

-- expert_skills: Which skills each expert has (many-to-many).
CREATE TABLE dbo.expert_skills (
  expert_id INT NOT NULL,
  skill_id  INT NOT NULL,
  CONSTRAINT PK_expert_skills PRIMARY KEY (expert_id, skill_id),
  CONSTRAINT FK_expert_skills_expert_id FOREIGN KEY (expert_id) REFERENCES dbo.experts (id) ON DELETE CASCADE,
  CONSTRAINT FK_expert_skills_skill_id FOREIGN KEY (skill_id) REFERENCES dbo.skills (id) ON DELETE CASCADE
);

-- expert_availability: Weekly time windows when an expert accepts sessions, and where.
CREATE TABLE dbo.expert_availability (
  id         INT          IDENTITY(1,1) NOT NULL,
  expert_id  INT          NOT NULL,
  space_id   INT          NULL,
  weekday    TINYINT      NOT NULL,
  start_time TIME         NOT NULL,
  end_time   TIME         NOT NULL,
  mode       NVARCHAR(10) NOT NULL DEFAULT 'space',
  CONSTRAINT PK_expert_availability PRIMARY KEY (id),
  CONSTRAINT FK_expert_availability_expert_id FOREIGN KEY (expert_id) REFERENCES dbo.experts (id) ON DELETE CASCADE,
  CONSTRAINT FK_expert_availability_space_id FOREIGN KEY (space_id) REFERENCES dbo.spaces (id),
  CONSTRAINT CK_expert_availability_weekday_rule CHECK (weekday BETWEEN 0 AND 6),
  CONSTRAINT CK_expert_availability_mode CHECK (mode IN ('space', 'online')),
  CONSTRAINT CK_expert_availability_end_after_start CHECK (end_time > start_time)
);

-- booking_units: The desks or rooms reserved by a booking (many-to-many).
CREATE TABLE dbo.booking_units (
  booking_id INT NOT NULL,
  unit_id    INT NOT NULL,
  CONSTRAINT PK_booking_units PRIMARY KEY (booking_id, unit_id),
  CONSTRAINT FK_booking_units_booking_id FOREIGN KEY (booking_id) REFERENCES dbo.bookings (id) ON DELETE CASCADE,
  CONSTRAINT FK_booking_units_unit_id FOREIGN KEY (unit_id) REFERENCES dbo.units (id)
);

-- booking_services: Add-on services chosen for a booking, with the price at that time.
CREATE TABLE dbo.booking_services (
  booking_id INT          NOT NULL,
  service_id INT          NOT NULL,
  price      DECIMAL(6,2) NOT NULL DEFAULT 0,
  CONSTRAINT PK_booking_services PRIMARY KEY (booking_id, service_id),
  CONSTRAINT FK_booking_services_booking_id FOREIGN KEY (booking_id) REFERENCES dbo.bookings (id) ON DELETE CASCADE,
  CONSTRAINT FK_booking_services_service_id FOREIGN KEY (service_id) REFERENCES dbo.services (id)
);

-- consultations: A paid session with an expert. Same lifecycle as a booking: request, approval, payment, session.
CREATE TABLE dbo.consultations (
  id                INT           IDENTITY(1,1) NOT NULL,
  user_id           INT           NOT NULL,
  company_id        INT           NULL,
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
  CONSTRAINT FK_consultations_user_id FOREIGN KEY (user_id) REFERENCES dbo.users (id),
  CONSTRAINT FK_consultations_company_id FOREIGN KEY (company_id) REFERENCES dbo.companies (id),
  CONSTRAINT FK_consultations_expert_id FOREIGN KEY (expert_id) REFERENCES dbo.experts (id),
  CONSTRAINT FK_consultations_space_id FOREIGN KEY (space_id) REFERENCES dbo.spaces (id),
  CONSTRAINT CK_consultations_mode CHECK (mode IN ('space', 'online')),
  CONSTRAINT CK_consultations_status CHECK (status IN ('requested', 'approved', 'confirmed', 'completed', 'declined', 'cancelled')),
  CONSTRAINT CK_consultations_base_fee_rule CHECK (base_fee >= 0),
  CONSTRAINT CK_consultations_total_fee_rule CHECK (total_fee >= 0),
  CONSTRAINT CK_consultations_payment_status CHECK (payment_status IN ('unpaid', 'paid', 'invoiced', 'refunded')),
  CONSTRAINT CK_consultations_payment_method CHECK (payment_method IN ('wallet', 'invoice'))
);

-- thread_participants: Who takes part in a thread and when they last read it (many-to-many).
CREATE TABLE dbo.thread_participants (
  thread_id    INT       NOT NULL,
  user_id      INT       NOT NULL,
  last_read_at DATETIME2 NULL,
  CONSTRAINT PK_thread_participants PRIMARY KEY (thread_id, user_id),
  CONSTRAINT FK_thread_participants_thread_id FOREIGN KEY (thread_id) REFERENCES dbo.threads (id) ON DELETE CASCADE,
  CONSTRAINT FK_thread_participants_user_id FOREIGN KEY (user_id) REFERENCES dbo.users (id)
);

-- messages: One message inside a thread.
CREATE TABLE dbo.messages (
  id        INT            IDENTITY(1,1) NOT NULL,
  thread_id INT            NOT NULL,
  sender_id INT            NOT NULL,
  body      NVARCHAR(2000) NOT NULL,
  sent_at   DATETIME2      NOT NULL DEFAULT SYSUTCDATETIME(),
  CONSTRAINT PK_messages PRIMARY KEY (id),
  CONSTRAINT FK_messages_thread_id FOREIGN KEY (thread_id) REFERENCES dbo.threads (id),
  CONSTRAINT FK_messages_sender_id FOREIGN KEY (sender_id) REFERENCES dbo.users (id)
);

-- favorite_experts: Experts a user has saved.
CREATE TABLE dbo.favorite_experts (
  user_id   INT       NOT NULL,
  expert_id INT       NOT NULL,
  saved_at  DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
  CONSTRAINT PK_favorite_experts PRIMARY KEY (user_id, expert_id),
  CONSTRAINT FK_favorite_experts_user_id FOREIGN KEY (user_id) REFERENCES dbo.users (id) ON DELETE CASCADE,
  CONSTRAINT FK_favorite_experts_expert_id FOREIGN KEY (expert_id) REFERENCES dbo.experts (id) ON DELETE CASCADE
);

-- service_requests: A member asks for a desk service (Wi-Fi help, cleaning) during a confirmed booking.
CREATE TABLE dbo.service_requests (
  id         INT           IDENTITY(1,1) NOT NULL,
  booking_id INT           NOT NULL,
  unit_id    INT           NOT NULL,
  service_id INT           NOT NULL,
  note       NVARCHAR(300) NULL,
  status     NVARCHAR(10)  NOT NULL DEFAULT 'open',
  created_at DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME(),
  CONSTRAINT PK_service_requests PRIMARY KEY (id),
  CONSTRAINT FK_service_requests_booking_id FOREIGN KEY (booking_id) REFERENCES dbo.bookings (id),
  CONSTRAINT FK_service_requests_unit_id FOREIGN KEY (unit_id) REFERENCES dbo.units (id),
  CONSTRAINT FK_service_requests_service_id FOREIGN KEY (service_id) REFERENCES dbo.services (id),
  CONSTRAINT CK_service_requests_status CHECK (status IN ('open', 'progress', 'done'))
);

-- wallet_transactions: Every movement of money in a user's wallet. The balance is the sum of the amounts.
CREATE TABLE dbo.wallet_transactions (
  id              INT           IDENTITY(1,1) NOT NULL,
  user_id         INT           NOT NULL,
  booking_id      INT           NULL,
  consultation_id INT           NULL,
  type            NVARCHAR(15)  NOT NULL,
  amount          DECIMAL(10,2) NOT NULL,
  description     NVARCHAR(200) NULL,
  created_at      DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME(),
  CONSTRAINT PK_wallet_transactions PRIMARY KEY NONCLUSTERED (id),
  CONSTRAINT FK_wallet_transactions_user_id FOREIGN KEY (user_id) REFERENCES dbo.users (id),
  CONSTRAINT FK_wallet_transactions_booking_id FOREIGN KEY (booking_id) REFERENCES dbo.bookings (id),
  CONSTRAINT FK_wallet_transactions_consultation_id FOREIGN KEY (consultation_id) REFERENCES dbo.consultations (id),
  CONSTRAINT CK_wallet_transactions_type CHECK (type IN ('topup', 'booking', 'consultation', 'refund', 'payout', 'adjustment'))
);
CREATE CLUSTERED INDEX CIX_wallet_transactions ON dbo.wallet_transactions (user_id, created_at);

-- reviews: A rating and comment for one booking or one session.
CREATE TABLE dbo.reviews (
  id              INT            IDENTITY(1,1) NOT NULL,
  author_id       INT            NOT NULL,
  booking_id      INT            NULL,
  consultation_id INT            NULL,
  rating          TINYINT        NOT NULL,
  tags            NVARCHAR(200)  NULL,
  comment         NVARCHAR(1000) NULL,
  created_at      DATETIME2      NOT NULL DEFAULT SYSUTCDATETIME(),
  CONSTRAINT PK_reviews PRIMARY KEY (id),
  CONSTRAINT FK_reviews_author_id FOREIGN KEY (author_id) REFERENCES dbo.users (id),
  CONSTRAINT FK_reviews_booking_id FOREIGN KEY (booking_id) REFERENCES dbo.bookings (id),
  CONSTRAINT FK_reviews_consultation_id FOREIGN KEY (consultation_id) REFERENCES dbo.consultations (id),
  CONSTRAINT CK_reviews_rating_rule CHECK (rating BETWEEN 1 AND 5),
  CONSTRAINT CK_reviews_one_target CHECK ((booking_id IS NULL AND consultation_id IS NOT NULL) OR (booking_id IS NOT NULL AND consultation_id IS NULL))
);

-- notifications: In-app notifications such as "approved, pay to confirm".
CREATE TABLE dbo.notifications (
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
  CONSTRAINT FK_notifications_user_id FOREIGN KEY (user_id) REFERENCES dbo.users (id) ON DELETE CASCADE,
  CONSTRAINT FK_notifications_booking_id FOREIGN KEY (booking_id) REFERENCES dbo.bookings (id),
  CONSTRAINT FK_notifications_consultation_id FOREIGN KEY (consultation_id) REFERENCES dbo.consultations (id),
  CONSTRAINT CK_notifications_type CHECK (type IN ('request', 'approved', 'declined', 'paid', 'cancelled', 'expired'))
);

GO

-- Unique values that may also be empty (one row may hold each value; any number may hold none)
CREATE UNIQUE NONCLUSTERED INDEX UQ_companies_tax_id ON dbo.companies (tax_id) WHERE tax_id IS NOT NULL;
CREATE UNIQUE NONCLUSTERED INDEX UQ_reviews_booking_id ON dbo.reviews (booking_id) WHERE booking_id IS NOT NULL;
CREATE UNIQUE NONCLUSTERED INDEX UQ_reviews_consultation_id ON dbo.reviews (consultation_id) WHERE consultation_id IS NOT NULL;

-- Indexes for the busiest searches
-- Finding which desks are taken on a day.
CREATE NONCLUSTERED INDEX IX_bookings_space_date ON dbo.bookings (space_id, booking_date)
  INCLUDE (status);

-- My bookings page, filtered by status.
CREATE NONCLUSTERED INDEX IX_bookings_user_status ON dbo.bookings (user_id, status);

-- The job that expires unpaid approved requests.
CREATE NONCLUSTERED INDEX IX_bookings_payby ON dbo.bookings (pay_by)
  WHERE status = 'approved';

-- Expert calendar.
CREATE NONCLUSTERED INDEX IX_consultations_expert_date ON dbo.consultations (expert_id, session_date);

-- The bell: unread first.
CREATE NONCLUSTERED INDEX IX_notifications_user_unread ON dbo.notifications (user_id, is_read, created_at);

-- Reading a conversation in order.
CREATE NONCLUSTERED INDEX IX_messages_thread_sent ON dbo.messages (thread_id, sent_at);

-- Browse active spaces by city.
CREATE NONCLUSTERED INDEX IX_spaces_city_status ON dbo.spaces (city, status);
