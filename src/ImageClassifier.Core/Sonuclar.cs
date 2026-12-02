namespace ImageClassifier.Core;

// Bir kategorinin olasiligi (0-1). Tum kategorilerin toplami 1'dir.
public sealed record KategoriSkoru(string Kategori, float Olasilik);

// Tek resmin tahmini: en olasi kategori, o kategorinin olasiligi (guven) ve tum kategoriler (buyukten kucuge).
public sealed record Tahmin(string Kategori, float Guven, IReadOnlyList<KategoriSkoru> Skorlar);

// Toplu tahminde bir dosyanin sonucu: ya Tahmin ya da hata mesaji (resim okunamadi gibi).
public sealed record TopluSonuc(string DosyaYolu, Tahmin? Tahmin, string? Hata, DateTimeOffset Zaman);

// Egitim raporu (models\egitim-raporu.json): README ve arayuz gercek olcumu buradan gosterir.
public sealed record EgitimRaporu(
    DateTimeOffset Tarih,
    IReadOnlyList<string> Kategoriler,
    int EgitimResmi,
    int TestResmi,
    double TestOrani,
    int Tohum,
    double MikroDogruluk,
    double MakroDogruluk,
    double LogKayip,
    IReadOnlyList<SinifSonucu> Siniflar,
    IReadOnlyList<IReadOnlyList<int>> KarisiklikMatrisi,   // satir: gercek, sutun: tahmin (Kategoriler sirasiyla)
    double EgitimSuresiSn,
    string Islemci,
    int Cekirdek,
    string IsletimSistemi);

public sealed record SinifSonucu(string Kategori, int TestResmi, int Dogru, double Duyarlilik);
