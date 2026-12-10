<#
.SYNOPSIS
    Stops and removes the CtrlSmartAgent service and its binaries.

.DESCRIPTION
    Development uninstall (brief §8.8). Configuration, credentials and logs in
    C:\ProgramData\CtrlSmart are kept unless -Purge is given. The device stays listed on the
    dashboard (as offline) either way.

.PARAMETER Purge
    Also delete C:\ProgramData\CtrlSmart, including the device credentials. The machine will
    need a new enrollment token to be installed again.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\scripts\uninstall-dev.ps1 -Purge
#>
#Requires -RunAsAdministrator
#Requires -Version 5.1
[CmdletBinding()]
param([switch] $Purge)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$ServiceName = 'CtrlSmartAgent'
$InstallDirectory = Join-Path $env:ProgramFiles 'CtrlSmart\Agent'
$DataDirectory = Join-Path $env:ProgramData 'CtrlSmart'

$service = Get-Service -Name $ServiceName -ErrorAction SilentlyContinue
if ($service) {
    if ($service.Status -ne 'Stopped') {
        Write-Host "Stopping $ServiceName..."
        Stop-Service -Name $ServiceName -Force
    }
    # Remove-Service needs PowerShell 6+; sc.exe works in Windows PowerShell 5.1 too.
    & sc.exe delete $ServiceName | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "sc.exe delete returned $LASTEXITCODE." }
    Write-Host "Removed service $ServiceName."
}

if (Test-Path $InstallDirectory) {
    Remove-Item -Path $InstallDirectory -Recurse -Force
    Write-Host "Removed $InstallDirectory."
}

if ($Purge -and (Test-Path $DataDirectory)) {
    Remove-Item -Path $DataDirectory -Recurse -Force
    Write-Host "Removed $DataDirectory (config, credentials, logs)."
}
