using System.Diagnostics;
using ImageClassifier.Core;
using Microsoft.ML.Data;

namespace ImageClassifier.PerformanceTests;

// Kullanicinin hissettigi sureler (gercek model + ResNet18, GPU yok):
//  - model yukleme (pencere acilinca, arka planda)
//  - tek resim tahmini: kucuk resim (veri setindeki gibi ~500 px) ve 12 MP fotograf (4000x3000, telefon fotografi boyutu)
//  - klasor toplu tahmini (resim basina ortalama)
//  - tahmin gecmisi: 1.000 kayit (ust sinir) kaydet / yukle; her tahminden sonra kaydedilir.
// Tahmin olcumlerinde ilk tur (isinma) sayilmaz; ortanca (medyan) alinir, tek bir yavas tur sonucu bozmasin.
// Esikler: Ali'nin bilgisayarinda (AMD Athlon Silver 7120U, 2 cekirdek, GPU yok, 02.12) olculenin ~1,5 kati, yuvarlanmis:
// yukleme 3170 ms; kucuk 172 ms (en yavas 420); 12 MP 782 ms; toplu 192 ms/resim; gecmis kaydet 49 / yukle 21 ms.
// Gecmis esikleri birkac ms'lik disk dalgalanmasina karsi en az 50 ms.
// Model yukleme: "dotnet test" cozum duzeyinde test projelerini AYNI ANDA calistirir; Ali'de birim testleriyle
// birlikte calisirken 5216 ms olculdu (tek basina 3170). Esik bu kotu durumun ~1,5 kati: 8000 ms.
[TestClass]
[TestCategory("Performans")]
public sealed class PerformansTestleri
{
    public TestContext TestContext { get; set; } = null!;

    private static string ModelYolu => Path.Combine(AppContext.BaseDirectory, "models", ResimSiniflandirici.ModelDosyaAdi);
    private static string Resim(string ad) => Path.Combine(AppContext.BaseDirectory, "Resimler", ad);
    private static readonly string[] Ornekler = ["aycicegi.jpg", "diger.jpg", "gul.jpg", "karahindiba.jpg", "lale.jpg", "papatya.jpg"];

    private string _klasor = null!;

