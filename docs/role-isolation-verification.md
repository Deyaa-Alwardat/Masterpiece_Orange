# Role isolation verification — 2026-12-24
- Server-side sign-in requires the selected account type to match the authenticated database role. A correct password for a different role cannot create a new session or change role claims.
- All protected MVC portal areas have a server-side area guard plus their controller attributes. Public catalogue pages remain public; private portal data and customer booking actions are role-restricted.
- Legacy booking creation/payment, personal wallet top-ups, subscription access, company profile/meetings/invoices, desk services, reviews, availability and AI matching have explicit role boundaries.
- Protected legacy HTML paths redirect to protected actions; unmapped protected HTML fails closed. API access failures use HTTP 401/403 rather than returning a sign-in page.
- Isolated SQL database: NexusWorkspace_RoleQA_20261224; five synthetic test logins. No original data edits or payments.
- Verified over local HTTPS: 399 route/API/legacy/public/guest and representative sign-in checks passed; an additional 20 wrong-role login combinations passed (all rejected); 6 existing-session and stale-cookie checks passed. These include an expert attempting Member, Space Owner, Company and Admin sign-in, direct access to their protected routes, and role-switch attempts with an existing cookie.
- Build: zero errors or warnings. The local Visual Studio instance must be restarted to load compiled server changes. No GitHub push performed.
