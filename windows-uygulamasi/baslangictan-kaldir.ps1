# Ekran Sesi'ni otomatik başlatmadan çıkarır ve kapatır.
Remove-Item (Join-Path ([Environment]::GetFolderPath('Startup')) 'Ekran Sesi.lnk') -ErrorAction SilentlyContinue
Get-Process EkranSesi -ErrorAction SilentlyContinue | ForEach-Object { $_.CloseMainWindow() | Out-Null; Stop-Process $_ -ErrorAction SilentlyContinue }
'Ekran Sesi başlangıçtan kaldırıldı.'
