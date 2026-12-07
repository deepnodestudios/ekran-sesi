param([switch]$Sessiz)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

$kaynak = Split-Path -Parent $PSScriptRoot
$hedef = Join-Path $env:LOCALAPPDATA 'Programs\EkranSesi'
$hedefWin = Join-Path $hedef 'windows-uygulamasi'
$hedefChrome = Join-Path $hedef 'chrome-eklentisi'
$hedefFirefox = Join-Path $hedef 'firefox'
$ayarDosyasi = Join-Path $hedefWin 'ayarlar.txt'

Write-Host '=============================================' -ForegroundColor Cyan
Write-Host '  Ekran Sesi - Kurulum (v1.1)' -ForegroundColor Cyan
Write-Host '=============================================' -ForegroundColor Cyan
Write-Host ''

# 1. Çalışan EkranSesi varsa temizce kapat
$calisan = Get-Process EkranSesi -ErrorAction SilentlyContinue
if ($calisan) {
    Write-Host '[1/5] Çalışan Ekran Sesi kapatılıyor...'
    $calisan | ForEach-Object { $_.CloseMainWindow() | Out-Null }
    Start-Sleep -Milliseconds 500
    Stop-Process -Name EkranSesi -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 300
} else {
    Write-Host '[1/5] Çalışan eski kopya yok.'
}

# 2. Hedef klasörleri oluştur ve dosyaları kopyala
Write-Host "[2/5] Dosyalar şuraya kopyalanıyor: $hedef"
New-Item -ItemType Directory -Path $hedefWin, $hedefChrome, $hedefFirefox -Force | Out-Null

$winDosyalar = @(
    'EkranSesi.cs',
    'derle.ps1',
    'baslangica-ekle.ps1',
    'baslangictan-kaldir.ps1'
)
foreach ($d in $winDosyalar) {
    Copy-Item -LiteralPath (Join-Path "$kaynak\windows-uygulamasi" $d) -Destination (Join-Path $hedefWin $d) -Force
}

$kaynakExeVar = (Test-Path (Join-Path "$kaynak\windows-uygulamasi" 'EkranSesi.exe')) -and (Test-Path (Join-Path "$kaynak\windows-uygulamasi" 'EkranSesi-Test.exe'))
if ($kaynakExeVar) {
    foreach ($exe in 'EkranSesi.exe', 'EkranSesi-Test.exe') {
        Copy-Item -LiteralPath (Join-Path "$kaynak\windows-uygulamasi" $exe) -Destination (Join-Path $hedefWin $exe) -Force
    }
}

if (Test-Path $ayarDosyasi) {
    Write-Host '      Mevcut ayarlar.txt korundu.' -ForegroundColor DarkGray
} else {
    Copy-Item -LiteralPath (Join-Path "$kaynak\windows-uygulamasi" 'ayarlar.txt') -Destination $ayarDosyasi -Force
}

Copy-Item -Path "$kaynak\chrome-eklentisi\*" -Destination $hedefChrome -Force
Copy-Item -Path "$kaynak\firefox\*" -Destination $hedefFirefox -Force
Copy-Item -LiteralPath (Join-Path $kaynak 'OKU-BENI.txt') -Destination (Join-Path $hedef 'OKU-BENI.txt') -Force

# İnternetten indirilen zip uyarısını (Mark-of-the-Web) temizle
Get-ChildItem -Path $hedef -Recurse -File | Unblock-File -ErrorAction SilentlyContinue

if (-not $kaynakExeVar) {
    Write-Host '      Hazır .exe bulunamadı; kaynak koddan otomatik derleniyor...' -ForegroundColor Yellow
    & (Join-Path $hedefWin 'derle.ps1')
    if ($LASTEXITCODE -ne 0) { throw 'Otomatik derleme başarısız oldu.' }
}

# Opsiyonel sertifika (yalnızca yerel kurulum paketinde .cer dosyası varsa)
$cerYolu = Join-Path $PSScriptRoot 'DeepNode-Software.cer'
if (Test-Path $cerYolu) {
    $cerNesne = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2($cerYolu)
    $tp = $cerNesne.Thumbprint
    $kokVar = Test-Path "Cert:\CurrentUser\Root\$tp"
    $yayinciVar = Test-Path "Cert:\CurrentUser\TrustedPublisher\$tp"
    if ($kokVar -and $yayinciVar) {
        Write-Host '[OK] Dijital imza bu bilgisayarda zaten güvenilir.' -ForegroundColor Green
    } elseif (-not $Sessiz) {
        Write-Host '      Windows sertifika güven onayı isteyebilir — çıkan pencerede "Evet"e tıkla.' -ForegroundColor Yellow
        try {
            if (-not $kokVar) { Import-Certificate -FilePath $cerYolu -CertStoreLocation 'Cert:\CurrentUser\Root' | Out-Null }
            if (-not $yayinciVar) { Import-Certificate -FilePath $cerYolu -CertStoreLocation 'Cert:\CurrentUser\TrustedPublisher' | Out-Null }
            Write-Host '[OK] Sertifika güvenilir olarak eklendi.' -ForegroundColor Green
        } catch {
            Write-Warning "Sertifika eklenemedi (atlandı): $($_.Exception.Message)"
        }
    }
}

