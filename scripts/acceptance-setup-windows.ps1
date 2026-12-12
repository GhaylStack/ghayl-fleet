#requires -Version 5.1
<#
.SYNOPSIS
Checks the Windows setup contract using an isolated fake Docker CLI.
.DESCRIPTION
This does not start Docker, containers or a Fleet installation. Only copies of
the shipped setup/template/Compose files in a new temporary directory are used.
PATH is restricted to the fake docker.cmd directory for every child process.
Evidence contains check names only, never generated credentials or CLI output.
#>
[CmdletBinding()]
param([string]$EvidencePath)

Set-PSDebug -Off
$ErrorActionPreference = 'Stop'
$fleetRepository = Split-Path -Parent $PSScriptRoot
if (-not $EvidencePath) {
    $EvidencePath = Join-Path $fleetRepository '.artifacts/setup-windows/evidence.json'
}
$EvidencePath = [System.IO.Path]::GetFullPath($EvidencePath)
$fleetTemporary = $null
$fleetPassed = $false
$fleetFailure = $null
$fleetChecks = [System.Collections.Generic.List[string]]::new()
$fleetEnvironmentNames = @('PATH', 'COMPOSE_PROJECT_NAME', 'FLEET_SETUP_TEST_MODE', 'FLEET_SETUP_TEST_TRACE', 'DOCKER_HOST', 'DOCKER_CONTEXT')
$fleetOriginalEnvironment = @{}
foreach ($fleetName in $fleetEnvironmentNames) {
    $fleetOriginalEnvironment[$fleetName] = [Environment]::GetEnvironmentVariable($fleetName, 'Process')
}

function Confirm-FleetContract {
    param([bool]$Condition, [string]$Label)
    if (-not $Condition) { throw $Label }
    $fleetChecks.Add($Label)
    Write-Output ('PASS ' + $Label)
}

function New-FleetTestCase {
    param([string]$Name)
    $directory = Join-Path $fleetTemporary $Name
    [void][System.IO.Directory]::CreateDirectory($directory)
    foreach ($filename in @('setup.ps1', '.env.example', 'docker-compose.yml')) {
        Copy-Item -LiteralPath (Join-Path $fleetSource $filename) -Destination (Join-Path $directory $filename)
    }
    return $directory
}

function Invoke-FleetTestSetup {
    param([string]$Directory, [string]$Mode = 'fresh')
    $env:FLEET_SETUP_TEST_MODE = $Mode
    $start = [System.Diagnostics.ProcessStartInfo]::new()
    $start.FileName = $fleetPowerShell
    # Windows filenames cannot contain a quote. No environment values or
    # credentials are placed on the command line.
    $start.Arguments = '-NoProfile -File "' + (Join-Path $Directory 'setup.ps1') + '" -NonInteractive'
    $start.WorkingDirectory = $Directory
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    $process = [System.Diagnostics.Process]::new()
    $process.StartInfo = $start
    try {
        if (-not $process.Start()) { throw 'Could not start the isolated PowerShell process.' }
        $stdout = $process.StandardOutput.ReadToEndAsync()
        $stderr = $process.StandardError.ReadToEndAsync()
        if (-not $process.WaitForExit(60000)) {
            $process.Kill()
            $process.WaitForExit()
            throw 'An isolated installer-contract process timed out.'
        }
        return [pscustomobject]@{
            ExitCode = $process.ExitCode
            Output = $stdout.GetAwaiter().GetResult() + $stderr.GetAwaiter().GetResult()
        }
    }
    finally {
        $process.Dispose()
    }
}

function Read-FleetTestSettings {
    param([string]$Path)
    $settings = @{}
    foreach ($line in [System.IO.File]::ReadAllLines($Path)) {
        if ($line -match '^([A-Za-z_][A-Za-z0-9_]*)=(.*)$') {
            $settings[$Matches[1]] = $Matches[2]
        }
    }
    return $settings
}

