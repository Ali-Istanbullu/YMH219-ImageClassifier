using System.Diagnostics;
using ImageClassifier.Core;
using ImageClassifier.WinForms;
using ImageClassifier.WinForms.Forms;
using ImageClassifier.WinForms.Platform;
using Microsoft.Extensions.DependencyInjection;
using ImageClassifierProgram = ImageClassifier.WinForms.Program;

namespace ImageClassifier.SmokeTests;

[TestClass]
[TestCategory("Smoke")]
public sealed class UygulamaSmokeTestleri
{
    private string _klasor = null!;

    [TestInitialize]
    public void Hazirla()
    {
        _klasor = Path.Combine(Path.GetTempPath(), "imgcls-smoke-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_klasor);
    }

    [TestCleanup]
    public void Temizle()
    {
        try { Directory.Delete(_klasor, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    private string GecmisDosyasi => Path.Combine(_klasor, "gecmis.json");
    private string LogDosyasi => Path.Combine(_klasor, "logs", "imageclassifier.log");
    private static string ModelKlasoru => Path.Combine(AppContext.BaseDirectory, "models");

    // ImageClassifier.exe'deki GERCEK DI kayitlari eksiksiz mi (ValidateOnBuild), pencere olusuyor mu?
    [TestMethod]
    public void DI_GercekKayitlarlaKurulur()
    {
        using ServiceProvider servisler = ImageClassifierProgram.ServisleriKur(new BosGunlukcu(), ModelKlasoru, GecmisDosyasi);

        using AnaForm form = servisler.GetRequiredService<AnaForm>();
        Assert.IsNotNull(form);
    }

    // Uygulamanin kendi cikti klasorundeki model + ResNet18 dosyalariyla (kuruluma girenlerle) gercek tahmin;
    // sonuc gecmis dosyasina yazilip geri okunuyor.
    [TestMethod]
    public void GercekModel_TahminEder_GecmiseYazilir()
    {
        using ServiceProvider servisler = ImageClassifierProgram.ServisleriKur(new BosGunlukcu(), ModelKlasoru, GecmisDosyasi);
        using ResimSiniflandirici siniflandirici = servisler.GetRequiredService<ModelKaynagi>().Yukle();
        Assert.IsNotNull(servisler.GetRequiredService<ModelKaynagi>().Rapor(), "egitim-raporu.json modelin yaninda olmali");

        string resim = Path.Combine(AppContext.BaseDirectory, "Resimler", "papatya.jpg");
        Tahmin tahmin = siniflandirici.TahminEt(resim);
        Assert.AreEqual("Papatya", tahmin.Kategori);

        GecmisDeposu gecmis = servisler.GetRequiredService<GecmisDeposu>();
        gecmis.Kaydet([new TopluSonuc(resim, tahmin, null, DateTimeOffset.Now)]);
        Assert.AreEqual("Papatya", gecmis.Yukle().Sonuclar.Single().Tahmin!.Kategori);
    }

    // Exe acilir, modeli yukler (logda gorunur), kapat denince duzgun kapanir. Ilk calistirma: mesaj kutusu cikmaz.
    [TestMethod]
    public void Exe_AcilirModeliYuklerVeDuzgunKapanir()
    {
        using Process surec = ExeyiBaslat();
        try
        {
            AnaPencereyiBekle(surec);
            LogdaBekle("Model yuklendi", 60000);

            surec.Refresh();
            StringAssert.StartsWith(surec.MainWindowTitle, "ImageClassifier —", "ana pencere yerine bir mesaj kutusu acik olmamali");
            Assert.IsTrue(surec.CloseMainWindow(), "Kapat mesaji gonderilemedi.");
            Assert.IsTrue(surec.WaitForExit(15000), "ImageClassifier 15 sn icinde kapanmadi.");
            Assert.AreEqual(0, surec.ExitCode);
        }
        finally
        {
            ZorlaKapat(surec);
        }
    }

    // Model klasoru bossa exe cokmez: hata mesaji gosterir, logda yazar, pencere acik kalir.
    [TestMethod]
    public void Exe_ModelYoksaCokmez()
    {
        string bosModel = Path.Combine(_klasor, "model-yok");
        Directory.CreateDirectory(bosModel);
        using Process surec = ExeyiBaslat(bosModel);
        try
        {
            AnaPencereyiBekle(surec);
            LogdaBekle("Model yuklenemedi", 30000);
            Assert.IsFalse(surec.HasExited, "uygulama cokmemeli");
        }
        finally
        {
            ZorlaKapat(surec);   // hata mesaj kutusu acik: test icin zorla kapatilir
        }
    }

    // Bozuk gecmis.json ile exe cokmez: dosya gecmis.bozuk-*.json olarak kenara alinir, icerigi korunur.
    [TestMethod]
    public void Exe_BozukGecmisleCokmez_DosyaKenaraAlinir()
    {
        File.WriteAllText(GecmisDosyasi, "{ bu bozuk bir dosya");
        using Process surec = ExeyiBaslat();
        try
        {
            AnaPencereyiBekle(surec);
            var sayac = Stopwatch.StartNew();
            while (Directory.GetFiles(_klasor, "gecmis.bozuk-*.json").Length == 0 && sayac.ElapsedMilliseconds < 15000)
            {
                Thread.Sleep(100);
            }
            string[] bozuklar = Directory.GetFiles(_klasor, "gecmis.bozuk-*.json");
            Assert.HasCount(1, bozuklar);
            Assert.AreEqual("{ bu bozuk bir dosya", File.ReadAllText(bozuklar[0]));
            Assert.IsFalse(surec.HasExited, "uygulama cokmemeli");
        }
        finally
        {
            ZorlaKapat(surec);   // uyari mesaj kutusu acik
        }
    }

    private Process ExeyiBaslat(string? modelKlasoru = null)
    {
        string exe = Path.Combine(AppContext.BaseDirectory, "ImageClassifier.exe");
        if (!File.Exists(exe))
        {
            Assert.Inconclusive($"Exe bulunamadi: {exe}");
        }
        var bilgi = new ProcessStartInfo(exe) { UseShellExecute = false };
        bilgi.Environment[UygulamaYollari.TestKlasoruDegiskeni] = _klasor;   // log + gecmis gecici klasore
        if (modelKlasoru is not null)
        {
            bilgi.Environment[UygulamaYollari.ModelKlasoruDegiskeni] = modelKlasoru;
        }
        return Process.Start(bilgi)!;
    }

    private void AnaPencereyiBekle(Process surec)
    {
        var sayac = Stopwatch.StartNew();
        while (surec.MainWindowHandle == IntPtr.Zero && !surec.HasExited && sayac.ElapsedMilliseconds < 15000)
        {
            Thread.Sleep(100);
            surec.Refresh();
        }
        Assert.IsFalse(surec.HasExited, $"ImageClassifier acilir acilmaz kapandi. Log: {LogDosyasi}");
        Assert.AreNotEqual(IntPtr.Zero, surec.MainWindowHandle, "Pencere 15 sn icinde acilmadi.");
    }

    // Log dosyasi uygulama acikken de okunabilir (Serilog paylasimli acar).
    private void LogdaBekle(string metin, int sureMs)
    {
        var sayac = Stopwatch.StartNew();
        while (sayac.ElapsedMilliseconds < sureMs)
        {
            if (File.Exists(LogDosyasi) && LogOku().Contains(metin))
            {
                return;
            }
            Thread.Sleep(200);
        }
        Assert.Fail($"Logda \"{metin}\" {sureMs / 1000} sn icinde gorunmedi. Log:\n{(File.Exists(LogDosyasi) ? LogOku() : "(yok)")}");
    }

    private string LogOku()
    {
        using var akis = new FileStream(LogDosyasi, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var okuyucu = new StreamReader(akis);
        return okuyucu.ReadToEnd();
    }

    private static void ZorlaKapat(Process surec)
    {
        if (!surec.HasExited)
        {
            surec.Kill();
            surec.WaitForExit(5000);
        }
    }
}
