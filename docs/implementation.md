# NEXUS implementation notes

Public frontend source files are consolidated under `wwwroot/`. Asset paths in these notes describe public URLs; edit their corresponding files inside `wwwroot`. The project overview and current startup instructions are in the root README.

## AI expert recommendations — local Ollama

The Experts page (`/pages/experts.html`) and member Expert matching (`/Users/Matching`) share `OllamaExpertMatcher`. A member describes a problem in Arabic or English. Ollama first extracts specialties without receiving profile text; the server requires specialty evidence in the published profile. Ollama assesses every relevant profile as direct, related or unsuitable for the particular task and learning level. It selects source keys, which the server resolves to exact public-profile excerpts; it does not invent evidence text. A missing/duplicate/unknown assessment is rejected. A vague request asks for clarification. Fewer than three results, including none, are valid.

Only approved experts with active expert accounts enter the comparison. The current public directory is bounded at 200 profiles. Batches of 8 bounded public-profile sources keep the model context limited. All assessed profiles enter deterministic ranking before the top three are selected. Optional governorate and hourly-budget filters on the member page remain hard limits. Returned IDs, duplicates, reason lengths and JSON structure are validated; profiles and price filters are checked again after inference. Private verification documents, passwords, account emails, database tools and payment tools are never provided to the model.

The existing `DayPlanner:Enabled` and `DayPlanner:Model` settings also configure expert matching. The Ollama endpoint is fixed to loopback, with redirects disabled. Both AI features share an inference gate. Expert matching has a 90-second deadline and three authenticated requests per account per minute. Offline, busy or invalid responses show an error; keyword results are not presented as AI. Browsing and booking work independently.

Successful matching stores an owned `AiQuery` with purpose `expert_ai` and the actual provider/model, plus ranked `AiRecommendation` rows. Score is zero because no confidence percentage is calculated. The UI displays rank, fit category, actual rating/review count, the model reason and optional profile evidence. Statements in the biography remain self-described rather than independently verified credentials. Recommendations never create bookings or debit wallets. The selected expert opens the existing session review, and the member decides.

### Expert ranking policy (specialty-evidence-v2)

ExpertRankingPolicy uses separate ordered factors: direct specialty fit before related fit; review reliability; actual completed sessions; lower hourly price; stable expert ID. Thus a generalist with a high rating cannot overtake a direct specialist. Within the same fit class, review reliability is (3.5 * 5 + average * distinctReviewerCount) / (5 + distinctReviewerCount). Five neutral prior observations reduce the impact of a single extreme review; no reviews is neutral, not zero. Repeated reviews from one account do not increase the independent-reviewer count.

Review statistics come from reviews authored by the session's booking member, on paid/refunded consultations that have ended and are confirmed/completed. Completed-session counts require ended, paid/refunded, completed consultations. Cancelled, unpaid, future and mismatched-author feedback does not influence ranking. Cached Expert.RatingAvg and Expert.SessionsCount are not used as ranking evidence. Specialty evidence, profile/account status and explicit price/location limits are rechecked after inference. New query metadata records the policy version and supporting excerpts. Saved searches from older methods remain accessible with a rerun notice; reading history never launches new model inference.

The model's specialty assessment is still an AI judgment based on published information, not a guarantee of competence or results. Prices and available times are checked by the existing session-review/booking flow; matching itself makes no reservation and transfers no funds.

## Plan my day — local Ollama

Members open **Plan my day** from their navigation or `/Users/Planner`. They can describe their requirements in Arabic/English or use the editable form directly. **Plan my day** calls the installed `gemma3:4b` model through the server's fixed loopback Ollama endpoint. No account, payment or database records are sent to the model. The model extracts criteria using [Ollama structured outputs](https://docs.ollama.com/capabilities/structured-outputs); it does not write SQL, pick database IDs or execute booking/payment actions. The server validates the response again. A single submission interprets the message and immediately searches verified options. Parsed criteria are shown as a short summary; precise fields remain optional. Enter sends the message, while Shift+Enter adds a line. A budget increase always requires an explicit member choice. The suggestion screen shows up to three visual cards using the workspace cover photo, capacity, expert name and complete total. An unpictured workspace renders a read-only 3D preview from its SQL units and saved floor positions. A compact request summary stays above results, while the composer is the primary entry surface. View plan opens a native dialog with a lazy-loaded 3D view, reasons, price breakdown and booking links. The protected detail GET also works as a normal page without JavaScript. Saved plans are checked for ownership, and prices/availability are checked again when details open. The request form collapses after searching and remains available under Refine your request. Forms update this screen using fetch; successful POSTs redirect to a member-owned saved-plan GET URL. Refresh therefore does not resubmit the form. Native form submissions use the same redirect if JavaScript is unavailable. The dialog supports Escape, close-button dismissal, focus return and disposal of its 3D renderer. The request-to-options illustration responds to submission and respects reduced-motion preferences.

Development settings enable `DayPlanner:Enabled` and set `DayPlanner:Model` to `gemma3:4b`. Ollama must be running on `127.0.0.1:11434` with this model installed. No cloud API key or model download is performed by the app. Cloud-tagged or remote-host models are not accepted. If local AI is offline, busy, invalid or times out after 45 seconds, the UI preserves the prompt and the planning form remains usable. The local inference semaphore prevents competing model requests; authenticated AI requests are rate-limited per account.

The planner reads approved active providers and the existing SQL availability/pricing services. It checks date/time, governorate, capacity, working style and the combined workspace + expert + service-fee budget. Nearby desk groups require the owner's saved normalized floor coordinates and a connected cluster within 4.2 m between neighbours; this is a planning approximation based on the submitted floor plan. Unmapped desks are never labelled adjacent. A single room is another way to keep a group together. Quiet-desk calls are scheduled outside the visit; calls from rooms/social desks can fit inside it. Expert sessions are online and must have a free one-hour slot on the selected date and relevant listed expertise.

Up to three workspace alternatives show selected units in the existing 3D renderer, an itinerary, complete fee breakdown and links into the established workspace/expert review flows. Planning never holds units, reserves an expert or takes payment. The two provider requests remain separate. Booking workflows recheck current eligibility, availability and prices. No extras or discounts are assumed. Results are not guaranteed to stay available, and the total budget is never silently relaxed.

Own-account history uses `ai_queries` (`day_plan_intent` / `day_plan`), with the actual provider/model recorded. Opening a saved search rebuilds recommendations against current SQL data; it does not replay stale availability. No new migration is required. `scripts/sql/view-day-planner-data.sql` provides a read-only inspection query. The first version is available in the member portal; company reservations continue through the company portal.

## Owner workspace setup

`/Owners/Inventory` guides owners through four saved steps: details/services, desks/rooms, cover/photos, and final review. New listings save as `draft`; saving details, units, images or layout does not submit an application. Editing a pending or published listing returns it to draft. Pending applications become `withdrawn` for history and can no longer be reviewed. Existing reservations and their agreed prices are preserved. Only the final protected submit action creates the admin application and notification, then returns the owner to My spaces. Submission requires an address, description, a bookable unit and a selected cover image. Floor plans are optional; an uploaded plan must have all units positioned before submission.

Unit counts represent the desired totals of desks, private rooms and meeting rooms (up to 200 combined). Saving unchanged totals does not create duplicates. Increasing a count adds only the difference; decreasing it requires confirmation and can remove only units with no booking or service history. The 3D inventory preview uses these saved units. Photos do not generate desks or rooms. Step 3 separates one required cover image (the workspace details header background), up to four additional photos, and one optional floor-plan image. Existing photos are retained; migration `AddWorkspaceCoverImage` selects the oldest existing workspace photo as its initial cover. Replacing a cover preserves the additional photos. An additional photo can also be promoted to cover.

Owners can set totals for desks, private rooms and meeting rooms (up to 200 total units per space). Codes are generated without collisions and blank unit prices inherit the workspace defaults. The original 3D view opens actual unit edit forms on click; the accessible list remains available. Step 3 has separate cover, additional-photo and optional floor-plan pickers. Owners can upload additional photos together (four additional photos plus one cover, 3 MB per file); every file is decoded/re-encoded before one atomic SQL save. Invalid files or capacity overflow save none of the batch. Next buttons name their destination, save pending unit counts before advancing, and keep selected images on the current step until saved or cleared. Unit dialogs use an accessible branded discard confirmation. Photo selections accumulate across chooser actions, support per-image removal before upload, and open in a full-size keyboard-accessible gallery. Saved photos use the same gallery; deletion still requires the owning account, CSRF, a current row version and confirmation. Owner inventory reuses the shared ticket-card style with separate Edit and Manage actions. Card accents follow the existing role palette (member cyan, owner mint, expert violet, company blue, administrator amber); public featured cards read their role hue from the server. All writes use active-owner ownership checks, row versions, rate limits, anti-forgery tokens and serializable transactions. Migration `AddWorkspaceDraftSetup` extends status check constraints only, without resetting records.

## Workspace floor plans

Owners can open **Space inventory → Photos & floor plan**, upload a JPG/PNG/WebP plan (up to 3 MB), then choose **Arrange on floor plan**. Add the actual inventory units first. Set the floor dimensions, place every desk/private room/team room by dragging or using percentage fields, preview in 3D, and save. Auto arrange is only a starting arrangement; it does not recognize walls or furniture in an image. The uploaded image is projected on the 3D floor, with inventory furniture at the saved positions. Arbitrary image walls are not automatically reconstructed in 3D.

Each space stores its own dimensions, image and unit coordinates in SQL. Home and the space details page read the same layout. Adding a unit leaves its location unset until the owner places it; other positions remain. Changing a unit type clears that unit's placement. Removing the floor-plan image clears its layout and coordinates without deleting inventory units. Spaces without a plan keep the existing automatic preview. Uploads and layout changes are saved as drafts. The owner sends the complete listing for admin review separately before public visibility.

The editor supports up to 200 inventory units, floor widths of 10–100 m and depths of 8–100 m. Server validation rejects overlaps, positions outside the floor, foreign units/images and stale edits. Saves require the active owning account, an anti-forgery token and current row versions. Layout saves do not change prices or reservations.

Migration `AddWorkspaceFloorPlans` adds nullable `units.plan_x` / `units.plan_y` and the `space_floor_plans` table. It preserves existing records. The application's existing startup migration flow applies it. In SSMS, select the database used by the running application, then execute `scripts/sql/view-floor-layout-data.sql` to inspect layout data without credentials or authentication tokens.

NEXUS is being moved from a static HTML/JavaScript prototype to an ASP.NET Core MVC application with SQL Server and Entity Framework Core Code First.

## Run in Visual Studio

1. Open `NEXUS_Masterpiece_Orange.csproj` in Visual Studio 2026 (version 18.0 or later) with the .NET 10 SDK installed.
2. Make sure the local SQL Server service is running. The configured server is `localhost` and the database is `NexusWorkspaceCodeFirstDb`. Open that database in SQL Server Management Studio to inspect the application's data.
3. Press **F5**. Pending EF Core migrations are applied during startup.

