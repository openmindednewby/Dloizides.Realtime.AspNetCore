[CmdletBinding(DefaultParameterSetName = "Bump")]
param(
  [switch]$AllowMajor,

  [Parameter(Mandatory = $true, ParameterSetName = "Bump")]
  [ValidateSet("patch", "minor", "major")]
  [string]$Bump,

  [Parameter(Mandatory = $true, ParameterSetName = "NoBump")]
  [switch]$NoBump,

  [string]$ApiKey
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

function Get-VersionFromPropsFile {
  param([Parameter(Mandatory = $true)][string]$PropsPath)

  $text = Get-Content -Path $PropsPath -Raw
  $match = [regex]::Match($text, "<Version>(?<version>[^<]+)</Version>")
  if (-not $match.Success) {
    throw "Could not find <Version> in $PropsPath"
  }

  return $match.Groups["version"].Value.Trim()
}

function Get-BumpedVersion {
  param(
    [Parameter(Mandatory = $true)][string]$CurrentVersion,
    [Parameter(Mandatory = $true)][ValidateSet("patch", "minor", "major")][string]$Bump
  )

  if ($CurrentVersion -notmatch "^(\d+)\.(\d+)\.(\d+)$") {
    throw "Unsupported version format '$CurrentVersion'. Expected 'major.minor.patch'."
  }

  $major = [int]$Matches[1]
  $minor = [int]$Matches[2]
  $patch = [int]$Matches[3]

  switch ($Bump) {
    "patch" {
      $patch++
    }
    "minor" {
      $minor++
      $patch = 0
    }
    "major" {
      $major++
      $minor = 0
      $patch = 0
    }
  }

  return "$major.$minor.$patch"
}

function Set-VersionInPropsFile {
  param(
    [Parameter(Mandatory = $true)][string]$PropsPath,
    [Parameter(Mandatory = $true)][string]$Version
  )

  $assemblyAndFileVersion = "$Version.0"

  $text = Get-Content -Path $PropsPath -Raw
  $text = $text -replace "<Version>[^<]+</Version>", "<Version>$Version</Version>"

  if ($text -match "<AssemblyVersion>[^<]+</AssemblyVersion>") {
    $text = $text -replace "<AssemblyVersion>[^<]+</AssemblyVersion>", "<AssemblyVersion>$assemblyAndFileVersion</AssemblyVersion>"
  }

  if ($text -match "<FileVersion>[^<]+</FileVersion>") {
    $text = $text -replace "<FileVersion>[^<]+</FileVersion>", "<FileVersion>$assemblyAndFileVersion</FileVersion>"
  }

  Set-Content -Path $PropsPath -Value $text -Encoding utf8
}

function Get-PackageIdFromPropsFile {
  param([Parameter(Mandatory = $true)][string]$PropsPath)

  $text = Get-Content -Path $PropsPath -Raw
  $match = [regex]::Match($text, "<PackageId>(?<id>[^<]+)</PackageId>")
  if ($match.Success) {
    return $match.Groups["id"].Value.Trim()
  }

  $repoRoot = Split-Path -Parent $PropsPath
  $srcPath = Join-Path $repoRoot "src"
  if (Test-Path $srcPath) {
    $csprojFiles = @(Get-ChildItem -Path $srcPath -Recurse -Filter "*.csproj" -File -ErrorAction SilentlyContinue)
    foreach ($csproj in $csprojFiles) {
      $csprojText = Get-Content -Path $csproj.FullName -Raw
      $csprojMatch = [regex]::Match($csprojText, "<PackageId>(?<id>[^<]+)</PackageId>")
      if ($csprojMatch.Success) {
        return $csprojMatch.Groups["id"].Value.Trim()
      }
    }
  }

  $dirName = Split-Path -Leaf $repoRoot
  return $dirName
}

$repoRoot = $PSScriptRoot
$propsPath = Join-Path $repoRoot "Directory.Build.props"
if (-not (Test-Path $propsPath)) {
  throw "Missing file: $propsPath"
}

$packageId = Get-PackageIdFromPropsFile -PropsPath $propsPath
$currentVersion = Get-VersionFromPropsFile -PropsPath $propsPath
$targetVersion = if ($NoBump) { $currentVersion } else { Get-BumpedVersion -CurrentVersion $currentVersion -Bump $Bump }
$guardBump = if ($NoBump) { '' } else { $Bump }

if ([string]::IsNullOrWhiteSpace($ApiKey)) {
  $envLocal = Join-Path $PSScriptRoot "..\..\.env.local"
  $keyLine = if (Test-Path -LiteralPath $envLocal) { Select-String -LiteralPath $envLocal -Pattern '^NUGET_API_KEY=(.+)$' | Select-Object -First 1 } else { $null }
  if (-not $keyLine) { throw "No -ApiKey given and NUGET_API_KEY not found in $envLocal" }
  $ApiKey = $keyLine.Matches[0].Groups[1].Value.Trim()
}

Write-Host "Building and publishing $packageId package..." -ForegroundColor Cyan
Write-Host "Version: $currentVersion -> $targetVersion"
Write-Host ""

$guardPath = Join-Path (Split-Path -Parent $PSScriptRoot) 'publish-guard.ps1'
if (-not (Test-Path -LiteralPath $guardPath)) {
  throw "publish-guard.ps1 not found at $guardPath. The guard is MANDATORY - it is the only thing standing between an uncommitted working tree and nuget.org. Restore it before publishing."
}
& $guardPath -PackageDir $PSScriptRoot -Bump $guardBump -AllowMajor:$AllowMajor

if (-not $NoBump) {
  Set-VersionInPropsFile -PropsPath $propsPath -Version $targetVersion
}

try {
  $slnFiles = @(Get-ChildItem -Path $repoRoot -Filter "*.sln*" -File -ErrorAction SilentlyContinue)
  if ($slnFiles.Count -eq 1) {
    $packTarget = $slnFiles[0].FullName
  } else {
    $srcPath = Join-Path $repoRoot "src"
    $csprojFiles = @(
      Get-ChildItem -Path $srcPath -Recurse -Filter "*.csproj" -File -ErrorAction SilentlyContinue |
      Where-Object { $_.FullName -notmatch "\\(bin|obj)\\" }
    )
    if ($csprojFiles.Count -eq 1) {
      $packTarget = $csprojFiles[0].FullName
    } else {
      throw "Could not find a single .sln or .csproj file"
    }
  }

  $artifactsDir = Join-Path $repoRoot "artifacts"
  New-Item -ItemType Directory -Force -Path $artifactsDir | Out-Null

  Write-Host "Step 0: Cleaning previous outputs..." -ForegroundColor Yellow
  dotnet clean $packTarget -c Release --verbosity quiet | Out-Null
  if ($LASTEXITCODE -ne 0) { throw "dotnet clean failed" }
  Get-ChildItem -Path $repoRoot -Recurse -Force -Directory -ErrorAction SilentlyContinue `
    | Where-Object { $_.Name -in @('bin','obj') } `
    | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
  Write-Host ""

  Write-Host "Step 1: Restoring dependencies..." -ForegroundColor Yellow
  dotnet restore $packTarget
  if ($LASTEXITCODE -ne 0) { throw "dotnet restore failed" }

  Write-Host ""
  Write-Host "Step 2: Building..." -ForegroundColor Yellow
  dotnet build $packTarget -c Release --no-restore
  if ($LASTEXITCODE -ne 0) { throw "dotnet build failed" }

  Write-Host ""
  Write-Host "Step 3: Packing..." -ForegroundColor Yellow
  dotnet pack $packTarget -c Release -o $artifactsDir --no-build /p:ContinuousIntegrationBuild=true
  if ($LASTEXITCODE -ne 0) { throw "dotnet pack failed" }

  Write-Host ""
  Write-Host "Step 4: Pushing version $targetVersion to NuGet.org..." -ForegroundColor Yellow
  $nupkgPath = Join-Path $artifactsDir "$packageId.$targetVersion.nupkg"

  if (-not (Test-Path $nupkgPath)) {
    throw "Package not found: $nupkgPath"
  }

  dotnet nuget push $nupkgPath --api-key $ApiKey --source "https://api.nuget.org/v3/index.json" --skip-duplicate

  if ($LASTEXITCODE -eq 0) {
    Write-Host ""
    Write-Host "Successfully published $packageId $targetVersion to NuGet.org!" -ForegroundColor Green
  } else {
    $exitCode = $LASTEXITCODE
    throw "Failed to push package (exit code: $exitCode)"
  }
}
catch {
  if (-not $NoBump) {
    Set-VersionInPropsFile -PropsPath $propsPath -Version $currentVersion
    Write-Warning "Rolled back version change in Directory.Build.props due to failure."
  }
  throw
}
