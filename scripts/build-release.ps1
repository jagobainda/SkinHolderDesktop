param(
    [switch]$Sign,
    [string]$CertThumbprint = "",
    [string]$KeyInfoFile = (Join-Path $env:USERPROFILE "keyinfo.inf")
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$TimestampUrl = "http://time.certum.pl"
$SigntoolExe = "C:\Program Files (x86)\Windows Kits\10\bin\10.0.26100.0\x64\signtool.exe"

$RepoRoot = Split-Path $PSScriptRoot -Parent
$ProjectFile = Join-Path $RepoRoot "SkinHolderDesktop\SkinHolderDesktop.csproj"
$IconFile = Join-Path $RepoRoot "SkinHolderDesktop\logo.ico"
$PublishDir = Join-Path $RepoRoot "publish"
$ReleasesDir = Join-Path $RepoRoot "releases"

$Version = "$(dotnet msbuild $ProjectFile -getProperty:Version)".Trim()
if ($LASTEXITCODE -ne 0 -or $Version -notmatch '^\d+\.\d+\.\d+$') {
    Write-Error "Version '$Version' from $ProjectFile must be X.Y.Z."
    exit 1
}

Write-Host ""
Write-Host "SkinHolder Desktop - Velopack release build" -ForegroundColor Cyan
Write-Host "  Version : $Version" -ForegroundColor Cyan
if ($Sign) {
    Write-Host "  Signing : Enabled (Certum smart card)" -ForegroundColor Cyan
}
Write-Host ""

if ($Sign) {
    if (-not $CertThumbprint) {
        Write-Error "-CertThumbprint is required when using -Sign."
        exit 1
    }
    if (-not (Test-Path $SigntoolExe)) {
        Write-Error "signtool.exe not found at: $SigntoolExe"
        exit 1
    }
    if (-not (Test-Path $KeyInfoFile)) {
        Write-Error "Key info file not found at: $KeyInfoFile"
        exit 1
    }
}

Write-Host "[1/3] Cleaning previous publish output..." -ForegroundColor Yellow
Remove-Item $PublishDir -Recurse -Force -ErrorAction SilentlyContinue

Write-Host "[2/3] Publishing (win-x64, self-contained)..." -ForegroundColor Yellow
dotnet publish $ProjectFile `
    --configuration Release `
    --runtime win-x64 `
    --self-contained true `
    --output $PublishDir

if ($LASTEXITCODE -ne 0) { Write-Error "dotnet publish failed."; exit 1 }

Write-Host "[3/3] Packaging with vpk..." -ForegroundColor Yellow

$vpkArgs = @(
    "pack"
    "--packId", "SkinHolderDesktop"
    "--packVersion", $Version
    "--packDir", $PublishDir
    "--mainExe", "SkinHolderDesktop.exe"
    "--packTitle", "Skinholder Desktop"
    "--icon", $IconFile
    "--outputDir", $ReleasesDir
)

if ($Sign) {
    Write-Host "Registering the smart card key..." -ForegroundColor Yellow
    certutil -repairstore -user MY $CertThumbprint $KeyInfoFile
    if ($LASTEXITCODE -ne 0) { Write-Error "certutil -repairstore failed."; exit 1 }

    $vpkArgs += @(
        "--signTemplate", "`"$SigntoolExe`" sign /sha1 $CertThumbprint /tr $TimestampUrl /td sha256 /fd sha256 {{file}}"
    )
}

& vpk @vpkArgs

if ($LASTEXITCODE -ne 0) { Write-Error "vpk pack failed."; exit 1 }

Write-Host ""
Write-Host "Package ready in: $ReleasesDir" -ForegroundColor Green
Get-ChildItem $ReleasesDir | Format-Table Name, Length -AutoSize
