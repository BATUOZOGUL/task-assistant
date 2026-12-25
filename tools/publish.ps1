# Görev Asistanı - tek dosya exe üretir -> dist\GorevAsistani.exe
$ErrorActionPreference = "Stop"
Set-Location (Join-Path $PSScriptRoot '..')

Get-Process GorevAsistani -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 700

Write-Host "Derleniyor (tek dosya, calisma zamani dahil)..." -ForegroundColor Cyan
dotnet publish src/GorevAsistani -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -p:DebugType=none `
  -o dist

if ($LASTEXITCODE -ne 0) {
  Write-Host "Tek dosya derleme basarisiz, calisma zamanina bagli surum deneniyor..." -ForegroundColor Yellow
  dotnet publish src/GorevAsistani -c Release -r win-x64 --self-contained false `
    -p:PublishSingleFile=true -p:DebugType=none -o dist
}

$exe = Join-Path (Get-Location) "dist\GorevAsistani.exe"
if (Test-Path $exe) {
  $mb = [math]::Round((Get-Item $exe).Length / 1MB, 1)
  Write-Host "`nHazir: $exe  ($mb MB)" -ForegroundColor Green
} else {
  Write-Host "`nHATA: exe uretilmedi." -ForegroundColor Red
  exit 1
}
