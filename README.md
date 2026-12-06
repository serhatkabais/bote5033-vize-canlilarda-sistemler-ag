# BOTE5033 Vize Projesi — Canlılarda Sistemler AG (Unity 6 LTS + Vuforia Engine)

**Öğrenci:** Serhat KABAİŞ (`24415000013`)  
**Ders:** BÖTE5033 – Eğitimde Sanal ve Artırılmış Gerçeklik: Kuram ve Uygulama (Prof. Dr. Muzaffer Özdemir)  
**Kaynak Kitap:** MEB 6. Sınıf Fen Bilimleri Ders Kitabı — 3. Ünite: *Canlılarda Sistemler* (S. 84–116 arası 10 sayfa)  
**Uygulama Sürümü:** `v1.0.3` (`versionCode=4`)

## Teknik Ortam ve Paket Sürümleri
- **Unity Sürümü:** `6000.6.4f1` (Unity 6 LTS, Universal Render Pipeline `17.6.0`)
- **AR Motoru:** **Vuforia Engine `11.4.4`** (`Packages/com.ptc.vuforia.engine-11.4.4.tgz`, `Image Targets`)
- **Diğer Paketler:** `com.unity.inputsystem` (`1.20.0`, `EnhancedTouch`), `com.unity.timeline` (`6.6.0`), `com.unity.ugui` (`2.6.0`)
- **Hedef Platform:** Android (`minSdkVersion 29`, `targetSdkVersion 36`, ARM64, IL2CPP, OpenGLES3, `UnityPlayerGameActivity`)
- **Doğrulanan Test Cihazı:** `Samsung SM-A346E` (Android 16 / API 36, `arm64-v8a`)
- **İzinler:** Uygulama manifestosu (`AndroidManifest.xml`) yalnızca çalışma zamanı **`android.permission.CAMERA`** iznini tanımlar (çevrimdışı veri seti kullanır; reklam, analitik veya kullanıcı veri toplama yoktur). *Not: `VuforiaEngine.aar` ve AndroidX kütüphaneleri standart yükleme zamanı (install-time) izinleri olan `INTERNET`, `ACCESS_NETWORK_STATE`, `HIGH_SAMPLING_RATE_SENSORS` ve `DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION` ekler.*

## Uygulama Tasarımı ve Dokunmatik Etkileşim (Vize Yönergesi Uyumlu)
- **Arayüzsüz ve Sessiz Açılış:** Uygulama açıldığında doğrudan tam ekran **Vuforia AR Kamera** görünümü gelir; menü, buton, metin kartı veya seslendirme bulunmaz.
- **Otomatik Takip ve Döngü:** 10 ek işaretçiden biri kameraya tutulduğunda (sıkı optik `TRACKED` durumu; `DeviceTracker / Extended Tracking` kapalıdır ve `maxSimultaneousImageTargets = 4` ayarlıdır) ilgili 3B animasyonlu model sayfa üzerinde otomatik başlar ve yalnızca o sayfaya ait tanımlı aralıkta (`12–20 sn`) döngüde oynar. Sayfa değiştirildiğinde önceki aktif hedef anında gizlenir, işaretçi kadrajdan çıktığında `0.25 sn` debounce sonrasında içerik kapanır.
- **Sıfır-UI Doğrudan Dokunmatik Jestler (`EnhancedTouch`):** Yönergenin arayüzsüz yapısını bozmadan model üzerinde serbest inceleme sağlar:
  - **1 parmak sürükleme:** Yatayda `360°` döndürme, dikeyde `-45°..+45°` eğim (yalnızca aktif görünür hedefi etkiler).
  - **2 parmak kıstırma/açma (pinch):** `%35–%300` arası ölçekleme.
  - **Çift dokunuş (double-tap):** Modeli başlangıç açısına ve ölçeğine yumuşak biçimde sıfırlama.

## 10 Sayfalık İşaretçi ve Modül Haritası (`10/10` 5★ Ek İşaretçi — `60 × 60 mm`)

İlk tam sayfa tarama testinde (`0.195 m`) 7 sayfa `0–3★` aldığından, uygulama genelinde eşit tanınma mesafesi (`30–50 cm`), tutarlı 3B ölçek ve aydınlatma kararlılığı için tüm 10 sayfada standart `60 × 60 mm` (`0.060 m`) yüksek kontrastlı ek işaretçilere geçilmiş ve **10/10 5★ (Active)** onayı alınmıştır.

| # | XML Hedef Adı (`60 × 60 mm`, 5★) | Kitap S. | 3B Modül | Döngü Aralığı |
|---|---|---|---|---|
| 1 | `target_01_s084_eseysizureme` | S. 84 | `M1_AsexualReproduction` | `0.00 → 0.74` (18 sn) |
| 2 | `target_02_s085_rejenerasyon` | S. 85 | `M1_AsexualReproduction` | `0.76 → 0.99` (12 sn) |
| 3 | `target_03_s088_cicekanatomisi` | S. 88 | `M2_FlowerAnatomy` | `0.00 → 0.99` (16 sn) |
| 4 | `target_04_s090_tozlasmameyve` | S. 90 | `M3_PollinationLifeCycle` | `0.00 → 0.99` (20 sn) |
| 5 | `target_05_s096_tohumcimlenme` | S. 96 | `M4_SeedGermination` | `0.00 → 0.49` (14 sn) |
| 6 | `target_06_s098_kelebekbaskalasim` | S. 98 | `M5_Metamorphosis` | `0.00 → 0.49` (14 sn) |
| 7 | `target_07_s101_kurbagabaskalasim` | S. 101 | `M5_Metamorphosis` | `0.51 → 0.99` (14 sn) |
| 8 | `target_08_s105_zigottanbebege` | S. 105 | `M6_HumanReproduction` | `0.51 → 0.99` (16 sn) |
| 9 | `target_09_s111_sinirrefleks` | S. 111 | `M7_NervousSystem` | `0.26 → 0.74` (16 sn) |
| 10 | `target_10_s116_icsalgibezleri` | S. 116 | `M8_EndocrineSystem` | `0.00 → 0.24` (14 sn) |

## Derleme ve Kurulum Notları
1. Projeyi Unity `6000.6.4f1` ile açın ve `Assets/Scenes/VizeARBook.unity` sahnesini yükleyin.
2. **Lisans Güvenliği (`.gitignore`):** `Assets/Resources/VuforiaConfiguration.asset` (Vuforia App License Key) ve Android imzalama keystore dosyaları güvenlik gereği depoya eklenmemiştir. Klonladıktan sonra `Window > Vuforia Configuration` üzerinden kendi **Vuforia Basic App License Key** değerinizi giriniz.
3. **Veritabanı:** `Assets/StreamingAssets/Vuforia/CanlilardaSistemler_Vize.{xml,dat}` projede hazırdır (yeniden üretilecekse Vuforia Developer Portal'da `../Isaretci_Seti_10Sayfa/Ek_Isaretci_10Adet_JPG/` içindeki 10 görsel `Width = 0.060` m ile yüklenmelidir).
4. Sahne hedeflerini yeniden bağlamak için üst menüden **Vize AR → 2. Bind Imported Vuforia Database** komutunu çalıştırabilirsiniz.
5. `File > Build Profiles > Android` üzerinden (veya `VizeSceneBuilder.BuildSignedAndroidApk()` ile) ARM64 / IL2CPP / OpenGLES3 / Min SDK 29 imzalı `.apk` dosyasını derleyin.