On a fresh database, configure the first admin without putting a password in the repository. In Visual Studio's Package Manager Console, run `dotnet user-secrets set --project NEXUS_Masterpiece_Orange.csproj "BootstrapAdmin:Email" "admin@example.com"` and set `BootstrapAdmin:Password` to a strong password of at least 12 characters. Optionally set `BootstrapAdmin:Name`. Restart the app; the admin account and its default preferences are created once.

### Password reset email (Gmail development setup)

The password-reset flow sends a single-use link that expires after two minutes. SMTP is configured once by the project owner; NEXUS users do not configure email settings. The MailKit sender supports implicit TLS on port 465 and requires STARTTLS on other SMTP ports. The development defaults point to Gmail on port 587; User Secrets override these defaults. Store the sender mailbox address and its Google App Password in .NET User Secrets (never in `appsettings*.json` or source control):

```powershell
dotnet user-secrets set --project NEXUS_Masterpiece_Orange.csproj "Smtp:UserName" "your-email@example.com"
dotnet user-secrets set --project NEXUS_Masterpiece_Orange.csproj "Smtp:FromAddress" "your-email@example.com"
dotnet user-secrets set --project NEXUS_Masterpiece_Orange.csproj "Smtp:Password" "YOUR_GOOGLE_APP_PASSWORD"
```

`Smtp:From` is also supported and takes priority over `Smtp:FromAddress`. `Smtp:Username` and `Smtp:UserName` are equivalent configuration keys. For a development-only SMTP inbox, explicitly set `Smtp:Mode=LocalInbox`, a loopback host, `Smtp:AllowInsecureLoopback=true`, and no credentials; this mode is rejected outside Development. Real SMTP always uses TLS with certificate validation and has a 30-second total delivery deadline.

For Gmail, the sender mailbox owner must enable 2-Step Verification and create an App Password for the app to authenticate to SMTP. This App Password is a credential for the platform's sender mailbox, not an action any NEXUS user takes. Restart the app after setting secrets. Then submit a reset request using an account email you can receive mail at and check Spam if it does not appear. For production, replace the local HTTPS `PublicBaseUrl` with the deployed HTTPS site URL and store SMTP credentials in the hosting provider's secret settings.

To use a different SQL Server, change `ConnectionStrings:NexusDatabase` in `appsettings.json` or override it with the `ConnectionStrings__NexusDatabase` environment variable. The old `NEXUS_Database.sql` creates a separate `NexusWorkspaceDb`; it is retained as a reviewed reference and is not run by this application's Code First migration.

## Backend status

### Workspace discovery and member reservations

`/Spaces/Spaces` lists SQL workspaces using the NEXUS public/member navigation, typography, Jordan map, dark/light themes and Arabic translations. `/Spaces/Spaces/Details?id=...` shows real units, availability, amenities and add-ons. The former `/pages/spaces.html` and `/pages/space.html` addresses redirect to these pages, preserving their query parameters. Search, governorate/type/zone/date filters, sorting and pagination run on SQL; inactive spaces and spaces with inactive owners are not public. No example workspaces or bookings are inserted.

Members choose units, a date, optional half-hour slots and extras, review the exact server-calculated price, then confirm. Daily bookings start at 09:00 Jordan time; hourly bookings remain within one day. Standard `HH:mm - HH:mm` opening hours are enforced for hourly slots. Other free-text opening hours are displayed as supplied and should be confirmed with the workspace. The booking window defaults to 30 days, member fee to 6%, owner commission to 8%, and payment window to 24 hours; existing SQL settings can override these within bounded ranges. Payment deadlines never exceed the booking start.

Both member POST actions require authentication, the `user` role, CSRF validation, limited request sizes and per-account rate limits. A protected review expires after five minutes and is bound to the member and security stamp. Prices, units, capacity, add-on eligibility, workspace status and availability are rechecked inside a serializable transaction. The additive `AddWorkspaceReservationIdempotency` migration adds a nullable request ID and unique filtered index to prevent duplicate bookings from repeated confirmation. Existing reservations and wallet entries are preserved. Personal bookings do not charge a linked employer.

Confirming creates an approved/unpaid reservation for instant approval, or a pending reservation for owner approval. It does not charge the wallet. The member continues on the existing `/Users/Bookings/Details` page to inspect status and pay after approval. Reserving and paying are separate explicit actions. Use `scripts/sql/view-workspace-reservations-data.sql` on `localhost` / `NexusWorkspaceCodeFirstDb` to check spaces, units, booked units, extras and payments. A workspace needs active owner/space statuses and actual unit records before a member can reserve it; empty SQL results are shown as empty states.

### Member reservations

`/Users/Bookings` renders the signed-in member's workspace bookings and expert sessions directly from SQL through MVC/Razor. The previous `/pages/user-bookings.html` URL redirects here. The page uses the same NEXUS navigation, fonts, dark/light themes and Arabic translations as the account pages. Search, period/status filters and pagination run on scoped SQL queries; CSV export uses the same filters, caps output at 500 rows and escapes spreadsheet formulas. Empty accounts see an empty state, with no sample reservations inserted.

Details, cancellation reviews and wallet-payment reviews check ownership on the server. Every write requires a CSRF token and a protected, account-bound confirmation valid for five minutes. SQL row versions on `bookings` and `consultations` reject changed reservations. Amounts, fees and ownership are recalculated or checked inside the workflow transaction; posted user IDs and prices are ignored. Concurrent/repeated requests cannot create a second successful debit or refund. Started bookings cannot be paid or cancelled by members. Full-day bookings use the existing 09:00 Jordan cancellation start time. Confirmations show the actual cancellation fee and wallet refund before submitting.

The existing `cancel_hours` setting defaults to 24: before that cutoff, paid cancellations receive a full wallet refund; later cancellations before the start retain 50%. Unpaid cancellation takes no wallet payment. Company invoice reservations remain visible but are managed by the company. A paid online session's meeting action checks ownership and opens only from 15 minutes before its start through its one-hour duration. The meeting code is not exported or exposed in booking lists.

Use `scripts/sql/view-member-bookings-data.sql` in SSMS on `localhost` to inspect reservations and payment/refund ledger entries. This page does not replace the separate workspace-creation or wallet-top-up workflows. The additive `AddReservationConcurrency` migration preserves existing bookings, sessions and wallet rows.

### Member browser notifications

The member settings page at `/Users/Settings` supports real Web Push using `Lib.Net.Http.WebPush`. Select **Enable notifications**, grant the browser's permission, then select **Send test**. Permission is always the user's choice. HTTPS is required; the browser and operating system must allow notifications. Closing a site tab is supported; delivery still depends on the browser's background service and device settings.

The server's stable P-256 VAPID credentials are stored under `WebPush:PublicKey`, `WebPush:PrivateKey`, and `WebPush:Subject` in User Secrets for local development. Only the public key is rendered in the page. Keep these credentials stable, and store them in hosting secrets when deploying. Persist and protect ASP.NET Data Protection keys across deployments, since they encrypt saved browser subscriptions. The browser uses the existing `/nexus-push-sw.js` service worker; it never caches pages or private account responses.

`browser_push_devices` records account-owned browser subscriptions; `browser_push_deliveries` records business-notification delivery attempts. The worker checks new, unread SQL notifications every five seconds, respects booking alerts, uses five bounded attempts for transient failures, and disables expired endpoints. New enrollment skips historical notifications. Lock-screen messages are generic; clicking opens the account-owned update inside the current settings design. Signing out revokes the current device; password/security-stamp changes invalidate old subscriptions. Preference saves do not enable push on another device. Test sends do not create business notifications.

Enrollment, revocation and test sends are authenticated MVC actions with CSRF checks, request limits and per-account rate limiting. Subscription URLs are restricted to supported push providers, redirects are disabled, and browser keys are validated. No SMTP credentials are used for browser push. `WebPush:AutomaticDelivery=false` pauses the background dispatcher for isolated tests or maintenance; it defaults to true. `WebPush:PollIntervalSeconds` defaults to 5 and accepts 1–3600 seconds.

Use `scripts/sql/view-browser-notifications-data.sql` to inspect device status and delivery receipts safely. Provider acceptance and operating-system display are distinct; use **Send test** on the actual device to confirm the visible notification.

- `Areas/Users`: registration, sign-in, sign-out, profile and notification-preference MVC pages. Public registration always creates a `user` role, saves default preferences in the same transaction and hashes passwords with ASP.NET Core's `PasswordHasher`.
- `Areas/Spaces`: active listing/search, owner-scoped management, and desk-service requests for units in paid bookings. Workspace listing search is rendered by MVC.
- `Areas/Payments`: transactional bookings, wallet ledger, transfer top-ups, subscriptions, company invoices, payment review and the loyalty pass. Bookings, owner review and subscriptions have server-rendered MVC pages. A background worker completes ended paid bookings and sessions and awards points once.
- `Areas/AI`: private request/result storage, rules-based matching, expert directory and application review, availability, and expert consultation workflows.
- `Areas/Common`: cross-feature favorites, reviews and support workflows. This backend folder avoids a case-insensitive Windows collision with the existing `shared` frontend folder.
- `Core/Entities`: all 38 tables from the SQL reference plus tables needed for AI history, subscriptions, company invoices and safe payment attempts.
- `Infrastructure/Configurations`: table-by-table column, relationship, constraint and index mappings, grouped by feature.
- `Infrastructure/Migrations`: additive Code First migrations. New features should add an entity/configuration and a migration rather than changing the original SQL script. Latest migrations: `AddLoyaltyOfferUsesAndPointIdempotency`, `AddOfferExpertTarget`, `AddPersistentMeetingRoomCodes` and `AddCancellationOutcomes`.
- `wwwroot`: contains the original NEXUS visual pages. Keep these screens in place as SQL-backed workflows are connected incrementally through the existing ASP.NET Core backend.

## Database review notes

The original SQL reference defines 38 tables plus indexes, functions, views, procedures and triggers. All 38 tables now have EF entities and feature-specific configurations, and additional tables cover AI history, payment attempts, subscription plans, company invoices and wallet transfer top-ups. The original SQL file remains a reference; do not run it against the Code First database because it creates the same base tables. SQL functions, views, procedures and triggers are represented by application queries and services rather than database-side program objects. A real card processor still needs provider credentials and an implementation of the payment gateway; member wallet payments and verified company bank transfers are supported. Company accounts use invoices and cannot receive wallet credit. Booking status changes are written to the audit log by the corresponding service.

To add a feature later, add its entities under `Core/Entities/<Feature>`, its EF configurations under `Infrastructure/Configurations/<Feature>`, expose the sets in `NexusDbContext`, then create and review a migration before running it. The migrations currently present are `InitialUsersAndSpaces`, `ExpandNexusSchema`, `AddAiPaymentsAndInvoices`, `AddWalletTopUps`, `AllowMultipleCompanyInvoicesPerPeriod`, `AddLoyaltyOfferUsesAndPointIdempotency`, `AddOfferExpertTarget`, `AddPersistentMeetingRoomCodes`, and `AddCancellationOutcomes`.

