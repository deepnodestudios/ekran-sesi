// ==UserScript==
// @name        Ekran Sesi
// @namespace   ekran-sesi
// @version     1.1
// @description 4K ekrana taşınan sekmenin sesini 4K monitörün hoparlöründen çalar.
// @match       *://*/*
// @run-at      document-start
// @grant       none
// @noframes
// ==/UserScript==
// Ekran Sesi: bu sekme 4K ekrandayken sesini 4K monitörün hoparlörüne gönderir.
// Aynı kod Chrome eklentisinde ve Firefox (Violentmonkey) betiğinde kullanılır.
(() => {
  'use strict';

  const AYAR = {
    hoparlor: 'M70D',              // 4K monitörün hoparlör adında geçen kelime
    aktifHoparlor: 'Hoparlör (Realtek', // Sadece varsayılan çıkış buyken çalış (kulaklıkta pasif)
    minGenislik: 3400,             // Bu genişlikten (gerçek piksel) büyük ekran "4K ekran" sayılır
  };

  if (!navigator.mediaDevices || !('setSinkId' in HTMLMediaElement.prototype)) return;

  let izinIstendi = false;  // Mikrofon izni en fazla bir kez istenir
  let sonDurum = null;
  let calisiyor = false;

  const log = (...a) => console.log('[Ekran Sesi]', ...a);

  // Sayfa yakınlaştırması iki değeri de aynı oranda değiştirdiği için çarpım ekranın gerçek genişliğini verir.
  const dortKEkranda = () => window.screen.width * window.devicePixelRatio >= AYAR.minGenislik;

  const medyalar = () => Array.from(document.querySelectorAll('video, audio'));

  async function cikislar() {
    return (await navigator.mediaDevices.enumerateDevices()).filter(d => d.kind === 'audiooutput');
  }

  function varsayilanCikis(liste) {
    return liste.find(d => d.deviceId === 'default') || liste[0] || null;
  }

  async function hedefHoparlorBul(izinIste) {
    let liste = await cikislar();
    // Tarayıcı hoparlör adlarını ancak mikrofon izni varsa gösterir. Mikrofon hemen kapatılır.
    if (!liste.some(d => d.label)) {
      if (!izinIste || izinIstendi) return '';
      izinIstendi = true;
      try {
        const akis = await navigator.mediaDevices.getUserMedia({ audio: true });
        akis.getTracks().forEach(t => t.stop());
      } catch (e) {
        log('Mikrofon izni verilmedi, ses değiştirilemiyor.', e);
        return '';
      }
      liste = await cikislar();
      if (!liste.some(d => d.label)) return '';
    }

    if (AYAR.aktifHoparlor) {
      const def = varsayilanCikis(liste);
      const defAd = def ? def.label : '';
      if (!defAd.toLowerCase().includes(AYAR.aktifHoparlor.toLowerCase())) {
        const durum = 'pasif:' + defAd;
        if (sonDurum !== durum) {
          sonDurum = durum;
          log('Pasif (aktif çıkış: ' + (defAd || 'bilinmiyor') + ')');
        }
        return '';
      }
    }

    const aranan = AYAR.hoparlor.toLowerCase();
    const bulunan = liste.find(
      d => d.deviceId !== 'default' && d.deviceId !== 'communications' && d.label.toLowerCase().includes(aranan)
    );
    if (!bulunan) {
      if (sonDurum !== 'yok') {
        sonDurum = 'yok';
        log('4K hoparlör bulunamadı. Mevcut hoparlörler:', liste.map(d => d.label));
      }
      return '';
    }
    sonDurum = 'aktif';
    return bulunan.deviceId;
  }

  async function uygula() {
    if (calisiyor) return;
    const ogeler = medyalar();
    if (!ogeler.length) return;
    calisiyor = true;
    try {
      let hedef = '';  // '' = varsayılan hoparlör
      if (dortKEkranda()) {
        const caliyor = ogeler.some(o => !o.paused);
        const yonlendirilmis = ogeler.some(o => o.sinkId);
        // İzin penceresi gereksiz yere çıkmasın: oynatma yokken (ve zaten yönlendirilmemişken) bekle.
        if (!caliyor && !yonlendirilmis) return;
        hedef = await hedefHoparlorBul(caliyor);
      }
      for (const o of ogeler) {
        if (o.sinkId === hedef) continue;
        try {
          await o.setSinkId(hedef);
          log(hedef ? '4K hoparlöre geçildi' : 'Normal hoparlöre dönüldü');
        } catch (e) {
          log('Hoparlör değiştirilemedi', e);
        }
      }
    } finally {
      calisiyor = false;
    }
  }

  document.addEventListener('play', uygula, true);
  window.addEventListener('resize', uygula);
  navigator.mediaDevices.addEventListener('devicechange', uygula);
  setInterval(uygula, 1000);
})();
