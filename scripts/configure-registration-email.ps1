# Configure registration email locally. No sender or credentials are stored in Git.
[CmdletBinding()]
param([string]$Email)
$ErrorActionPreference='Stop'
$project=Join-Path $PSScriptRoot '../NEXUS_Masterpiece_Orange.csproj'
if(!$Email){$Email=Read-Host 'Registration sender email'}
if($Email -notmatch '^[^\s@]+@[^\s@]+\.[^\s@]+$'){throw 'Enter a valid sender email.'}
$secret=Read-Host 'Google App Password for the sender' -AsSecureString
try {
    $credential=[pscredential]::new($Email,$secret)
    $password=$credential.GetNetworkCredential().Password.Replace(' ','')
    if($password.Length -ne 16){throw 'Enter the 16-character Google App Password.'}
    @{'RegistrationSmtp:From'=$Email;'RegistrationSmtp:Username'=$Email;'RegistrationSmtp:Password'=$password} |
        ConvertTo-Json -Compress | dotnet user-secrets set --project $project | Out-Null
    if($LASTEXITCODE -ne 0){throw 'Failed to save the SMTP configuration.'}
} finally {
    $secret.Dispose()
    Remove-Variable credential,password -ErrorAction SilentlyContinue
}
