-- Use the same SQL Server instance and company account as the running application.
USE [NexusWorkspaceCodeFirstDb];
GO
DECLARE @Email nvarchar(150) = N'YOUR_REGISTERED_EMAIL';
DECLARE @Days int = 90; -- 30, 90 or 365
DECLARE @Kind varchar(10) = 'all'; -- all, spaces or sessions
DECLARE @Payment varchar(10) = 'all'; -- all, paid or unpaid
DECLARE @Today date = CONVERT(date, SYSDATETIMEOFFSET() AT TIME ZONE 'Jordan Standard Time');
DECLARE @From date = DATEADD(day, 1 - @Days, @Today);
DECLARE @CompanyId int = (
    SELECT u.company_id FROM dbo.users u JOIN dbo.companies c ON c.id = u.company_id
    WHERE u.email = @Email AND u.role = 'company' AND u.status = 'active' AND c.status = 'approved'
);

;WITH Activity AS (
    SELECT b.id, CAST('spaces' AS varchar(10)) AS kind, b.booking_date AS service_date,
           s.name AS item, u.name AS representative, b.status, b.payment_status, b.pay_by,
           b.total_fee AS reservation_value,
           (SELECT COUNT(*) FROM dbo.booking_units units WHERE units.booking_id = b.id) AS units
    FROM dbo.bookings b JOIN dbo.spaces s ON s.id = b.space_id JOIN dbo.users u ON u.id = b.user_id
    WHERE b.company_id = @CompanyId AND b.payer = 'company'
    UNION ALL
    SELECT c.id, 'sessions', c.session_date, expert_user.name, representative.name,
           c.status, c.payment_status, c.pay_by, c.total_fee, 0
    FROM dbo.consultations c JOIN dbo.experts e ON e.id = c.expert_id
    JOIN dbo.users expert_user ON expert_user.id = e.user_id
    JOIN dbo.users representative ON representative.id = c.user_id
    WHERE c.company_id = @CompanyId AND c.payer = 'company'
), Filtered AS (
    SELECT * FROM Activity
    WHERE service_date BETWEEN @From AND @Today
      AND status NOT IN ('cancelled', 'declined', 'expired') AND payment_status <> 'refunded'
      AND NOT (status = 'approved' AND payment_status <> 'paid' AND pay_by IS NOT NULL AND pay_by <= SYSUTCDATETIME())
      AND (@Kind = 'all' OR kind = @Kind)
      AND (@Payment = 'all' OR @Payment = 'paid' AND payment_status = 'paid'
           OR @Payment = 'unpaid' AND payment_status IN ('unpaid', 'invoiced'))
)
SELECT id, kind, service_date, item, representative, status, payment_status, units, reservation_value,
       SUM(CASE WHEN payment_status = 'paid' THEN reservation_value ELSE 0 END) OVER () AS report_paid_value,
       SUM(CASE WHEN payment_status IN ('unpaid','invoiced') THEN reservation_value ELSE 0 END) OVER () AS report_unpaid_value,
       COUNT(*) OVER () AS report_reservations,
       SUM(units) OVER () AS report_unit_reservations
FROM Filtered ORDER BY service_date DESC, kind, id DESC;
