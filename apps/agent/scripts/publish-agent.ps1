<#
.SYNOPSIS
    Publishes the service and the desktop helper for installing (brief §8.8).

.DESCRIPTION
    Self-contained, single-file, win-x64 executables, so endpoints need no .NET runtime. Output:
    artifacts\publish\service and artifacts\publish\desktop. Used by install-dev.ps1 and
    build-msi.ps1; needs the .NET 10 SDK but not elevation.
#>
#Requires -Version 5.1
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$AgentRoot = Split-Path -Parent $PSScriptRoot
$PublishRoot = Join-Path $AgentRoot 'artifacts\publish'

foreach ($target in @(
        @{ Project = 'CtrlSmart.Agent.Service'; Output = 'service' },
        @{ Project = 'CtrlSmart.Agent.Desktop'; Output = 'desktop' })) {
    Write-Host "Publishing $($target.Project)..."
    # PublishSingleFile would also turn on the single-file analyzer, whose ILLink pack is not in the
    # lock files (its version follows the installed SDK), so every publish rewrote them.
    & dotnet publish (Join-Path $AgentRoot "src\$($target.Project)") -c Release -r win-x64 --self-contained `
        -p:PublishSingleFile=true -p:EnableSingleFileAnalyzer=false -o (Join-Path $PublishRoot $target.Output) --nologo -v quiet
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish $($target.Project) failed with exit code $LASTEXITCODE." }
}