    [TestInitialize]
    public void Hazirla()
    {
        _klasor = Path.Combine(Path.GetTempPath(), "imgcls-perf-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_klasor);
    }

    [TestCleanup]
    public void Temizle()
    {
        try { Directory.Delete(_klasor, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    [TestMethod]
    public void ModelYukleme()
    {
        var sure = Stopwatch.StartNew();
        using var siniflandirici = new ResimSiniflandirici(ModelYolu);
        sure.Stop();

        Yaz($"Model yukleme: {sure.ElapsedMilliseconds} ms (esik {ModelYuklemeEsikMs}).");
        Assert.IsLessThan(ModelYuklemeEsikMs, sure.ElapsedMilliseconds);
    }

    [TestMethod]
    public void TekTahmin_KucukResim()
    {
        using var siniflandirici = new ResimSiniflandirici(ModelYolu);
        siniflandirici.TahminEt(Resim(Ornekler[0]));   // isinma

        List<double> sureler = [];
        for (int tur = 0; tur < 3; tur++)
        {
            foreach (string ad in Ornekler)
            {
                sureler.Add(Olc(() => siniflandirici.TahminEt(Resim(ad))));
            }
        }
        double ortanca = Ortanca(sureler);

        Yaz($"Kucuk resim tahmini: ortanca {ortanca:0} ms, en yavas {sureler.Max():0} ms ({sureler.Count} tahmin, esik {KucukTahminEsikMs}).");
        Assert.IsLessThan(KucukTahminEsikMs, ortanca);
    }

    [TestMethod]
    public void TekTahmin_BuyukFotograf_12MP()
    {
        string buyuk = Path.Combine(_klasor, "buyuk-4000x3000.jpg");
        BuyukResimUret(buyuk, 4000, 3000);
        using var siniflandirici = new ResimSiniflandirici(ModelYolu);
        siniflandirici.TahminEt(buyuk);   // isinma

        List<double> sureler = [.. Enumerable.Range(0, 5).Select(_ => Olc(() => siniflandirici.TahminEt(buyuk)))];
        double ortanca = Ortanca(sureler);

        Yaz($"12 MP fotograf tahmini ({new FileInfo(buyuk).Length / 1024} KB jpg): ortanca {ortanca:0} ms, en yavas {sureler.Max():0} ms " +
            $"(esik {BuyukTahminEsikMs}).");
        Assert.IsLessThan(BuyukTahminEsikMs, ortanca);
    }

    [TestMethod]
    public void KlasorToplu_60Resim()
    {
        for (int i = 0; i < 10; i++)
        {
            foreach (string ad in Ornekler)
            {
                File.Copy(Resim(ad), Path.Combine(_klasor, $"{i:00}-{ad}"));
            }
        }
        using var siniflandirici = new ResimSiniflandirici(ModelYolu);
        siniflandirici.TahminEt(Resim(Ornekler[0]));   // isinma
        IReadOnlyList<string> dosyalar = TopluTahminci.Resimler(_klasor);

        IReadOnlyList<TopluSonuc>? sonuclar = null;
        double toplam = Olc(() => sonuclar = new TopluTahminci(siniflandirici).HepsiniTahminEt(dosyalar, null, CancellationToken.None));
        double resimBasina = toplam / dosyalar.Count;

        Assert.HasCount(60, sonuclar!);
        Assert.IsTrue(sonuclar!.All(s => s.Hata is null));
        Yaz($"Klasor toplu tahmin: {dosyalar.Count} resim {toplam / 1000:0.0} sn, resim basina {resimBasina:0} ms (esik {TopluResimBasinaEsikMs}).");
        Assert.IsLessThan(TopluResimBasinaEsikMs, resimBasina);
    }

    [TestMethod]
    public void Gecmis_1000Kayit_KaydetYukle()
    {
        var tahmin = new Tahmin("Gül", 0.91f, [.. Enumerable.Range(0, 6).Select(i => new KategoriSkoru($"Kategori {i}", i == 0 ? 0.91f : 0.018f))]);
        List<TopluSonuc> sonuclar = [.. Enumerable.Range(0, GecmisDeposu.EnFazlaKayit)
            .Select(i => new TopluSonuc($@"C:\Users\kullanici\Pictures\Çiçekler\resim-{i:0000}.jpg", tahmin, null, DateTimeOffset.Now))];
        var depo = new GecmisDeposu(Path.Combine(_klasor, "gecmis.json"));
        depo.Kaydet(sonuclar);   // isinma
        depo.Yukle();

        double kayit = Olc(() => depo.Kaydet(sonuclar));
        double yukleme = Olc(() => depo.Yukle());
        long boyut = new FileInfo(depo.Yol).Length;

        Yaz($"Gecmis {GecmisDeposu.EnFazlaKayit} kayit, dosya {boyut / 1024} KB: kaydet {kayit:0} ms, yukle {yukleme:0} ms " +
            $"(esikler {GecmisKayitEsikMs}/{GecmisYuklemeEsikMs}).");
        Assert.IsLessThan(GecmisKayitEsikMs, kayit);
        Assert.IsLessThan(GecmisYuklemeEsikMs, yukleme);
    }

    // ================= Esikler (ms) =================
    private const int ModelYuklemeEsikMs = 8000;
    private const int KucukTahminEsikMs = 300;
    private const int BuyukTahminEsikMs = 1200;
    private const int TopluResimBasinaEsikMs = 300;
    private const int GecmisKayitEsikMs = 100;
    private const int GecmisYuklemeEsikMs = 50;

    // ================= Yardimcilar =================

    private void Yaz(string satir) => TestContext.WriteLine($"{satir} Cekirdek: {Environment.ProcessorCount}.");

    private static double Olc(Action is_)
    {
        var sure = Stopwatch.StartNew();
        is_();
        return sure.Elapsed.TotalMilliseconds;
    }

    private static double Ortanca(List<double> sureler)
    {
        List<double> sirali = [.. sureler.Order()];
        int orta = sirali.Count / 2;
        return sirali.Count % 2 == 1 ? sirali[orta] : (sirali[orta - 1] + sirali[orta]) / 2;
    }

    // Fotografa benzer 12 MP resim: yumusak renk gecisleri + hafif gurultu (duz renk jpg'si gercekci olmayacak kadar
    // kucuk olur ve hizli cozulur). MLImage yuksek kaliteyle kaydettigi icin dosya ~7,5 MB: tipik telefon
    // fotografindan (3-5 MB) buyuk, yani "kotu durum" olcumu. Ayni tohumla her bilgisayarda ayni resim.
    private static void BuyukResimUret(string yol, int genislik, int yukseklik)
    {
        var rastgele = new Random(1);
        byte[] pikseller = new byte[genislik * yukseklik * 4];
        for (int y = 0; y < yukseklik; y++)
        {
            for (int x = 0; x < genislik; x++)
            {
                int i = (y * genislik + x) * 4;
                int gurultu = rastgele.Next(-8, 9);
                pikseller[i] = (byte)Math.Clamp(x * 255 / genislik + gurultu, 0, 255);
                pikseller[i + 1] = (byte)Math.Clamp(y * 255 / yukseklik + gurultu, 0, 255);
                pikseller[i + 2] = (byte)Math.Clamp(128 + (int)(100 * Math.Sin((x + y) / 150.0)) + gurultu, 0, 255);
                pikseller[i + 3] = 255;
            }
        }
        using MLImage resim = MLImage.CreateFromPixels(genislik, yukseklik, MLPixelFormat.Bgra32, pikseller);
        resim.Save(yol);
    }
}