# 3. Windows başlangıç kısayolunu oluştur
Write-Host '[3/5] Bilgisayar açılışına ekleniyor...'
$baslangicKlasoru = [Environment]::GetFolderPath('Startup')
$kisayolYolu = Join-Path $baslangicKlasoru 'Ekran Sesi.lnk'
$hedefExe = Join-Path $hedefWin 'EkranSesi.exe'
$wsh = New-Object -ComObject WScript.Shell
$kisayol = $wsh.CreateShortcut($kisayolYolu)
$kisayol.TargetPath = $hedefExe
$kisayol.WorkingDirectory = $hedefWin
$kisayol.Description = '4K ekrandaki sesleri monitör hoparlörüne yönlendirir'
$kisayol.Save()

# 4. Uygulamayı başlat ve doğrula
Write-Host '[4/5] Ekran Sesi başlatılıyor...'
& $hedefExe
Start-Sleep -Seconds 1
$yeniSurec = Get-Process EkranSesi -ErrorAction SilentlyContinue
if ($yeniSurec) {
    Write-Host '[OK] Ekran Sesi arka planda çalışıyor (saatin yanındaki simgeden görebilirsin).' -ForegroundColor Green
} else {
    Write-Warning 'Ekran Sesi başlatılamadı! Lütfen windows-uygulamasi\EkranSesi.exe dosyasını elle çalıştırmayı dene.'
}

Write-Host '[5/5] Kurulum tamamlandı!' -ForegroundColor Green
Write-Host ''

if ($Sessiz) { return }

# 5. Tarayıcı eklentileri için kolay yardımcı menü
while ($true) {
    Write-Host '---------------------------------------------' -ForegroundColor DarkGray
    Write-Host 'Sonraki adımlar (isteğe bağlı yardımcı menü):' -ForegroundColor Cyan
    Write-Host '  [1] Chrome eklenti klasörünü aç ve yolunu kopyala'
    Write-Host '  [2] Firefox (Violentmonkey) betiğini panoya kopyala'
    Write-Host '  [3] Sistem testini çalıştır (4K ekran ve hoparlör kontrolü)'
    Write-Host '  [0] Çıkış (Enter)'
    Write-Host ''
    $secim = Read-Host 'Seçiminiz'
    if ([string]::IsNullOrWhiteSpace($secim) -or $secim -eq '0') { break }

    switch ($secim.Trim()) {
        '1' {
            Set-Clipboard -Value $hedefChrome
            explorer.exe $hedefChrome
            Write-Host ''
            Write-Host "[OK] Klasör açıldı ve yolu panoya kopyalandı: $hedefChrome" -ForegroundColor Green
            Write-Host 'Chrome adımları:' -ForegroundColor Yellow
            Write-Host '  1. Chrome adres çubuğuna  chrome://extensions  yaz ve Enter''a bas.'
            Write-Host '  2. Sağ üstten "Geliştirici modu"nu aç.'
            Write-Host '  3. "Paketlenmemiş öğe yükle"ye basıp adres kutusuna Ctrl+V ile yapıştır ve seç.'
            Write-Host ''
        }
        '2' {
            $betik = Get-Content -LiteralPath (Join-Path $hedefFirefox 'ekran-sesi.user.js') -Raw -Encoding UTF8
            Set-Clipboard -Value $betik
            Write-Host ''
            Write-Host '[OK] Firefox betiği panoya kopyalandı!' -ForegroundColor Green
            Write-Host 'Firefox adımları:' -ForegroundColor Yellow
            Write-Host '  1. Violentmonkey kurulu değilse kur: https://addons.mozilla.org/firefox/addon/violentmonkey/'
            Write-Host '  2. Violentmonkey simgesi > + (Yeni betik) aç.'
            Write-Host '  3. Sayfadaki her şeyi sil, Ctrl+V ile yapıştır ve "Kaydet ve kapat"a bas.'
            Write-Host ''
        }
        '3' {
            Write-Host ''
            & (Join-Path $hedefWin 'EkranSesi-Test.exe') --test
            Write-Host ''
        }
        default {
            Write-Host 'Geçersiz seçim, lütfen 1, 2, 3 veya 0 girin.' -ForegroundColor Red
        }
    }
}
