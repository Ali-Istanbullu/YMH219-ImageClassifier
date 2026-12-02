using Microsoft.ML;
using Microsoft.ML.Data;

namespace ImageClassifier.Core;

// Egitilmis modeli yukler ve resim tahmin eder.
// Hat: resim dosyasi -> ozellik (ResNet18) -> siniflandirici (models\siniflandirici.zip) -> olasiliklar.
// Dosya once ayrica acilip cozulur (resim mi?): bozuk/resim olmayan dosya anlasilir ResimHatasi verir.
// PredictionEngine thread-guvenli degil: tahminler tek kilit altinda.
public sealed class ResimSiniflandirici : IDisposable
{
    public const string ModelDosyaAdi = "siniflandirici.zip";

    private readonly Lock _kilit = new();
    private readonly PredictionEngine<ResimGirdisi, ResimCiktisi> _motor;
    private readonly string[] _kategoriler;

    public ResimSiniflandirici(string modelYolu)
    {
        if (!File.Exists(modelYolu))
        {
            throw new ModelHatasi($"Model dosyası bulunamadı ({Path.GetFileName(modelYolu)}). ImageClassifier'ı yeniden kurun " +
                "ya da Trainer ile modeli yeniden eğitin.");
        }
        var ml = new MLContext(seed: 1);
        ITransformer siniflandirici;
        try
        {
            siniflandirici = ml.Model.Load(modelYolu, out _);
        }
        catch (Exception hata) when (hata is InvalidOperationException or FormatException or IOException or InvalidDataException
                                     or ArgumentException or NotSupportedException)
        {
            throw new ModelHatasi("Model dosyası bozuk ya da okunamadı. ImageClassifier'ı yeniden kurun.", hata);
        }

        // Ozellik adimlarinin egitilecek parametresi yok: bos veriyle "Fit" sadece semayi kurar.
        // ResNet18 burada bellege yuklenir (~400-600 MB): bos bellek yetmezse anlasilir ModelHatasi.
        try
        {
            IDataView bos = ml.Data.LoadFromEnumerable(Array.Empty<ResimGirdisi>());
            ITransformer ozellik = OzellikHatti.Adimlar(ml).Fit(bos);
            ITransformer hat = ozellik.Append(siniflandirici);
            _motor = ml.Model.CreatePredictionEngine<ResimGirdisi, ResimCiktisi>(hat, ignoreMissingColumns: true);
        }
        catch (Exception hata) when (BellekYetmezligi.Mi(hata))
        {
            throw new ModelHatasi("Model yüklenemedi: bilgisayarda yeterli boş bellek (RAM) yok. Açık programları kapatıp " +
                "ImageClassifier'ı yeniden açın.", hata);
        }

        VBuffer<ReadOnlyMemory<char>> adlar = default;
        _motor.OutputSchema["Score"].GetSlotNames(ref adlar);
        _kategoriler = adlar.DenseValues().Select(a => a.ToString()).ToArray();
        if (_kategoriler.Length < 2)
        {
            throw new ModelHatasi("Model dosyası geçersiz: en az 2 kategori olmalı.");
        }
    }

    public IReadOnlyList<string> Kategoriler => _kategoriler;

    public Tahmin TahminEt(string resimYolu)
    {
        ResmiDogrula(resimYolu);
        float[] skorlar;
        try
        {
            lock (_kilit)
            {
                skorlar = _motor.Predict(new ResimGirdisi { Yol = Path.GetFullPath(resimYolu) }).Score;
            }
        }
        catch (Exception hata) when (BellekYetmezligi.Mi(hata))
        {
            throw BellekHatasi(resimYolu, hata);
        }
        List<KategoriSkoru> liste = _kategoriler
            .Select((k, i) => new KategoriSkoru(k, skorlar[i]))
            .OrderByDescending(s => s.Olasilik)
            .ToList();
        return new Tahmin(liste[0].Kategori, liste[0].Olasilik, liste);
    }

    public void Dispose() => _motor.Dispose();

    // Desteklenen uzantilar (toplu tahmin bunlari tarar).
    public static readonly string[] Uzantilar = [".jpg", ".jpeg", ".png", ".bmp", ".gif", ".webp"];

    private static void ResmiDogrula(string yol)
    {
        if (!File.Exists(yol))
        {
            throw new ResimHatasi($"Resim bulunamadı: {yol}");
        }
        try
        {
            using MLImage resim = MLImage.CreateFromFile(yol);
        }
        catch (Exception hata) when (hata is ArgumentException or InvalidOperationException or IOException or UnauthorizedAccessException
                                     or NotSupportedException)
        {
            throw new ResimHatasi($"Resim okunamadı ya da desteklenmeyen biçim: {Path.GetFileName(yol)}", hata);
        }
        catch (Exception hata) when (BellekYetmezligi.Mi(hata))
        {
            throw BellekHatasi(yol, hata);
        }
    }

    // Cok buyuk resim ya da az bos bellek: o resim tahmin edilemez, uygulama calismaya devam eder
    // (toplu tahminde o satira hata yazilir, sonraki resme gecilir).
    private static ResimHatasi BellekHatasi(string yol, Exception hata) =>
        new($"Bu resim için bellek yetmedi: {Path.GetFileName(yol)} (resim çok büyük olabilir ya da boş bellek az). " +
            "Açık programları kapatıp tekrar deneyin.", hata);

    internal sealed class ResimGirdisi
    {
        public string Yol { get; set; } = "";

        // Kayitli hat egitimdeki "Kategori -> Label" adimini da icerir; tahminde bos verilir (sonucu etkilemez).
        public string Kategori { get; set; } = "";
    }

    internal sealed class ResimCiktisi
    {
        public float[] Score { get; set; } = [];
    }
}
