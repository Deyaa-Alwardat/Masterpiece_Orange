## Graduation submission

| Material | Open |
| --- | --- |
| Design, wireframes, and prototype | [Figma and design files](01-Figma/) |
| Interactive presentation | [NEXUS Presentation](https://htmlpreview.github.io/?https://raw.githubusercontent.com/Deyaa-Alwardat/Masterpiece_Orange/main/02-Presentation/NEXUS-Presentation.html) |
| Technical documentation | [NEXUS Documentation PDF](03-Documentation/NEXUS-Documentation.pdf) |
| Booking, payment, and verification notes | [Release addendum](03-Documentation/NEXUS-Release-Addendum.md) |

<h1 align="center">
  <img src="docs/submission/media/nexus-readme-banner.jpg" alt="NEXUS — a workspace booking and expert consultation platform for Jordan" width="900">
</h1>

<p align="center"><strong>A space to work. Expertise to grow.</strong></p>

<p align="center">
  <a href="#a-workday-on-nexus">The workday</a> ·
  <a href="#five-roles">Five roles</a> ·
  <a href="#see-it-in-action">Screens and video</a> ·
  <a href="#run-locally">Setup</a> ·
  <a href="#graduation-submission">Submission</a>
</p>

NEXUS brings workspace booking, desk services, and expert consultations together for people and teams in Jordan. The platform has an English interface and an Arabic right-to-left interface, with separate portals for each role.

## A workday on NEXUS

Imagine you need a quiet desk for the morning and advice on a project in the afternoon.

1. **Find a place.** Search by governorate and date, then compare desks, private rooms, and team spaces.
2. **Pick your spot.** Select an available unit from the workspace layout. Review the time and price before submitting the reservation.
3. **Get help during the visit.** Request available desk services from an eligible reservation, such as print or Wi-Fi assistance.
4. **Meet an expert.** Browse by specialty or describe what you need in the matcher. Review the expert and available times before booking a session.

A company can also reserve on behalf of its team. For a larger event, it can send a venue request, compare proposals, then review a selected offer before booking.

<details>
<summary>What happens if availability or plans change?</summary>

| Situation | What NEXUS does |
| --- | --- |
| A seat is no longer available | Rechecks the unit and time before confirming. |
| A booking is waiting for a decision | Shows its status and any applicable review or payment deadline. |
| An eligible member booking is reported as a no-show | Opens a limited window for one replacement slot. The booking details show the applicable deadline and refund outcome. |
| A company payment needs verification | Keeps the invoice under review until the payment outcome is known. |

</details>

## See it in action

<p align="center">
  <a href="docs/submission/media/nexus-walkthrough.webm"><img src="docs/submission/media/nexus-tour.gif" alt="Screen recording showing the NEXUS home page, workspace directory, expert matching, and desk services" width="740"></a>
</p>

<p align="center"><a href="docs/submission/media/nexus-walkthrough.webm"><strong>Watch or download the full 13-second walkthrough</strong></a></p>

<details>
<summary>View the desktop and Arabic mobile screenshots</summary>

<p align="center">
  <img src="docs/submission/media/product-gallery.jpg" alt="NEXUS workspace search on desktop and desk services in Arabic on mobile" width="740">
</p>

<p align="center">
  <a href="docs/submission/media/home.jpg">Home and 3D preview</a> ·
  <a href="docs/submission/media/workspaces.jpg">Workspace directory</a> ·
  <a href="docs/submission/media/arabic-mobile.jpg">Arabic mobile view</a>
</p>

</details>

## Five roles

| Portal | What you can do |
| --- | --- |
| **Member** | Book a workspace, request desk services, find an expert, and track reservations and wallet activity. |
| **Expert** | Publish availability, review session requests, manage appointments, and track earnings and feedback. |
| **Space Owner** | Publish spaces and units, manage reservations and desk-service requests, and review occupancy and earnings. |
| **Company** | Reserve for a team, request and compare venue offers, and track budgets, bookings, and invoices. |
| **Admin** | Review approval requests, follow up on payments and payouts, handle support tickets, and check administration history. |

## The NEXUS assistant

- **Ask** in Arabic or English to find the right page or check a permitted account record.
- **Match** with experts based on published profiles, specialties, and review information.
- **Plan** a workday with workspace and expert options that account for time, location, and budget.

Ollama runs the model locally. The role-aware assistant retrieves authorized platform records, guides users through multi-step actions, and requires review and confirmation before creating or changing records. Payment continues through the platform checkout. See [the implementation notes](docs/implementation.md).

## Under the hood

| Layer | Technology and files |
| --- | --- |
| Web | C#, ASP.NET Core MVC on .NET 10, Razor, JavaScript, HTML and CSS. Portal features live in [Areas](Areas/). |
| Data | SQL Server and EF Core. Entities live in [Core](Core/) and mappings and migrations in [Infrastructure](Infrastructure/). |
| Frontend | Public styles, scripts, fonts, images, and the 3D workspace experience live in [wwwroot](wwwroot/). Arabic copy is maintained in [translations](translations/). |
| AI | Ollama powers local inference for configured features. |
| Payments and documents | PayPal and JoPACC Sandbox configuration, PDF invoices, and Excel exports. See [PayPal payouts](docs/PayPal-Payouts.md) and [JoPACC Sandbox](docs/JoPACC-Sandbox.md). |

For the expected routes and role boundaries, see the [core routes checklist](docs/core-routes-checklist.md) and [role isolation notes](docs/role-isolation-verification.md).

## Run locally

1. Install the .NET 10 SDK and SQL Server.
2. Open [NEXUS_Masterpiece_Orange.sln](NEXUS_Masterpiece_Orange.sln) in Visual Studio and configure `ConnectionStrings:NexusDatabase` using User Secrets or an environment variable.
3. Select the **NEXUS Masterpiece Orange** launch profile, press F5, and open [localhost:7184](https://localhost:7184/). For a fresh local database, startup applies pending EF Core migrations.

<details>
<summary>Optional AI, sample data, and SQL setup</summary>

- For local AI, run Ollama with the configured model. The day planner uses `gemma3:4b` in development.
- To seed a separate development database, follow the [development data instructions](docs/implementation.md#isolated-development-dataset). The seed accounts are generated locally.
- For manual schema setup, run [NEXUS_Final_Schema.sql](docs/database/NEXUS_Final_Schema.sql) against an empty database. The script contains the database schema without account or booking records.
- Configure SMTP and provider credentials through User Secrets or environment variables. PayPal is disabled by default in base settings. The Sandbox routes are for testing.

</details>

