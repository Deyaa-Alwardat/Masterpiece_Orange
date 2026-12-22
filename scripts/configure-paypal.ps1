param([ValidateSet('Live','Sandbox')][string]$Mode = 'Live')
$ErrorActionPreference = 'Stop'
# Run interactively on the application server. Credentials go to .NET user secrets,
# never appsettings.json, browser scripts, git, or command-line argument values.
# Production hosting should supply the same PayPal__* keys through its secret store.
$projectPath = Join-Path $PSScriptRoot '../NEXUS_Masterpiece_Orange.csproj'
$clientId = Read-Host "PayPal $Mode Client ID"
$merchantId = Read-Host "PayPal $Mode merchant ID"
$usdRateText = Read-Host 'Your disclosed checkout conversion rate: USD per 1 JOD'
$usdRate = 0m
if (-not [decimal]::TryParse($usdRateText, [Globalization.NumberStyles]::Number, [Globalization.CultureInfo]::InvariantCulture, [ref]$usdRate) -or $usdRate -le 0 -or $usdRate -gt 100) { throw 'Enter a positive rate using a decimal point.' }
if ([string]::IsNullOrWhiteSpace($clientId) -or [string]::IsNullOrWhiteSpace($merchantId)) { throw 'Client ID and merchant ID are required.' }
$secureSecret = Read-Host "PayPal $Mode Secret" -AsSecureString
$secretPointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secureSecret)
try {
    $settings = @{
        'PayPal:Enabled' = 'true'; 'PayPal:Environment' = $Mode
        'PayPal:ClientId' = $clientId.Trim(); 'PayPal:MerchantId' = $merchantId.Trim()
        'PayPal:ClientSecret' = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($secretPointer)
        'PayPal:UsdPerJod' = $usdRate.ToString([Globalization.CultureInfo]::InvariantCulture)
    }
    if ([string]::IsNullOrWhiteSpace($settings['PayPal:ClientSecret'])) { throw 'A secret is required.' }
    $settings | ConvertTo-Json -Compress | dotnet user-secrets set --project $projectPath
    if ($LASTEXITCODE -ne 0) { throw 'Could not save PayPal credentials.' }
}
finally {
    [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($secretPointer)
    if ($settings) { $settings.Clear() }
    $secureSecret.Dispose()
}
Write-Host 'Configuration saved. Restart the app. Live mode requires a database without demo wallet funds; never point Live at the development dataset.'
