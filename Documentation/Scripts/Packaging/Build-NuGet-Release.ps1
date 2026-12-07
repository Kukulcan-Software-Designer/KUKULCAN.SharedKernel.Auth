[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

function Invoke-Checked {
    param([string]$File, [string[]]$Arguments)
    & $File @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "Command failed ($LASTEXITCODE): $File $($Arguments -join ' ')"
    }
}

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
Set-Location $repoRoot

Write-Host '== KUKULCAN.SharedKernel.Auth NuGet Release Pack ==' -ForegroundColor Cyan

if (-not (Get-Command git -ErrorAction SilentlyContinue)) { throw 'Git is required.' }
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { throw '.NET SDK 10 is required.' }

$branch = (& git branch --show-current).Trim()
if ($LASTEXITCODE -ne 0 -or $branch -ne 'main') {
    throw "Run this script from the main branch. Current branch: '$branch'."
}

$status = & git status --porcelain
if ($LASTEXITCODE -ne 0) { throw 'Could not inspect the Git working tree.' }
if ($status) { throw 'The working tree is not clean. Commit or stash changes before packaging.' }

Invoke-Checked git @('fetch', '--prune', 'origin', 'main')
$head = (& git rev-parse HEAD).Trim()
$remoteMain = (& git rev-parse origin/main).Trim()
if ($LASTEXITCODE -ne 0 -or $head -ne $remoteMain) {
    throw 'Local main is not identical to origin/main. Pull/reconcile main and run again.'
}

$sdkVersion = (& dotnet --version).Trim()
if ($LASTEXITCODE -ne 0 -or $sdkVersion -notmatch '^10\.') {
    throw ".NET SDK 10 is required. Detected: '$sdkVersion'."
}

$project = Join-Path $repoRoot 'Source/KUKULCAN.SharedKernel.Auth/KUKULCAN.SharedKernel.Auth.csproj'
$propsPath = Join-Path $repoRoot 'Directory.Build.props'
[xml]$props = Get-Content -Raw $propsPath
$version = $props.Project.PropertyGroup.VersionPrefix
if ([string]::IsNullOrWhiteSpace($version)) { throw 'VersionPrefix was not found in Directory.Build.props.' }

$output = Join-Path $repoRoot 'NuGet'
New-Item -ItemType Directory -Force -Path $output | Out-Null
$expectedPackage = Join-Path $output "KUKULCAN.SharedKernel.Auth.$version.nupkg"

Write-Host "Repository : $repoRoot"
Write-Host "Branch     : $branch"
Write-Host "Commit     : $head"
Write-Host "SDK        : $sdkVersion"
Write-Host "Configuration: Release"
Write-Host "Package version: $version"
Write-Host "Output     : $output"

Invoke-Checked dotnet @('restore', $project)
Invoke-Checked dotnet @('pack', $project, '--configuration', 'Release', '--no-restore', '--output', $output, '-p:GeneratePackageOnBuild=false')

if (-not (Test-Path -LiteralPath $expectedPackage -PathType Leaf)) {
    throw "Packaging completed but expected package was not found: $expectedPackage"
}

$package = Get-Item -LiteralPath $expectedPackage
Write-Host ''
Write-Host 'Package created successfully:' -ForegroundColor Green
Write-Host "  $($package.FullName)"
Write-Host "  Size: $($package.Length) bytes"
Write-Host ''
Write-Host 'The package has NOT been published to NuGet.org.'
