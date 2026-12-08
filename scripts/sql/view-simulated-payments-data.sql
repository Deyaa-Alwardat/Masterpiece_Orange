-- SSMS: connect to localhost with Windows Authentication, then run this whole file.
-- Read-only: this script does not add users, bookings, funds or payments.
USE [NexusWorkspaceCodeFirstDb];
GO
DECLARE @Email nvarchar(150) = NULL; -- Optionally put your registered email here.

SELECT TOP (50) p.id, u.email, p.provider, p.amount, N'JOD' AS currency,
    p.status, p.booking_id, p.consultation_id, p.wallet_transaction_id,
    p.created_at AS created_utc, p.expires_at AS expires_utc,
    p.completed_at AS completed_utc
FROM dbo.simulated_payments AS p
JOIN dbo.users AS u ON u.id = p.user_id
WHERE @Email IS NULL OR u.email = @Email
ORDER BY p.id DESC;

SELECT u.id, u.email, COALESCE(SUM(w.amount), 0) AS wallet_balance_jod
FROM dbo.users AS u
LEFT JOIN dbo.wallet_transactions AS w ON w.user_id = u.id
WHERE u.role = N'user' AND (@Email IS NULL OR u.email = @Email)
GROUP BY u.id, u.email;

SELECT TOP (50) w.id, u.email, w.type, w.amount, w.method,
    w.description, w.booking_id, w.consultation_id, w.created_at AS created_utc
FROM dbo.wallet_transactions AS w
JOIN dbo.users AS u ON u.id = w.user_id
WHERE @Email IS NULL OR u.email = @Email
ORDER BY w.id DESC;

-- Expected: zero rows. Every successful simulation has exactly one matching credit.
SELECT p.id AS inconsistent_payment
FROM dbo.simulated_payments AS p
LEFT JOIN dbo.wallet_transactions AS w ON w.id = p.wallet_transaction_id
WHERE (p.status = N'succeeded' AND
      (w.id IS NULL OR w.user_id <> p.user_id OR w.amount <> p.amount OR w.type <> N'topup'))
   OR (p.status <> N'succeeded' AND p.wallet_transaction_id IS NOT NULL);
