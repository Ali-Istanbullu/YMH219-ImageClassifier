namespace ImageClassifier.Core;

// Veri setinin klasor adlari (Ingilizce) -> arayuzde gorunen Turkce kategori adlari.
// Model Turkce adlarla egitilir; tahmin dogrudan Turkce ad dondurur. Tabloda olmayan klasor adi aynen kullanilir.
public static class KategoriAdlari
{
    // 6. sinif: cicek olmayan ya da bu 5 cicekten biri olmayan resimler (Caltech-101'den, Ali karari 02.12).
    public const string Diger = "Diğer";

    private static readonly Dictionary<string, string> Turkce = new(StringComparer.OrdinalIgnoreCase)
    {
        ["daisy"] = "Papatya",
        ["dandelion"] = "Karahindiba",
        ["roses"] = "Gül",
        ["sunflowers"] = "Ayçiçeği",
        ["tulips"] = "Lale",
    };

    public static string Cevir(string klasorAdi) => Turkce.TryGetValue(klasorAdi, out string? ad) ? ad : klasorAdi;
}
