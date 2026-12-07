# Ekran Sesi'ni bilgisayar açılınca otomatik başlatır ve şimdi de başlatır.
$exe = Join-Path $PSScriptRoot 'EkranSesi.exe'
$kisayol = Join-Path ([Environment]::GetFolderPath('Startup')) 'Ekran Sesi.lnk'
$k = (New-Object -ComObject WScript.Shell).CreateShortcut($kisayol)
$k.TargetPath = $exe
$k.WorkingDirectory = $PSScriptRoot
$k.Save()
Start-Process $exe
'Ekran Sesi başlangıca eklendi ve çalıştırıldı. Saatin yanındaki simgeden kapatabilirsin.'
