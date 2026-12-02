# ImageClassifier (ML.NET ile Görüntü Sınıflandırma)

[![CI](https://github.com/Ali-Istanbullu/YMH219-ImageClassifier/actions/workflows/ci.yml/badge.svg)](https://github.com/Ali-Istanbullu/YMH219-ImageClassifier/actions/workflows/ci.yml)

<p align="center"><img src="assets/imageclassifier.png" width="96" alt="ImageClassifier ikonu"></p>

Seçilen bir fotoğraftaki çiçeğin türünü tahmin eden Windows Forms uygulaması. Model ML.NET ile **kodla** eğitildi:
hazır ResNet18 ağı (ImageNet'te eğitilmiş) her resimden 512 sayılık bir özellik vektörü çıkarır, bunun üstüne
ML.NET sınıflandırıcısı (LbfgsMaximumEntropy) eğitilir. Uygulama eğitilmiş modeli yükleyip `Predict` ile tahmin alır.
5 çiçek (Ayçiçeği, Gül, Karahindiba, Lale, Papatya) ve bunların dışındaki her şey için **Diğer** sınıfı.
**YMH219 Nesne Tabanlı Programlama**, ek uygulama ödevi (ML.NET Image Classifier).

**Ali İstanbullu, 250542019**

## Ekran Görüntüleri

| Tek resim tahmini (Resim sekmesi) | Tahmin geçmişi (Sonuçlar sekmesi) |
|---|---|
| ![Tahmin](docs/screenshots/tahmin.png) | ![Sonuçlar](docs/screenshots/sonuclar.png) |

Ekran görüntülerindeki resimler veri setinin test kısmından (eğitimde kullanılmadı); atıflar
`tests/ImageClassifier.UnitTests/Resimler/KAYNAKLAR.txt` içinde.

## Özellikler

**Tahmin**
- Resim seçilir (jpg, jpeg, png, bmp, gif, webp), PictureBox'ta gösterilir, tahmin edilen kategori ve **güven skoru**
  yazılır.
- **Tüm kategorilerin olasılıkları** çubuklarla listelenir (toplamları %100).
- **"Emin değil" uyarısı:** en yüksek olasılık %80'in altındaysa tahminin yanında turuncu uyarı çıkar
  (ölçümü Sınırlamalar bölümünde).
- Model pencere açıldıktan sonra arka planda yüklenir; tahminler arka planda çalışır, pencere donmaz.

**Toplu tahmin ve kayıt**
- **Klasörü Tahmin Et:** seçilen klasördeki bütün resimler (alt klasörler hariç) tahmin edilir; ilerleme çubuğu ve
  İptal. Bozuk bir resim işi durdurmaz, o satıra hata yazılır.
- **Tahmin geçmişi:** bütün tahminler `%LocalAppData%\ImageClassifier\gecmis.json` dosyasında kalıcı tutulur,
  uygulama açılınca geri gelir. En fazla 1.000 kayıt; aşılınca en eskiler silinir. Satıra çift tıklayınca resim
  (orijinal dosyasından) ve kayıtlı olasılıklar açılır. "Geçmişi temizle" onay sorar.
- **CSV'ye kaydet:** Türkçe Excel'in doğrudan açtığı biçimde (UTF-8, `;` ayırıcı, ondalık virgül): dosya, tahmin,
  güven, "emin değil", her kategorinin olasılığı, zaman, hata.

**Hata yönetimi**
- **Resim yok / bozuk / resim değil:** "bulunamadı" ya da "okunamadı" mesajı; uygulama devam eder.
- **Model yok / bozuk / ResNet18 dosyaları eksik:** mesaj, pencere açık kalır, düğmeler kapanır.
- **Visual C++ çalışma zamanı eksik** (kurulumsuz çalıştırmada): eksik dosyalar ve indirme adresi söylenir.
- **Bellek yetmezse** (model yüklenirken ya da çok büyük resimde): "bellek yetmedi, programları kapatıp tekrar
  deneyin" mesajı.
- **Geçmiş dosyası bozuksa:** silinmez, `gecmis.bozuk-<tarih>.json` adıyla kenara alınır; boş geçmişle açılır.
  Yazma önce geçici dosyaya yapılır, önceki sürüm `.bak` olarak kalır.
- Beklenmeyen hatalar (bug): Debug'da debugger durur; Release'te loga yazılır ve tek bir genel mesaj gösterilir.

## Veri Seti

| Sınıf | Kaynak | Resim |
|---|---|---|
| Ayçiçeği, Gül, Karahindiba, Lale, Papatya | [TensorFlow çiçek fotoğrafları](https://storage.googleapis.com/download.tensorflow.org/example_images/flower_photos.tgz) (sunflowers, roses, dandelion, tulips, daisy) | 699 / 641 / 898 / 799 / 633 |
| Diğer | [Caltech-101](https://doi.org/10.22002/D1.20086) | 1.322 |
| **Toplam** | | **4.992** |

- **Çiçekler:** Flickr fotoğrafları, lisans Creative Commons Attribution 2.0; fotoğrafçılar arşivdeki `LICENSE.txt`
  dosyasında.
- **Diğer:** Li, F.-F., Andreeto, M., Ranzato, M., Perona, P. (2022). *Caltech 101* (1.0) [Data set]. CaltechDATA.
  https://doi.org/10.22002/D1.20086. Lisans Creative Commons Attribution 4.0. Seçim (`VeriSeti.DigerOku`):
  her nesne kategorisinden en çok 8 resim; başka çiçek örneği olarak `lotus` ve `water_lilly`'nin, karışık sahne
  örneği olarak `BACKGROUND_Google`'ın tamamı. Ayçiçeği ile çakışan `sunflower`, insan yüzleri (`Faces`,
  `Faces_easy`) ve telifli çizgi karakterler (`garfield`, `snoopy`) alınmadı.
- **Bölme:** her sınıfın %20'si test (sabit tohum 1, her bilgisayarda aynı): **3.993 eğitim, 999 test**. Test resimleri
  eğitimde kullanılmaz.
- Veri seti repoya girmez (iki arşiv: 228,8 MB + 137,4 MB); `scripts\veri-indir.ps1` indirir ve SHA-256 ile doğrular.
  Repoda eğitilmiş model var (`models\siniflandirici.zip`, 10 KB).

## Eğitim Ortamı ve Sonuçlar

| | |
|---|---|
| Bilgisayar | AMD Athlon Silver 7120U (2 çekirdek), 5,7 GB RAM, **GPU yok** (CPU ile eğitim) |
| İşletim sistemi | Windows 10 (10.0.19045) |
| Kategori sayısı | 6 (5 çiçek + Diğer) |
| Özellik ağı | ResNet18 (ImageNet, eğitilmez); resim 224×224'e ölçeklenir (en-boy korunur, ortadan kırpılır) |
| Sınıflandırıcı | ML.NET `LbfgsMaximumEntropy`; 6 × 512 ağırlık + 6 sabit = 3.078 parametre |
| Eğitim süresi | 349 sn (3.993 resim) |
| Test doğruluğu | **%92,2** (999 test resminin 921'i); sınıf ortalaması %91,4; log kaybı 0,313 |

Sınıf başına doğru bilme oranı ve karışıklık matrisi (999 test resmi; satır: gerçek sınıf, sütun: tahmin):

| Gerçek \ Tahmin | Ayçiçeği | Diğer | Gül | Karahindiba | Lale | Papatya | Doğru |
|---|---|---|---|---|---|---|---|
| **Ayçiçeği** | **128** | 0 | 3 | 2 | 4 | 3 | %91,4 |
| **Diğer** | 1 | **257** | 2 | 0 | 4 | 0 | %97,3 |
| **Gül** | 1 | 3 | **113** | 0 | 9 | 2 | %88,3 |
| **Karahindiba** | 3 | 0 | 0 | **168** | 2 | 7 | %93,3 |
| **Lale** | 3 | 4 | 8 | 1 | **140** | 4 | %87,5 |
| **Papatya** | 2 | 1 | 2 | 3 | 4 | **115** | %90,6 |

En çok karışan çift Gül ile Lale (9 + 8 resim). Rapor `models\egitim-raporu.json` dosyasında; uygulama da model
bilgisini oradan gösterir.

## Kurulum ve Çalıştırma

[Releases](https://github.com/Ali-Istanbullu/YMH219-ImageClassifier/releases) sayfasından
`ImageClassifier-Kurulum-1.0.0.exe` (67,5 MB) indirilip çalıştırılır. Model ve ResNet18 kurulumun içindedir; kurulumdan
sonra internet gerekmez.

| Gereksinim | Kurulum ne yapıyor |
|---|---|
| Windows 10/11 x64 | Windows 10 altı ve Arm64 Windows'ta kurulum başlamaz |
| .NET 10 Desktop Runtime (x64) | Yoksa indirip sessizce kurar |
| Microsoft Visual C++ 2015-2022 (x64) | Yoksa indirip sessizce kurar (ONNX Runtime ister) |

Kaldırınca program klasörü silinir; tahmin geçmişi ve loglar (`%LocalAppData%\ImageClassifier`) kalır.

### Kaynak koddan

Windows x64, .NET SDK 10.0.401, Visual C++ 2015-2022 x64:

```powershell
dotnet build -c Release
dotnet run --project src/ImageClassifier.WinForms -c Release
```

Modeli yeniden eğitmek için (veri setini indirir, yaklaşık 6 dakika sürer, `models\` klasörünün üzerine yazar):

```powershell
powershell -ExecutionPolicy Bypass -File scripts\veri-indir.ps1
dotnet run --project src/ImageClassifier.Trainer -c Release -- veri\flower_photos models veri\101_ObjectCategories
```

Kurulum dosyası için: `installer\kurulum-olustur.ps1` (Inno Setup gerekir).

## Testler

| Proje | Ne test ediliyor | Sayı |
|---|---|---|
| `ImageClassifier.UnitTests` | Gerçek modelle 6 test resmi, bozuk/olmayan dosya ve model hataları, toplu tahmin ve iptal, CSV biçimi, veri seti bölme, küçük eğitim, tahmin geçmişi (sınır, `.bak`, 6 bozuk dosya çeşidi), bellek hatası tanıma | 28 |
| `ImageClassifier.SmokeTests` | DI kayıtları, exe'nin yanındaki model ile gerçek tahmin, exe açılıp modeli yüklüyor ve kapanıyor mu, model yokken ve geçmiş bozukken exe çökmüyor mu | 5 |
| `ImageClassifier.PerformanceTests` | Model yükleme, tahmin süreleri, toplu tahmin, 1.000 kayıtlık geçmiş | 5 |

Her test projesi ResNet18'i belleğe yükler; hepsini birlikte çalıştırırken `dotnet test -c Release -m:1`
(sırayla). Ölçümler (geliştirici bilgisayarı, Release):

| Ölçüm | Süre | Eşik |
|---|---|---|
| Model yükleme | 3,2 sn (diğer testlerle aynı anda 5,2 sn) | 8 sn |
| Küçük resim tahmini (veri setindeki boyutta, ortanca) | 172 ms | 300 ms |
| 12 MP fotoğraf (4000×3000, 7,5 MB jpg, ortanca) | 782 ms | 1,2 sn |
| Klasör toplu tahmin (60 resim) | resim başına 192 ms | 300 ms |
| Tahmin geçmişi, 1.000 kayıt (758 KB) | kaydet 49 ms, yükle 21 ms | 100 / 50 ms |

## Teknolojiler

C# / .NET 10, Windows Forms (PictureBox, TabControl, DataGridView, ProgressBar), System.Text.Json. NuGet paketleri:
- Microsoft.ML 6.0.0, Microsoft.ML.ImageAnalytics 6.0.0, Microsoft.ML.OnnxTransformer 6.0.0
- Microsoft.ML.OnnxRuntime 1.32.0, Microsoft.ML.DnnImageFeaturizer.ResNet18 0.24.0
- Microsoft.Extensions.DependencyInjection 11.0.0
- Serilog 4.4.0 ve Serilog.Sinks.File 7.0.0
- MSTest 4.0.2

Kurulum Inno Setup ile, CI/CD GitHub Actions ile.

## Proje Yapısı

```
src/ImageClassifier.Core       ML.NET hattı, sınıflandırıcı (tahmin), eğitim, veri seti, toplu tahmin, CSV, geçmiş (WinForms'suz)
src/ImageClassifier.Trainer    Konsol: modeli eğitir, test doğruluğunu ve karışıklık matrisini yazar
src/ImageClassifier.WinForms   ImageClassifier.exe: pencere, genel hata yakalayıcı, log, DI (sadece Program.cs)
models/                        Eğitilmiş sınıflandırıcı + eğitim raporu
scripts/veri-indir.ps1         Veri setlerini indirir ve doğrular
tests/...                      Birim, smoke, performans testleri
installer/                     Inno Setup betiği ve kurulum oluşturma betiği
.github/workflows              CI (her push'ta derle + test), Release (v* etiketiyle kurulum dosyası)
```

## Kod Sözlüğü

| Kod | Anlamı |
|---|---|
| `OzellikHatti` | Resmi sayılara çeviren ortak adımlar: yükle → 224×224 → pikseller → ResNet18 (512 özellik). Eğitimde ve tahminde aynı |
| `ModelEgitici` | Özellik hattı + sınıflandırıcıyı eğitir, test kümesinde ölçer, modeli ve raporu kaydeder |
| `VeriSeti`, `EtiketliResim` | Klasörden etiketli resimleri okur, "Diğer"i seçer, eğitim/test bölmesi yapar |
| `ResimSiniflandirici` | Modeli yükler, bir resmi tahmin eder (`Predict`); olasılıkları büyükten küçüğe döner |
| `Tahmin`, `KategoriSkoru` | Tahmin sonucu: kategori, güven, tüm olasılıklar; `EminDegil` (%80 altı) |
| `TopluTahminci`, `TopluSonuc` | Klasördeki resimleri sırayla tahmin eder; ilerleme ve iptal |
| `SonucKaydedici` | Sonuçları CSV'ye yazar |
| `GecmisDeposu` | Tahmin geçmişini JSON'a güvenli yazar ve okur; 1.000 kayıt sınırı |
| `KategoriAdlari` | Veri setindeki İngilizce klasör adlarını Türkçe kategori adına çevirir |
| `EgitimRaporu` | Eğitimin ölçümleri: doğruluk, karışıklık matrisi, süre, işlemci |
| `ModelHatasi`, `ResimHatasi`, `KayitHatasi` | Beklenen hatalar; mesajı kullanıcıya aynen gösterilir |
| `BellekYetmezligi` | Bellek yetmediği için oluşan hataları tanır (beklenen hata sayılır) |
| `ModelKaynagi` | Modelin yeri; yüklemeden önce Visual C++ dosyalarını kontrol eder |
| `GenelHataYakalayici` | Beklenmeyen hatalar (bug): Debug'da debugger durur, Release'te log + tek mesaj |

## Sınırlamalar

- **Kapalı küme:** model sadece 5 çiçeği ve "Diğer"i bilir; her resmi bu 6 sınıftan birine koymak zorundadır.
  Veri setinde olmayan bir çiçek, kendine en çok benzeyen sınıfa gider. Örnek: internetten alınan bir spirea
  (keçisakalı) fotoğrafı, bir önceki 6 sınıflı modelde %82,5 güvenle "Karahindiba" dendi ve eşiğin üstünde olduğu için
  uyarı da çıkmadı. ResNet18 özelliklerinde spirea karahindibaya, gerçek test resimlerinin ortanca benzerliği kadar
  benziyor (kosinüs 0,759); yani benzerlik eşiğiyle de ayrılamıyor.
- **"Diğer" her şeyi kapsayamaz:** Caltech-101'in nesne ve sahne resimleriyle öğretildi. Test kümesindeki Diğer
  resimlerinin %97,3'ünü bilir, ama oradakilere benzemeyen bir resim (ör. kalabalık bir oda) yine bir çiçeğe gidebilir.
- **"Emin değil" uyarısı her hatayı yakalamaz.** Repodaki modelle 999 test resminde ölçüm:

  | Eşik | Uyarı alan yanlış tahmin | Gereksiz uyarı alan doğru tahmin |
  |---|---|---|
  | %70 | 78'in 29'u | 921'in 40'ı |
  | **%80 (seçilen)** | **78'in 40'ı** | **921'in 61'i** |
  | %90 | 78'in 54'ü | 921'in 94'ü |

- **Bellek:** ResNet18 yüklüyken uygulama birkaç yüz MB bellek kullanır. 6 GB civarı RAM'li bir bilgisayarda başka
  ağır programlar açıkken model yüklenemeyebilir; uygulama bunu mesajla söyler.
- **Hız:** GPU kullanılmaz. Büyük fotoğraf çözmek tahmin süresini uzatır (12 MP: ~0,8 sn, geliştirici bilgisayarı).
- Sadece Windows 10/11 x64. Kurulum dosyası imzasız: SmartScreen uyarısında "Ek bilgi → Yine de çalıştır".
- Loglara resimler ve tam dosya yolları yazılmaz. Loglar `%LocalAppData%\ImageClassifier\logs` altında, 1 MB × 5 dosya.

## Lisans

Kod: [MIT](LICENSE) © 2026 Ali İstanbullu. Veri setleri ve test resimleri kendi lisanslarıyla (Veri Seti bölümü).
