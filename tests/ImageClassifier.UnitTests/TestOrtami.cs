using ImageClassifier.Core;

namespace ImageClassifier.UnitTests;

public static class TestOrtami
{
    public static string ModelYolu => Path.Combine(AppContext.BaseDirectory, "models", ResimSiniflandirici.ModelDosyaAdi);

    public static string Resim(string ad) => Path.Combine(AppContext.BaseDirectory, "Resimler", ad);

    // Dosya adi -> beklenen kategori (Resimler\KAYNAKLAR.txt).
    public static readonly (string Dosya, string Kategori)[] OrnekResimler =
    [
        ("aycicegi.jpg", "Ayçiçeği"), ("gul.jpg", "Gül"), ("karahindiba.jpg", "Karahindiba"), ("lale.jpg", "Lale"), ("papatya.jpg", "Papatya"),
        ("diger.jpg", "Diğer")
    ];

    public static string GeciciKlasor()
    {
        string klasor = Path.Combine(Path.GetTempPath(), "imgcls-test-" + Guid.NewGuid().ToString("N"), "Türkçe klasör");
        Directory.CreateDirectory(klasor);
        return klasor;
    }

    public static void Sil(string klasor)
    {
        string kok = Path.GetDirectoryName(klasor)!;
        if (Directory.Exists(kok))
        {
            Directory.Delete(kok, recursive: true);
        }
    }
}
