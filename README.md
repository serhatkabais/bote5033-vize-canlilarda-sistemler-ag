# BOTE5033 Vize Projesi — Canlılarda Sistemler AG (Unity 6 LTS + Vuforia Engine)

**Öğrenci:** Serhat KABAİŞ (24415000013)  
**Ders:** BÖTE5033 – Eğitimde Sanal ve Artırılmış Gerçeklik: Kuram ve Uygulama (Prof. Dr. Muzaffer Özdemir)  
**Kaynak Kitap:** MEB 6. Sınıf Fen Bilimleri Ders Kitabı — 3. Ünite: *Canlılarda Sistemler* (S. 84–116 arası 10 sayfa)

## Teknik Ortam ve Paket Sürümleri
- **Unity Sürümü:** `6000.6.4f1` (Unity 6 LTS, Universal Render Pipeline `17.6.0`)
- **AR Motoru:** **Vuforia Engine `11.4.4`** (`Packages/com.ptc.vuforia.engine-11.4.4.tgz`, `Image Targets`)
- **Diğer Paketler:** `com.unity.ugui` (`2.6.0`), `com.unity.timeline` (`6.6.0`), `com.unity.inputsystem` (`1.20.0`)
- **Hedef Platform:** Android (ARM64, IL2CPP, Min SDK 26)
- **İzinler:** Yalnızca `android.permission.CAMERA` (internet, reklam, analitik veya veri toplama yoktur; tamamen çevrimdışı çalışır).

## Uygulama Tasarımı (Vize Yönergesi Uyumlu)
- Uygulama açıldığında doğrudan tam ekran **Vuforia AR Kamera** görünümü açılır; menü, buton, metin kartı veya seslendirme yoktur.
- 10 ders kitabı sayfasından biri kameraya tutulduğunda ilgili 3B animasyonlu model sayfa üzerinde otomatik başlar ve döngüde oynar (12–22 sn); sayfa kadrajdan çıkınca içerik gizlenir.

## 10 Sayfalık İşaretçi ve Modül Haritası

| # | Hedef Adı | Kitap S. | 3B Modül | Döngü Aralığı |
|---|---|---|---|---|
| 1 | `Target_01_S084_EseysizUreme` | S. 84 | `M1_AsexualReproduction` | `0.00 → 0.72` (18 sn) |
| 2 | `Target_02_S085_Rejenerasyon` | S. 85 | `M1_AsexualReproduction` | `0.72 → 1.00` (12 sn) |
| 3 | `Target_03_S088_CicekAnatomisi` | S. 88 | `M2_FlowerAnatomy` | `0.00 → 1.00` (16 sn) |
| 4 | `Target_04_S090_TozlasmaMeyve` | S. 90 | `M3_PollinationLifeCycle` | `0.00 → 1.00` (20 sn) |
| 5 | `Target_05_S096_TohumCimlenme` | S. 96 | `M4_SeedGermination` | `0.00 → 0.58` (16 sn) |
| 6 | `Target_06_S098_KelebekBaskalasim` | S. 98 | `M5_Metamorphosis` | `0.00 → 0.50` (14 sn) |
| 7 | `Target_07_S101_KurbagaBaskalasim` | S. 101 | `M5_Metamorphosis` | `0.50 → 1.00` (14 sn) |
| 8 | `Target_08_S105_ZigottanBebege` | S. 105 | `M6_HumanReproduction` | `0.00 → 1.00` (20 sn) |
| 9 | `Target_09_S111_SinirRefleks` | S. 111 | `M7_NervousSystem` | `0.00 → 1.00` (18 sn) |
| 10 | `Target_10_S116_IcSalgiBezleri` | S. 116 | `M8_EndocrineSystem` | `0.00 → 1.00` (22 sn) |

## Derleme ve Vuforia Veritabanı Adımları
1. Projeyi Unity `6000.6.4f1` ile açın ve `Assets/Scenes/VizeARBook.unity` sahnesini yükleyin.
2. Vuforia Developer Portal'da `CanlilardaSistemler_Vize` veritabanına `../Isaretci_Seti_10Sayfa/Vuforia_Yukleme_JPG/` içindeki 10 JPG dosyasını gerçek baskı genişliği `0.195` m olarak yükleyin.
3. İndirilen Device Database `.unitypackage` dosyasını Unity'ye içe aktarın ve `Window > Vuforia Configuration` içine App License Key'i girin.
4. Üst menüden **Vize AR → 2. Bind Imported Vuforia Database** komutunu çalıştırın.
5. `File > Build Profiles > Android` üzerinden ARM64 / IL2CPP imzalı `.apk` dosyasını derleyin.