try {
    if ($env:OS -ne 'Windows_NT') { throw 'This installer-contract test requires a Windows host.' }
    $fleetSource = Join-Path $fleetRepository 'deploy/docker'
    $fleetPowerShell = Join-Path $env:SystemRoot 'System32/WindowsPowerShell/v1.0/powershell.exe'
    if (-not (Test-Path -LiteralPath $fleetPowerShell -PathType Leaf)) { throw 'Windows PowerShell 5.1 is unavailable.' }
    $fleetTemporary = Join-Path ([System.IO.Path]::GetTempPath()) ('ghayl-fleet-setup-contract-' + [Guid]::NewGuid().ToString('N'))
    [void][System.IO.Directory]::CreateDirectory($fleetTemporary)
    $fleetMockDirectory = Join-Path $fleetTemporary 'mock-bin'
    [void][System.IO.Directory]::CreateDirectory($fleetMockDirectory)
    $fleetTrace = Join-Path $fleetTemporary 'docker-commands.log'
    $fleetUtf8 = [System.Text.UTF8Encoding]::new($false)
    $fleetMockCommand = @'
@echo off
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -File "%~dp0docker-mock.ps1" %*
exit /b %ERRORLEVEL%
'@
    $fleetMockImplementation = @'
$ErrorActionPreference = 'Stop'
Add-Content -LiteralPath $env:FLEET_SETUP_TEST_TRACE -Value ($args -join ' ')
if ($args.Count -lt 2) { exit 90 }
if ($args[0] -eq 'context' -and $args[1] -eq 'inspect') {
    if ($env:FLEET_SETUP_TEST_MODE -eq 'remote-context') {
        Write-Output 'ssh://MOCK_PRIVATE_ENDPOINT@example.invalid'; exit 0
    }
    if ($env:FLEET_SETUP_TEST_MODE -eq 'context-failure') {
        [Console]::Error.WriteLine('MOCK_PRIVATE_ENDPOINT'); exit 15
    }
    if ($env:FLEET_SETUP_TEST_MODE -eq 'default-pipe') {
        Write-Output 'npipe:////./pipe/docker_engine'; exit 0
    }
    Write-Output 'npipe:////./pipe/dockerDesktopLinuxEngine'; exit 0
}
if ($args[0] -eq 'compose' -and $args[1] -eq 'version') { Write-Output 'Docker Compose fake installer-contract CLI'; exit 0 }
if ($args[0] -eq 'info') {
    if ($env:FLEET_SETUP_TEST_MODE -eq 'daemon-failure') { exit 11 }
    if ($env:FLEET_SETUP_TEST_MODE -eq 'windows-containers') { Write-Output 'windows'; exit 0 }
    Write-Output 'linux'
    exit 0
}
if ($args[0] -eq 'volume' -and $args[1] -eq 'ls') {
    if ($env:FLEET_SETUP_TEST_MODE -eq 'existing-volume') { Write-Output 'fake-existing-volume' }
    exit 0
}
if ($args[0] -eq 'ps') {
    if ($env:FLEET_SETUP_TEST_MODE -eq 'existing-container') { Write-Output 'fake-existing-container' }
    exit 0
}
if ($args[0] -eq 'compose' -and $args -contains 'config' -and $args -contains '--quiet') {
    if ($env:FLEET_SETUP_TEST_MODE -eq 'invalid-config') {
        [Console]::Error.WriteLine('MOCK_CONFIG_DIAGNOSTIC_MUST_NOT_ESCAPE')
        exit 12
    }
    $index = [Array]::IndexOf($args, '--env-file')
    if ($index -lt 0 -or ($index + 1) -ge $args.Length) { exit 13 }
    if (-not (Test-Path -LiteralPath $args[$index + 1] -PathType Leaf)) { exit 14 }
    exit 0
}
# No lifecycle, cleanup, build, network or real Docker operation is implemented.
exit 99
'@
    [System.IO.File]::WriteAllText((Join-Path $fleetMockDirectory 'docker.cmd'), $fleetMockCommand, $fleetUtf8)
    [System.IO.File]::WriteAllText((Join-Path $fleetMockDirectory 'docker-mock.ps1'), $fleetMockImplementation, $fleetUtf8)
    Remove-Item Env:DOCKER_HOST -ErrorAction SilentlyContinue
    Remove-Item Env:DOCKER_CONTEXT -ErrorAction SilentlyContinue
    $env:PATH = $fleetMockDirectory
    $env:COMPOSE_PROJECT_NAME = 'fleet-setup-contract-' + [Guid]::NewGuid().ToString('N')
    $env:FLEET_SETUP_TEST_TRACE = $fleetTrace
    $resolved = Get-Command docker -CommandType Application -ErrorAction Stop | Select-Object -First 1
    Confirm-FleetContract ($resolved.Source -eq (Join-Path $fleetMockDirectory 'docker.cmd')) 'Only the explicit fake Docker CLI is reachable'

    $fresh = New-FleetTestCase 'fresh installation with spaces'
    $first = Invoke-FleetTestSetup $fresh
    $configuration = Join-Path $fresh '.env'
    Confirm-FleetContract ($first.ExitCode -eq 0 -and (Test-Path -LiteralPath $configuration -PathType Leaf)) 'Fresh setup creates a configuration in an isolated directory'
    $settings = Read-FleetTestSettings $configuration
    Confirm-FleetContract ($settings.GHAYL_BIND_HOST -eq '127.0.0.1' -and $settings.GHAYL_API_URL -eq 'http://localhost:8080' -and $settings.GHAYL_ADMIN_URL -eq 'http://localhost:8081' -and $settings.GHAYL_DASHBOARD_URL -eq 'http://localhost:8082' -and $settings.GHAYL_S3_PUBLIC_URL -eq 'http://localhost:9000' -and $settings.GHAYL_MAILPIT_PORT -eq '8025') 'Generated defaults are loopback and HTTP localhost'
    Confirm-FleetContract (-not $settings.ContainsKey('COMPOSE_PROJECT_NAME')) 'Generated configuration does not override an exported Compose project'
    $secretKeys = @('JWT_SIGNING_KEY', 'SEED_ADMIN_PASSWORD', 'HANGFIRE_PASSWORD', 'POSTGRES_PASSWORD', 'REDIS_PASSWORD', 'RUSTFS_ACCESS_KEY', 'RUSTFS_SECRET_KEY')
    $unique = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)
    foreach ($key in $secretKeys) {
        if (-not $settings.ContainsKey($key) -or $settings[$key].Length -lt 20) { throw 'A generated credential is missing or too short.' }
        if ($first.Output.Contains($settings[$key])) { throw 'A generated credential appeared in installer output.' }
        [void]$unique.Add($settings[$key])
    }
    Confirm-FleetContract ($unique.Count -eq $secretKeys.Count -and $settings.JWT_SIGNING_KEY.Length -ge 64 -and $settings.SEED_ADMIN_PASSWORD -cmatch '[A-Z]' -and $settings.SEED_ADMIN_PASSWORD -cmatch '[a-z]' -and $settings.SEED_ADMIN_PASSWORD -match '[0-9]') 'Independent long credentials satisfy the account password character requirements'
    Confirm-FleetContract $true 'Installer stdout and stderr contain no generated credential'

    $identity = [System.Security.Principal.WindowsIdentity]::GetCurrent().User
    $acl = Get-Acl -LiteralPath $configuration
    $owner = ([System.Security.Principal.NTAccount]::new($acl.Owner)).Translate([System.Security.Principal.SecurityIdentifier])
    $rules = @($acl.GetAccessRules($true, $true, [System.Security.Principal.SecurityIdentifier]))
    $private = $acl.AreAccessRulesProtected -and $owner.Value -eq $identity.Value -and $rules.Count -gt 0
    foreach ($rule in $rules) {
        $private = $private -and $rule.IdentityReference.Value -eq $identity.Value -and $rule.AccessControlType -eq [System.Security.AccessControl.AccessControlType]::Allow -and -not $rule.IsInherited
    }
    Confirm-FleetContract $private 'Generated .env has an explicit current-account-only ACL'

    Add-Content -LiteralPath $configuration -Value 'GHAYL_DEFAULT_LANGUAGE=ar-OM'
    $before = [System.IO.File]::ReadAllBytes($configuration)
    $aclBefore = (Get-Acl -LiteralPath $configuration).Sddl
    $repeat = Invoke-FleetTestSetup $fresh
    $after = [System.IO.File]::ReadAllBytes($configuration)
    Confirm-FleetContract ($repeat.ExitCode -eq 0 -and [Convert]::ToBase64String($before) -ceq [Convert]::ToBase64String($after) -and $aclBefore -eq (Get-Acl -LiteralPath $configuration).Sddl) 'Rerunning setup preserves existing file bytes and permissions'
    foreach ($key in $secretKeys) {
        if ($repeat.Output.Contains($settings[$key])) { throw 'A preserved credential appeared in installer output.' }
    }

    $independent = New-FleetTestCase 'independent'
    $second = Invoke-FleetTestSetup $independent
    Confirm-FleetContract ($second.ExitCode -eq 0) 'A separate installation can generate its own configuration'
    $secondSettings = Read-FleetTestSettings (Join-Path $independent '.env')
    $different = $true
    foreach ($key in $secretKeys) { $different = $different -and $settings[$key] -cne $secondSettings[$key] }
    Confirm-FleetContract $different 'Separate installations use different credentials'

    foreach ($mode in @('existing-volume', 'existing-container', 'daemon-failure', 'windows-containers', 'invalid-config')) {
        $directory = New-FleetTestCase $mode
        $result = Invoke-FleetTestSetup $directory $mode
        Confirm-FleetContract ($result.ExitCode -ne 0 -and -not (Test-Path -LiteralPath (Join-Path $directory '.env'))) ("Setup refuses $mode without creating .env")
        if ($result.Output.Contains('MOCK_CONFIG_DIAGNOSTIC_MUST_NOT_ESCAPE')) { throw 'Raw Compose diagnostics escaped into installer output.' }
    }
    # These rejections must occur before any daemon query or .env creation.
    foreach ($mode in @('remote-context', 'context-failure')) {
        $directory = New-FleetTestCase $mode
        $traceBefore = [System.IO.File]::ReadAllText($fleetTrace).Length
        $result = Invoke-FleetTestSetup $directory $mode
        $newTrace = [System.IO.File]::ReadAllText($fleetTrace).Substring($traceBefore)
        Confirm-FleetContract ($result.ExitCode -ne 0 -and
            -not (Test-Path -LiteralPath (Join-Path $directory '.env')) -and
            $newTrace -notmatch '(?m)^info\b' -and
            -not $result.Output.Contains('MOCK_PRIVATE_ENDPOINT')) ("Local setup rejects $mode without contacting the daemon or exposing endpoint details")
    }
    $remoteHost = New-FleetTestCase 'remote DOCKER_HOST'
    $env:DOCKER_HOST = 'tcp://example.invalid:2376'
    try {
        $traceBefore = [System.IO.File]::ReadAllText($fleetTrace).Length
        $result = Invoke-FleetTestSetup $remoteHost
        Confirm-FleetContract ($result.ExitCode -ne 0 -and
            -not (Test-Path -LiteralPath (Join-Path $remoteHost '.env')) -and
            [System.IO.File]::ReadAllText($fleetTrace).Length -eq $traceBefore -and
            -not $result.Output.Contains('example.invalid')) 'Remote DOCKER_HOST blocks all Docker commands without exposing endpoint details'
    }
    finally { Remove-Item Env:DOCKER_HOST -ErrorAction SilentlyContinue }
    $defaultPipe = New-FleetTestCase 'default Docker named pipe'
    $result = Invoke-FleetTestSetup $defaultPipe 'default-pipe'
    Confirm-FleetContract ($result.ExitCode -eq 0 -and
        (Test-Path -LiteralPath (Join-Path $defaultPipe '.env') -PathType Leaf)) 'The standard local Windows Docker named pipe remains supported'
    $invalidExisting = Invoke-FleetTestSetup $fresh 'invalid-config'
    Confirm-FleetContract ($invalidExisting.ExitCode -ne 0 -and [Convert]::ToBase64String($before) -ceq [Convert]::ToBase64String([System.IO.File]::ReadAllBytes($configuration))) 'A failed validation leaves an existing .env unchanged'

    $trace = [System.IO.File]::ReadAllText($fleetTrace)
    Confirm-FleetContract ($trace.Contains('label=com.docker.compose.project=' + $env:COMPOSE_PROJECT_NAME)) 'The exported project name is used for existing-data checks'
    Confirm-FleetContract (-not ($trace -match '(?m)^(?:.*\s)?(?:up|down|rm|prune|build)(?:\s|$)')) 'No lifecycle or destructive Docker command was requested'
    $fleetPassed = $true
}
catch {
    # Assertions use fixed labels. Never include captured installer output,
    # environment contents or native command text in evidence or console logs.
    $fleetFailure = $_.Exception.GetType().Name + ': ' + $_.Exception.Message
    Write-Output ('FAIL ' + $fleetFailure)
}
finally {
    foreach ($fleetName in $fleetEnvironmentNames) {
        [Environment]::SetEnvironmentVariable($fleetName, $fleetOriginalEnvironment[$fleetName], 'Process')
    }
    if ($fleetTemporary -and (Test-Path -LiteralPath $fleetTemporary)) {
        Remove-Item -LiteralPath $fleetTemporary -Recurse -Force -ErrorAction SilentlyContinue
    }
    [void][System.IO.Directory]::CreateDirectory((Split-Path -Parent $EvidencePath))
    $record = [ordered]@{
        completedAtUtc = [DateTime]::UtcNow.ToString('o')
        passed = $fleetPassed
        checks = $fleetChecks.ToArray()
        failure = $fleetFailure
        scope = 'Windows PowerShell 5.1 installer-contract checks using an explicit fake Docker CLI; no Docker engine, containers, or Windows full application startup exercised.'
    }
    [System.IO.File]::WriteAllText($EvidencePath, ($record | ConvertTo-Json -Depth 5), [System.Text.UTF8Encoding]::new($false))
}

if (-not $fleetPassed) { exit 1 }
exit 0
