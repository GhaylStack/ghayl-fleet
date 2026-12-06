#requires -Version 5.1
<#
.SYNOPSIS
Verifies run-local.ps1 with an isolated fake Docker CLI on Windows.
.DESCRIPTION
Does not create real containers or contact Docker Desktop. All generated .env
files are confined to disposable test copies and removed after the contract.
#>
[CmdletBinding()]
param([string]$EvidencePath)

Set-PSDebug -Off
$ErrorActionPreference = 'Stop'
$fleetRepository = Split-Path -Parent $PSScriptRoot
if (-not $EvidencePath) { $EvidencePath = Join-Path $fleetRepository '.artifacts/start-windows/evidence.json' }
$EvidencePath = [IO.Path]::GetFullPath($EvidencePath)
$fleetChecks = [Collections.Generic.List[string]]::new()
$fleetPassed = $false
$fleetFailure = $null
$fleetTemporary = $null
$tracked = @('PATH', 'COMPOSE_PROJECT_NAME', 'FLEET_START_TRACE', 'FLEET_START_MODE',
    'FSH_BIND_HOST', 'FSH_API_URL', 'FSH_ADMIN_URL', 'FSH_DASHBOARD_URL', 'FSH_S3_PUBLIC_URL')
$original = @{}
foreach ($name in $tracked) { $original[$name] = [Environment]::GetEnvironmentVariable($name, 'Process') }

function Confirm-FleetStart {
    param([bool]$Condition, [string]$Label)
    if (-not $Condition) { throw $Label }
    $fleetChecks.Add($Label)
    Write-Output ('PASS ' + $Label)
}
function New-FleetStartCase {
    param([string]$Name)
    $project = Join-Path $fleetTemporary $Name
    $deploy = Join-Path $project 'deploy/docker'
    [void][IO.Directory]::CreateDirectory($deploy)
    foreach ($file in @('setup.ps1', '.env.example', 'docker-compose.yml')) {
        Copy-Item -LiteralPath (Join-Path $fleetRepository ('deploy/docker/' + $file)) -Destination (Join-Path $deploy $file)
    }
    Copy-Item -LiteralPath (Join-Path $fleetRepository 'run-local.ps1') -Destination (Join-Path $project 'run-local.ps1')
    Copy-Item -LiteralPath (Join-Path $fleetRepository 'run-local.cmd') -Destination (Join-Path $project 'run-local.cmd')
    return $project
}
function Invoke-FleetStart {
    param([string]$Directory, [string]$Options = '')
    $start = [Diagnostics.ProcessStartInfo]::new()
    $start.FileName = $fleetPowerShell
    $start.Arguments = '-NoProfile -File "' + (Join-Path $Directory 'run-local.ps1') + '" ' + $Options
    $start.WorkingDirectory = $Directory
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    $process = [Diagnostics.Process]::new()
    $process.StartInfo = $start
    try {
        if (-not $process.Start()) { throw 'Could not start the isolated Windows contract process' }
        $stdout = $process.StandardOutput.ReadToEndAsync()
        $stderr = $process.StandardError.ReadToEndAsync()
        if (-not $process.WaitForExit(90000)) {
            $process.Kill()
            $process.WaitForExit()
            throw 'Windows local launcher contract timed out'
        }
        return [pscustomobject]@{ ExitCode = $process.ExitCode
            Output = $stdout.GetAwaiter().GetResult() + $stderr.GetAwaiter().GetResult() }
    }
    finally { $process.Dispose() }
}

