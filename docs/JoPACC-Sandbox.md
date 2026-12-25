# JoPACC CliQ Sandbox and test card checkout

## What is implemented

NEXUS keeps PayPal, the internal wallet, the existing subscription and reservation flows, and the existing checkout theme. **CliQ is a bank-transfer payment rail, not a card gateway.** The Test Card option is a separate educational flow. Its four inputs have no HTML names, so only the restricted demo scenario is submitted to the server; cardholder name, number, expiry and CVV do not leave the browser or enter the database. The existing verification and settlement steps are still required. Never type real card details into this demo.

For real card payments retain the payment provider's secure hosted checkout or use the provider's documented hosted fields/tokenization; do not send card data to CliQ or NEXUS.

## Local sandbox (no external calls)

The Development-only local fallback is not an official JoPACC sandbox API. It uses deterministic test aliases with no bank calls:

| Alias | Result |
| --- | --- |
| 0790000000 / nexus.demo | Pending at creation, succeeded on server confirmation |
| 0790000002 / nexus.pending | Remains pending until expired/cancelled |
| 0790000001 / nexus.decline | Failed |
| Any other alias | Rejected |

Start an isolated database using the existing development-data script:

    powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\development-data.ps1 -Action Seed
    powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\development-data.ps1 -Action Run

This uses NexusWorkspace_TestData, never the primary database. Development test accounts are generated locally. Keep their credentials private. To force local-only testing, set the following configuration in your test process (do not override the normal application configuration):

    JoPACC__Enabled=true
    JoPACC__Environment=Sandbox
    JoPACC__AllowLocalFallback=true
    JoPACC__RemoteApiEnabled=false

For a local fallback, leave BaseUrl, TokenUrl, ClientId and ClientSecret unset. If any remote settings are supplied, the service fails closed unless the explicit remote switch and complete credentials are both present. Do not enable the remote switch until the provider's authorized API contract is verified. Non-Sandbox environments are prohibited for this integration.

## NEXUS endpoints and verification

- POST /Payments/JoPacc/Start: signed-in member/company, validated request, anti-forgery token, server-computed reservation/invoice/plan amount in JOD and unique request ID.
- GET /Payments/JoPacc/Checkout/{id}: transaction summary and status, restricted to its owner.
- POST /Payments/JoPacc/Confirm: checks status on the backend; pending is not treated as settled. Final settlement updates the applicable wallet/reservation/invoice/subscription inside a transaction.
- POST /Payments/JoPacc/Cancel: closes a pending local test transaction; remote cancellation requirements must be validated before external use.
- GET /Admin/Financials?tab=jopacc: authorized administrative history, with totals, status, transaction reference, message ID, confirmation ID, amount and timestamp.
- The EF migration 20261225160000_AddJoPaccTransactions creates the transaction table and indexes. The checked-in model snapshot and final schema include it.

The transaction reference is derived from the authenticated account and request ID. Duplicate requests reuse the same transaction, and final confirmations are idempotent. The database records status, amount, currency, message/confirmation IDs, created/confirmed times and target IDs, not card data.

## Remote JoPACC Sandbox API: contract verification outstanding

Official JoPACC public material describes request-to-pay, bank/mobile wallet authorization and ISO 20022 interoperability. It also explains that direct system access is through eligible participating financial entities. Public product descriptions do not establish the exact merchant Sandbox token endpoint, HTTP request/payment status endpoints, request/response JSON, certificates, test identities or final settlement codes for this specific integration.

Official sources:
- https://www.jopacc.com/what-we-do/systems-platforms/instant-payment-system-cliq/cliq-services
- https://www.jopacc.com/what-we-do/systems-platforms/instant-payment-system-cliq/cliq-features
- https://www.jopacc.com/who-we-are/governance

An existing HTTP adapter in JoPaccCliQGateway is present but the token scope, /request and /request/{messageId} routes, payload and status mapping are **provisional and unverified**. They must not be represented as official or used for real payment. Obtain the authorized Domestic CliQ Sandbox OpenAPI/Swagger or participant integration guide from JoPACC or the sponsoring bank/acquirer. Before activation verify authentication (including any required certificate/signature), payer and creditor identification, exact JOD amount, immutable request reference, idempotency contract, final settlement status/amount/currency/reference matching, pending and failure events, expiry/cancellation/reconciliation and the prescribed sandbox accounts end-to-end.

Config keys are JoPACC:BaseUrl, JoPACC:TokenUrl, JoPACC:ClientId, JoPACC:ClientSecret, JoPACC:CreditorIban, JoPACC:CreditorAlias, JoPACC:PurposeCode. Store authorized values using .NET User Secrets or environment variables, not source files, logs or chat. Leave JoPACC:RemoteApiEnabled=false until contract validation and sandbox-only verification are complete.

No real funds were charged. Local simulated credits and statuses are not bank receipts.

## QA result — 2026-12-25

- Latest .NET build: 0 errors, 0 warnings.
- 40/40 migrations applied to the new isolated NexusWorkspace_TestData database.
- 21/21 isolated pricing, workspace-hours, local gateway and EF model checks passed.
- 44/44 end-to-end HTTP cases passed against the isolated app, including concurrent idempotent creation, repeated confirmation, pending and decline, cross-account authorization, administrative history filters, company invoice settlement, subscription pricing/duplicate protection, and Visa/declined demo verification.
- 8/8 JavaScript logic checks passed: formatting, expiry/CVV validation, invalid details clearing and submission of the fixed demo scenario only.
- 32/32 core routes passed against the fixed app. Database audit found zero duplicate wallet credit groups.
- The normal database and running normal app were not modified or restarted during testing. They need the new compiled source and migration at the next normal application startup.
- No external JoPACC API call was made; official remote endpoint verification is outstanding.

### Local deployment

After isolated verification, migration 40 was applied to NexusWorkspaceCodeFirstDb. The main JoPACC table was initially empty; no test records were copied. The temporary NexusWorkspace_TestData database and generated test account file were removed at the project owner's request. The running normal app still requires a rebuild/restart to load the updated code.
