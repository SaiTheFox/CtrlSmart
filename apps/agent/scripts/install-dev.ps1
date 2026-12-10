<#
.SYNOPSIS
    Builds the agent, installs it as the CtrlSmartAgent Windows service, and enrolls it.

.DESCRIPTION
    Development install (brief §8.8). Run from an elevated PowerShell on the endpoint, inside a
    clone of the repository, with the .NET 10 SDK installed. Re-running it upgrades the binaries
    and keeps the existing enrollment unless -Force is given.

    Unsigned remote-access binaries are flagged by Defender/SmartScreen. Use a test machine.

.PARAMETER ServerUrl
    Agent API base URL, e.g. https://agent.ctrlsmart.com (or http://localhost:8787 for a local Worker).

.PARAMETER EnrollmentToken
    A token created on the dashboard's Enrollment page. Used once; never written to disk.

.PARAMETER Force
    Enroll again even if this machine already has credentials. The server sees a new device.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\scripts\install-dev.ps1 -ServerUrl https://agent.ctrlsmart.com -EnrollmentToken <token>
#>
#Requires -RunAsAdministrator
#Requires -Version 5.1
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $ServerUrl,
    [Parameter(Mandatory)] [string] $EnrollmentToken,
    [switch] $Force
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# Must match ServiceIdentity.Name in CtrlSmart.Agent.Service.
$ServiceName = 'CtrlSmartAgent'
$InstallDirectory = Join-Path $env:ProgramFiles 'CtrlSmart\Agent'
$AgentRoot = Split-Path -Parent $PSScriptRoot
$PublishRoot = Join-Path $AgentRoot 'artifacts\publish'

# Exit codes of `CtrlSmart.Agent.Service.exe enroll` (EnrollCommandRunner.ExitCodes).
$EnrollExitEnrolled = 0
$EnrollExitAlreadyEnrolled = 3

function Publish-AgentProject([string] $Project, [string] $Output) {
    Write-Host "Publishing $Project..."
    & dotnet publish (Join-Path $AgentRoot "src\$Project") -c Release -r win-x64 --self-contained `
        -p:PublishSingleFile=true -o $Output --nologo -v quiet
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish $Project failed with exit code $LASTEXITCODE." }
}

Publish-AgentProject 'CtrlSmart.Agent.Service' (Join-Path $PublishRoot 'service')
Publish-AgentProject 'CtrlSmart.Agent.Desktop' (Join-Path $PublishRoot 'desktop')

$existing = Get-Service -Name $ServiceName -ErrorAction SilentlyContinue
if ($existing -and $existing.Status -ne 'Stopped') {
    Write-Host "Stopping $ServiceName..."
    Stop-Service -Name $ServiceName -Force
}

Write-Host "Copying binaries to $InstallDirectory..."
New-Item -ItemType Directory -Path $InstallDirectory -Force | Out-Null
Copy-Item -Path (Join-Path $PublishRoot 'service\*'), (Join-Path $PublishRoot 'desktop\*') -Destination $InstallDirectory -Recurse -Force

$serviceExe = Join-Path $InstallDirectory 'CtrlSmart.Agent.Service.exe'
$enrollArguments = @('enroll', '--server-url', $ServerUrl, '--token', $EnrollmentToken)
if ($Force) { $enrollArguments += '--force' }
& $serviceExe @enrollArguments
switch ($LASTEXITCODE) {
    $EnrollExitEnrolled { Write-Host 'Enrolled.' }
    $EnrollExitAlreadyEnrolled { Write-Warning 'Already enrolled; keeping the existing credentials (pass -Force to enroll as a new device).' }
    default { throw "Enrollment failed with exit code $LASTEXITCODE. See the message above." }
}

if (-not $existing) {
    Write-Host "Creating service $ServiceName..."
    New-Service -Name $ServiceName -BinaryPathName "`"$serviceExe`"" -DisplayName 'CtrlSmart Agent' `
        -Description 'CtrlSmart remote management agent.' -StartupType Automatic | Out-Null
    # Restart after a crash: 5 s, then 30 s, then every 60 s; the failure count resets daily.
    & sc.exe failure $ServiceName reset= 86400 actions= restart/5000/restart/30000/restart/60000 | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "sc.exe failure returned $LASTEXITCODE." }
}

Start-Service -Name $ServiceName
Write-Host "$ServiceName is running. Logs: $(Join-Path $env:ProgramData 'CtrlSmart\logs')"
