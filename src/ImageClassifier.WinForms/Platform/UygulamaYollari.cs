namespace ImageClassifier.WinForms.Platform;

// ImageClassifier'in dosyalari:
//   {program}\models\siniflandirici.zip, egitim-raporu.json   egitilmis model (uygulamayla gelir)
//   {program}\DnnImageModels\                                   ResNet18 (NuGet paketiyle gelir)
//   %LocalAppData%\ImageClassifier\logs\                        log (1 MB x 5)
// Program klasorune veri yazilmaz.
public static class UygulamaYollari
{
    // Testler exe'yi gecici klasorle / baska model klasoruyle calistirir.
    public const string TestKlasoruDegiskeni = "IMGCLS_VERI_KLASORU";
    public const string ModelKlasoruDegiskeni = "IMGCLS_MODEL_KLASORU";

    public static string KokKlasor()
    {
        string? test = Environment.GetEnvironmentVariable(TestKlasoruDegiskeni);
        string klasor = !string.IsNullOrWhiteSpace(test)
            ? test
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ImageClassifier");
        Directory.CreateDirectory(klasor);
        return klasor;
    }

    public static string ModelKlasoru()
    {
        string? ozel = Environment.GetEnvironmentVariable(ModelKlasoruDegiskeni);
        return !string.IsNullOrWhiteSpace(ozel) ? ozel : Path.Combine(AppContext.BaseDirectory, "models");
    }

    public static string GunlukDosyasi()
    {
        string klasor = Path.Combine(KokKlasor(), "logs");
        Directory.CreateDirectory(klasor);
        return Path.Combine(klasor, "imageclassifier.log");
    }
}
