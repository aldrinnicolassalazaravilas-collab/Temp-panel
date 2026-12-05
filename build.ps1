# Build and package the local TempPanel 4.0.1 release.
# Usage: powershell -ExecutionPolicy Bypass -File C:\tempanel\build.ps1

$ErrorActionPreference = "Stop"
$proj = "C:\tempanel\TempPanel\TempPanel.csproj"
$webDir = "C:\tempanel\TempPanel\Web"
$publishDir = "C:\tempanel\publish\v4.0.1"
$dotnet = "C:\Program Files\dotnet\dotnet.exe"
$iscc = "C:\Users\LENOVO\AppData\Local\Programs\Inno Setup 6\ISCC.exe"
$setup = "C:\tempanel\TempPanel\InnoSetup\setup.iss"

if (!(Test-Path $dotnet)) { throw "dotnet.exe not found: $dotnet" }
if (!(Test-Path $iscc)) { throw "Inno Setup not found: $iscc" }

Write-Host "== Building the Svelte interface ==" -ForegroundColor Cyan
Push-Location $webDir
try {
  npm run build
  if ($LASTEXITCODE -ne 0) { throw "npm run build failed" }
}
finally { Pop-Location }

Write-Host "== Restoring dependencies ==" -ForegroundColor Cyan
& $dotnet restore $proj
if ($LASTEXITCODE -ne 0) { throw "dotnet restore failed" }

Write-Host "== Building app ==" -ForegroundColor Cyan
& $dotnet build $proj -c Release --no-restore -m:1
if ($LASTEXITCODE -ne 0) { throw "dotnet build failed" }

Write-Host "== Publishing self-contained win-x64 ==" -ForegroundColor Cyan
& $dotnet publish $proj -c Release -r win-x64 --self-contained true -m:1 `
  /p:PublishSingleFile=true `
  /p:IncludeNativeLibrariesForSelfExtract=true `
  /p:EnableWindowsTargeting=true `
  -o $publishDir
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed" }

$exe = Join-Path $publishDir "TempPanel.exe"
$presentMon = Join-Path $publishDir "Tools\PresentMon-2.6.0-x64.exe"
if (!(Test-Path $exe)) { throw "Published executable missing: $exe" }
if (!(Test-Path $presentMon)) { throw "PresentMon missing from publish output: $presentMon" }

Write-Host "== Building the v4.0.1 installer ==" -ForegroundColor Cyan
& $iscc "/DPublishDir=$publishDir" $setup
if ($LASTEXITCODE -ne 0) { throw "Inno Setup compilation failed" }

Write-Host "Release ready:" -ForegroundColor Green
Write-Host $exe
Write-Host "C:\tempanel\dist\TempPanel-Setup-x64-v4.0.1.exe"