## MVC pages

- `/Users/Account/Register` and `/Users/Account/Login` — registration and sign-in forms.
- `/Users/Profile` — edit the signed-in member profile and notification preferences.
- `/Spaces/Spaces` — search active workspaces and begin a booking request.
- `/Payments/Bookings` — view bookings, pay from a member wallet, or cancel; `/Payments/Bookings/OwnerQueue` is restricted to workspace owners and administrators.
- `/Payments/Subscriptions` — view plans, subscribe through wallet or an approved company invoice, and set cancellation at period end.
- `/AI/Experts` and `/AI/Experts/Details/{id}` — browse approved profiles and availability; `/AI/Experts/Apply` lets a member submit or update an expert profile for review.
- `/Admin/Dashboard` — administrator-only activity and financial summary.

These pages are rendered by MVC controllers and Razor Views; form changes are handled by controller actions with anti-forgery validation. The database access stays in the existing feature services and EF Core Code First context. More workflows from the source project are still being moved to this page-and-form structure.

## Frontend language files

- `translations/ar.json` is the editable Arabic dictionary; `translations/ar-rules.js` contains translations for text that includes changing values.
- Run `node scripts/build-translations.js` after editing translations. It checks the dictionary and sample dynamic phrases, then updates both browser copies.
- `scripts/rtl/generate.js` regenerates the right-to-left CSS files. Run it with `node scripts/rtl/generate.js`; it uses built-in JavaScript modules only.
## Routes

- `/` — original NEXUS landing page
- `/Users/Account/Register` — create a member account
- `/Users/Account/Login` — sign in
- `/Spaces/Spaces` — list/search active spaces
- `/pages/...` — original NEXUS presentation and navigation. Connected account, settings, member booking and workspace URLs redirect to their SQL-backed MVC pages with the shared NEXUS design; other workflows retain their existing presentation.

Connect data incrementally, keeping the shared NEXUS colours, typography, themes and navigation. Some remaining frontend workflows still use demo browser data and have not yet been migrated; do not confuse those with the connected account, settings, member-booking and workspace pages.

The SQL-backed workflows require the configured SQL Server (`localhost` by default). The app logs a migration error and remains open if SQL Server is unavailable; connected pages show a service-unavailable message rather than substituting demo records.

On a fresh database, a one-time starter offer catalog is seeded after migrations. Later edits are stored in SQL and are not overwritten at startup. For migration commands, install the matching EF CLI with `dotnet tool install --global dotnet-ef --version 10.0.12`. The idempotent migration script can then be generated with `dotnet ef migrations script --idempotent`.

## Member wallet and educational payment simulation

- `/Users/Wallet` reads the signed-in member's balance, transactions and recent test payments from SQL. The old `/pages/user-wallet.html` address redirects here.
- `/Users/Wallet/AddFunds` offers Visa/Mastercard, Orange Money and CliQ **simulations**, not official provider integrations. Users select supplied test identities, never real card numbers, phone numbers, PINs or OTPs.
- An approved personal reservation can open test checkout from `/Users/Bookings/Details`. Funding and the existing wallet booking/session payment execute in a single serializable SQL transaction. If reservation verification fails, all funding changes roll back. The reservation's payment method remains `wallet`; the funding provider is recorded separately in `simulated_payments`.
- Start with an amount from 1 to 2,000 JOD (two decimals). For a reservation, the amount is loaded from SQL and reviewed on the checkout page. Each checkout expires after 10 minutes. The user can demonstrate success, decline, cancellation or timeout. Only a successful simulation creates one wallet credit. GET redirects never mark a payment successful.
- Anti-forgery tokens, active-member authorization, ownership filters, password security stamps, row-version checks, request idempotency and unique credit indexes protect the flow. Repeated confirmation returns the terminal result without a second credit.
- Enable only in Development with `Payments:SimulationEnabled=true` in `appsettings.Development.json`. It defaults to false and is always blocked outside Development. This is **not** provider sandbox settlement, PCI certification or production money handling. Do not migrate a demonstration database containing simulated balances into a real-money deployment.
- Migration: `AddSimulatedMemberPayments` creates only `simulated_payments` and its constraints/indexes. It does not seed wallet balances or users.
- SSMS: connect to `localhost`, choose `NexusWorkspaceCodeFirstDb`, and run `scripts/sql/view-simulated-payments-data.sql`. The final consistency query should return zero rows.

Main code is in `Areas/Payments/Services/SimulatedPaymentService.cs`, `Areas/Users/Controllers/WalletController.cs`, `Areas/Users/ViewModels/MemberWalletViewModels.cs` and `Areas/Users/Views/Wallet`. The service contains payment rules; MVC handles forms, sign-in, antiforgery and errors; Razor renders SQL data; JavaScript only mounts the shared NEXUS portal and prevents repeated submits. Original presentation files and the other account portals are retained.

## Member messages

`/Users/Messages` is the member's SQL-backed MVC inbox; `/pages/user-messages.html` redirects here. The member navbar uses the native route. No conversation data or drafts are written to local/session storage. The existing expert/owner/company inbox presentation is a separate migration task; their existing messaging service remains compatible with the shared SQL tables.

The inbox has account-scoped search, unread filtering, 20-conversation pages and 50-message history pages. New conversations open in a native dialog. Contacts come from the member's own personal, non-cancelled/non-declined/non-expired workspace bookings and expert sessions, with active recipients and available spaces/approved experts. The server derives the recipient from the booking/session; there is no arbitrary email/user-ID recipient field. An existing private thread with the same contact/workspace is reused. Support requests remain at `/Users/Settings#contact-support`.

Send/start/read are authenticated, member-only MVC POST actions with antiforgery validation, bounded sizes, server validation and per-account rate limits. Serializable transactions and the unique `(sender_id, client_request_id)` index prevent repeated/concurrent retries from duplicating messages or notifications. The new column is nullable, so existing messages and other portals remain compatible. Plain-text Razor output escapes message content. Notifications generated by the new member workflow use generic previews. Messages are private to participants, but are not end-to-end encrypted.

JavaScript submits the ordinary MVC forms and displays their server-rendered response in the same inbox. If it is unavailable, the forms still work through normal redirects. Selected conversations refresh every 15 seconds while visible, paused while typing a draft, browsing earlier history or using the new-conversation dialog. Read acknowledgments require CSRF and are sent only for the displayed conversation when scrolled to the latest messages. Network failures retain the current draft and request nonce. The inbox shows an unavailable state rather than substituting sample records when SQL is down.

Migration: `AddMessageRequestSafety`. It adds the nullable request ID and message indexes, preserving existing message rows. Inspect the data in SSMS on `localhost` / `NexusWorkspaceCodeFirstDb` with `scripts/sql/view-member-messages-data.sql`.

## Member saved items

`/Users/Saved` replaces `/pages/user-saved.html` and reads `favorite_spaces` and `favorite_experts` directly from SQL. Tabs, search and 12-item pagination are account-scoped. Authenticated members save from workspace/expert detail pages through MVC forms. Save/remove require CSRF, member authorization, request limits and a per-account rate limit. Composite favorite keys make repeated saves harmless; deletes always include the signed-in user ID. Inactive listings remain removable with generic unavailable labels and no hidden listing details. The native confirmation dialog supports Escape and returns focus; normal forms work when JavaScript is off. No schema migration or example data is required. Read-only SSMS checks: `scripts/sql/view-member-saved-data.sql`.

## Member reviews

`/Users/Reviews` replaces `/pages/user-feedback.html`. Members see their own published reviews, with 12-item pagination, and can review their own ended paid reservations through a native dialog. MVC writes use antiforgery, member authorization, bounded request sizes and rate limits. The shared review service validates input, rechecks ownership/end time, rejects duplicates and updates the listing average in the same serializable transaction. Existing unique review indexes enforce one review per reservation. A daily booking without an explicit end time becomes eligible the next Jordan calendar day; expert sessions end one hour after their actual session date/time, including midnight rollover. Comments are escaped plain text. No schema migration or sample application data is required. SQL inspection: `scripts/sql/view-member-reviews-data.sql`.

## Member dashboard

`/Users/Dashboard` replaces `/pages/user-dashboard.html`. This read-only, member-only MVC page loads the account's own upcoming workspace bookings and expert sessions, approved/unpaid action count, SQL wallet balance, unread participant messages, saved/review counts and five latest wallet transactions. Future active reservations exclude expired payment deadlines; daily reservations start at 09:00 Jordan time. The next list combines at most four rows per reservation type, orders by actual UTC start and displays four. Payment links select the appropriate spaces/sessions tab. Company invoice bookings do not appear in personal payment attention counts. Messages are counted without exposing their bodies. All database reads filter by the authenticated member ID; no user-ID query parameter controls ownership. Private responses use no-store. SQL failures show an unavailable state instead of partial or invented counters. No schema changes or sample application data are required.

## Native member NEXUS Pass

`/Users/Pass` replaces `/pages/user-pass.html` and is linked from the Dashboard shortcuts. It uses the existing SQL loyalty ledger, offers and personal coupons. Rewards/offers/coupons/history are presented in separate tabs with 12-item pagination. The shared loyalty snapshot reconciles derived earned/reversed points and expired personal coupons. No example points or coupons are inserted into the application database.

Reward redemption is an authenticated member MVC POST with CSRF validation, rate/size limits and a protected five-minute confirmation bound to the account, password security stamp, offer terms and prior coupon count. The count is checked inside the same serializable transaction as coupon creation and point deduction. Replays, concurrent requests with the same confirmation, changed terms, inactive accounts, insufficient points, expired/paused offers, exhausted stock, personal limits, minimum completed bookings and unavailable targeted providers are rechecked on the server. A competing transaction may receive a retry message after SQL rolls it back; it cannot create another coupon from the same confirmation. Decimal terms are normalized before hashing. The underlying redemption method remains compatible with existing callers through optional confirmation arguments.

Coupons are account-owned and single-use; payment workflows revalidate ownership, status, expiry, target, minimum spend and discount caps when applying them. Redemption creates a coupon rather than paying a reservation. Points reversals after refunds may legitimately make the ledger balance negative. Existing unique earned/reversal ledger indexes remain in force. Pending schema changes are not required for this page. SQL inspection: `scripts/sql/view-member-pass-data.sql`.

## Native member expert matching

`/Users/Matching` replaces `/pages/user-matchmaking.html` and is linked from Dashboard shortcuts. The member describes a goal, optionally selects one of Jordan's twelve governorates and a maximum hourly rate, then submits a CSRF-protected MVC form. Matching uses the existing local profile/skill/location/budget rules, not an external generative AI service. Search and recommendation records commit atomically in SQL. The member's ten latest completed searches can be reopened; ownership is checked before returning a stored query. Withdrawn/suspended profiles are filtered from historical results. Match scores are guidance, not guaranteed outcomes or live availability.

