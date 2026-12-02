namespace ImageClassifier.WinForms.Platform;

// ImageClassifier'in dosyalari:
//   {program}\models\siniflandirici.zip, egitim-raporu.json   egitilmis model (uygulamayla gelir)
//   {program}\DnnImageModels\                                   ResNet18 (NuGet paketiyle gelir)
//   %LocalAppData%\ImageClassifier\logs\                        log (1 MB x 5)
//   %LocalAppData%\ImageClassifier\gecmis.json                  tahmin gecmisi (en fazla 1000 kayit)
// Program klasorune veri yazilmaz.
public static class UygulamaYollari
{
    // Testler exe'yi gecici klasorle / baska model klasoruyle calistirir.
    public const string TestKlasoruDegiskeni = "IMGCLS_VERI_KLASORU";
    public const string ModelKlasoruDegiskeni = "IMGCLS_MODEL_KLASORU";

    public static string KokKlasor()
    {
        string klasor = KokYolu();
        Directory.CreateDirectory(klasor);
        return klasor;
    }

    private static string KokYolu()
    {
        string? test = Environment.GetEnvironmentVariable(TestKlasoruDegiskeni);
        return !string.IsNullOrWhiteSpace(test)
            ? test
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ImageClassifier");
    }

    public static string ModelKlasoru()
    {
        string? ozel = Environment.GetEnvironmentVariable(ModelKlasoruDegiskeni);
        return !string.IsNullOrWhiteSpace(ozel) ? ozel : Path.Combine(AppContext.BaseDirectory, "models");
    }

    // Klasoru olusturmaz: GecmisDeposu yazarken olusturur, hata olursa kullaniciya kendi mesajiyla soyler.
    public static string GecmisDosyasi() => Path.Combine(KokYolu(), "gecmis.json");

    public static string GunlukDosyasi()
    {
        string klasor = Path.Combine(KokKlasor(), "logs");
        Directory.CreateDirectory(klasor);
        return Path.Combine(klasor, "imageclassifier.log");
    }
}
