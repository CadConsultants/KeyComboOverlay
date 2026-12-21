<#
.SYNOPSIS
    Builds Key Combo Overlay for every Windows architecture and, optionally, an MSI installer for each.

.DESCRIPTION
    For each architecture (x64, x86, arm64) this publishes a single-file KeyComboOverlay.exe to
    artifacts\publish\win-<arch>\. With -Msi it also builds artifacts\msi\KeyComboOverlay-<version>-<arch>.msi.

    By default the exes are self-contained: they run on any Windows 10/11 PC of that architecture
    without .NET installed (about 50-70 MB each). -FrameworkDependent makes small exes (~0.2 MB)
    that need the .NET 10 Desktop Runtime of the matching architecture on the target PC.

    The version comes from <Version> in KeyComboOverlay\KeyComboOverlay.csproj.

.EXAMPLE
    .\publish.ps1
    All three architectures, self-contained exes.

.EXAMPLE
    .\publish.ps1 -Msi -Test
    Run the unit tests, then build exes and MSIs for all three architectures.

.EXAMPLE
    .\publish.ps1 -Architectures x64 -FrameworkDependent
    Just a small x64 exe that needs the .NET runtime installed.
#>
[CmdletBinding()]
param(
    [ValidateSet('x64', 'x86', 'arm64')]
    [string[]] $Architectures = @('x64', 'x86', 'arm64'),

    # Small exes that need the .NET 10 Desktop Runtime on the target PC.
    [switch] $FrameworkDependent,

    # Also build an MSI installer per architecture.
    [switch] $Msi,

    # Run the unit tests before building.
    [switch] $Test,

    [string] $Configuration = 'Release',

    [string] $Output = (Join-Path $PSScriptRoot 'artifacts')
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$appProject = Join-Path $PSScriptRoot 'KeyComboOverlay\KeyComboOverlay.csproj'
$installerProject = Join-Path $PSScriptRoot 'installer\KeyComboOverlay.Installer.wixproj'

function Invoke-Dotnet {
    & dotnet @args
    if ($LASTEXITCODE -ne 0) { throw "dotnet $($args -join ' ') failed with exit code $LASTEXITCODE" }
}

$version = (& dotnet msbuild $appProject -nologo -getProperty:Version).Trim()
if (-not $version) { throw "Could not read <Version> from $appProject" }

$kind = if ($FrameworkDependent) { 'framework-dependent' } else { 'self-contained' }
Write-Host "Key Combo Overlay ${version}: $kind, $($Architectures -join ', ')$(if ($Msi) { ', with MSIs' })" -ForegroundColor Cyan
if ($Msi -and $FrameworkDependent) {
    Write-Warning 'These MSIs will install an exe that needs the .NET 10 Desktop Runtime; the installer does not check for it.'
}

if ($Test) {
    Write-Host "`n== Unit tests" -ForegroundColor Cyan
    Invoke-Dotnet test (Join-Path $PSScriptRoot 'tests\KeyComboOverlay.Tests') -c $Configuration --nologo
}

$results = foreach ($arch in $Architectures) {
    $rid = "win-$arch"
    $publishDir = Join-Path $Output "publish\$rid"
    Write-Host "`n== $rid" -ForegroundColor Cyan

    if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
    $publishArgs = @(
        'publish', $appProject, '-c', $Configuration, '-r', $rid, '-o', $publishDir, '--nologo',
        '-p:PublishSingleFile=true', '-p:DebugType=none'
    )
    if ($FrameworkDependent) {
        $publishArgs += '--self-contained', 'false'
    } else {
        $publishArgs += '--self-contained', 'true', '-p:EnableCompressionInSingleFile=true', '-p:IncludeNativeLibrariesForSelfExtract=true'
    }
    Invoke-Dotnet @publishArgs

    $exe = Join-Path $publishDir 'KeyComboOverlay.exe'
    $result = [ordered]@{ Architecture = $arch; Exe = $exe; ExeMB = [math]::Round((Get-Item $exe).Length / 1MB, 1); Msi = $null }

    if ($Msi) {
        $msiDir = Join-Path $Output 'msi'
        $msiName = "KeyComboOverlay-$version-$arch"
        Invoke-Dotnet build $installerProject -c $Configuration --nologo `
            "-p:Platform=$arch" `
            "-p:AppPublishDir=$publishDir\" `
            "-p:ProductVersion=$version" `
            "-p:OutputName=$msiName" `
            "-p:OutputPath=$msiDir\" `
            "-p:IntermediateOutputPath=obj\$arch\$Configuration\"
        $result.Msi = Join-Path $msiDir "$msiName.msi"
    }
    [pscustomobject]$result
}

Write-Host "`n== Done" -ForegroundColor Green
$results | Format-Table -AutoSize
