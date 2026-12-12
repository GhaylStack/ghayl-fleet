#requires -Version 5.1
<#
.SYNOPSIS
Prepares local Ghayl Fleet configuration without starting containers.
.DESCRIPTION
Creates .env from .env.example with localhost URLs and unique credentials.
An existing .env is validated without being changed. Docker and the Compose
plugin must already be installed and running in Linux-container mode.
#>
[CmdletBinding()]
param(
    [switch]$NonInteractive,
    [Alias('h')][switch]$Help
)

Set-PSDebug -Off
$ErrorActionPreference = 'Stop'

if ($Help) {
    Write-Output 'Usage: powershell -NoProfile -File deploy/docker/setup.ps1 [-NonInteractive]'
    Write-Output 'Prepares local HTTP configuration only; no prompts, container startup or volume changes.'
    Write-Output 'Then run docker compose up -d --build from deploy/docker.'
    exit 0
}

function New-FleetHex {
    param([Parameter(Mandatory = $true)][int]$ByteCount)
    $bytes = New-Object byte[] $ByteCount
    $generator = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try {
        $generator.GetBytes($bytes)
    }
    finally {
        $generator.Dispose()
    }
    return [BitConverter]::ToString($bytes).Replace('-', '').ToLowerInvariant()
}

function Set-FleetPrivateAccess {
    param([Parameter(Mandatory = $true)][string]$Path, [switch]$Directory)
    $identity = [System.Security.Principal.WindowsIdentity]::GetCurrent()
    if ($Directory) {
        $security = [System.Security.AccessControl.DirectorySecurity]::new()
        $rule = [System.Security.AccessControl.FileSystemAccessRule]::new(
            $identity.User,
            [System.Security.AccessControl.FileSystemRights]::FullControl,
            ([System.Security.AccessControl.InheritanceFlags]::ContainerInherit -bor [System.Security.AccessControl.InheritanceFlags]::ObjectInherit),
            [System.Security.AccessControl.PropagationFlags]::None,
            [System.Security.AccessControl.AccessControlType]::Allow
        )
    }
    else {
        $security = [System.Security.AccessControl.FileSecurity]::new()
        $rule = [System.Security.AccessControl.FileSystemAccessRule]::new(
            $identity.User,
            [System.Security.AccessControl.FileSystemRights]::FullControl,
            [System.Security.AccessControl.AccessControlType]::Allow
        )
    }
    $security.SetAccessRuleProtection($true, $false)
    $security.SetOwner($identity.User)
    $security.AddAccessRule($rule)
    Set-Acl -LiteralPath $Path -AclObject $security
}

function Test-FleetComposeConfiguration {
    param([Parameter(Mandatory = $true)][string]$EnvironmentPath)
    try {
        # Invalid dotenv values can appear in Compose diagnostics. Keep them out
        # of terminal/CI output; the caller prints a safe diagnostic instead.
        & $fleetDocker.Source compose --project-directory $fleetDirectory --env-file $EnvironmentPath -f $fleetCompose config --quiet *> $null
        return $LASTEXITCODE -eq 0
    }
    catch {
        return $false
    }
}

$fleetDirectory = $PSScriptRoot
$fleetEnvironment = Join-Path $fleetDirectory '.env'
$fleetTemplate = Join-Path $fleetDirectory '.env.example'
$fleetCompose = Join-Path $fleetDirectory 'docker-compose.yml'
$fleetTemporary = $null
$fleetCreated = $false

