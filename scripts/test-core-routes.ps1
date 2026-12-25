param(
    [string]$BaseUrl = "https://localhost:7184",
    [switch]$SkipCertificateCheck
)

$ErrorActionPreference = "Stop"
$BaseUrl = $BaseUrl.TrimEnd('/')

if ($SkipCertificateCheck) {
    [System.Net.ServicePointManager]::ServerCertificateValidationCallback = { $true }
}

function Invoke-Check {
    param(
        [string]$Name,
        [string]$Path,
        [int[]]$ExpectedStatus,
        [string]$Method = "GET",
        [string]$ExpectedLocationContains = "",
        [switch]$CheckSecurityHeaders
    )

    $url = "$BaseUrl$Path"
    $status = 0
    $location = ""
    $headers = $null

    try {
        $req = [System.Net.HttpWebRequest]::Create($url)
        $req.Method = $Method
        $req.AllowAutoRedirect = $false
        $req.Timeout = 10000
        $req.UserAgent = "NEXUS-CoreRoutesSmokeTest/1.0"
        if ($Method -eq "POST") {
            $req.ContentLength = 0
        }
        $resp = $req.GetResponse()
        $status = [int]$resp.StatusCode
        $location = [string]$resp.Headers["Location"]
        $headers = $resp.Headers
        $resp.Close()
    }
    catch [System.Net.WebException] {
        if ($_.Exception.Response) {
            $resp = $_.Exception.Response
            $status = [int]$resp.StatusCode
            $location = [string]$resp.Headers["Location"]
            $headers = $resp.Headers
            $resp.Close()
        }
        else {
            return [PSCustomObject]@{ Result = "FAIL"; Name = $Name; Path = $Path; Status = "ERR"; Detail = $_.Exception.Message }
        }
    }

    $ok = $ExpectedStatus -contains $status
    $detail = "HTTP $status"
    if ($ExpectedLocationContains -and $ok) {
        if ($location -notlike "*$ExpectedLocationContains*") {
            $ok = $false
            $detail = "HTTP $status, unexpected Location: $location"
        }
        else {
            $detail = "HTTP $status -> $location"
        }
    }

    if ($CheckSecurityHeaders -and $ok -and $headers) {
        $missing = @()
        if ($headers["X-Content-Type-Options"] -ne "nosniff") { $missing += "X-Content-Type-Options" }
        if (-not $headers["X-Frame-Options"]) { $missing += "X-Frame-Options" }
        if (-not $headers["Referrer-Policy"]) { $missing += "Referrer-Policy" }
        if (-not $headers["Permissions-Policy"]) { $missing += "Permissions-Policy" }
        if ($headers["Cross-Origin-Opener-Policy"] -ne "same-origin-allow-popups") { $missing += "Cross-Origin-Opener-Policy" }
        if ($missing.Count -gt 0) {
            $ok = $false
            $detail += " | missing headers: $($missing -join ', ')"
        }
        else {
            $detail += " | headers OK"
        }
    }

    return [PSCustomObject]@{
        Result = if ($ok) { "PASS" } else { "FAIL" }
        Name   = $Name
        Path   = $Path
        Status = $status
        Detail = $detail
    }
}

