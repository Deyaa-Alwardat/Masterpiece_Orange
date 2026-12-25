# NEXUS — release addendum

This note accompanies the original graduation-project documentation dated 23 December 2026. The original document is preserved; where its version or setup language predates the submission build, use the following release information.

## Database and setup
The release candidate includes 40 Entity Framework Core migrations for SQL Server. The primary local database is `NexusWorkspaceCodeFirstDb`. Keep local records and credentials private; the reusable project is distributed with source, migrations, and schema rather than a populated database. Apply migrations to the intended database; use the schema script only on a new, empty database.

## Booking fees and discounts
Standard Member and Company bookings use a 6% customer service fee. New Company Venue Offers use 12%; previously issued offers retain their quoted rate. The 8% Space Owner and 10% Expert commissions are deducted from the provider's base charge. Provider-funded discounts come from the provider's share.

## No-show policy
For eligible paid personal workspace bookings using the internal wallet, a no-show confirmed by the Space Owner or Administrator triggers a 24-hour grace period. The member may renew the booking once during that period. If it is not renewed by the deadline, 50% of the eligible amount is retained and the remaining 50% is refunded to the member's internal wallet. This does not apply to all booking types or external payment methods, and no live charge is implied.

## Payments and verification scope
PayPal runs in Sandbox for the verified local setup. CliQ and internal wallet accounting use the application's payment records; Visa has been removed from the customer payment options. Live bank transfers, live card charges and production payouts have not been verified.

The final local verification checklist covers the role-specific portals, account/data isolation, booking and venue-offer workflows, notification and messaging flows, AI responses based on permitted application data, reporting/export, and responsive interface behavior. Individual scenarios must be interpreted according to the final QA results; this is not a claim of production acceptance, exhaustive coverage, or live settlement.