try {
    if ($env:OS -ne 'Windows_NT') {
        throw 'Use setup.sh on Linux or macOS. This script uses Windows account permissions to protect .env.'
    }
    if (-not (Test-Path -LiteralPath $fleetTemplate -PathType Leaf) -or -not (Test-Path -LiteralPath $fleetCompose -PathType Leaf)) {
        throw 'Missing .env.example or docker-compose.yml beside this script. Extract the complete repository first.'
    }
    $fleetDocker = Get-Command docker -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $fleetDocker) {
        # Docker Desktop can be installed successfully while its CLI directory
        # is absent from PATH in an existing Windows session. Check only known
        # installer locations; do not recurse arbitrary directories.
        $fleetDockerCandidates = @()
        if ($env:ProgramFiles) {
            $fleetDockerCandidates += (Join-Path $env:ProgramFiles 'Docker\Docker\resources\bin\docker.exe')
            $fleetDockerCandidates += (Join-Path $env:ProgramFiles 'Docker\Docker\resources\docker.exe')
        }
        if ($env:LOCALAPPDATA) {
            $fleetDockerCandidates += (Join-Path $env:LOCALAPPDATA 'Programs\DockerDesktop\resources\bin\docker.exe')
        }
        foreach ($fleetDockerCandidate in $fleetDockerCandidates) {
            if (Test-Path -LiteralPath $fleetDockerCandidate -PathType Leaf) {
                $fleetDockerDirectory = Split-Path -Parent $fleetDockerCandidate
                $env:PATH = $fleetDockerDirectory + [IO.Path]::PathSeparator + $env:PATH
                $fleetDocker = Get-Command docker -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
                if ($fleetDocker) { break }
            }
        }
    }
    if (-not $fleetDocker) {
        throw 'Docker CLI not found. Install/start Docker Desktop, or make docker.exe available on PATH, then retry.'
    }
    # Local browser origins refer to this Windows machine, not a remote
    # Docker daemon. Validate the transport before inspecting the engine or
    # generating credentials. Do not print endpoint strings or raw CLI errors.
    $fleetLocalPipe = '^npipe:////\./pipe/(?:docker_engine|dockerDesktopLinuxEngine)\z'
    if ($env:DOCKER_HOST -and $env:DOCKER_HOST -notmatch $fleetLocalPipe) {
        throw 'Local Windows setup requires a Docker Desktop named pipe; remove a conflicting DOCKER_HOST before retrying.'
    }
    try {
        $fleetDockerEndpoint = (& $fleetDocker.Source context inspect --format '{{.Endpoints.docker.Host}}' 2>$null | Out-String).Trim()
        if ($LASTEXITCODE -ne 0 -or $fleetDockerEndpoint -notmatch $fleetLocalPipe) {
            throw 'Unverified Docker endpoint'
        }
    }
    catch {
        throw 'Local Windows setup requires a verified local Docker Desktop context; select the local Linux engine and retry. No configuration or containers were changed.'
    }
    try {
        & $fleetDocker.Source compose version *> $null
        if ($LASTEXITCODE -ne 0) { throw 'Compose unavailable' }
    }
    catch {
        throw "The Docker Compose plugin is unavailable. Enable/update Docker Desktop so 'docker compose version' works."
    }
    try {
        $fleetOperatingSystem = (& $fleetDocker.Source info --format '{{.OSType}}' 2>$null | Out-String).Trim()
        if ($LASTEXITCODE -ne 0) { throw 'Docker unavailable' }
    }
    catch {
        throw "Docker is not reachable. Start Docker Desktop and check that 'docker info' works for your account."
    }
    if ($fleetOperatingSystem -ne 'linux') {
        throw 'Fleet requires Linux containers. Switch Docker Desktop to Linux-container mode and run setup again.'
    }

    if ($NonInteractive) {
        Write-Output '[Fleet] Preparing local evaluation settings in non-interactive mode; no services will be started.'
    }
    else {
        Write-Output '[Fleet] Preparing local evaluation settings; no services will be started.'
    }
    if (Test-Path -LiteralPath $fleetEnvironment) {
        if (-not (Test-Path -LiteralPath $fleetEnvironment -PathType Leaf)) {
            throw 'The existing .env must be a readable regular file. It has not been changed.'
        }
        Write-Output '[Fleet] Existing .env preserved; checking its Compose configuration.'
    }
    else {
        $fleetProject = $env:COMPOSE_PROJECT_NAME
        if ([string]::IsNullOrWhiteSpace($fleetProject)) { $fleetProject = 'ghaylfleet-local' }
        try {
            $fleetVolumes = (& $fleetDocker.Source volume ls --filter "label=com.docker.compose.project=$fleetProject" --format '{{.Name}}' 2>$null | Out-String).Trim()
            if ($LASTEXITCODE -ne 0) { throw 'Volume inspection failed' }
            $fleetContainers = (& $fleetDocker.Source ps -a --filter "label=com.docker.compose.project=$fleetProject" --format '{{.ID}}' 2>$null | Out-String).Trim()
            if ($LASTEXITCODE -ne 0) { throw 'Container inspection failed' }
        }
        catch {
            throw 'Cannot inspect Docker containers/volumes. Check Docker access before generating configuration.'
        }
        if ($fleetVolumes -or $fleetContainers) {
            throw "An installation already exists for project '$fleetProject', but .env is missing. Restore its original .env; setup will not replace credentials or remove data. For an independent evaluation, select a new COMPOSE_PROJECT_NAME and unused ports."
        }

        # Restrict the empty directory before writing any credentials. The final
        # file receives an explicit account-only ACL before it is moved in place.
        $fleetTemporary = Join-Path $fleetDirectory ('.fleet-setup.' + [Guid]::NewGuid().ToString('N'))
        [void][System.IO.Directory]::CreateDirectory($fleetTemporary)
        Set-FleetPrivateAccess -Path $fleetTemporary -Directory
        $fleetCandidate = Join-Path $fleetTemporary '.env'
        $fleetOverrides = @{
            GHAYL_API_URL = 'http://localhost:8080'
            GHAYL_ADMIN_URL = 'http://localhost:8081'
            GHAYL_DASHBOARD_URL = 'http://localhost:8082'
            GHAYL_S3_PUBLIC_URL = 'http://localhost:9000'
            GHAYL_DEFAULT_TENANT = 'root'
            GHAYL_BIND_HOST = '127.0.0.1'
            GHAYL_API_PORT = '8080'
            GHAYL_ADMIN_PORT = '8081'
            GHAYL_DASHBOARD_PORT = '8082'
            GHAYL_S3_PORT = '9000'
            GHAYL_MAILPIT_PORT = '8025'
            COMPOSE_PROFILES = 'mail-catcher'
            GHAYL_SMTP_HOST = 'mailpit'
            GHAYL_SMTP_PORT = '1025'
            GHAYL_SMTP_SECURITY = 'None'
            GHAYL_SMTP_USERNAME = ''
            GHAYL_SMTP_PASSWORD = ''
            GHAYL_MAIL_FROM = 'no-reply@ghaylfleet'
            JWT_SIGNING_KEY = (New-FleetHex 48)
            SEED_ADMIN_PASSWORD = ('F1a-' + (New-FleetHex 32))
            HANGFIRE_USERNAME = ('fleet-' + (New-FleetHex 6))
            HANGFIRE_PASSWORD = ('F1a-' + (New-FleetHex 32))
            POSTGRES_PASSWORD = (New-FleetHex 32)
            REDIS_PASSWORD = (New-FleetHex 32)
            RUSTFS_ACCESS_KEY = (New-FleetHex 10)
            RUSTFS_SECRET_KEY = (New-FleetHex 20)
        }
        $fleetSeen = @{}
        $fleetLines = New-Object 'System.Collections.Generic.List[string]'
        $fleetLines.Add('# Ghayl Fleet local evaluation: HTTP on this computer.')
        $fleetLines.Add('# Generated from .env.example. Keep this file private and with your data.')
        $fleetLines.Add('# Setup never replaces this file. Production guidance: docs/OPERATIONS.md.')
        foreach ($fleetLine in [System.IO.File]::ReadAllLines($fleetTemplate)) {
            if ($fleetLine -match '^([A-Za-z_][A-Za-z0-9_]*)=') {
                $fleetKey = $Matches[1]
                if ($fleetSeen.ContainsKey($fleetKey)) { throw "Duplicate variable in .env.example: $fleetKey" }
                $fleetSeen[$fleetKey] = $true
                if ($fleetOverrides.ContainsKey($fleetKey)) {
                    $fleetLines.Add($fleetKey + '=' + $fleetOverrides[$fleetKey])
                }
                else {
                    $fleetLines.Add($fleetLine)
                }
            }
        }
        foreach ($fleetKey in $fleetOverrides.Keys) {
            if (-not $fleetSeen.ContainsKey($fleetKey)) {
                throw "Required local variable missing from .env.example: $fleetKey. No .env was created."
            }
        }
        $fleetEncoding = New-Object System.Text.UTF8Encoding($false)
        [System.IO.File]::WriteAllLines($fleetCandidate, $fleetLines.ToArray(), $fleetEncoding)
        Set-FleetPrivateAccess -Path $fleetCandidate
        if (-not (Test-FleetComposeConfiguration -EnvironmentPath $fleetCandidate)) {
            throw 'Compose rejected the generated configuration. Check that .env.example and docker-compose.yml belong to the same version. No .env was created.'
        }
        try {
            # File.Move without an overwrite overload fails if .env already exists.
            [System.IO.File]::Move($fleetCandidate, $fleetEnvironment)
        }
        catch {
            throw 'Could not create .env exclusively. An existing file has not been overwritten; check permissions or rerun setup to validate it.'
        }
        $fleetCreated = $true
    }

    if (-not (Test-FleetComposeConfiguration -EnvironmentPath $fleetEnvironment)) {
        throw "Compose configuration is invalid. .env was preserved. Check its required settings, URLs and ports against .env.example; run 'docker compose config --quiet' from deploy/docker locally for details."
    }
    Write-Output '[Fleet] Configuration validated. Credentials were not printed.'
    if ($fleetCreated) {
        Write-Output '[Fleet] Created deploy/docker/.env with account-only permissions and unique credentials.'
        Write-Output 'Admin:     http://localhost:8081'
        Write-Output 'Dashboard: http://localhost:8082'
        Write-Output 'Mail inbox: http://localhost:8025'
    }
    else {
        Write-Output '[Fleet] Use the service URLs and credentials already configured in .env.'
    }
    Write-Output ''
    Write-Output 'Next: from deploy/docker, run docker compose up -d --build'
    Write-Output 'Then: docker compose ps -a'
    Write-Output 'Admin sign-in: tenant root, email admin@root.com.'
    Write-Output 'Open .env in your local editor for SEED_ADMIN_PASSWORD; do not share this file.'
    Write-Output 'Create a workspace in Admin before signing into Dashboard with its administrator.'
    Write-Output 'Guide (Arabic / English): docs/FIRST-RUN.md'
}
catch {
    Write-Error ('[Fleet] ' + $_.Exception.Message) -ErrorAction Continue
    exit 1
}
finally {
    if ($fleetTemporary -and (Test-Path -LiteralPath $fleetTemporary)) {
        Remove-Item -LiteralPath $fleetTemporary -Recurse -Force -ErrorAction SilentlyContinue
    }
}
