# Build and package the local TempPanel 6.0.0 release.
# Usage: powershell -ExecutionPolicy Bypass -File C:\tempanel\build.ps1

$ErrorActionPreference = "Stop"
$proj = "C:\tempanel\TempPanel\TempPanel.csproj"
$webDir = "C:\tempanel\TempPanel\Web"
$nativeDir = "C:\tempanel\TempPanel\Native"
$publishDir = "C:\tempanel\publish\v6.0.0"
$dotnet = "C:\Program Files\dotnet\dotnet.exe"
$cargoCommand = Get-Command cargo.exe -ErrorAction SilentlyContinue
$cargoPath = if ($cargoCommand) { $cargoCommand.Source } else { Join-Path $env:USERPROFILE ".cargo\bin\cargo.exe" }
$rustTarget = "x86_64-pc-windows-msvc"
$rustDll = Join-Path $nativeDir "target\$rustTarget\release\temppanel_core.dll"
$iscc = "C:\Users\LENOVO\AppData\Local\Programs\Inno Setup 6\ISCC.exe"
$setup = "C:\tempanel\TempPanel\InnoSetup\setup.iss"

if (!(Test-Path $dotnet)) { throw "dotnet.exe not found: $dotnet" }
if (!(Test-Path $iscc)) { throw "Inno Setup not found: $iscc" }
if (!(Test-Path $cargoPath)) { throw "Rust/Cargo not found. Install the stable Windows MSVC Rust toolchain first." }

Write-Host "== Building the Rust FPS core ==" -ForegroundColor Cyan
Push-Location $nativeDir
try {
  & $cargoPath build --manifest-path (Join-Path $nativeDir "Cargo.toml") --release --target $rustTarget
  $rustBuildExit = $LASTEXITCODE
}
finally { Pop-Location }
if ($rustBuildExit -ne 0) { throw "Rust core build failed" }
if (!(Test-Path $rustDll)) { throw "Rust core DLL missing: $rustDll" }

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

# Package only files managed by the updater; user data and the uninstaller stay outside it.
$package = "C:\tempanel\dist\TempPanel-Update-x64-v6.0.0.zip"
New-Item -ItemType Directory -Force -Path (Split-Path $package) | Out-Null
$payload = @((Join-Path $publishDir "TempPanel.exe"), (Join-Path $publishDir "Frontend"), (Join-Path $publishDir "Tools"))
if (Test-Path (Join-Path $publishDir "temppanel_core.dll")) { $payload += (Join-Path $publishDir "temppanel_core.dll") }
Compress-Archive -Path $payload -DestinationPath $package -Force

Write-Host "== Building the v6.0.0 installer ==" -ForegroundColor Cyan
& $iscc "/DPublishDir=$publishDir" $setup
if ($LASTEXITCODE -ne 0) { throw "Inno Setup compilation failed" }

Write-Host "Release ready:" -ForegroundColor Green
Write-Host $exe
Write-Host "C:\tempanel\dist\TempPanel-Setup-x64-v6.0.0.exe"