An authorized MVC expert-preview request renders approved active profile details, skills, the current hourly price/service fee/total and up to 60 available one-hour online slots over seven days in a native dialog. There is a standalone HTML fallback when JavaScript is unavailable. Personal session requests use a five-minute protected review bound to user ID, password security stamp, expert, date/time and reviewed total. They require CSRF, member authorization, size/rate limits and a topic of 3–300 characters. The consultation workflow rechecks active status, self-booking, price, weekly availability and overlap inside a serializable transaction. The member request cannot charge a linked employer and creates a requested/unpaid reservation; it redirects to the existing owned booking details and does not debit a wallet. Repeat requests for the same slot fail without creating another reservation. Existing consultation callers remain compatible through optional review/personal arguments.

The slot loop uses monotonic ticks to stop safely for schedules ending at 23:00, and excludes times before the full one-hour notice period across midnight. SQL failures and unavailable previews show clear error states without sample profiles. No schema migration or sample application data is required.

## Member all-pages hub and navigation

`/Users/Hub` replaces `/pages/user-hub.html` and is reached through **All pages** in the shared member navbar or Dashboard quick access. The main navbar retains spaces, experts, bookings, messages and wallet, and moves the settings link into the clearly labelled hub account group. Settings remain available at `/Users/Settings`. The hub contains 13 fixed internal cards grouped into work, personal collection, account/support and discovery. Destinations are the connected MVC pages; the old demo desk-services presentation is not included as a connected account feature.

Member-only authorization and no-store protect the account context. The controller reads only the signed-in member's profile and participant-scoped unread message count; it accepts no account ID or dynamic destination URL. Directory routes are fixed server values. Search is bounded to 80 characters, uses English/Arabic keywords, and works through GET forms without JavaScript. Progressive client-side search/group filters work on the complete initial directory; server-filtered responses retain normal navigation so clearing filters never silently loses entries. No queries, profile data or link preferences are written to browser storage, and this page adds no tables or sample records.

Shared navigation script cache versions were refreshed for HTML and Razor entry points.

## Member UI consistency review

The eleven native account pages (Dashboard, Profile, Settings, Bookings, Wallet, Messages, Saved, Reviews, Pass, Matching and Hub) load `css/member-experience.css` after their own styles. The stylesheet is deliberately scoped to native member bodies: it unifies card borders/shadows, heading rhythm, readable inputs, focus indicators and short card entrance motion. Reduced-motion users get no animation or transitions. Every native layout includes a bilingual keyboard skip link; the shared shell makes its content target focusable without adding a Tab stop. Wallet transaction/payment tables become readable stacked rows on small screens so amounts/actions do not require horizontal scrolling. Desktop and print receipt layouts retain their existing behavior. Source assets and their generated RTL copies are mirrored to `wwwroot`.

## Native expert dashboard (first expert portal page)

`/Experts/Dashboard` replaces `/pages/expert-dashboard.html`, retaining the expert sidebar, request cards, earnings chart, formats and ratings. `Areas/Experts/Services/ExpertDashboardService.cs` queries only the signed-in expert's sessions/reviews, using the existing SQL earnings rules for commissions, provider discounts and reserved payouts. Pending/declined profiles and missing expert records have explicit states. Counts and request previews omit past requests; upcoming sessions must be future, confirmed and paid. Monthly earnings labels use only the displayed month, while the six-month chart includes completed net earnings. Data-load failure returns a friendly 503 rather than invented metrics.

The native controller requires the expert role and no-store responses. Accept/decline are CSRF-protected, size/rate-limited MVC POSTs, using the existing serializable consultation workflow and an 8-byte SQL rowversion. Ownership, current active/approved expert status, current request state and future start are rechecked inside the transaction. Approval stays unpaid and sets a payment deadline no later than session start. It creates one member notification, not a wallet credit. Repeated/stale decisions cannot create another notification or charge. Dashboard JavaScript only mounts the existing shell/charts and a confirmation dialog; it loads no demo store, seeds or browser API. Other expert pages remain separate migration steps.

## Native expert profile

`/Experts/Profile` replaces `/pages/expert-profile.html` and uses the existing expert sidebar and NEXUS card styles. `ExpertProfileService` reads the signed-in account's personal fields, public expert headline/experience/hourly rate, skill links and actual availability formats. One CSRF-protected multipart MVC save updates personal/public fields and skills atomically. Email, account role/status, expert approval, ratings, session counts, earnings, workspace ownership and availability are excluded from the editable model. Images reuse the existing signature/dimension/size checks and are decoded/re-encoded as metadata-free 256px PNG; the avatar endpoint returns only the authenticated expert's own photo with no-store/nosniff headers.

An account- and security-stamp-bound protected edit token expires after one hour and signs a snapshot of the account rowversion, public expert fields, approval status and specialties. The serializable save rechecks the complete snapshot; stale/tampered/replayed edits show a 409 and retain the draft without automatically rebinding it to fresh data. Rates must be 1–10000 JOD with at most two decimals; skills are 1–20 unique comma-separated names, at most 60 characters each. Phone/governorate/name validation reuses the existing account rules. Changed names refresh the existing cookie claims without changing login credentials or persistence.

Approval states follow the existing SQL constraint: expert status is pending/approved/suspended; rejection belongs to an approval request. A normal edit preserves suspension. A previously rejected application may explicitly request another review, moving only to pending and creating one pending review request; only an administrator can approve. Pending submissions notify admins once. Session formats are read from saved availability and managed on the calendar, rather than fake checkboxes that do not persist. No extra profile columns or migrations are introduced.



## Expert availability calendar

`/Experts/Calendar` replaces `/pages/expert-calendar.html`. The page displays only the signed-in expert's SQL sessions, a month calendar, and editable recurring weekly periods. Online periods have no workspace; in-person periods require an active workspace with an active owner. Periods use half-hour boundaries, last at least one hour, end by 23:00, and cannot overlap on the same weekday even across locations or formats. Removing periods or explicitly pausing an empty schedule affects new booking slots; existing consultations remain intact. Public booking availability reads the same SQL periods.

Saving uses an account-bound protected edit snapshot, expert authorization, antiforgery, request/rate limits and a serializable transaction. Changed schedules, profiles and expired confirmations are rejected rather than overwritten. Suspended experts can view their calendar but cannot change availability. Calendar views are restricted to a bounded month range and no-store responses. This page adds no tables or migrations. To inspect records, use `scripts/sql/view-expert-calendar-data.sql` with the expert's registered email.


## Expert session requests and meetings

`/Experts/Meetings` replaces `/pages/expert-meetings.html`. The native page lists only the authenticated expert's requests, upcoming sessions, completed paid sessions and full history. Search by client name/topic/reference and 12-item pagination run in SQL. Net earnings use the existing commission, discount and retained-fee rules. Details and action reviews open in a native dialog, with normal MVC page links as a fallback.

Accept, decline and provider cancellation require CSRF, expert authorization, request/rate limits and a five-minute account/action/security-stamp-bound confirmation. Each action rechecks ownership, current state and SQL rowversion; cancellation also binds the displayed total. Approval remains unpaid until the member pays. Eligible provider cancellation refunds the member's wallet once with no provider-imposed cancellation penalty. Started sessions cannot be cancelled by the expert. Paid company invoices require support/admin review. Existing automatic completion remains responsible for ending sessions; no early-completion or attendance-fee controls are exposed here.

Meeting access requires a current approved expert profile and a confirmed, paid online session. The server validates the stored random room code and exposes its Join redirect only from 15 minutes before the start until the scheduled one-hour end. The external meeting service controls the room itself; NEXUS does not terminate an already-open external call. Room codes are not embedded in list/details HTML. Ownership, payment, schedule and code are read together before redirecting to the fixed meeting host with no-referrer and no-store headers. Private data failures show an unavailable state without sample records. No schema migration is added. Inspect records with `scripts/sql/view-expert-sessions-data.sql` using the expert account email.

Consultation completion and earnings calculations use the full date plus one-hour duration, including older sessions that cross midnight. They do not classify a session as ended by comparing wrapped clock times.

## Company workspace booking

`/Companies/Booking` replaces `/pages/company-booking.html`. The company portal's **Book for the team** item opens the native page. Public workspace details also link company accounts to this flow. Search supports all 12 Jordanian governorates. Daily and hourly availability, unit capacity and optional add-ons use the shared workspace directory and price rules.

The workflow is selection, server review, then a CSRF-protected confirmation. JavaScript progressively opens the review in an accessible dialog and retains the current selection when closed; ordinary MVC forms work without JavaScript. Schedule changes require another availability check. The page supports English/Arabic, dark/light, mobile layouts and reduced motion. Business data is read from SQL, with no demo store or browser business storage.

The server resolves the primary company from the active representative's persisted account and requires company approval. An encrypted five-minute quote binds the actor, security stamp, company, units, date/time, exact price and request identifier. The final serializable transaction rechecks authorization, provider status, units, availability, capacity and price. User/workspace update locks serialize overlapping creation attempts; the request identifier prevents duplicate bookings and invoices. Receipts are scoped to the signed-in representative's linked company. Recent request links help resolve an uncertain network result without blindly rebooking.

Manual requests wait for owner approval before an invoice is issued. Instant approval creates an unpaid company invoice atomically with the booking; the visit is confirmed after invoice settlement. Creating a request never debits the representative's personal wallet. Existing member reservations retain their personal payer and wallet flow. This page adds no schema changes. To inspect records, replace the representative email and execute `scripts/sql/view-company-booking-data.sql` against the same SQL Server instance used by the application.

## Company team reservations

`/Companies/Bookings` replaces `/pages/company-bookings.html` and opens through **Team bookings** in the company sidebar. Workspace reservations and expert sessions have separate tabs, search, status/time filters, eight records per page, and a CSV export capped at 500 matching records. Upcoming results show nearest dates first. Details open in a dialog with normal MVC navigation as a fallback. Arabic/English, dark/light, keyboard focus and reduced motion use the existing platform styles.

Every list, count, search, detail and export query checks the active representative's primary SQL company link, security stamp and company approval. Additional employee memberships do not grant access to another company's records. No meeting room codes, authentication secrets or demo business data are returned. CSV cells neutralize spreadsheet formulas.

Approved company representatives can cancel future unpaid reservations belonging to their linked company, including requests made by another representative. The cancellation review is protected for five minutes and binds actor, company, reservation kind/ID, row version and total. Confirmation requires CSRF and rate/size limits. Shared workspace/session workflows recheck the actual SQL actor and company inside a serializable transaction, with update locks on company cancellation targets. Changed roles, company links, security stamps, prices, versions and expired reviews invalidate authorization or the review. The audit records the representative who performed the action.

