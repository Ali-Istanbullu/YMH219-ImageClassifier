using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using Microsoft.ML;
using Microsoft.ML.Data;

namespace ImageClassifier.Core;

// Egitim hatti (Trainer ve testler ayni kodu kullanir):
//   resim -> ozellik (ResNet18, egitilmez) -> kategori anahtari -> LbfgsMaximumEntropy (cok sinifli lojistik regresyon)
// Sadece siniflandirici kaydedilir (birkac KB); ResNet18 her bilgisayarda NuGet paketinden gelir.
// Test resimleri egitimde hic kullanilmaz; rapordaki dogruluk bu resimlerle olculur.
public static class ModelEgitici
{
    public const string RaporDosyaAdi = "egitim-raporu.json";

    internal static readonly JsonSerializerOptions JsonSecenekleri = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
    };

    public static (ITransformer Model, DataViewSchema Sema, EgitimRaporu Rapor) Egit(
        IReadOnlyList<EtiketliResim> egitim, IReadOnlyList<EtiketliResim> test, double testOrani, int tohum,
        IProgress<string>? ilerleme = null)
    {
        var ml = new MLContext(seed: tohum);
        var sure = Stopwatch.StartNew();
        IEstimator<ITransformer> ozellikHatti = OzellikHatti.Adimlar(ml);

        IDataView egitimVerisi = ml.Data.LoadFromEnumerable(egitim);
        ITransformer ozellik = ozellikHatti.Fit(egitimVerisi);
        ilerleme?.Report($"{egitim.Count} eğitim resminin özellikleri çıkarılıyor (ResNet18)...");
        IDataView egitimOzellik = ml.Data.Cache(ozellik.Transform(egitimVerisi), OzellikHatti.OzellikSutunu, nameof(EtiketliResim.Kategori));

        ilerleme?.Report("Sınıflandırıcı eğitiliyor...");
        IEstimator<ITransformer> siniflandirici = ml.Transforms.Conversion.MapValueToKey("Label", nameof(EtiketliResim.Kategori))
            .Append(ml.MulticlassClassification.Trainers.LbfgsMaximumEntropy("Label", OzellikHatti.OzellikSutunu))
            .Append(ml.Transforms.Conversion.MapKeyToValue("PredictedLabel"));
        ITransformer model = siniflandirici.Fit(egitimOzellik);
        double egitimSn = sure.Elapsed.TotalSeconds;

        ilerleme?.Report($"{test.Count} test resmiyle doğruluk ölçülüyor...");
        IDataView testCikti = model.Transform(ozellik.Transform(ml.Data.LoadFromEnumerable(test)));
        MulticlassClassificationMetrics olcum = ml.MulticlassClassification.Evaluate(testCikti);

        VBuffer<ReadOnlyMemory<char>> adlar = default;
        testCikti.Schema["Score"].GetSlotNames(ref adlar);
        string[] kategoriler = adlar.DenseValues().Select(a => a.ToString()).ToArray();
        var matris = Enumerable.Range(0, kategoriler.Length)
            .Select(i => (IReadOnlyList<int>)Enumerable.Range(0, kategoriler.Length).Select(j => (int)olcum.ConfusionMatrix.Counts[i][j]).ToList())
            .ToList();
        var siniflar = kategoriler.Select((k, i) =>
        {
            int toplam = matris[i].Sum();
            return new SinifSonucu(k, toplam, matris[i][i], toplam == 0 ? 0 : (double)matris[i][i] / toplam);
        }).ToList();

        var rapor = new EgitimRaporu(DateTimeOffset.Now, kategoriler, egitim.Count, test.Count, testOrani, tohum,
            olcum.MicroAccuracy, olcum.MacroAccuracy, olcum.LogLoss, siniflar, matris, egitimSn,
            IslemciAdi(), Environment.ProcessorCount, RuntimeInformation.OSDescription);
        return (model, egitimOzellik.Schema, rapor);
    }

    public static void Kaydet(ITransformer model, DataViewSchema sema, EgitimRaporu rapor, string klasor)
    {
        try
        {
            Directory.CreateDirectory(klasor);
            new MLContext().Model.Save(model, sema, Path.Combine(klasor, ResimSiniflandirici.ModelDosyaAdi));
            File.WriteAllText(Path.Combine(klasor, RaporDosyaAdi), JsonSerializer.Serialize(rapor, JsonSecenekleri));
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
        {
            throw new KayitHatasi($"Model kaydedilemedi: {klasor}\n{hata.Message}", hata);
        }
    }

    // Arayuz model bilgisini gosterir; rapor yoksa/bozuksa null (tahmin yine calisir).
    public static EgitimRaporu? RaporuOku(string klasor)
    {
        try
        {
            return JsonSerializer.Deserialize<EgitimRaporu>(File.ReadAllText(Path.Combine(klasor, RaporDosyaAdi)), JsonSecenekleri);
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private static string IslemciAdi()
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                return Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0",
                    "ProcessorNameString", null) as string is { } ad ? ad.Trim() : "bilinmiyor";
            }
            string? satir = File.Exists("/proc/cpuinfo")
                ? File.ReadLines("/proc/cpuinfo").FirstOrDefault(s => s.StartsWith("model name", StringComparison.Ordinal))
                : null;
            return satir?.Split(':', 2)[1].Trim() ?? "bilinmiyor";
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return "bilinmiyor";
        }
    }
}
