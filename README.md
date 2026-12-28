# NEXUS

## Graduation submission

**[Open the interactive presentation](https://htmlpreview.github.io/?https://raw.githubusercontent.com/Deyaa-Alwardat/Masterpiece_Orange/main/02-Presentation/NEXUS-Presentation.html) | [View technical documentation](https://github.com/Deyaa-Alwardat/Masterpiece_Orange/blob/main/03-Documentation/NEXUS-Documentation.pdf)**

A workspace booking and expert consultation platform built with ASP.NET Core MVC, Entity Framework Core and SQL Server. It provides member, expert, space-owner, company and administrator portals, local AI assistance through Ollama, messaging, notifications, PayPal checkout integration and provider payout workflows.

## Product preview

**[Watch the 13-second walkthrough](docs/submission/media/nexus-walkthrough.webm)** · [Run locally](#run-locally) · [Submission documents](#submission-documents)

<p align="center">
  <a href="docs/submission/media/nexus-walkthrough.webm"><img src="docs/submission/media/home.jpg" alt="Play the NEXUS walkthrough. The opening screen shows the interactive workspace model." width="740"></a>
</p>

<p align="center">
  <a href="docs/submission/media/product-gallery.jpg"><img src="docs/submission/media/product-gallery.jpg" alt="The desktop workspace directory and the Arabic desk services page on mobile." width="740"></a>
</p>

<p align="center">
  <a href="docs/submission/media/workspaces.jpg">Workspace directory</a> ·
  <a href="docs/submission/media/arabic-mobile.jpg">Arabic mobile view</a>
</p>

## Project structure

- **Areas/**: features grouped by role, including their controllers, services, view models and views.
- **Controllers/** and **Views/**: shared MVC entry points and layouts.
- **Core/**: database entities and interfaces.
- **Infrastructure/**: database context, mappings, repositories, migrations and optional development seed data.
- **wwwroot/**: the only location for public HTML, CSS, JavaScript, images and fonts. Edit frontend assets here.
- **translations/**: editable translation dictionary and language rules.
- **scripts/**: translation/style generation, development-data commands and read-only SQL inspection helpers.
- **Properties/**: Visual Studio launch profiles.
- **docs/**: design documents, database reference, asset sources and detailed feature documentation.
- **App_Data/**: private verification uploads; these files are excluded from Git.

## Run locally

1. Open `NEXUS_Masterpiece_Orange.sln` in Visual Studio with the .NET 10 SDK installed.
2. Start local SQL Server and configure the `NexusDatabase` connection string using User Secrets or environment variables.
3. Choose **NEXUS Masterpiece Orange** and press F5. The normal profile uses `NexusWorkspaceCodeFirstDb` by default; pending EF Core migrations apply at startup.
4. Keep the normal profile pointed to `NexusWorkspaceCodeFirstDb`. Optional development data is isolated and is not required to run the platform.

To prepare the optional seed on a new machine, run from the project directory:

`powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\development-data.ps1 -Action Seed`

Generated development login details are stored locally at `%LOCALAPPDATA%\NEXUS\DevelopmentData\accounts.json`, outside the repository. SMTP and other credentials belong in User Secrets, not source files. Local AI requires Ollama with the configured model, currently `gemma3:4b`.

## Frontend and database

Public asset URLs such as `/css/...` and `/assets/...` map to files inside `wwwroot`; do not recreate duplicate frontend folders in the project root. After editing the Arabic dictionary, run `node scripts/build-translations.js`.

EF Core entities and migrations define the active database schema. `docs/database/NEXUS_Database.sql` is an original design reference. Read-only SQL helpers under `scripts/sql` inspect application data; choose the database used by the running profile.

The repository ships the database schema and migrations, not live records or backup files. To create the final schema manually in SQL Server Management Studio, select an empty user database and run [NEXUS_Final_Schema.sql](docs/database/NEXUS_Final_Schema.sql). It applies all 40 migrations and does not include account or booking data. Use the [read-only database check](scripts/sql/nexus-main-database.sql) to confirm the main catalog. Company venue requests support multi-day events, comparing offers, editing before the first offer, and withdrawal before acceptance. New Venue Offers include a 12% NEXUS fee paid by the company on the room package and paid add-ons. Standard company and member bookings keep their regular 6% default; owner commission remains separate.

PayPal supports sandbox and live configuration. Sandbox checkout and simulated payment flows do not move real funds. Live checkout requires valid merchant configuration, and live payouts require separate production activation, merchant approval and verified funding. PayPal is disabled by default in the checked-in base settings. Keep provider credentials and environment-specific configuration local. See [PayPal payout integration](docs/PayPal-Payouts.md) and [JoPACC CliQ sandbox and test card checkout](docs/JoPACC-Sandbox.md).

## Submission documents

- **[01 - Figma](01-Figma/)**: final wireframe, mockups (dark/light), and interactive prototype.
- **[02 - Presentation](02-Presentation/)**: interactive HTML presentation.
- **[03 - Documentation](03-Documentation/)**: technical documentation and release addendum.

- [NEXUS Technical Documentation (PDF)](03-Documentation/NEXUS-Documentation.pdf)
- [NEXUS Presentation (interactive HTML)](https://htmlpreview.github.io/?https://raw.githubusercontent.com/Deyaa-Alwardat/Masterpiece_Orange/main/02-Presentation/NEXUS-Presentation.html)
- [Release addendum](03-Documentation/NEXUS-Release-Addendum.md): final database, fees, no-show recovery and verification scope.

## Source control

Git files are preserved. Build output (`bin`, `obj`), Visual Studio state (`.vs`), private uploads, local secrets and diagnostic output are excluded by `.gitignore`. The SDK and Visual Studio recreate their local folders automatically.

Detailed implementation notes are in [docs/implementation.md](docs/implementation.md).

## Conversational assistant

Signed-in roles can ask questions naturally. The assistant answers nearest-reservation questions using current, scoped SQL records and shows expert recommendations inline using published profile evidence and verified review statistics. It supports short follow-ups such as the next reservation or prices of suggested experts. Chat is limited to verified NEXUS product information and permitted account records. It does not teach general SQL/programming or answer external topics. Unknown questions receive a bounded clarification rather than unrestricted model generation. Nearby-space requests ask for a governorate when location is missing, then show published options without inventing GPS distances or live availability. The chat supports expand/restore, readable code blocks and compact follow-up suggestions. Account rows and private expert notes are never sent to the model.

Conversation context is protected, tied to the account, role and security stamp, expires after 20 minutes, and keeps at most two recent user questions and a short prior public guidance answer. It stays in page memory; New conversation clears it. The assistant cannot charge, cancel, book, approve or publish. Those actions remain on their reviewed confirmation pages. Chat expert comparisons do not create saved-search rows.

Platform how-to knowledge lives in `Areas/AI/Services/PlatformGuide.cs`: verified payment methods and steps, role-specific navigation, messaging, reservations, cancellation, session notes, owner setup and admin review. Update this catalog when product workflows change. Common guidance remains available without model inference. Workspace opening hours are read directly from published SQL records; an unspecified space requires selection and missing hours are reported honestly. Only public product guidance and user questions reach the model. No private hours/drafts, bank details or write operations are exposed through chat.

Session preparation uses four fixed questions about the booked topic: desired outcome, a relevant example, previous attempts and constraints. No external technical questions are generated. AI note drafts are extractive: each summary/task/follow-up must match an excerpt of the saved notes, after whitespace normalization; unsupported text is rejected before saving. This verifies text provenance, not the truth of the original notes or the semantic appropriateness of an action. The assigned expert must review, edit and explicitly share the result.

## Reservation and portal consistency

Workspace hours have one typed parser. Unknown schedules cannot be booked; legacy valid AM/PM schedules normalize to 24-hour times. New daily reservations snapshot their opening/closing time; historical records without a saved time retain their original timing. Signed reviews check the schedule as well as pricing. The workspace picker uses the same 30-minute grid as the server.

Manual unpaid workspace requests have a review deadline (default 24 hours, capped by their start). The administrator can set `booking_review_hours` for new requests. A background worker sends one reminder, expires unpaid overdue requests, releases units and records notifications/audit entries. Future legacy pending requests receive a fresh grace window; paid/approved records are excluded. Expired manual holds stop blocking availability immediately. Migration `AddWorkspaceReviewDeadlines` adds nullable metadata without deleting records.

The planner uses the same expert matcher and specialty-evidence ranking as the expert directory, then applies date, slot and remaining-budget checks. Historical rule-based searches remain readable; the retired expert-creation API directs clients to the current directory.

Sign-in verifies the password and selected account type against the stored role. Private MVC areas and API operations enforce role authorization on the server, and a changed account security stamp invalidates older sessions. Per-account attempt protection supplements the IP limiter. All MVC/API writes require antiforgery validation. Portal screens keep their primary tasks ahead of assistance; mobile uses a compact assistant button without a welcome overlay.