Unpaid invoice lines are removed atomically on cancellation, remaining charges are retained, and an empty invoice is cancelled with total zero. A transfer pending review blocks cancellation. Paid company reservations require an administrator invoice credit; this page never refunds company money to a personal wallet. Direct legacy company cancellation endpoints cannot bypass the review. Member, owner and expert workflows retain their existing behavior. No new migration is needed. Use `scripts/sql/view-company-team-bookings.sql` with the representative's email to inspect reservations and invoice changes in SQL.

## Company video meetings

`/Companies/Meetings` replaces `/pages/company-meetings.html` and opens through **Video meetings** in the company sidebar. It combines team meetings and company-paid online expert reservations, with search, upcoming/past/cancelled filters, eight results per page and private details. Scheduling and details use accessible dialogs with ordinary MVC navigation and forms as a fallback. English/Arabic, light/dark, mobile layouts and reduced motion follow the company portal styles. Meeting records come from SQL; the page does not load the browser demo store or business API client.

Creating a team meeting requires an approved primary company link, an active persisted company account and its current security stamp. Dates must be at least five minutes ahead and within 90 days; supported durations are 15–120 minutes. Up to 20 attendee addresses are normalized and saved. **Invitations are not emailed automatically**: an authorized representative copies and shares the team invitation. The protected creation form binds actor, company, security stamp, expiry and a random room identifier. A serializable transaction rechecks access and serializes submissions; replaying the same form and content returns the original record, while changed content is rejected. Creation and cancellation record the acting representative in the audit log.

Cancellation uses a five-minute protected review bound to the actor, company, meeting ID and a hash of the current meeting and attendee state. CSRF, request limits, rate limits and update locks protect writes. Foreign-company IDs, secondary memberships, tampered/expired confirmations and changed account permissions cannot grant access. The legacy room-list/create/cancel endpoints are retired so they cannot bypass the native flow. GET requests do not create room codes or change SQL records.

Joining through NEXUS is allowed from 15 minutes before the start until the scheduled end. Expert sessions additionally require confirmation, payment, an approved active expert and the actual booking account. Room codes are excluded from lists, expert details and calendar exports. Calendar files contain a reminder and a route back through NEXUS authorization, with escaped/folded iCalendar text. Meetings open in the external Jitsi service in a new tab; NEXUS does not control external room availability. Cancelling in NEXUS blocks its join action but does not revoke invitation URLs already shared externally; notify guests of cancellation. Existing rows without a room link display an unavailable-room message.

No schema migration is required. To verify persistence, schedule a meeting, run `scripts/sql/view-company-meetings-data.sql` in SSMS after replacing `YOUR_REGISTERED_EMAIL`, then cancel the meeting and rerun it: the row remains and its status becomes `cancelled`. The helper uses `NexusWorkspaceCodeFirstDb` and excludes room codes and credentials. Select the same SQL Server instance configured for the running application.

## Company activity reports

`/Companies/Reports` replaces `/pages/company-reports.html` and opens through **Reports** in the company sidebar. The native MVC page supports 30-, 90- and 365-day inclusive periods ending today in Amman, workspace/expert filters, and paid/unpaid filters. Summary cards separate paid reservation value from unpaid requests or invoice commitments. Monthly paid values, the top six workspaces, the top eight booking representatives and eight activity records per page all use the selected filters. Totals include the entire matching selection, not only the displayed groups or page. Empty months receive zero values; an empty company or selection gets a clear zero state.

The reporting basis is **service date**, not payment date. Cancelled, declined, refunded, explicitly expired and approved-but-unpaid reservations past their payment deadline are excluded. Values include service fees and add-ons. The query never joins invoice lines into totals, which prevents duplicate charges in aggregates. This is a reservation activity report, not a cash ledger or invoice; cancellation charges and refund accounting belong to billing. Unit reservations count the assigned units on each booking and do not represent unique desks, attendance or days. Representative groups use persisted booking-account IDs so equal names do not merge different accounts.

Every aggregate, chart, page and CSV query pins the initially resolved primary company and rechecks the actual SQL account role, active status, security stamp, company link and approval. Posted company IDs and additional employee memberships cannot select a different tenant. SQL performs grouping, totals and pagination, with no browser demo store or business API client. The page does not modify bookings or payments. Detail links progressively reuse the existing protected Team bookings dialog and retain normal MVC navigation without JavaScript; any cancellation from those details still uses the original CSRF-protected signed review and transaction.

CSV exports include up to 500 matching reservations, ordered by service date, independently of pagination. A visible notice appears when the selection exceeds that limit; `X-NEXUS-Export-Truncated` also reports truncation. Exports use UTF-8 with BOM, quote cells and neutralize spreadsheet formula prefixes, including whitespace and formatting-mark variants. The report is limited to 30 requests per minute per account, and exports share the existing four-per-minute reservation export limit. Responses are private with `Cache-Control: no-store`. No credentials, room codes, attendee addresses or personal-payer reservations are included.

Arabic/English, dark/light, responsive cards, keyboard dialogs and reduced motion use the existing design system. No new migration is required. In SSMS, open `scripts/sql/view-company-reports-data.sql`, replace `YOUR_REGISTERED_EMAIL`, and choose the same `@Days`, `@Kind` and `@Payment` filters as the page. The repeated `report_paid_value`, `report_unpaid_value`, `report_reservations` and `report_unit_reservations` columns reconcile with the summary cards. Use the SQL Server instance configured for the application and `NexusWorkspaceCodeFirstDb`.

## Company reviews

`/Companies/Feedback` replaces `/pages/company-feedback.html` and opens through **Reviews** in the company sidebar. Ready-to-review and submitted tabs have workspace/expert filters, title/comment search and eight records per page. Summary cards show the signed-in representative's all-time eligible count, submitted count and average rating. The page supports English/Arabic, dark/light, responsive cards, keyboard navigation and reduced motion. Review forms progressively open in a centred native dialog; normal MVC forms work without JavaScript. No demo business store or browser business API client is loaded.

Only company-payer reservations made by the signed-in account for its current approved primary company are included. Secondary memberships, colleagues' bookings, personal-payer bookings and other companies are excluded. Workspace reservations must be confirmed/completed, paid/refunded, and have ended: daily reservations become eligible after their service date, hourly reservations after their end time. Expert sessions become eligible one hour after their scheduled start, including sessions crossing midnight. A reservation can receive only one review. Submitted reviews remain an own-account history; public visibility still follows the shared eligible-review queries.

The write form has a five-minute protected token bound to actor, security stamp, company, reservation kind/ID, row version and expiry. Publishing requires CSRF, request limits and per-account rate limits. The shared review transaction rechecks the actual SQL account, company approval/link and target ownership, status, payment, completion time and reviewed version. Company callers cannot publish through the legacy API or call the shared writer without the verified company authorization. Changed roles, suspended accounts, stale stamps and expired/tampered forms are rejected. Validation errors preserve the comment and form values; uncertain network results direct the user to check submitted reviews. Repeated identical submissions return the saved review without another row or audit; changed submissions cannot overwrite it.

Ratings are 1–5, comments are optional up to 1,000 characters and at most three predefined highlights are accepted. Workspace-only highlights are excluded from expert forms. Comments are rendered as encoded text, with a clear notice that the review and account name may be public. There are no placeholder platform-feedback submissions in this flow. Publishing completes the eligible reservation and updates the workspace/expert average using the same queries as public and provider pages. Actor/company/provider/reservation locks and the existing unique review indexes protect concurrent submissions. Provider locks are obtained before upgrading reservation locks, so rating recalculation can safely read other reservations. The normal member review path continues to use the shared service.

No new schema migration is needed. To inspect persistence, publish a review, then run `scripts/sql/view-company-reviews-data.sql` in SSMS against the application's SQL Server instance after replacing `YOUR_REGISTERED_EMAIL`. It lists your company review, its reservation, rating, comment/highlights, provider rating average and `company_review_published` audit entries in `NexusWorkspaceCodeFirstDb`. The testing fixtures and browser captures are kept outside the project.

## Company saved items

`/Companies/Saved` replaces `/pages/company-saved.html` and opens through **Saved** in the company sidebar. Workspaces and experts have separate tabs, search, counts and eight items per page, ordered by saved time. This is a **private account shortlist**, not a shared team list: colleagues and other company accounts have independent favorites. The existing `favorite_spaces` and `favorite_experts` tables remain keyed by user and listing ID, so no migration or new company favorites table is required.

**Add to shortlist** opens a native dialog with searchable, paginated SQL listings and clear saved states. Previews open inside the same dialog; normal MVC browse/detail pages and form submissions work without JavaScript. Public workspace and expert details also route company save buttons to the native company action. Saving does not reserve a desk or expert session. Workspace previews link to Book for the team, and expert previews offer the full public profile. Availability must still be checked before booking. English/Arabic, dark/light, reduced motion and mobile layouts use the company design system.

### Company Venue Offers pricing

New offers include a 12% NEXUS service fee paid by the company, calculated per day on the quoted room package plus paid catalog add-ons. Complimentary water is excluded. Standard company and member bookings keep the independently configured workspace fee (6% by default). The space owner's commission remains a separate deduction on the room package (8% by default); expert session fees are unaffected.

The quote stores both the fee amount and rate. On acceptance the server rechecks availability and reproduces the displayed quote for each event day, then creates the bookings and invoices using the quoted totals. Offers issued before this change keep their quoted fee amount; existing bookings and invoices are not repriced. The additive `RecordVenueOfferServiceFeeRate` migration records the rate for new quotes without backfilling existing records.

The shared saved-items service now supports company accounts with a current security stamp and approved primary company link. Every company list/count query checks persisted account authorization. Company saves and removals lock the actor and company inside a serializable SQL transaction and recheck active role, stamp, link and approval. Posted account/company IDs are ignored. Saves require an active workspace with an active owner/admin, or an approved expert with an active expert account. Duplicate and concurrent saves retain one favorite and its original saved date. Removals are scoped to the actor and remain harmless when repeated. Existing member and expert shortlist flows continue through the shared service.

Unavailable favorites remain counted and removable, but their name, location/title, price and rating are replaced with generic unavailable data. Searching does not reveal their hidden metadata; picker and preview queries exclude them. Company callers cannot use legacy favorites API endpoints to bypass the native flow. Native writes require CSRF and size/form-value limits, with 30 changes per minute per account. Responses are private with `Cache-Control: no-store`; no browser demo business store or business API client is loaded. Progressive save feedback handles session expiry, throttling and uncertain results, and closing a changed picker refreshes the shortlist from SQL.

To verify persistence in SSMS, run `scripts/sql/view-company-saved-data.sql` on the application's SQL Server instance and replace `YOUR_REGISTERED_EMAIL`. Add a workspace or expert, rerun the query and find its user/listing IDs and saved timestamp. Remove it and rerun the query: that account's favorite row disappears while other accounts' rows remain unchanged. The helper uses `NexusWorkspaceCodeFirstDb`; unavailable-listing rows remain inspectable in SQL until removed. Validation fixtures, logs and browser captures are outside the project.


## Company messages, account settings, team, invoices and expert requests

