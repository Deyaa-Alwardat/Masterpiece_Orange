# Provider PayPal payouts (Sandbox integration)
This is separate from PayPal Checkout: experts and owners request withdrawals from completed earnings, administrators review, then the worker submits a PayPal payout using the server-generated reference. Local status remains approved/reserved until the provider returns a matching successful item; a verified failed, denied or returned item releases the reserved amount. An ambiguous result stays reserved. Bank/CliQ/Orange Money remain internal records, not provider transfers.

## Safe test configuration
The feature is **disabled by default**. It requires Development, the existing PayPal Sandbox configuration, and an explicitly named database matching the prefix NexusWorkspace_PayoutQA_. It refuses the main database and all Live mode requests. Never copy sample or QA balances into a live settlement account. Use only Sandbox recipient accounts.
Set process environment variables PayPal__PayoutsEnabled=true and PayPal__PayoutsTestDatabase to the exact dedicated test database, with ConnectionStrings__NexusDatabase pointed to that same database. Apply the additive migration there first. The integration reuses the existing locally configured Sandbox API credentials; do not place them in source control.

The request screen is available through Expert > Earnings wallet and Space Owner > Financials. The administrator has the usual Financials review workflow, with PayPal-specific review details and status. Rates are fixed at review; records carry the USD amount and original JOD amount.

## Verified
- SQL integration checks on NexusWorkspace_PayoutQA_20261224: 31 passed, including owner/expert review, approval, reserved funds, verified failure, provider success, receipt mismatch, and duplicate protection. HTTP provider responses were local test doubles.
- Actual PayPal Sandbox OAuth confirmed Payouts scope. PayPal's documented simulator returned HTTP 201 (pending), HTTP 403 (expected test rejection) and HTTP 200 (success). No actual funds were transferred.
- An authenticated QA expert rendered the new request and review in the browser, with 5 JOD converted to 7.05 USD in both stages, without confirming a transfer. The 390px responsive form had no horizontal overflow.
- Official API: https://developer.paypal.com/api/payouts
- Provider simulator: https://developer.paypal.com/api/payouts/test-go-live

## Production release gate (not yet enabled)
A production PayPal Business account must have Payouts access and actual funded balance. Before removing the intentional Sandbox-only code guard, implement and audit verified funding provenance for completed earnings (no simulated wallet topups or manually recorded invoice payments), separate live ledger/database, approved recipients, provider fees and exchange-rate policy, verified reconciliation/webhooks including reversed/refunded payouts, operator approval and monitoring, and sandbox end-to-end transfer to a verified test recipient. Verify merchant eligibility and compliance with current PayPal and applicable requirements. Do not treat simulated payments or existing historical statuses as genuine funds.
