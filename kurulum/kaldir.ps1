param([switch]$Sessiz)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

$hedef = Join-Path $env:LOCALAPPDATA 'Programs\EkranSesi'
$kisayol = Join-Path ([Environment]::GetFolderPath('Startup')) 'Ekran Sesi.lnk'

Write-Host 'Ekran Sesi kaldırılıyor...' -ForegroundColor Cyan

$calisan = Get-Process EkranSesi -ErrorAction SilentlyContinue
if ($calisan) {
    $calisan | ForEach-Object { $_.CloseMainWindow() | Out-Null }
    Start-Sleep -Milliseconds 500
    Stop-Process -Name EkranSesi -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 300
    Write-Host '[OK] Çalışan uygulama durduruldu.' -ForegroundColor Green
}

if (Test-Path $kisayol) {
    Remove-Item -LiteralPath $kisayol -Force -ErrorAction SilentlyContinue
    Write-Host '[OK] Başlangıç kısayolu silindi.' -ForegroundColor Green
}

if (Test-Path $hedef) {
    Remove-Item -LiteralPath $hedef -Recurse -Force
    Write-Host "[OK] Kurulum klasörü silindi: $hedef" -ForegroundColor Green
} else {
    Write-Host 'Kurulum klasörü zaten mevcut değil.' -ForegroundColor DarkGray
}

Write-Host ''
Write-Host 'Ekran Sesi bu bilgisayardan kaldırıldı.' -ForegroundColor Green

if (-not $Sessiz) {
    Read-Host 'Kapatmak için Enter''a bas' | Out-Null
}