The final company destinations now use native MVC pages: `/Companies/Messages`, `/Companies/Settings`, `/Companies/Organisation/Team`, `/Companies/Organisation/Invoices` and `/Companies/Experts`. The company sidebar and legacy company HTML redirects open these pages. Existing SQL tables are reused; these changes do not require a new migration.

Messages reuse the shared inbox and thread service. Company contacts come from the actor's own primary-company bookings and expert sessions. Reads require thread participation; creating or replying also rechecks the account and relevant booking relationship. Native forms require antiforgery tokens, request size limits and rate limits; a client request ID makes retries idempotent.

Settings reuse the shared preferences, password, support and browser-push services. Concurrent preference changes are rejected through the existing row version. Team management and invoice-reference submission require the linked company's actual administrator membership. Adding a contact creates an address-book row only, never a login or administrator permission. Invoice reference reviews are protected for five minutes and bound to the actor, security stamp, company, invoice and current line items. A reference creates one pending payment attempt, not a bank transaction or a paid invoice. Administrator settlement remains a separate workflow.

Company expert matching reuses the existing rule-based matching service; it does not claim to call a generative AI model. Search history is private to the actor. Available online session reviews bind the company, actor/security stamp, expert, date, time, latest price and expiry in a protected token. On submission the shared consultation workflow locks and rechecks the actor and approved primary company, price and expert availability. Posted prices and company IDs cannot override the review. Repeated identical submissions return the existing session. An approved company session is invoiced through the existing expert approval workflow; requesting a session does not debit a personal wallet or mark a payment complete. Legacy unreviewed company session creation is rejected.

Run `scripts/sql/view-company-completion-data.sql` in SSMS on the same SQL Server instance as the application after replacing `YOUR_REGISTERED_EMAIL`. Change a preference, add a contact, send a message or request an expert session, then rerun its SELECT to inspect persistence. The script does not display password hashes, reset tokens or security stamps.

## Native administration overview

`/Admin/Dashboard` and the legacy admin dashboard URL now open the native administration portal. It displays paid volume/revenue using the existing recognized-payment calculations, booking/session status counts, approval/payout/support queues, community totals and the latest eight audit actions. Audit detail payloads are excluded from the overview. SQL role, active status and security stamp are checked before access; private responses are marked `no-store`. Database failures display an unavailable state instead of invented zero totals. English/Arabic, dark/light, mobile layouts, keyboard focus and reduced-motion settings are supported.

Use `scripts/sql/view-admin-overview-data.sql` to compare the underlying counts. Total paid volume/revenue account for recognized payments, provider shares, funded offers and cancellation penalties; pending references are excluded. This section completes the overview page only. The remaining administrator financials, profile and platform settings pages still require their individual migration and security validation. Management, approvals and reviews are documented below.

Company messages, settings/team/invoices and expert request checks ran against temporary SQL databases with native MVC requests and desktop/mobile browser checks. The admin overview was checked for role denial, immediate revocation after SQL demotion, encoded audit actions, excluded sensitive details, actual SQL totals, redirects and both English desktop/dark and Arabic mobile/light rendering. Build output, test fixtures and captures remain outside the repository.


## Administrator users and reservations

Open **Users & bookings** in the administrator sidebar, or `/Admin/Management`. The legacy `/pages/admin-management.html` redirects to this page. Three native tabs cover **Accounts**, **Workspace bookings** and **Expert sessions**. Search by account name/email, provider name or numeric ID; account role and status filters run in SQL, with 12 records per page. Cards, previews and confirmation dialogs support English/Arabic, light/dark, mobile, keyboard use and reduced motion. Normal MVC pages and form submissions also work without JavaScript. This page does not load the demo business store or a business API client.

`AdminOperationsService` selects only the management fields that are displayed. Every entry point checks the actual SQL administrator role, active status and current security stamp. Responses use `Cache-Control: no-store`. Forms require antiforgery tokens, have an 8 KB request limit and allow 30 review/confirmation requests per minute per administrator. SQL failures show a safe unavailable state; uncertain writes instruct the administrator to refresh the record before retrying.

Account editing has two steps: choose the role/status, then review and confirm. Five-minute protected confirmations bind the actor, security stamp, target, action, row version and selected permissions. The administrator cannot edit their own privileges from this page. SQL application/row locks serialize account changes, including two administrators demoting each other; the acting administrator is rechecked inside the transaction and one active administrator must remain. Any effective role/status change rotates the target security stamp, revoking old sessions even if the account is later restored. Roles requiring provider records cannot be newly granted in place of the approval process. Bookings, balances and provider records are retained.

Reservation actions are offered according to the latest state: approve/decline unpaid requests, cancel eligible future reservations, and complete paid ended reservations or record a confirmed personal-wallet no-show. Confirmations bind the reservation row version and total. A serializable transaction rechecks the SQL administrator, reservation and current eligibility before calling the shared booking/session workflow. Concurrent or repeated confirmations cannot create another invoice line, refund or points award. The original customer receives any wallet refund; a matching wallet debit and absence of a previous refund are required. No-show processing retains half the verified payment. Paid company or external-payment refunds require a separate finance reconciliation and are not converted into wallet credit. Pending company invoice transfers block cancellation atomically. Provider/customer availability is checked again when approving.

The existing booking/session workflows and loyalty synchronization can reuse this outer transaction; standalone owner, expert and member calls still open and commit their own transactions. Native administration action summaries are written to `audit_log` within the same transaction. The old unreviewed account update and admin booking/session mutation endpoints are retired with a 409 response directing administrators to the review page; other roles keep their existing native flows.

No schema migration is needed. To verify locally:

1. Sign in as an administrator and open **Users & bookings**.
2. Review a different account or eligible reservation, then confirm the change.
3. In SSMS, connect to the application's SQL Server instance and open `scripts/sql/view-admin-management-data.sql`.
4. Replace `YOUR_REGISTERED_EMAIL` with the target account email and execute the script against `NexusWorkspaceCodeFirstDb`.
5. Compare the role/status or reservation state, wallet refund, points and audit summaries. Refresh the website to see the same stored state. The helper deliberately excludes passwords and session/reset secrets.

All seven administrator destinations are now complete: overview, users/bookings management, approvals, reviews, financials/payouts, profile and platform settings. Integration fixtures, temporary SQL databases, validation code and screenshots are kept outside the repository. The validation checks account/session authorization, stale/tampered/expired confirmations, concurrent approvals/demotions, invoice rollback, wallet refunds, one-time points, retired endpoints and standalone shared-workflow behavior, alongside interactive browser checks in both languages and themes.

The management validation completed 71 checks, including four interactive browser configurations (English/dark desktop, Arabic/light desktop, Arabic/dark mobile and English/light mobile). Both workspace/session tabs and the account review dialog were exercised; all three read-only SQL verification helpers executed successfully against the isolated database. The Release build completed with zero warnings and zero errors.


## Administrator application approvals

Open **Approvals** in the administrator sidebar or `/Admin/Approvals`. The legacy approval HTML URL redirects to the native page. Pending and reviewed queues support application type, applicant/title/numeric-ID search and 12 records per page. Workspace, expert, company and verification requests open inside an accessible dialog, with a normal MVC detail-page fallback. English/Arabic, dark/light, mobile, keyboard and reduced-motion settings use the administration design system. No demo business API client or browser business store is loaded.

Reviewing and confirming are separate native POST forms with antiforgery tokens, an 8 KB request limit and 30 requests per minute per administrator. A five-minute protected confirmation binds the administrator/security stamp, application, selected decision, note and a SHA-256 snapshot of the request, applicant, linked provider, document metadata/content and newer related requests. Changes require a new review, including changes to a company/expert record without a row-version column. The actual SQL administrator role/status/stamp is checked again inside a serializable transaction. The same SQL account-administration application lock used by account management prevents approval decisions from racing permission changes.

Administrators cannot decide their own applications. Only a current, owned pending provider target and an active eligible applicant can be approved. A stale/mismatched request may be declined without suspending an unrelated provider or the provider attached to a newer request. Approving a workspace/expert/company activates the eligible target and preserves an existing administrator role where applicable; normal applicant role promotion and access expansion rotate its security stamp. No suspended login account is silently reactivated. Company approval does not automatically link arbitrary address-book emails to login accounts or grant company-admin membership. Verification is a separate decision: approving a provider does not automatically approve its verification documents.

Declining requires a reason of 3–200 characters. The original submission note is preserved, including the role prefix used by the existing verification dashboard. The decision note is saved in a bounded `audit_log` summary and the applicant's platform notification. The request records its reviewer, decision and time. Retries/concurrent decisions cannot duplicate the decision, audit or notification. A verified document request requires one to three available PDF/PNG/JPEG private files from an eligible provider account; verifying documents does not itself activate a provider listing.

Private files remain in `App_Data/VerificationDocuments`, outside `wwwroot`. The authenticated download endpoint rechecks SQL admin authority and accepts only generated GUID filenames with approved extensions. Canonical-path, reparse-point, size, MIME and byte-signature checks reject traversal, external URLs and mismatched content. Downloads are attachments with `nosniff`, a sandbox CSP and `no-store`; storage locations are never rendered. Missing/invalid files return 404. The old approval decision endpoint returns 409 directing administrators to the native review, and its old document endpoint redirects to the guarded attachment route.

No schema migration is needed. In SSMS, run `scripts/sql/view-admin-approvals-data.sql` on the same SQL Server instance as the application and replace `YOUR_REGISTERED_EMAIL` with the applicant email. Compare `approval_requests` with the provider status, user role, decision audit and notification. The helper excludes password/reset/session secrets and private file paths. Validation uses isolated SQL databases and temporary private-file directories outside the project, including concurrent decisions, role revocation, changed documents/provider details, newer requests, malformed ownership, rejection-note limits and interactive dialog reviews.

All seven administrator destinations are complete: overview, users/bookings, approvals, reviews, financials/payouts, profile and platform settings.

The approvals validation completed 58 checks, including four interactive English/Arabic, dark/light desktop/mobile configurations, protected decision dialogs, concurrent confirmations, private PDF signature/path checks, unchanged submission notes and the read-only SSMS helper. The Release build completed without warnings or errors.


## Administrator reviews

Open **Reviews** in the administrator sidebar or `/Admin/Feedback`. The old `/pages/admin-feedback.html` redirects to the native page. It preserves the original read-only administration scope: customers' ratings, comments and highlights are displayed without changing their reviews, reservations or cached provider averages. The page reads the existing `reviews`, users, reservations and provider tables through `AdminReviewsService`; no business API client or demo browser store is loaded.

Search by reviewer, provider, comment or numeric ID. `REV-12`, `BK-8` and `EX-4` select an exact review, workspace booking or expert session reference. Type, rating, current author role, eligibility and sort filters run in SQL, with a stable tie-breaking ID order and 12 records per page. Counts, eligible average and distribution cover all matching pages. A review can be visible to administrators while being excluded from rating calculations: the shared rules require the reservation author to match, completion, eligible paid/refunded payment status and an ended reservation. `ExpertReviewQuery.EligibleAll` shares the existing expert-specific query rules; public, owner, expert and company review behavior stays consistent.

