using ImageClassifier.Core;
using ImageClassifier.WinForms.Forms;
using ImageClassifier.WinForms.Platform;
using Microsoft.Extensions.DependencyInjection;

namespace ImageClassifier.WinForms;

// ================================================================================
//  IMAGECLASSIFIER BASLANGIC NOKTASI ve "KOMPOZISYON KOKU"
//   1) Genel hata yakalayici ve log
//   2) Siniflar birbirine baglanir: DI container SADECE burada kurulur
//   3) Pencere acilir; model pencere acildiktan sonra arka planda yuklenir (pencere donmaz)
// ================================================================================
internal static class Program
{
    [STAThread]
    private static void Main()
    {
        var genelHataYakalayici = new GenelHataYakalayici();
        genelHataYakalayici.Kur();

        ApplicationConfiguration.Initialize();

        using var gunlukcu = new SerilogGunlukcu(LogDosyasi());
        genelHataYakalayici.GunlukcuyuAta(gunlukcu);
        gunlukcu.Bilgi($"ImageClassifier {Application.ProductVersion} açıldı.");

        try
        {
            using ServiceProvider servisler = ServisleriKur(gunlukcu, UygulamaYollari.ModelKlasoru(), UygulamaYollari.GecmisDosyasi());
            Application.Run(servisler.GetRequiredService<AnaForm>());
        }
        catch (Exception hata) when (!DerlemeModu.HataAyiklamaMi)   // Debug'da debugger dursun
        {
            gunlukcu.Hata(hata, "ImageClassifier baslatilamadi.");
            MessageBox.Show("ImageClassifier başlatılamadı. Ayrıntı log dosyasında.", GenelHataYakalayici.Baslik,
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            gunlukcu.Bilgi("ImageClassifier kapandı.");
        }
    }

    // ================= DI KURULUMU (hepsi Singleton) =================
    // internal: smoke testleri ayni kayitlarla container'i kurabilsin.
    internal static ServiceProvider ServisleriKur(IGunlukcu gunlukcu, string modelKlasoru, string gecmisDosyasi)
    {
        var servisler = new ServiceCollection();

        servisler.AddSingleton(gunlukcu);
        servisler.AddSingleton(new ModelKaynagi(modelKlasoru));
        servisler.AddSingleton(new GecmisDeposu(gecmisDosyasi));
        servisler.AddSingleton<AnaForm>();

        return servisler.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });
    }

    private static string LogDosyasi()
    {
        try
        {
            return UygulamaYollari.GunlukDosyasi();
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
        {
            return Path.Combine(Path.GetTempPath(), "ImageClassifier", "imageclassifier.log");
        }
    }
}
