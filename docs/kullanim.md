# Görev Asistanı

Windows için masaüstü görev/hatırlatıcı uygulaması. Tepside çalışır, işin vakti gelince
ekranın sağ altında pop-up çıkarır ve **"Yaptım" demeden hiçbir görev kapanmaz**.

---

## Kurulum

`tools/publish.ps1` ile üretilen `dist\GorevAsistani.exe` tek dosyadır ve kurulum gerektirmez. Çift tıkla çalışır.

İstersen bu dosyayı istediğin klasöre taşı; verilerin exe'nin yanında değil,
`%APPDATA%\GorevAsistani\` içinde durduğu için taşımak hiçbir şeyi bozmaz.

**Önemli:** "Windows açılışında otomatik başlat" ayarını, exe'yi son kez taşıdıktan
**sonra** aç — kayıt o anki dosya yolunu tutar.

---

## Nasıl çalışıyor

### Pop-up hatırlatma
Görevin saati geldiğinde ekranın sağ alt köşesinde bir pencere açılır. Üç seçenek var:

| Düğme | Ne yapar |
|---|---|
| **Yaptım** | Görevi kapatır. Tekrarlı bir görevse bir sonraki tarihe atlar. |
| **Erteleme düğmeleri** | Ayarlar'dan seçtiğin süreler (en fazla 1 saat). |
| **…** | Kalan erteleme süreleri ve "Görevi düzenle". |

Pencereyi **X** ile kapatırsan görev tamamlanmış sayılmaz — varsayılan erteleme
süresi kadar (Ayarlar'dan değiştirilebilir) ertelenir ve geri gelir.

### Bilgisayar kapalıyken geçen hatırlatmalar
Uygulama açılışta ve uyku/kilit dönüşünde geçmiş hatırlatmaları tarar.
Saati bilgisayar kapalıyken geçen görev, makineyi açtığın anda karşına çıkar.

Bunun çalışması için **Ayarlar → Windows açılışında otomatik başlat** açık olmalı.

### Uzun vadeli işler
Görev eklerken *Hatırlatma* bölümünde iki ayar var:

- **İlk uyarı** — kaç önce hatırlatmaya başlasın (10 dk … 1 ay önce).
- **Bitene kadar aralıklarla hatırlat** — görev tamamlanana dek belirli aralıklarla
  (saatte bir … haftada bir) tekrar dürtsün.

Örnek: *"Vergi beyannamesi, 30 Kasım 17:00 — 2 hafta önceden başla, 2 günde bir hatırlat."*

### Tekrar eden işler
Her gün / hafta içi / her hafta / 2 haftada bir / her ay / her yıl / N günde bir.
"Yaptım" dediğinde görev silinmez, bir sonraki tarihe kayar.

### Takvim
Sol menüde **Takvim**. Ay görünümünde günlerin altındaki noktalar o günkü görevleri
gösterir (kırmızı = gecikmiş). Bir güne tıklayınca o günün listesi sağda açılır.

---

## Kısayollar

| Tuş | İşlev |
|---|---|
| `Ctrl + N` | Yeni görev |
| `Ctrl + F` | Arama kutusu |
| `Esc` | Pencereyi tepsiye gizle |
| Tepsi simgesine çift tık | Pencereyi aç |
| Görev kartına sağ tık | Bugüne al / ertele / çoğalt / sil |

**Pencereyi kapatmak uygulamayı kapatmaz** — tepside çalışmaya devam eder, yoksa
hatırlatmalar gelmez. Tamamen çıkmak için: tepsi simgesine sağ tık → **Çıkış**.

---

### Hepsini 7 saat ertele

Üst çubuktaki turuncu düğme, **zamanı geçmiş bütün görevleri** tek tıkla 7 saat sonraya atar.
Üzerinde kaç görevi etkileyeceği yazar ("12 gecikmiş işi 7 saat ertele"). Gecikmiş iş yoksa pasiftir.

Bu düğme bilerek **yalnızca uygulamanın içinde** var — pop-up'ta yok. Pop-up'tan tek tek
erteleme hâlâ en fazla 1 saat; 7 saatlik toplu erteleme ancak uygulamayı açıp bilerek basınca olur.

Hiçbir görev tamamlanmış sayılmaz, hiçbiri silinmez — sadece hatırlatma saati ileri alınır.

### Erteleme sürelerini kendin belirle

Ayarlar → *Hatırlatmalar → Erteleme süreleri*. Çiplerden istediklerini seç; listede olmayan
bir süre istersen kutuya yaz ve **Süre ekle** de. **Üst sınır 1 saat** — daha uzunu yok,
çünkü o noktada erteleme değil tarih değişikliği gerekir (görev kartına sağ tık →
*Yarına ertele* / *Gelecek haftaya al*).

Seçtiğin sürelerin ilk ikisi pop-up'ta doğrudan düğme olur, kalanlar "…" menüsüne girer.
Pop-up'ı X ile kapatırsan hangi sürenin uygulanacağını da buradan seçersin.

---

## Veriler

```
%APPDATA%\GorevAsistani\
  data.json              görevler + ayarlar
  data.bak               bir önceki kaydın yedeği
  yedekler\data-*.json   her gün otomatik yedek (hiç silinmez)
  log.txt                yalnızca hata olursa oluşur
```

Ayarlar → **Şimdi yedek al** tarihli bir kopya oluşturur. **Klasörü aç** bu klasöre gider.

### Yanlışlıkla silmeye karşı

- Silinen görevler **çöp kutusuna** gider, kalıcı silinmez. Ayarlar → Veri → **Son sileni geri al**
  ile geri gelir. Çöp kutusu hiç boşaltılmaz.
- Her gün ilk açılışta `yedekler\` klasörüne o günün kopyası alınır ve **hiç silinmez**.
- Kartın üzerindeki kalem/çöp simgeleri yalnızca fare kartın üstündeyken tıklanabilir.

