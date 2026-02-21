# DevPen Build Script
# Usage: .\build.ps1 [-Configuration Release] [-CreateInstaller]

param(
    [string]$Configuration = "Release",
    [switch]$CreateInstaller,
    [switch]$Clean
)

$ErrorActionPreference = "Stop"
$projectRoot = $PSScriptRoot
$projectPath = Join-Path $projectRoot "src\DevPen\DevPen.csproj"
$publishDir  = Join-Path $projectRoot "publish"
$distDir     = Join-Path $projectRoot "dist"

Write-Host ""
Write-Host "========================================" -ForegroundColor Cyan
Write-Host "  DevPen Build Script v1.0" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan
Write-Host ""

# Step 1: Clean
if ($Clean) {
    Write-Host "[1/4] Cleaning..." -ForegroundColor Yellow
    if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
    if (Test-Path $distDir)    { Remove-Item $distDir    -Recurse -Force }
    dotnet clean $projectPath -c $Configuration --nologo -v q
}

# Step 2: Restore
Write-Host "[2/4] Restoring NuGet packages..." -ForegroundColor Yellow
dotnet restore $projectPath --nologo -v q
if ($LASTEXITCODE -ne 0) { throw "Restore failed" }

# Step 3: Publish (self-contained, single file)
Write-Host "[3/4] Publishing ($Configuration)..." -ForegroundColor Yellow
dotnet publish $projectPath `
    -c $Configuration `
    -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:PublishReadyToRun=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -o $publishDir `
    --nologo

if ($LASTEXITCODE -ne 0) { throw "Publish failed" }

$exe = Get-ChildItem $publishDir -Filter "DevPen.exe" -ErrorAction SilentlyContinue
if ($exe) {
    $size = [math]::Round($exe.Length / 1MB, 2)
    Write-Host "  Output: $($exe.FullName) ($size MB)" -ForegroundColor Green
}

# Step 4: Create installer (optional)
if ($CreateInstaller) {
    Write-Host "[4/4] Creating installer..." -ForegroundColor Yellow
    
    $innoSetup = @(
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "${env:ProgramFiles}\Inno Setup 6\ISCC.exe"
    ) | Where-Object { Test-Path $_ } | Select-Object -First 1

    if (-not $innoSetup) {
        Write-Host "  Inno Setup 6 not found. Skipping installer creation." -ForegroundColor Red
        Write-Host "  Download from: https://jrsoftware.org/isinfo.php" -ForegroundColor Yellow
    } else {
        if (-not (Test-Path $distDir)) { New-Item -ItemType Directory -Path $distDir | Out-Null }
        & $innoSetup (Join-Path $projectRoot "installer\devpen-setup.iss")
        if ($LASTEXITCODE -eq 0) {
            Write-Host "  Installer created in: $distDir" -ForegroundColor Green
        }
    }
} else {
    Write-Host "[4/4] Skipping installer (use -CreateInstaller to build)" -ForegroundColor DarkGray
}

Write-Host ""
Write-Host "Build complete!" -ForegroundColor Green
Write-Host ""
