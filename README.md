# Ekran Sesi

Çift monitörlü Windows bilgisayarlarda, ses çıkaran bir programın veya tarayıcı sekmesinin penceresini **4K monitöre** taşıdığınızda sesini otomatik olarak o monitörün hoparlörüne gönderen, diğer ekrana aldığınızda normal hoparlöre döndüren hafif araç takımı.

## Özellikler

- **Windows Uygulaması (`windows-uygulamasi`):** Arka planda sistem tepsisinde çalışır; VLC, medya oynatıcılar, oyunlar ve diğer masaüstü uygulamalarının penceresi 4K ekrandayken sesini monitör hoparlörüne yönlendirir.
- **Chrome Eklentisi (`chrome-eklentisi`) & Firefox Betiği (`firefox`):** Tarayıcı sekmelerini sekme bazında takip eder; 4K ekrandaki sekmenin sesini monitör hoparlöründen çalar.
- **Kulaklıkta Otomatik Pasif Mod:** Windows'un aktif ses çıkışı tanımlı ana hoparlör değilse (örneğin Bluetooth veya kablolu kulaklık bağladığınızda) hem Windows uygulaması hem tarayıcı eklentileri kendiliğinden pasif olur, sesinize dokunmaz.
- **Sıfır Bağımlılık:** Ekstra kütüphane gerektirmez; Windows ile hazır gelen .NET Framework C# derleyicisiyle tek komutla derlenir.

## Hızlı Kurulum

1. [Son Sürüm (Releases)](https://github.com/deepnodestudios/ekran-sesi/releases/latest) sayfasından hazır `.zip` paketini indirin ve klasöre çıkarın *(veya kaynak kodu indirip doğrudan kurun; gerekirse otomatik derlenir)*.
2. **`KUR.bat`** dosyasına çift tıklayın:
   - Uygulamayı `%LOCALAPPDATA%\Programs\EkranSesi` klasörüne kurar,
   - Windows başlangıcına ekler ve arka planda başlatır.
3. Kurulum sonrası açılan yardımcı menüden:
   - **`1`** tuşu → Chrome eklenti klasörünü açar ve yolunu panoya kopyalar (`chrome://extensions` → **Geliştirici modu** → **Paketlenmemiş öğe yükle**).
   - **`2`** tuşu → Firefox ([Violentmonkey](https://addons.mozilla.org/firefox/addon/violentmonkey/)) betiğini panoya kopyalar (yeni betik oluşturup yapıştırıp kaydedin).
   - **`3`** tuşu → 4K ekran ve hoparlör algılama testini çalıştırır.

Kaldırmak için **`KALDIR.bat`** dosyasına çift tıklamanız yeterlidir.

> **Tarayıcı İzni Notu:** Bir siteden ilk kez 4K ekranda ses çalarken tarayıcı hoparlör adlarını okuyabilmek için mikrofon izni ister. Mikrofon kesinlikle kullanılmaz ve hemen kapatılır.

## Ayarlar

### Windows Uygulaması (`windows-uygulamasi/ayarlar.txt`)

- `hoparlor` — 4K monitörün hoparlör adında geçen kelime (varsayılan: `M70D`).
- `aktif_hoparlor` — Sadece Windows'un varsayılan ses çıkışı bu cihazken yönlendirme çalışır; kulaklık vb. bağlıyken uygulama otomatik pasif olur (varsayılan: `Hoparlör (Realtek`). Boş bırakılırsa her zaman çalışır.
- `min_genislik` — 4K ekran sayılacak en düşük gerçek piksel genişliği (varsayılan: `3400`).
- `haric` — Windows uygulamasının dokunmayacağı işlemler (varsayılan: `chrome,firefox,msedge,audiodg`).

### Tarayıcı Eklentileri

`chrome-eklentisi/ekran-sesi.js` ve `firefox/ekran-sesi.user.js` dosyalarının başındaki `AYAR` nesnesinden `hoparlor`, `aktifHoparlor` ve `minGenislik` değerlerini kendi monitör ve hoparlörünüze göre düzenleyebilirsiniz.

## Kaynak Koddan Derleme

```powershell
powershell -ExecutionPolicy Bypass -File .\windows-uygulamasi\derle.ps1
```

Doğrulama ve cihaz listesini görmek için:

```powershell
.\windows-uygulamasi\EkranSesi-Test.exe --test
```

## Lisans

Bu proje [MIT Lisansı](LICENSE) altında sunulmaktadır.
