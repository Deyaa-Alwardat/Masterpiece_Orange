param(
    [ValidateSet('Seed', 'Run', 'Status', 'Reset')]
    [string] $Action = 'Seed',
    [string] $ConfirmDatabase = '',
    [switch] $AllowEmail
)

$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$buildFolder = Join-Path $env:LOCALAPPDATA 'NEXUS\DevelopmentData\build'
$previousEnvironment = $env:ASPNETCORE_ENVIRONMENT
$previousDotnetEnvironment = $env:DOTNET_ENVIRONMENT

if ($Action -eq 'Reset' -and $ConfirmDatabase -cne 'NexusWorkspace_TestData') {
    throw 'Reset deletes this test database and recreates its seed. Stop its website, then pass -ConfirmDatabase NexusWorkspace_TestData.'
}

try {
    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    $env:DOTNET_ENVIRONMENT = 'Development'
    Push-Location -LiteralPath $projectRoot
    try {
        # A separate output avoids locking the normal Visual Studio executable.
        & dotnet build 'NEXUS_Masterpiece_Orange.csproj' --output $buildFolder --verbosity quiet
        if ($LASTEXITCODE -ne 0) { throw 'Build failed. No database preparation was started.' }
        $arguments = @((Join-Path $buildFolder 'NEXUS_Masterpiece_Orange.dll'), '--TestData:Enabled=true')
        if ($Action -eq 'Run') {
            $arguments += '--urls=https://localhost:7284;http://localhost:5284'
            $arguments += "--TestData:AllowEmail=$($AllowEmail.IsPresent.ToString().ToLowerInvariant())"
            Write-Host 'Test website: https://localhost:7284/Users/Account/Login'
            Write-Host 'Database: NexusWorkspace_TestData. Stop with Ctrl+C.'
        } else {
            $arguments += "--TestData:Action=$($Action.ToLowerInvariant())"
            if ($Action -eq 'Reset') { $arguments += "--TestData:ConfirmReset=$ConfirmDatabase" }
        }
        & dotnet @arguments
        if ($LASTEXITCODE -ne 0) { throw 'The development data command failed. Check the error above.' }
    } finally { Pop-Location }
} finally {
    $env:ASPNETCORE_ENVIRONMENT = $previousEnvironment
    $env:DOTNET_ENVIRONMENT = $previousDotnetEnvironment
}
