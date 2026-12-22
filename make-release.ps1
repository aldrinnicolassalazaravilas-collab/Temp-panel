# Crea el Release v6.0.0 en GitHub y sube el instalador como asset.
# Usa la credencial ya guardada en el equipo (no pide ni muestra secretos).
# Ejecutar cuando dist\TempPanel-Setup-x64-v6.0.0.exe sea el build final.
$ErrorActionPreference = "Stop"

$owner = "aldrinnicolassalazaravilas-collab"
$repo = "Temp-panel"
$tag = "v6.0.0"
$asset = "C:\tempanel\dist\TempPanel-Setup-x64-v6.0.0.exe"
$updateAsset = "C:\tempanel\dist\TempPanel-Update-x64-v6.0.0.zip"
if (-not (Test-Path $updateAsset)) { throw "FALTA paquete de actualizacion: $updateAsset" }

if (-not (Test-Path $asset)) { Write-Output "FALTA asset: $asset"; exit 1 }

$fill = ("protocol=https`nhost=github.com`n`n" | git credential fill)
$token = ($fill | Where-Object { $_ -match '^password=' } | Select-Object -First 1) -replace '^password=',''
if (-not $token) { Write-Output "Sin credencial guardada"; exit 1 }

$H = @{ Authorization = "Bearer $token"; Accept = "application/vnd.github+json"; "X-GitHub-Api-Version" = "2022-11-28" }

# 1. Existe ya el release?
$rel = $null
try { $rel = Invoke-RestMethod -Uri "https://api.github.com/repos/$owner/$repo/releases/tags/$tag" -Headers $H -TimeoutSec 30 }
catch { $rel = $null }

if (-not $rel) {
  Write-Output "Creando release $tag..."
  # [string] fuerza un String real: en PS 5.1 Get-Content -Raw adjunta propiedades
  # del proveedor y ConvertTo-Json serializaria {"value": ...} en vez del texto.
  $notes = [string](Get-Content "C:\tempanel\release-notes-v6.0.0.md" -Raw -Encoding UTF8)
  $json = @{ tag_name = $tag; name = "TempPanel $tag"; draft = $false; prerelease = $false;
    body = $notes } | ConvertTo-Json
  # Enviar bytes UTF-8: con un string, PS 5.1 usa la codificación ANSI y los
  # acentos rompen el JSON en el servidor ("Problems parsing JSON").
  $payload = [Text.Encoding]::UTF8.GetBytes($json)
  $rel = Invoke-RestMethod -Method Post -Uri "https://api.github.com/repos/$owner/$repo/releases" -Headers $H -Body $payload -ContentType "application/json" -TimeoutSec 30
} else { Write-Output "Release $tag ya existe (id $($rel.id))" }

# 2. Publicar el nombre versionado y el alias para versiones anteriores.
$assetNames = @("TempPanel-Setup-x64-v6.0.0.exe", "TempPanel-Setup-x64.exe", "TempPanel-Update-x64-v6.0.0.zip")
foreach ($assetName in $assetNames) {
  foreach ($a in @($rel.assets)) {
    if ($a.name -eq $assetName) {
      Write-Output "Borrando asset anterior..."
      Invoke-RestMethod -Method Delete -Uri "https://api.github.com/repos/$owner/$repo/releases/assets/$($a.id)" -Headers $H -TimeoutSec 30 | Out-Null
    }
  }
}
$uploadBase = ([string]$rel.upload_url).Split('{')[0]
Write-Output "Subiendo instaladores..."
Add-Type -AssemblyName System.Net.Http
$handler = New-Object System.Net.Http.HttpClientHandler
$client = New-Object System.Net.Http.HttpClient($handler)
$client.Timeout = [TimeSpan]::FromMinutes(10)
$client.DefaultRequestHeaders.Authorization = New-Object System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", $token)
$client.DefaultRequestHeaders.UserAgent.ParseAdd("TempPanel-release-script")
$client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json")
$baseNameUrl = "${uploadBase}"
foreach ($assetName in $assetNames) {
  $upUrl = "${baseNameUrl}?name=$([uri]::EscapeDataString($assetName))"
  $uploadFile = if ($assetName -like "TempPanel-Update-*") { $updateAsset } else { $asset }
  $fs = [IO.File]::OpenRead($uploadFile)
  $content = New-Object System.Net.Http.StreamContent($fs)
  $content.Headers.ContentType = New-Object System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream")
  $respMsg = $client.PostAsync($upUrl, $content).Result
  $fs.Close(); $content.Dispose()
  Write-Output ("Subida " + $assetName + ": " + [int]$respMsg.StatusCode)
  if (-not $respMsg.IsSuccessStatusCode) {
    Write-Output $respMsg.Content.ReadAsStringAsync().Result
    $client.Dispose()
    exit 1
  }
}
$client.Dispose()

# 3. Verificar releases/latest
$latest = Invoke-RestMethod -Uri "https://api.github.com/repos/$owner/$repo/releases/latest" -Headers $H -TimeoutSec 30
Write-Output ("latest: " + $latest.tag_name)
foreach ($a in @($latest.assets)) { Write-Output ("asset: " + $a.name + " (" + $a.size + " bytes)") }
$token = $null
Write-Output "OK"