A detail dialog shows the full original comment/highlights, current provider-wide eligible average and reservation context. Its reservation link opens the existing protected management workflow. Normal GET forms and standalone detail pages remain usable without JavaScript. On mobile the filters collapse, statistics stay compact and cards use one column; larger screens use two review columns with the rating distribution alongside. English/Arabic, dark/light, keyboard focus, Escape-to-close and reduced motion are supported.

Both controller and service check the actual SQL admin role, active status and security stamp. Authenticated responses use `no-store`; inactive or demoted accounts cannot keep reading with old cookies. Query parameters have explicit limits/allowlists and search terms are SQL parameters. User text is Razor-encoded, including comments and malformed legacy highlight values; details are inserted only from the native server-rendered section. Password hashes, security stamps, avatar blobs, payment credentials and meeting room codes are not selected for this page. There are no edit/delete/rating-mutation endpoints in this read-only feature.

No schema migration is needed. To inspect the stored data in SSMS, connect to the application's SQL Server instance, open `scripts/sql/view-admin-reviews-data.sql`, replace `YOUR_REGISTERED_EMAIL` with a review author's email and execute it in `NexusWorkspaceCodeFirstDb`. It shows original review rows, eligibility and provider-wide calculated averages under Amman-time rules. The admin page does not write these values. Existing stored provider averages continue to be maintained by the review-publishing workflow.

The completed administrator destinations are overview, users/bookings management, approvals, reviews, financials/payouts, profile and platform settings: seven of seven. Validation data, browser captures and test code remain outside the repository.

The reviews validation completed 61 checks against an isolated SQL database, including all non-admin roles, immediate session revocation, invalid filters, encoded script/HTML payloads, provider-specific averages, exact reference search, bounded pagination, unchanged review data and cached averages, and the SSMS helper. Four interactive desktop/mobile language/theme configurations and standalone navigation with JavaScript disabled passed. The Release build completed with zero warnings and zero errors.


## Administrator financials and payouts

Open **Financials & payouts** in the administrator sidebar or `/Admin/Financials`. The old `/pages/admin-financials.html` redirects to this native MVC page. Four SQL-backed tabs cover provider payouts, recognized paid revenue, manual wallet-transfer requests and company invoice payment references. Cards, summary totals, search, state filters and stable 12-row pagination share the administrator design system. All-time totals include every recognized paid workspace/session row; they are not limited to the current page or the legacy API's 2,000-row response. Dashboard and financials now share the same SQL revenue query and cent rounding used by provider earnings, including provider-funded discounts and retained cancellation fees.

Financial changes use two native POST steps: review, then confirmation. Antiforgery, bounded request sizes, per-account rate limits and a five-minute encrypted confirmation protect the decision. The confirmation binds the SQL administrator, security stamp, record, amount/reference, chosen decision, note, recipient and relevant funding/invoice state. Nothing trusts a posted amount or recipient. A serializable SQL transaction and the shared account-administration application lock protect the final recheck, ledger changes, notifications and audits. Changed, expired, repeated, tampered or cross-account confirmations cannot apply a decision. Administrators cannot decide their own financial requests; inactive or demoted administrators lose access immediately.

Payout approval records an existing eligible owner/expert request as paid only when completed earnings cover it after other reserved/paid requests. Upcoming reservations cannot fund withdrawals. Wallet approval creates exactly one linked wallet credit; companies cannot receive personal wallet credit. Declining requires a 5–200-character reason. Previously credited transfers cannot be credited again.

Invoice approval requires matching JOD amount/currency, invoice lines, company ownership and eligible unpaid targets. It never revives cancelled reservations or expired future payment holds. Historical services become completed after settlement; future eligible services become confirmed. Invoice subscriptions require a valid active monthly/yearly plan and are activated for that interval; an existing active company subscription blocks another activation. All linked targets settle atomically, points use the shared idempotent workflow, and other pending references for the same invoice close. Rejecting an invalid reference leaves its invoice and reservations unchanged. Legacy financial mutation endpoints return 409 directing administrators to the reviewed native flow; the old unsafe invoice-settlement method was removed.

This graduation-project workflow records ledger decisions and does not send bank transfers. CSV export uses the active filters, a 5,000-row limit, quoted cells, UTF-8 and spreadsheet-formula protection. Private business responses are not cached. English/Arabic, light/dark, mobile, keyboard dialogs and normal no-JavaScript MVC review/confirmation are supported.

No schema migration is needed. In SSMS, connect to the application's SQL Server instance and execute `scripts/sql/view-admin-financials-data.sql` against the configured database. Compare `payouts`, `wallet_top_ups`, their linked `wallet_transactions`, invoice payment attempts, invoice states and the bounded financial audit records. It is a read-only helper and excludes password/reset/session secrets.

Financial validation passed 70 checks in an isolated temporary SQL database, including concurrent confirmations, single wallet credits, stale recipient/funding changes, invalid and mixed invoices, subscription activation, cancelled-booking protection, cent-rounding agreement, CSV injection handling and retired routes. Four interactive desktop/mobile English/Arabic light/dark configurations and native review/confirmation without JavaScript passed. Temporary data, test code and captures remain outside the repository. The Release build completed with zero warnings and zero errors. All seven administrator pages are complete, including platform settings.


## Administrator personal profile

Open **My profile** in the administrator sidebar or `/Admin/Profile`. The old `/pages/admin-profile.html` redirects to the native page. The shared personal-profile interface now supports administrators with explicit Admin-area form routes, an administrator identity card, account completeness, all 12 Jordan governorates, photo preview/removal, unsaved-change feedback and inline password controls. Email is read-only and there is no fictional job-title field without database storage. English/Arabic, light/dark, desktop/mobile, keyboard and reduced-motion preferences are supported. Personal forms also work without JavaScript. No demo business API/store/seed scripts are loaded.

The signed-in account ID comes only from its authenticated claims. AdminProfileService checks the actual SQL role, active status and security stamp on reads and again inside writes. Personal updates allow only name, phone, city, bio and photo; submitted account IDs, email, role, status and permission fields cannot change an account. SQL row versions reject stale or concurrent edits. Native POST forms require antiforgery tokens and bounded uploads; administrator-scoped policies limit profile updates to 12 and password changes to five requests per minute. Serializable transactions use the same account-administration application lock and row-lock order as management and financial decisions. Successful writes include bounded audit records without personal details or credentials.

The shared photo service validates actual image content, size and pixel count, then crops/orients/re-encodes it as a metadata-free 256×256 PNG. SVGs and files with fake image extensions are rejected; invalid photos do not partially save other fields. Avatar responses are authenticated, private, no-store PNGs with nosniff and a sandbox CSP. They always refer to the current administrator, never a posted/query account ID.

Changing a password requires the correct current password and matching valid new values. The shared password-hashing workflow rejects reusing the current password, rotates the security stamp, retires unused reset links and disables previously authorized browser push devices/preferences. Other sessions are rejected on their next request. The current session is refreshed using this operation's stamp captured inside the transaction, without adopting a later concurrent password change. Password inputs never render submitted values back into HTML. The shared password service still owns its transaction for standalone callers, and reuses an outer transaction when administration includes an audit and privilege check.

No schema migration is needed. To verify your saved data:

1. Sign in as an administrator, open **My profile**, edit personal details and save.
2. In SSMS, connect to the same SQL Server instance as the application.
3. Open `scripts/sql/view-admin-profile-data.sql`, replace `YOUR_REGISTERED_EMAIL` with that administrator's email and select the application's database.
4. Compare `users` fields, photo presence/size, row version and the profile/password audit actions. The helper shows reset-link/device counts without hashes, tokens, stamps or subscription contents.
5. After changing a password, verify that a previously signed-in browser is signed out on its next request while the current session stays active.

Validation passed 60 checks against an isolated temporary SQL database, including ignored overposted privileges/identity, stale and concurrent updates, CSRF, role revocation, image spoofing and PNG re-encoding, password hashing/session rotation, retired reset links/devices, password rate limiting and standalone shared-password regression. Four English/Arabic light/dark desktop/mobile browser configurations and a native no-JavaScript save passed. Temporary validation code/data/captures remain outside the repository. The Release build completed with zero warnings and zero errors. All seven administrator pages are complete, including **platform settings**.


## Administrator platform settings

Open **Platform settings** in the administrator sidebar or `/Admin/Settings`. The old `/pages/admin-settings.html` redirects to this native MVC page. Four sections manage the 12 settings actually consumed by the backend: workspace/session customer fees and provider commissions; payment/cancellation/advance-booking windows and minimum payout; registrations/reservation maintenance; points rate and new coupon validity. Missing rows use documented runtime defaults and are labelled as defaults rather than being silently seeded. No demo-data reset, browser business store, arbitrary setting editor or SMTP credential field is loaded.

The fee section includes a live 100 JOD example. Reviewing a form opens an accessible before/after dialog; normal MVC review and confirmation also work without JavaScript. Each section has a separate five-minute encrypted edit/review snapshot. The server requires the exact allowlisted keys, rejects duplicates/unknown keys, validates canonical boolean values and invariant numeric ranges/precision, and binds confirmations to the actual SQL administrator and security stamp. Both POST steps require antiforgery, a 16 KB body limit and a per-account rate limit of 20 requests per minute. Changed, inserted, expired, replayed, cross-account or tampered settings snapshots cannot be applied.

Confirmation rechecks SQL authority and current values inside a serializable transaction with the shared account-administration application lock and sorted settings row/range locks. Only actual changed values are saved, atomically with one bounded audit. Separate section snapshots permit independent edits without overwriting another section. Recent history displays allowlisted section labels and UTC timestamps; arbitrary audit details and unknown configuration values are never rendered. The old arbitrary-key settings PUT endpoint returns 409 and directs administrators to the protected native flow. The legacy read now also excludes unmanaged configuration keys.

Turning off registration blocks creation in the real account-registration transaction for every self-registering role. It does not disable existing sign-in or password recovery. Reservation maintenance blocks new workspace and expert-session requests in the shared backend workflows for member/company callers, while existing bookings, payment actions and account access remain usable. Idempotent repeats of already-created requests remain repeats. Access gates use held SQL reads in the write transaction; malformed persisted access flags fail closed. The shared advance-booking window now also governs expert sessions.

New reservations use current saved fees; original booking/session amounts and previous payment deadlines are not rewritten. Payment hours apply at new approval, cancellation hours at cancellation review, minimum payout at a new withdrawal request, points when completed activity first receives an award, and coupon validity at new issuance. Existing awards/expiry dates are preserved. A zero points rate stops new awards while still reversing previously earned points for cancelled/refunded activity.

No schema migration is needed. To verify in SSMS:

1. Sign in as an administrator and open **Platform settings**.
2. Change one value, review its before/after summary, and confirm. Reopen the section to verify persistence.
3. Connect to the application's SQL Server instance and run `scripts/sql/view-admin-settings-data.sql` in the configured database.
4. Compare `settings` and the `platform_settings_updated` audit with the website. Existing booking/session snapshot amounts remain unchanged.
5. For access controls, test a new registration/reservation while paused, then turn the control back on and verify creation resumes. Existing-account sign-in remains available.

Validation passed 76 checks against a temporary isolated SQL database, including actual new booking/session prices, cancellation/payment/advance rules, minimum payouts, registration pause/resume, reservation maintenance, points and coupon behavior, stale/concurrent protected confirmations, unknown keys/secrets, role revocation and SQL verification helpers. Four desktop/mobile English/Arabic light/dark configurations and a no-JavaScript review/confirmation passed. An additional 24 company expert/session regression checks passed after the shared workflow changes. The Release build completed with zero warnings and zero errors. Validation fixtures, temporary data, test code and captures remain outside the repository.

The seven main administrator destinations are now complete: **Overview**, **Users & bookings**, **Approvals**, **Reviews**, **Financials & payouts**, **My profile**, and **Platform settings**.

## Home desk preview navigation

The original day-pass ticket cards and interactive workspace design are retained. The directory renders `shared/css/space-card.css`; workspace details reuse the markup and 3D interactions from `js/space.js` in `js/space-sql.js`, with `css/space.css` and the existing `room3d.js`. The original prototype files remain present. `workspace-data.js` connects this presentation to SQL-backed MVC reads, and the original booking-summary button submits the selected SQL units/add-ons to the protected member or company review action. It does not use the demo database or store reservations in browser storage. Favorites require antiforgery and the current account's role. Desktop/mobile English/Arabic light/dark layouts and the selection/review/return flow were checked against the isolated development dataset.

The home floor preview reads active SQL workspaces and their actual unit availability through the read-only MVC action `/Home/WorkspacePreview`. It no longer maps demonstration ids such as `s1` to SQL details or stores the selected desk in browser storage. **Open space details** opens the native workspace page; **Choose this desk/room** opens the reservation section with that available unit preselected. Company accounts are directed to their company booking page. Guests sign in and return to the same local selection. Unavailable or foreign units cannot be selected by changing the URL, and the normal protected review/confirmation flow still rechecks prices, availability and permissions before saving a reservation.

## Isolated development dataset

The optional **NEXUS Development Data** launch profile uses `NexusWorkspace_TestData` on the same local SQL Server as the configured application. The normal profile and its connection remain unchanged. No new schema migration is required. This mode refuses Production and remote SQL Servers, uses a separate authentication cookie, disables automatic browser-push delivery and disables SMTP unless explicitly opted in.

From the project terminal:

```powershell
./scripts/development-data.ps1 -Action Seed
./scripts/development-data.ps1 -Action Status
./scripts/development-data.ps1 -Action Run
```

`Seed` prepares nine clearly named accounts: Lina (member with activity), Yousef (new member with empty pages), Omar (space owner), Sara (approved expert), Nour (company administrator), Rana (platform administrator), Samer (suspended member), Huda (expert awaiting approval), and Fadi (owner with a space awaiting approval). Their `example.test` email addresses are deliberately non-deliverable. Each account receives a unique random password, hashed by the normal `PasswordHasher<User>`. Login details are saved only in `%LOCALAPPDATA%\NEXUS\DevelopmentData\accounts.json`, outside the repository. Do not publish that file.

The dataset contains three spaces (including one pending), 20 units (including one blocked), seven bookings, six expert sessions, company team members, an upcoming meeting, open/paid invoices, messages, reviews, favorites and a simulated wallet balance. Booking/session dates are relative to the seed date in Jordan. The primary sample floor matches the original animation: 12 desks (six quiet, six social), two private rooms and two meeting rooms with capacities 2, 4, 8 and 12. A one-time, ownership-guarded floor completion adds missing sample units to an existing test dataset without deleting bookings or rotating passwords. Subsequent `Seed` runs preserve edits rather than duplicating rows or shifting dates. Display labels T01–T12, P1/P2 and M1/M2 map separately to actual SQL primary keys, so choosing a displayed desk always submits its actual unit id.

Use `https://localhost:7284/Users/Account/Login` when running the test profile. Select the corresponding account type before signing in. The normal website remains on port 7184. Read `scripts/sql/view-development-data.sql` in SSMS to inspect the seeded records without displaying password hashes. `Run` uses a separate build output so it does not overwrite a running normal executable. Do not run two copies of the test profile simultaneously.

To discard all development activity and regenerate fresh dates/passwords, first stop the test website. The following command deletes and recreates **only** the fixed test database; it also verifies the seeder's ownership marker before deletion:

```powershell
./scripts/development-data.ps1 -Action Reset -ConfirmDatabase NexusWorkspace_TestData
```

For a deliberate real email test, register an account with an inbox you own in the test website, then restart with `-Action Run -AllowEmail`. This uses the existing SMTP configuration; seeding itself sends no email. Leave email disabled when using the fictional seed accounts. These records exercise the application; they do not replace manually testing registration or represent real financial transactions.


### Complete admin application review

`/Admin/Approvals` displays complete SQL-backed workspace and expert submissions inside the existing review dialog and standalone detail page. Workspace review includes pricing, hours, services, amenities, every unit, photos, optional floor plan and a read-only 3D arrangement. Expert review includes contact/profile information, specialties, professional background, weekly availability, linked locations and any attached verification documents. Missing information is identified explicitly. Reviewed historical requests show a notice that displayed listing details are current saved data, not an immutable archive of the old application.

Pending workspace images and expert profile images use admin-only, no-store media routes bound to the approval request and correct target. They do not make pending listing photos publicly available. The protected review digest now includes unit rows, services, amenities, floor layout, image content hashes, expert skills and availability, in addition to the existing request/applicant/document checks. Changes require a fresh review before final confirmation. No new tables or data reset are needed.


## Session companion

The session companion is part of the existing consultation details for members, experts and approved company payers. It does not create another booking or charge the wallet.

- Before a confirmed, paid consultation starts, participants can generate preparation questions from the booking topic with the installed local Ollama model.
- From the session start, the assigned expert can save private written notes. Raw notes and unpublished AI drafts are never included in the recipient panel or download.
- After the one-hour session ends, the expert can generate a summary, action items and follow-up points from saved notes. The expert reviews and edits these fields, then explicitly shares them. A manual summary remains available if local AI is offline.
- The booking recipient can mark shared tasks complete and download preparation questions and reviewed notes as a UTF-8 TXT file. Unchanged tasks retain progress when the expert shares a revision.

The additive AddConsultationNotes migration creates consultation_notes. Writes require current account status, a matching security stamp, the actual consultation relationship, eligibility and a matching note rowversion. The final write rechecks access and consultation state inside a short SQL transaction; model inference runs outside that transaction. Mutations require antiforgery tokens, bounded inputs and per-account rate limits. The AI endpoint is fixed to local loopback, with no model tools or database access.

To inspect shared records as the database administrator:

~~~sql
SELECT consultation_id, published_revision, published_at, published_json
FROM dbo.consultation_notes
ORDER BY updated_at DESC;
~~~

Open My bookings > the expert session > details as a member; open Session requests > session details as the expert. Company consultations expose the same companion inside team booking details. Changing the site language controls the language requested from AI. There is no automatic session recording.


## Contextual platform assistant

The existing floating robot now offers local AI assistance and a separate human-support section. A small entry on account pages offers three role-specific suggestions; the planner keeps its existing AI hero and gains a compact assistant button.

Ollama classifies the request using a strict intent/scope/date schema. The classifier receives the user's request, role and current local date, never account rows, balances, private notes or credentials. The application retrieves the permitted facts and builds the response cards and internal links itself. Existing pages still control validation, availability, payment, cancellation, approval and publication. The assistant has no mutation tools, arbitrary SQL, URL generation or access to another actor ID.

Supported account views:

- Member: own reservation shortlist and details, own wallet ledger balance, published session notes with outstanding tasks, and request handoff to workday planning or expert matching.
- Expert: assigned consultation schedule, published session follow-up progress, calendar/profile/earnings shortcuts. Raw notes and unpublished drafts remain outside chat.
- Space owner: own workspace listings and review status, reservations for owned spaces and management shortcuts.
- Approved company representative: bookings and published notes scoped to the linked company, current-month reservation totals separated into paid and committed amounts, and company reports/expert shortcuts.
- Administrator: oldest pending application shortlist and review links. No approval decision is made in chat.

Replies show at most three records. Reservation dates/times use Amman time. Company figures describe reservation visit dates, not invoice accounting totals. An empty result is explicit; the assistant does not invent records or availability. When AI is busy/offline, the typed request and role-specific page links stay available.

Plan/matching handoffs are compressed, protected with ASP.NET Data Protection, bound to the account/security stamp/target and expire after ten minutes. They prefill the original request without submitting, booking or paying. Chat turns remain only in the current page's DOM, limited to the latest two exchanges. No new conversation table or data reset is required. Signed-in context and all AI asks recheck account permissions; asks require antiforgery validation and per-account rate limiting.

The original expert studio remains `/pages/experts.html`. Assistant shortcuts and member matching entry links use this page; protected expert-request handoffs prefill its existing input without submitting. The assistant uses the NEXUS network mark, a bottom-entry launcher and a viewport-bounded panel with fixed header/composer and an independently scrolling middle region. Reduced-motion settings disable its entrance/network animations.

The floating helper now uses the modest NEXUS concierge illustration (hijab, loose long violet coat, wide trousers). It remains fixed on the right, occasionally waves, or briefly hides behind that edge and returns. Gestures pause during typing/scrolling/dialogs and honor reduced-motion settings. Invitations can be dismissed without disabling the assistant. See assets/assistant/README.md for the asset layout and final visual brief.

## Demo checkout verification

The Development checkout supports Visa/Mastercard, Orange Money and CliQ simulations. No external processor is contacted and no real money moves. Select a method, use the supplied demo-account buttons, then reveal the local six-digit verification code to confirm. Codes expire after two minutes; checkout expires after ten minutes. Five incorrect codes lock the checkout, and only two resends are allowed with a 30-second interval.

The server accepts only supplied demo identifiers, stores masked account labels and clears verification material after completion. Full card numbers, CVV values and wallet approval codes are not persisted. A unique payment request and database transaction prevent repeated funding; reservation prices and versions are checked against SQL before payment. Simulation is unavailable outside Development.

## Shared notification inbox

The navigation bell uses the authenticated SQL notification feed across member, expert, owner, company and administrator pages. The feed returns the latest 40 updates and the complete unread count, honours booking-alert preferences and refreshes while the page is visible. Read actions require antiforgery validation and are restricted to the signed-in recipient. Notification text is escaped and external links are rejected. Browser push permission remains an explicit choice in account settings.
