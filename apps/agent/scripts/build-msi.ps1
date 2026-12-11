<#
.SYNOPSIS
    Builds the agent MSI (ADR-0010).

.DESCRIPTION
    Publishes both executables (publish-agent.ps1), builds installer\CtrlSmart.Agent.Installer.wixproj
    and writes artifacts\installer\CtrlSmart.Agent-<version>-x64.msi, the version being the agent's
    <Version> in Directory.Build.props. Needs the .NET 10 SDK and network access to restore the
    WiX SDK from NuGet, but not elevation. Prints the command that uploads the MSI to the
    dashboard's download (docs/runbooks/agent-installer.md).

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\scripts\build-msi.ps1
#>
#Requires -Version 5.1
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$AgentRoot = Split-Path -Parent $PSScriptRoot
$PublishRoot = Join-Path $AgentRoot 'artifacts\publish'
$InstallerRoot = Join-Path $AgentRoot 'artifacts\installer'
$BuildOutput = Join-Path $InstallerRoot 'build'
# Must match the bucket in apps/server/wrangler.jsonc and the key pattern the Worker serves.
$BucketName = 'ctrlsmart-installers'

& (Join-Path $PSScriptRoot 'publish-agent.ps1')

Write-Host 'Building the MSI...'
if (Test-Path $BuildOutput) { Remove-Item -Path $BuildOutput -Recurse -Force }
& dotnet build (Join-Path $AgentRoot 'installer\CtrlSmart.Agent.Installer.wixproj') -c Release `
    "-p:PublishDirectory=$PublishRoot" --nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw "Building the MSI failed with exit code $LASTEXITCODE." }

# The MSI takes its version from the service executable's file version (0.1.0.0 for <Version>0.1.0).
$fileVersion = (Get-Item (Join-Path $PublishRoot 'service\CtrlSmart.Agent.Service.exe')).VersionInfo.FileVersion
$version = ([version] $fileVersion).ToString(3)
$fileName = "CtrlSmart.Agent-$version-x64.msi"
$msi = Join-Path $InstallerRoot $fileName
$built = @(Get-ChildItem -Path $BuildOutput -Filter '*.msi' -Recurse)
if ($built.Count -ne 1) { throw "Expected one MSI under $BuildOutput, found $($built.Count)." }
Move-Item -Path $built[0].FullName -Destination $msi -Force

$sizeMiB = [math]::Round((Get-Item $msi).Length / 1MB, 1)
Write-Host "Built $msi ($sizeMiB MiB)."
Write-Host 'Upload it for the dashboard''s download link (from the repository root):'
Write-Host "  pnpm --filter @ctrlsmart/server exec wrangler r2 object put $BucketName/agent/$fileName --file `"$msi`" --content-type application/x-msi --remote"