try {
    if ($env:OS -ne 'Windows_NT') { throw 'Windows host required' }
    $fleetPowerShell = Join-Path $env:SystemRoot 'System32/WindowsPowerShell/v1.0/powershell.exe'
    if (-not (Test-Path -LiteralPath $fleetPowerShell -PathType Leaf)) { throw 'Windows PowerShell 5.1 unavailable' }
    $fleetTemporary = Join-Path ([IO.Path]::GetTempPath()) ('ghayl-fleet-start-' + [Guid]::NewGuid().ToString('N'))
    [void][IO.Directory]::CreateDirectory($fleetTemporary)
    $mock = Join-Path $fleetTemporary 'fake-docker'
    [void][IO.Directory]::CreateDirectory($mock)
    $trace = Join-Path $fleetTemporary 'commands.log'
    $encoding = [Text.UTF8Encoding]::new($false)
    [IO.File]::WriteAllText((Join-Path $mock 'docker.cmd'), @'
@echo off
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -File "%~dp0docker-mock.ps1" %*
exit /b %ERRORLEVEL%
'@, $encoding)
    [IO.File]::WriteAllText((Join-Path $mock 'docker-mock.ps1'), @'
$ErrorActionPreference = 'Stop'
Add-Content -LiteralPath $env:FLEET_START_TRACE -Value ($args -join ' ')
if ($args[0] -eq 'compose' -and $args -contains 'version') { Write-Output 'Fake Compose'; exit 0 }
if ($args[0] -eq 'info') {
    if ($env:FLEET_START_MODE -eq 'daemon-failure') { exit 11 }
    Write-Output 'linux'; exit 0
}
if ($args[0] -eq 'volume' -and $args[1] -eq 'ls') { exit 0 }
if ($args[0] -eq 'ps') { exit 0 }
if ($args[0] -eq 'compose' -and $args -contains 'config' -and $args -contains '--quiet') {
    if ($env:FLEET_START_MODE -eq 'invalid-config') { exit 12 }
    $envIndex = [Array]::IndexOf($args, '--env-file')
    if ($envIndex -lt 0 -or -not (Test-Path -LiteralPath $args[$envIndex + 1] -PathType Leaf)) { exit 13 }
    exit 0
}
if ($args[0] -eq 'compose' -and $args -contains 'config' -and $args -contains 'json') {
    if ($env:FLEET_START_MODE -eq 'invalid-resolved-config') {
        [Console]::Error.WriteLine('MOCK_PRIVATE_CONFIG_DIAGNOSTIC')
        exit 16
    }
    $index = [Array]::IndexOf($args, '--env-file')
    $settings = @{}
    foreach ($line in [IO.File]::ReadAllLines($args[$index + 1])) {
        if ($line -match '^([A-Za-z_][A-Za-z_0-9]*)=(.*)
    if (-not ($args -contains '-d') -or (-not ($args -contains '--build') -and -not ($args -contains '--no-build'))) { exit 14 }
    Write-Output 'Fake Docker Compose startup'
    exit 0
}
if ($args[0] -eq 'compose' -and $args -contains 'ps' -and $args -contains '-a') {
    Write-Output 'Fake containers running'; exit 0
}
exit 99
'@, $encoding)

    # Keep fake-CLI cases independent of the host environment.
    foreach ($key in @('FSH_BIND_HOST','FSH_API_URL','FSH_ADMIN_URL','FSH_DASHBOARD_URL','FSH_S3_PUBLIC_URL')) {
        [Environment]::SetEnvironmentVariable($key, $null, 'Process')
    }
    $env:PATH = $mock
    $env:COMPOSE_PROJECT_NAME = 'fleet-windows-start-' + [Guid]::NewGuid().ToString('N')
    $env:FLEET_START_TRACE = $trace
    $env:FLEET_START_MODE = 'success'
    $found = Get-Command docker -CommandType Application -ErrorAction Stop | Select-Object -First 1
    Confirm-FleetStart ($found.Source -eq (Join-Path $mock 'docker.cmd')) 'Only fake Docker CLI can be reached by launcher'

    $project = New-FleetStartCase 'fresh with spaces'
    $first = Invoke-FleetStart $project
    $privateEnv = Join-Path $project 'deploy/docker/.env'
    Confirm-FleetStart ($first.ExitCode -eq 0 -and (Test-Path -LiteralPath $privateEnv -PathType Leaf)) 'One command creates local private configuration and runs Compose'
    $bytesBefore = [IO.File]::ReadAllBytes($privateEnv)
    $settings = @{}
    foreach ($line in [IO.File]::ReadAllLines($privateEnv)) {
        if ($line -match '^([A-Za-z_][A-Za-z0-9_]*)=(.*)$') { $settings[$Matches[1]] = $Matches[2] }
    }
    Confirm-FleetStart ($settings['FSH_BIND_HOST'] -eq '127.0.0.1' -and $settings['FSH_API_URL'] -eq 'http://localhost:8080') 'Launcher only exposes generated loopback endpoints'
    foreach ($key in @('JWT_SIGNING_KEY','SEED_ADMIN_PASSWORD','POSTGRES_PASSWORD','REDIS_PASSWORD','RUSTFS_SECRET_KEY')) {
        if ($first.Output.Contains($settings[$key])) { throw 'Generated credential appeared in startup output' }
    }
    Confirm-FleetStart $true 'Launcher output does not disclose generated credentials'
    $firstTrace = [IO.File]::ReadAllText($trace)
    Confirm-FleetStart ($firstTrace -match 'up -d --build' -and $firstTrace -match 'compose .*ps -a') 'First invocation builds images and checks Compose services'

    $second = Invoke-FleetStart $project '-NoBuild'
    $bytesAfter = [IO.File]::ReadAllBytes($privateEnv)
    $secondTrace = [IO.File]::ReadAllText($trace)
    Confirm-FleetStart ($second.ExitCode -eq 0 -and
        [Convert]::ToBase64String($bytesBefore) -ceq [Convert]::ToBase64String($bytesAfter) -and
        $secondTrace -match 'up -d --no-build') 'NoBuild reuses Docker images and preserves all existing configuration bytes'
    $beforeUnsafe = @($secondTrace -split '\r?\n' | Where-Object { $_ -match 'up -d' }).Count

    # The saved configuration remains safe. Inherited overrides must not
    # bypass the launcher's loopback and browser-origin guard.
    $env:FSH_BIND_HOST = '0.0.0.0'
    $overriddenBind = Invoke-FleetStart $project '-NoBuild'
    Remove-Item Env:FSH_BIND_HOST
    $afterOverride = @(([IO.File]::ReadAllText($trace)) -split '\r?\n' | Where-Object { $_ -match 'up -d' }).Count
    Confirm-FleetStart ($overriddenBind.ExitCode -ne 0 -and $afterOverride -eq $beforeUnsafe) 'Effective public bind from process environment blocks startup despite a safe .env'

    $env:FSH_API_URL = 'https://example.invalid'
    $overriddenOrigin = Invoke-FleetStart $project '-NoBuild'
    Remove-Item Env:FSH_API_URL
    $afterOrigin = @(([IO.File]::ReadAllText($trace)) -split '\r?\n' | Where-Object { $_ -match 'up -d' }).Count
    Confirm-FleetStart ($overriddenOrigin.ExitCode -ne 0 -and $afterOrigin -eq $beforeUnsafe) 'Effective external API origin from process environment blocks startup'

    $env:FLEET_START_MODE = 'invalid-resolved-config'
    $invalidResolved = Invoke-FleetStart $project '-NoBuild'
    $env:FLEET_START_MODE = 'success'
    $afterInvalid = @(([IO.File]::ReadAllText($trace)) -split '\r?\n' | Where-Object { $_ -match 'up -d' }).Count
    Confirm-FleetStart ($invalidResolved.ExitCode -ne 0 -and $afterInvalid -eq $beforeUnsafe -and
        -not $invalidResolved.Output.Contains('MOCK_PRIVATE_CONFIG_DIAGNOSTIC')) 'Unverifiable effective configuration fails closed without printing raw diagnostics'
    Confirm-FleetStart ([Convert]::ToBase64String($bytesBefore) -ceq [Convert]::ToBase64String([IO.File]::ReadAllBytes($privateEnv))) 'Rejected effective configuration leaves .env unchanged'

    # PowerShell's WriteAllLines produces CRLF on Windows; a bare "$" would
    # match before LF but *after* CR, silently leaving the original binding.
    $unsafeContents = [IO.File]::ReadAllText($privateEnv) -replace '(?m)^FSH_BIND_HOST=127\.0\.0\.1(?=\r?$)', 'FSH_BIND_HOST=0.0.0.0'
    if ($unsafeContents -notmatch '(?m)^FSH_BIND_HOST=0\.0\.0\.0(?=\r?$)') {
        throw 'Test fixture did not establish a non-loopback bind host'
    }
    [IO.File]::WriteAllText($privateEnv, $unsafeContents, $encoding)
    $unsafe = Invoke-FleetStart $project '-NoBuild'
    $afterUnsafe = @(([IO.File]::ReadAllText($trace)) -split '\r?\n' | Where-Object { $_ -match 'up -d' }).Count
    Confirm-FleetStart ($unsafe.ExitCode -ne 0 -and $beforeUnsafe -eq $afterUnsafe) 'Launcher refuses public bind host before starting any Compose service'

    $env:FLEET_START_MODE = 'daemon-failure'
    $withoutDaemon = New-FleetStartCase 'daemon failure'
    $daemonResult = Invoke-FleetStart $withoutDaemon
    Confirm-FleetStart ($daemonResult.ExitCode -ne 0 -and
        -not (Test-Path -LiteralPath (Join-Path $withoutDaemon 'deploy/docker/.env'))) 'Unavailable Docker daemon blocks startup without creating secrets'

    $all = [IO.File]::ReadAllText($trace)
    Confirm-FleetStart (-not ($all -match '(?m)(^|\s)(down|rm|prune|volume rm)(\s|$)')) 'Launcher requests no volume deletion or destructive cleanup'
    $fleetPassed = $true
}
catch {
    $fleetFailure = $_.Exception.GetType().Name + ': ' + $_.Exception.Message
    Write-Output ('FAIL ' + $fleetFailure)
}
finally {
    foreach ($name in $tracked) { [Environment]::SetEnvironmentVariable($name, $original[$name], 'Process') }
    if ($fleetTemporary -and (Test-Path -LiteralPath $fleetTemporary)) {
        Remove-Item -LiteralPath $fleetTemporary -Recurse -Force -ErrorAction SilentlyContinue
    }
    [void][IO.Directory]::CreateDirectory((Split-Path -Parent $EvidencePath))
    $evidence = [ordered]@{
        completedAtUtc = [DateTime]::UtcNow.ToString('o')
        passed = $fleetPassed
        checks = $fleetChecks.ToArray()
        failure = $fleetFailure
        scope = 'Windows PowerShell 5.1 one-command launcher verified with an isolated fake Docker CLI; real Docker Desktop, containers and actual Windows application startup were not tested.'
    }
    [IO.File]::WriteAllText($EvidencePath, ($evidence | ConvertTo-Json -Depth 5), [Text.UTF8Encoding]::new($false))
}
if (-not $fleetPassed) { exit 1 }
exit 0
) { $settings[$Matches[1]] = $Matches[2] }
    }
    # Model Compose interpolation precedence: process values win over .env.
    foreach ($key in @('FSH_BIND_HOST','FSH_API_URL','FSH_ADMIN_URL','FSH_DASHBOARD_URL','FSH_S3_PUBLIC_URL')) {
        $override = [Environment]::GetEnvironmentVariable($key, 'Process')
        if ($null -ne $override) { $settings[$key] = $override }
    }
    $ports = @(@{ host_ip = $settings.FSH_BIND_HOST; published = '8080'; target = 8080 })
    @{
        services = @{
            api = @{ ports = $ports; environment = @{
                CorsOptions__AllowedOrigins__0 = $settings.FSH_ADMIN_URL
                CorsOptions__AllowedOrigins__1 = $settings.FSH_DASHBOARD_URL
                Storage__S3__PresignServiceUrl = $settings.FSH_S3_PUBLIC_URL
            } }
            admin = @{ ports = $ports; environment = @{
                FSH_API_URL = $settings.FSH_API_URL
                FSH_DASHBOARD_URL = $settings.FSH_DASHBOARD_URL
            } }
            dashboard = @{ ports = $ports; environment = @{ FSH_API_URL = $settings.FSH_API_URL } }
        }
    } | ConvertTo-Json -Depth 8 -Compress
    exit 0
}
if ($args[0] -eq 'compose' -and $args -contains 'up') {
    if (-not ($args -contains '-d') -or (-not ($args -contains '--build') -and -not ($args -contains '--no-build'))) { exit 14 }
    Write-Output 'Fake Docker Compose startup'
    exit 0
}
if ($args[0] -eq 'compose' -and $args -contains 'ps' -and $args -contains '-a') {
    Write-Output 'Fake containers running'; exit 0
}
exit 99
'@, $encoding)

    $env:PATH = $mock
    $env:COMPOSE_PROJECT_NAME = 'fleet-windows-start-' + [Guid]::NewGuid().ToString('N')
    $env:FLEET_START_TRACE = $trace
    $env:FLEET_START_MODE = 'success'
    $found = Get-Command docker -CommandType Application -ErrorAction Stop | Select-Object -First 1
    Confirm-FleetStart ($found.Source -eq (Join-Path $mock 'docker.cmd')) 'Only fake Docker CLI can be reached by launcher'

    $project = New-FleetStartCase 'fresh with spaces'
    $first = Invoke-FleetStart $project
    $privateEnv = Join-Path $project 'deploy/docker/.env'
    Confirm-FleetStart ($first.ExitCode -eq 0 -and (Test-Path -LiteralPath $privateEnv -PathType Leaf)) 'One command creates local private configuration and runs Compose'
    $bytesBefore = [IO.File]::ReadAllBytes($privateEnv)
    $settings = @{}
    foreach ($line in [IO.File]::ReadAllLines($privateEnv)) {
        if ($line -match '^([A-Za-z_][A-Za-z0-9_]*)=(.*)$') { $settings[$Matches[1]] = $Matches[2] }
    }
    Confirm-FleetStart ($settings['FSH_BIND_HOST'] -eq '127.0.0.1' -and $settings['FSH_API_URL'] -eq 'http://localhost:8080') 'Launcher only exposes generated loopback endpoints'
    foreach ($key in @('JWT_SIGNING_KEY','SEED_ADMIN_PASSWORD','POSTGRES_PASSWORD','REDIS_PASSWORD','RUSTFS_SECRET_KEY')) {
        if ($first.Output.Contains($settings[$key])) { throw 'Generated credential appeared in startup output' }
    }
    Confirm-FleetStart $true 'Launcher output does not disclose generated credentials'
    $firstTrace = [IO.File]::ReadAllText($trace)
    Confirm-FleetStart ($firstTrace -match 'up -d --build' -and $firstTrace -match 'compose .*ps -a') 'First invocation builds images and checks Compose services'

    $second = Invoke-FleetStart $project '-NoBuild'
    $bytesAfter = [IO.File]::ReadAllBytes($privateEnv)
    $secondTrace = [IO.File]::ReadAllText($trace)
    Confirm-FleetStart ($second.ExitCode -eq 0 -and
        [Convert]::ToBase64String($bytesBefore) -ceq [Convert]::ToBase64String($bytesAfter) -and
        $secondTrace -match 'up -d --no-build') 'NoBuild reuses Docker images and preserves all existing configuration bytes'
    $beforeUnsafe = @($secondTrace -split '\r?\n' | Where-Object { $_ -match 'up -d' }).Count

    # PowerShell's WriteAllLines produces CRLF on Windows; a bare "$" would
    # match before LF but *after* CR, silently leaving the original binding.
    $unsafeContents = [IO.File]::ReadAllText($privateEnv) -replace '(?m)^FSH_BIND_HOST=127\.0\.0\.1(?=\r?$)', 'FSH_BIND_HOST=0.0.0.0'
    if ($unsafeContents -notmatch '(?m)^FSH_BIND_HOST=0\.0\.0\.0(?=\r?$)') {
        throw 'Test fixture did not establish a non-loopback bind host'
    }
    [IO.File]::WriteAllText($privateEnv, $unsafeContents, $encoding)
    $unsafe = Invoke-FleetStart $project '-NoBuild'
    $afterUnsafe = @(([IO.File]::ReadAllText($trace)) -split '\r?\n' | Where-Object { $_ -match 'up -d' }).Count
    Confirm-FleetStart ($unsafe.ExitCode -ne 0 -and $beforeUnsafe -eq $afterUnsafe) 'Launcher refuses public bind host before starting any Compose service'

    $env:FLEET_START_MODE = 'daemon-failure'
    $withoutDaemon = New-FleetStartCase 'daemon failure'
    $daemonResult = Invoke-FleetStart $withoutDaemon
    Confirm-FleetStart ($daemonResult.ExitCode -ne 0 -and
        -not (Test-Path -LiteralPath (Join-Path $withoutDaemon 'deploy/docker/.env'))) 'Unavailable Docker daemon blocks startup without creating secrets'

    $all = [IO.File]::ReadAllText($trace)
    Confirm-FleetStart (-not ($all -match '(?m)(^|\s)(down|rm|prune|volume rm)(\s|$)')) 'Launcher requests no volume deletion or destructive cleanup'
    $fleetPassed = $true
}
catch {
    $fleetFailure = $_.Exception.GetType().Name + ': ' + $_.Exception.Message
    Write-Output ('FAIL ' + $fleetFailure)
}
finally {
    foreach ($name in $tracked) { [Environment]::SetEnvironmentVariable($name, $original[$name], 'Process') }
    if ($fleetTemporary -and (Test-Path -LiteralPath $fleetTemporary)) {
        Remove-Item -LiteralPath $fleetTemporary -Recurse -Force -ErrorAction SilentlyContinue
    }
    [void][IO.Directory]::CreateDirectory((Split-Path -Parent $EvidencePath))
    $evidence = [ordered]@{
        completedAtUtc = [DateTime]::UtcNow.ToString('o')
        passed = $fleetPassed
        checks = $fleetChecks.ToArray()
        failure = $fleetFailure
        scope = 'Windows PowerShell 5.1 one-command launcher verified with an isolated fake Docker CLI; real Docker Desktop, containers and actual Windows application startup were not tested.'
    }
    [IO.File]::WriteAllText($EvidencePath, ($evidence | ConvertTo-Json -Depth 5), [Text.UTF8Encoding]::new($false))
}
if (-not $fleetPassed) { exit 1 }
exit 0
