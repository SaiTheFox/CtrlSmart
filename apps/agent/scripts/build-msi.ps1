<#
.SYNOPSIS
    Builds the agent MSI (ADR-0010, ADR-0011), signed when a certificate is given.

.DESCRIPTION
    Publishes both executables (publish-agent.ps1), signs them, builds
    installer\CtrlSmart.Agent.Installer.wixproj with the server URL built in, signs the MSI, and
    writes artifacts\installer\CtrlSmart.Agent-<version>-x64.msi. The version is the agent's
    <Version> in Directory.Build.props.

    Needs the .NET 10 SDK and network access to restore the WiX SDK, but not elevation. Signing
    needs signtool.exe from the Windows SDK. Prints the command that uploads the MSI to the
    dashboard's download (docs/runbooks/agent-installer.md).

.PARAMETER ServerUrl
    The agent URL built into the MSI, e.g. https://agent.ctrlsmart.com. Installers downloaded
    from the dashboard enroll with it without any command line.

.PARAMETER CertificateThumbprint
    Sign with this code-signing certificate (SHA-1 thumbprint) from the current user's certificate
    store, including one on a hardware token.

.PARAMETER TrustedSigningMetadata
    Sign with Azure Trusted Signing: the metadata.json naming the endpoint, account and
    certificate profile. Needs -TrustedSigningDlib and an Azure sign-in the client can use.

.PARAMETER TrustedSigningDlib
    Azure.CodeSigning.Dlib.dll from the Trusted Signing client tools.

.PARAMETER TimestampUrl
    RFC 3161 timestamp server. Defaults to DigiCert's for certificates and Microsoft's for
    Trusted Signing.

.PARAMETER AcceptWixEula
    Accept the WiX v7 Open Source Maintenance Fee EULA for this build (AcceptEula=wix7). Only for
    an owner who has read and accepted it (ADR-0011).

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\scripts\build-msi.ps1 -ServerUrl https://agent.ctrlsmart.com

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\scripts\build-msi.ps1 -ServerUrl https://agent.ctrlsmart.com -CertificateThumbprint 0123456789ABCDEF0123456789ABCDEF01234567
#>
#Requires -Version 5.1
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $ServerUrl,
    [string] $CertificateThumbprint,
    [string] $TrustedSigningMetadata,
    [string] $TrustedSigningDlib,
    [string] $TimestampUrl,
    [switch] $AcceptWixEula
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$AgentRoot = Split-Path -Parent $PSScriptRoot
$PublishRoot = Join-Path $AgentRoot 'artifacts\publish'
$InstallerRoot = Join-Path $AgentRoot 'artifacts\installer'
$BuildOutput = Join-Path $InstallerRoot 'build'
# Must match the bucket in apps/server/wrangler.jsonc and the key pattern the Worker serves.
$BucketName = 'ctrlsmart-installers'

# The URL ends up in an MSI property and on the enroll command line: no spaces, quotes or ';'.
if ($ServerUrl -notmatch '^https?://[^\s;"]+$') { throw "ServerUrl must be an http(s) URL, not '$ServerUrl'." }

function Get-SignArguments {
    if ($CertificateThumbprint -and $TrustedSigningMetadata) { throw 'Pass either -CertificateThumbprint or -TrustedSigningMetadata, not both.' }
    if ($CertificateThumbprint) {
        $timestamp = if ($TimestampUrl) { $TimestampUrl } else { 'http://timestamp.digicert.com' }
        return @('sign', '/fd', 'SHA256', '/sha1', $CertificateThumbprint, '/tr', $timestamp, '/td', 'SHA256')
    }
    if ($TrustedSigningMetadata) {
        if (-not $TrustedSigningDlib) { throw '-TrustedSigningMetadata needs -TrustedSigningDlib.' }
        $timestamp = if ($TimestampUrl) { $TimestampUrl } else { 'http://timestamp.acs.microsoft.com' }
        return @('sign', '/fd', 'SHA256', '/tr', $timestamp, '/td', 'SHA256', '/dlib', $TrustedSigningDlib, '/dmdf', $TrustedSigningMetadata)
    }
    return $null
}

function Find-SignTool {
    $found = Get-ChildItem -Path "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\signtool.exe" -ErrorAction SilentlyContinue |
        Sort-Object -Property FullName -Descending | Select-Object -First 1
    if (-not $found) { throw 'signtool.exe was not found. Install the Windows SDK (Signing Tools for Desktop Apps).' }
    return $found.FullName
}

function Invoke-Signing([string[]] $Paths) {
    if (-not $signArguments) { return }
    & $signTool @signArguments @Paths
    if ($LASTEXITCODE -ne 0) { throw "signtool failed with exit code $LASTEXITCODE." }
    foreach ($path in $Paths) {
        $signature = Get-AuthenticodeSignature -FilePath $path
        if ($signature.Status -in @('NotSigned', 'HashMismatch')) { throw "$path is not signed ($($signature.Status))." }
        if ($signature.Status -ne 'Valid') { Write-Warning "$path is signed but not trusted on this machine: $($signature.StatusMessage)" }
    }
}

$signArguments = Get-SignArguments
$signTool = if ($signArguments) { Find-SignTool } else { $null }
if (-not $signArguments) { Write-Warning 'No certificate given: the executables and the MSI will be unsigned.' }

& (Join-Path $PSScriptRoot 'publish-agent.ps1')
Invoke-Signing @(
    (Join-Path $PublishRoot 'service\CtrlSmart.Agent.Service.exe'),
    (Join-Path $PublishRoot 'desktop\CtrlSmart.Agent.Desktop.exe'))

Write-Host 'Building the MSI...'
if (Test-Path $BuildOutput) { Remove-Item -Path $BuildOutput -Recurse -Force }
$buildArguments = @(
    'build', (Join-Path $AgentRoot 'installer\CtrlSmart.Agent.Installer.wixproj'), '-c', 'Release',
    "-p:PublishDirectory=$PublishRoot", "-p:ServerUrl=$ServerUrl", '--nologo', '-v', 'quiet')
if ($AcceptWixEula) { $buildArguments += '-p:AcceptEula=wix7' }
& dotnet @buildArguments
if ($LASTEXITCODE -ne 0) { throw "Building the MSI failed with exit code $LASTEXITCODE." }

# The MSI takes its version from the service executable's file version (0.1.0.0 for <Version>0.1.0).
$fileVersion = (Get-Item (Join-Path $PublishRoot 'service\CtrlSmart.Agent.Service.exe')).VersionInfo.FileVersion
$version = ([version] $fileVersion).ToString(3)
$fileName = "CtrlSmart.Agent-$version-x64.msi"
$msi = Join-Path $InstallerRoot $fileName
$built = @(Get-ChildItem -Path $BuildOutput -Filter '*.msi' -Recurse)
if ($built.Count -ne 1) { throw "Expected one MSI under $BuildOutput, found $($built.Count)." }
Move-Item -Path $built[0].FullName -Destination $msi -Force
Invoke-Signing @($msi)

$sizeMiB = [math]::Round((Get-Item $msi).Length / 1MB, 1)
Write-Host "Built $msi ($sizeMiB MiB) for $ServerUrl."
Write-Host 'Upload it for the dashboard''s download (from the repository root):'
Write-Host "  pnpm --filter @ctrlsmart/server exec wrangler r2 object put $BucketName/agent/$fileName --file `"$msi`" --content-type application/x-msi --remote"
