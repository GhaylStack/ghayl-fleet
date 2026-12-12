#requires -Version 5.1
<#
.SYNOPSIS
Starts an isolated, loopback-only Ghayl Fleet Docker evaluation on Windows.
.DESCRIPTION
Requires Docker Desktop in Linux-container mode. Generates a private .env on
first run using the shipped installer, preserves it on subsequent runs, builds
images locally and starts services. Never deletes volumes, data or credentials.
No host .NET SDK or Node.js installation is required.
#>
[CmdletBinding()]
param(
    [switch]$NoBuild,
    [Alias('h')][switch]$Help
)

Set-PSDebug -Off
$ErrorActionPreference = 'Stop'

if ($Help) {
    Write-Output 'Usage: powershell -NoProfile -File run-local.ps1 [-NoBuild]'
    Write-Output 'From the extracted source directory, prepare and start the loopback-only Docker installation.'
    Write-Output '-NoBuild reuses existing local images. Existing credentials and data are preserved.'
    exit 0
}

try {
    if ($env:OS -ne 'Windows_NT') {
        throw 'This command is for Windows. Use deploy/docker/setup.sh and docker compose on Linux/macOS.'
    }
    $fleetRoot = $PSScriptRoot
    $fleetDirectory = Join-Path $fleetRoot 'deploy\docker'
    $fleetSetup = Join-Path $fleetDirectory 'setup.ps1'
    $fleetCompose = Join-Path $fleetDirectory 'docker-compose.yml'
    $fleetEnvironment = Join-Path $fleetDirectory '.env'
    if (-not (Test-Path -LiteralPath $fleetSetup -PathType Leaf) -or -not (Test-Path -LiteralPath $fleetCompose -PathType Leaf)) {
        throw 'The downloaded source is incomplete: deploy/docker/setup.ps1 or docker-compose.yml is missing.'
    }

    # Run the installer in this PowerShell process. If Docker Desktop's executable
    # was not on PATH, the installer adds a known install directory for this
    # process only, so the Compose startup below can find the same Docker CLI.
    & $fleetSetup -NonInteractive
    if ($LASTEXITCODE -ne 0) {
        throw 'Local configuration was not accepted. No container startup was attempted.'
    }
    if (-not (Test-Path -LiteralPath $fleetEnvironment -PathType Leaf)) {
        throw 'Local .env was not found after setup. No container startup was attempted.'
    }

    # This convenience command is strictly a localhost evaluation launcher.
    # Do not accidentally expose an existing operator-modified configuration
    # through its published ports: remote deployment uses docs/OPERATIONS.md.
    $fleetSettings = @{}
    foreach ($fleetLine in [System.IO.File]::ReadAllLines($fleetEnvironment)) {
        if ($fleetLine -match '^([A-Za-z_][A-Za-z0-9_]*)=(.*)$') {
            $fleetSettings[$Matches[1]] = $Matches[2]
        }
    }
    # Resolve older settings without rewriting a user's local environment file.
    foreach ($key in @($fleetSettings.Keys)) {
        if ($key.StartsWith('FSH_', [StringComparison]::Ordinal)) {
            $current = 'GHAYL_' + $key.Substring(4)
            if (-not $fleetSettings.ContainsKey($current)) {
                $fleetSettings[$current] = $fleetSettings[$key]
            } elseif ($fleetSettings[$current] -cne $fleetSettings[$key]) {
                throw "Conflicting local settings for $current."
            }
        }
    }
    if ($fleetSettings['GHAYL_BIND_HOST'] -cne '127.0.0.1') {
        throw 'run-local requires GHAYL_BIND_HOST=127.0.0.1; use the operator deployment guide for other hosts.'
    }
    foreach ($fleetKey in @('GHAYL_API_URL', 'GHAYL_ADMIN_URL', 'GHAYL_DASHBOARD_URL', 'GHAYL_S3_PUBLIC_URL')) {
        $fleetOrigin = $null
        # Only a bare browser origin on the address actually published by the
        # launcher is supported. Uri.IsLoopback alone accepts userinfo, paths,
        # queries, fragments and other loopback addresses (including IPv6).
        # Reject those before the URL can reach Compose or be printed.
        if (-not $fleetSettings.ContainsKey($fleetKey) -or
            $fleetSettings[$fleetKey] -cnotmatch '^http://(?:localhost|127\.0\.0\.1)(?::[1-9][0-9]{0,4})?\z' -or
            -not [Uri]::TryCreate($fleetSettings[$fleetKey], [UriKind]::Absolute, [ref]$fleetOrigin) -or
            $fleetOrigin.Port -lt 1 -or $fleetOrigin.Port -gt 65535) {
            throw ('run-local requires a bare loopback HTTP origin (localhost or 127.0.0.1, with no credentials, path, query or fragment) for ' + $fleetKey + '; no containers were started.')
        }
    }

    $fleetDocker = Get-Command docker -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $fleetDocker) { throw 'Docker CLI unavailable after setup. No containers were started.' }
    # Compose gives inherited process variables precedence over --env-file.
    # Inspect the resolved service model, not only the raw .env. Its JSON
    # contains credentials, so capture it in memory and never print it.
    $fleetComposeArguments = @('compose', '--project-directory', $fleetDirectory,
                               '--env-file', $fleetEnvironment, '-f', $fleetCompose)
    try {
        $fleetResolvedJson = & $fleetDocker.Source @fleetComposeArguments config --format json 2>$null | Out-String
        if ($LASTEXITCODE -ne 0) { throw 'Compose config failed' }
        $fleetResolved = ConvertFrom-Json -InputObject $fleetResolvedJson -ErrorAction Stop
    }
    catch {
        throw 'Cannot verify effective Compose configuration; no containers were started.'
    }
    finally {
        $fleetResolvedJson = $null
    }
    if (-not $fleetResolved.services) {
        throw 'Compose did not return expected services; no containers were started.'
    }
    foreach ($fleetService in $fleetResolved.services.PSObject.Properties) {
        if ($fleetService.Value.network_mode -eq 'host') {
            throw 'run-local does not allow host networking; no containers were started.'
        }
        foreach ($fleetPort in @($fleetService.Value.ports)) {
            if ($null -ne $fleetPort -and $fleetPort.host_ip -cne '127.0.0.1') {
                throw 'Effective Compose port binding is not loopback-only; remove conflicting environment settings before retrying.'
            }
        }
    }
    $fleetEffectiveOrigins = @{
        GHAYL_API_URL = $fleetResolved.services.admin.environment.GHAYL_API_URL
        GHAYL_ADMIN_URL = $fleetResolved.services.api.environment.CorsOptions__AllowedOrigins__0
        GHAYL_DASHBOARD_URL = $fleetResolved.services.api.environment.CorsOptions__AllowedOrigins__1
        GHAYL_S3_PUBLIC_URL = $fleetResolved.services.api.environment.Storage__S3__PresignServiceUrl
    }
    foreach ($fleetKey in $fleetEffectiveOrigins.Keys) {
        if ($fleetEffectiveOrigins[$fleetKey] -cne $fleetSettings[$fleetKey]) {
            throw ('Effective Compose origin differs from .env for ' + $fleetKey + '; no containers were started.')
        }
    }
    if ($fleetResolved.services.dashboard.environment.GHAYL_API_URL -cne $fleetSettings['GHAYL_API_URL'] -or
        $fleetResolved.services.admin.environment.GHAYL_DASHBOARD_URL -cne $fleetSettings['GHAYL_DASHBOARD_URL']) {
        throw 'Effective client origins differ from .env; no containers were started.'
    }
    # A loopback bind can still be wrong if the shell overrides a published
    # port while the saved browser URL remains unchanged. Check each advertised
    # HTTP endpoint against the resolved TCP mapping before starting anything.
    $fleetEndpointMappings = @(
        @{ Service = 'api'; Target = 8080; Origin = 'GHAYL_API_URL' }
        @{ Service = 'admin'; Target = 80; Origin = 'GHAYL_ADMIN_URL' }
        @{ Service = 'dashboard'; Target = 80; Origin = 'GHAYL_DASHBOARD_URL' }
        @{ Service = 'rustfs'; Target = 9000; Origin = 'GHAYL_S3_PUBLIC_URL' }
    )
    foreach ($fleetMapping in $fleetEndpointMappings) {
        $fleetEndpointService = $fleetResolved.services.PSObject.Properties[$fleetMapping.Service]
        $fleetExpectedPort = ([Uri]$fleetSettings[$fleetMapping.Origin]).Port
        $fleetMatches = @()
        if ($fleetEndpointService) {
            $fleetMatches = @($fleetEndpointService.Value.ports | Where-Object {
                $null -ne $_ -and $_.target -eq $fleetMapping.Target -and
                ($_.protocol -eq 'tcp' -or -not $_.protocol)
            })
        }
        if ($fleetMatches.Count -ne 1 -or
            [string]$fleetMatches[0].published -cne [string]$fleetExpectedPort) {
            throw ('Effective Compose port does not match ' + $fleetMapping.Origin + '; remove conflicting environment settings or correct the saved port and URL together. No containers were started.')
        }
    }
    $fleetResolved = $null

    $fleetArguments = $fleetComposeArguments + @('up', '-d')
    if ($NoBuild) { $fleetArguments += '--no-build' } else { $fleetArguments += '--build' }
    Write-Output '[Fleet] Starting loopback-only Docker services. Existing volumes and .env are preserved.'
    & $fleetDocker.Source @fleetArguments
    if ($LASTEXITCODE -ne 0) {
        throw 'Docker Compose startup failed. Inspect docker compose ps/logs in deploy/docker; no volumes were deleted.'
    }
    & $fleetDocker.Source compose --project-directory $fleetDirectory --env-file $fleetEnvironment -f $fleetCompose ps -a
    if ($LASTEXITCODE -ne 0) { throw 'Containers started, but docker compose ps failed. Inspect them manually.' }

    Write-Output ''
    Write-Output '[Fleet] Docker startup command completed. Verify the service health before using the application.'
    Write-Output ('Admin:     ' + $fleetSettings['GHAYL_ADMIN_URL'])
    Write-Output ('Dashboard: ' + $fleetSettings['GHAYL_DASHBOARD_URL'])
    Write-Output 'Admin sign-in: root / admin@root.com; see SEED_ADMIN_PASSWORD in private deploy/docker/.env.'
    Write-Output 'For the actual first-run sequence, open docs/FIRST-RUN.md.'
}
catch {
    Write-Error ('[Fleet] ' + $_.Exception.Message) -ErrorAction Continue
    exit 1
}