$checks = @(
    # Public MVC views
    (Invoke-Check -Name "Home index"             -Path "/"                          -ExpectedStatus @(200) -CheckSecurityHeaders),
    (Invoke-Check -Name "Home about"             -Path "/Home/About"                -ExpectedStatus @(200)),
    (Invoke-Check -Name "Home contact"           -Path "/Home/Contact"              -ExpectedStatus @(200)),
    (Invoke-Check -Name "Home legal"             -Path "/Home/Legal"                -ExpectedStatus @(200)),
    (Invoke-Check -Name "Home experts"           -Path "/Home/Experts"              -ExpectedStatus @(200)),
    (Invoke-Check -Name "Home services"          -Path "/Home/Services"             -ExpectedStatus @(200)),
    (Invoke-Check -Name "Spaces directory"       -Path "/Spaces/Spaces"             -ExpectedStatus @(200, 503)),
    (Invoke-Check -Name "Login page"             -Path "/Users/Account/Login"       -ExpectedStatus @(200) -CheckSecurityHeaders),
    (Invoke-Check -Name "Register page"          -Path "/Users/Account/Register"    -ExpectedStatus @(200)),
    (Invoke-Check -Name "Forgot password page"   -Path "/Users/Account/ForgotPassword" -ExpectedStatus @(200)),

    # Public read-only JSON endpoints
    (Invoke-Check -Name "Session JSON"           -Path "/Home/Session"              -ExpectedStatus @(200)),
    (Invoke-Check -Name "Assistant context"      -Path "/AI/Assistant/Context"      -ExpectedStatus @(200, 503)),
    (Invoke-Check -Name "Expert catalog"         -Path "/AI/ExpertBooking/Catalog"  -ExpectedStatus @(200, 503)),
    (Invoke-Check -Name "Public offers API"      -Path "/api/v1/offers"             -ExpectedStatus @(200, 503)),

    # Protected MVC portals must challenge anonymous requests (302 to Login)
    (Invoke-Check -Name "User dashboard guard"   -Path "/Users/Dashboard"           -ExpectedStatus @(302) -ExpectedLocationContains "/Users/Account/Login"),
    (Invoke-Check -Name "Expert dashboard guard" -Path "/Experts/Dashboard"         -ExpectedStatus @(302) -ExpectedLocationContains "/Users/Account/Login"),
    (Invoke-Check -Name "Owner dashboard guard"  -Path "/Owners/Dashboard"          -ExpectedStatus @(302) -ExpectedLocationContains "/Users/Account/Login"),
    (Invoke-Check -Name "Company dashboard guard"-Path "/Companies/Dashboard"       -ExpectedStatus @(302) -ExpectedLocationContains "/Users/Account/Login"),
    (Invoke-Check -Name "Admin dashboard guard"  -Path "/Admin/Dashboard"           -ExpectedStatus @(302) -ExpectedLocationContains "/Users/Account/Login"),
    (Invoke-Check -Name "Subscriptions guard"    -Path "/Payments/Subscriptions"    -ExpectedStatus @(302) -ExpectedLocationContains "/Users/Account/Login"),
    (Invoke-Check -Name "Promotions guard"       -Path "/Promotions"                -ExpectedStatus @(302) -ExpectedLocationContains "/Users/Account/Login"),

    # Protected APIs must return 401 (never 200 or redirect)
    (Invoke-Check -Name "Admin API guard"        -Path "/api/v1/admin/dashboard"    -ExpectedStatus @(401)),
    (Invoke-Check -Name "Pass API guard"         -Path "/api/v1/pass"               -ExpectedStatus @(401)),
    (Invoke-Check -Name "TopUps API guard"       -Path "/api/v1/wallet/top-ups/mine" -ExpectedStatus @(401)),
    (Invoke-Check -Name "Earnings API guard"     -Path "/api/v1/earnings"           -ExpectedStatus @(401)),
    (Invoke-Check -Name "Messages API guard"     -Path "/api/v1/messages/threads"   -ExpectedStatus @(401)),
    (Invoke-Check -Name "Notifications guard"    -Path "/Common/Notifications/Feed" -ExpectedStatus @(401)),

    # Legacy HTML redirects and fail-closed guard
    (Invoke-Check -Name "Legacy login redirect"  -Path "/pages/login.html"          -ExpectedStatus @(302) -ExpectedLocationContains "/Users/Account/Login"),
    (Invoke-Check -Name "Legacy admin redirect"  -Path "/pages/admin-dashboard.html" -ExpectedStatus @(302) -ExpectedLocationContains "/Admin/Dashboard"),
    (Invoke-Check -Name "Legacy checkout redirect" -Path "/pages/checkout.html"     -ExpectedStatus @(302) -ExpectedLocationContains "/Home/LegacyReservation"),
    (Invoke-Check -Name "Unmapped legacy blocked"-Path "/pages/admin-unknown.html"  -ExpectedStatus @(404)),

    # Regression: LogoutConfirmed accepts POST (without antiforgery token it must return 400, not 405)
    (Invoke-Check -Name "Logout POST antiforgery"-Path "/Users/Account/LogoutConfirmed" -Method "POST" -ExpectedStatus @(400))
)

$checks | Format-Table Result, Name, Path, Status, Detail -AutoSize

$failed = @($checks | Where-Object { $_.Result -ne "PASS" })
Write-Host ""
Write-Host ("Total: {0} | Passed: {1} | Failed: {2}" -f $checks.Count, ($checks.Count - $failed.Count), $failed.Count)

if ($failed.Count -gt 0) {
    exit 1
}
