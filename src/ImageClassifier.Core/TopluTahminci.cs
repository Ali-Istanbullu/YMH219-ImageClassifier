namespace ImageClassifier.Core;

// O3: bir klasordeki (alt klasorler dahil degil) tum resimleri sirayla tahmin eder. Okunamayan resim tum isi
// durdurmaz: o dosyanin sonucunda hata mesaji olur. Iptal edilebilir; her sonucla ilerleme bildirilir.
public sealed class TopluTahminci(ResimSiniflandirici siniflandirici, Func<DateTimeOffset>? saat = null)
{
    private readonly Func<DateTimeOffset> _saat = saat ?? (() => DateTimeOffset.Now);

    public static IReadOnlyList<string> Resimler(string klasor)
    {
        if (!Directory.Exists(klasor))
        {
            throw new ResimHatasi($"Klasör bulunamadı: {klasor}");
        }
        try
        {
            return Directory.EnumerateFiles(klasor)
                .Where(d => ResimSiniflandirici.Uzantilar.Contains(Path.GetExtension(d), StringComparer.OrdinalIgnoreCase))
                .Order(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
        {
            throw new ResimHatasi($"Klasör okunamadı: {klasor}\n{hata.Message}", hata);
        }
    }

    public IReadOnlyList<TopluSonuc> HepsiniTahminEt(IReadOnlyList<string> dosyalar, IProgress<TopluSonuc>? ilerleme, CancellationToken iptal)
    {
        var sonuclar = new List<TopluSonuc>(dosyalar.Count);
        foreach (string dosya in dosyalar)
        {
            iptal.ThrowIfCancellationRequested();
            TopluSonuc sonuc;
            try
            {
                sonuc = new TopluSonuc(dosya, siniflandirici.TahminEt(dosya), null, _saat());
            }
            catch (ResimHatasi hata)
            {
                sonuc = new TopluSonuc(dosya, null, hata.Message, _saat());
            }
            sonuclar.Add(sonuc);
            ilerleme?.Report(sonuc);
        }
        return sonuclar;
    }
}
