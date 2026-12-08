# NEXUS

A workspace booking and expert consultation platform built with ASP.NET Core MVC, Entity Framework Core and SQL Server. It provides member, expert, space-owner, company and administrator portals, local AI assistance through Ollama, messaging, notifications and educational payment simulation.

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
3. Choose the normal project profile and press F5. Pending EF Core migrations are applied at startup.
4. To use the existing seeded database and accounts, select **NEXUS Development Data**. This uses `NexusWorkspace_TestData` and does not reset existing data.

To prepare the optional seed on a new machine, run from the project directory:

`powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\development-data.ps1 -Action Seed`

Generated development login details are stored locally at `%LOCALAPPDATA%\NEXUS\DevelopmentData\accounts.json`, outside the repository. SMTP and other credentials belong in User Secrets, not source files. Local AI requires Ollama with the configured model, currently `gemma3:4b`.

## Frontend and database

Public asset URLs such as `/css/...` and `/assets/...` map to files inside `wwwroot`; do not recreate duplicate frontend folders in the project root. After editing the Arabic dictionary, run `node scripts/build-translations.js`.

EF Core entities and migrations define the active database schema. `docs/database/NEXUS_Database.sql` is an original design reference. Read-only SQL helpers under `scripts/sql` inspect application data; choose the database used by the running profile.

The payment feature is a Development-only simulation. It accepts supplied demo identifiers and verification codes; no real money is transferred.

## Source control

Git files are preserved. Build output (`bin`, `obj`), Visual Studio state (`.vs`), private uploads, local secrets and diagnostic output are excluded by `.gitignore`. The SDK and Visual Studio recreate their local folders automatically.

Detailed implementation notes are in [docs/implementation.md](docs/implementation.md).
