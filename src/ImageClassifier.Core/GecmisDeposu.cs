using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace ImageClassifier.Core;

// Tahmin gecmisi (Ali karari 02.12): tek resim ve toplu tahminler bilgisayarda JSON dosyasinda kalici tutulur,
// uygulama acilinca yuklenir. En fazla EnFazlaKayit tutulur; asilirsa EN ESKILER silinir.
// Resmin kendisi kopyalanmaz, sadece yolu tutulur: onizleme orijinal dosyadan acilir (dosya tasinmis ya da
// silinmisse onizleme olmaz, kayitli tahmin yine gorunur).
// Guvenli yazma (NotepadApp ile ayni): once .tmp'ye yazilir, sonra File.Replace; onceki dosya .bak olarak kalir.
// Asil dosya yoksa ama .bak varsa ondan yuklenir. Bozuk dosya gecmis.bozuk-<tarih>.json olarak kenara alinir,
// bos gecmisle devam edilir (kullanicinin verisi silinmez).
public sealed class GecmisDeposu(string yol)
{
    public const int EnFazlaKayit = 1000;
    private const int Surum = 1;

    private static readonly JsonSerializerOptions Ayarlar = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,   // Turkce harfler ü diye kacmasin (dosya okunur kalsin)
        RespectNullableAnnotations = true,                      // null olmamasi gereken alan null ise bozuk say
        RespectRequiredConstructorParameters = true             // eksik alan varsa bozuk say
    };

    public string Yol { get; } = yol;
    private string YedekYolu => Yol + ".bak";
    private string GeciciYol => Yol + ".tmp";

    // Gecmisi okur (eskiden yeniye). Dosya yoksa bos liste. Bozuksa kenara alip bos liste + yedek dosyanin yolu.
    // Okunamiyorsa (izin, kilit) KayitHatasi: cagiran bu durumda dosyanin uzerine yazmamali.
    public GecmisYuklemesi Yukle()
    {
        string? kaynak = File.Exists(Yol) ? Yol : File.Exists(YedekYolu) ? YedekYolu : null;
        if (kaynak is null)
        {
            return new GecmisYuklemesi([], null);
        }
        try
        {
            string metin;
            using (var okuyucu = new StreamReader(kaynak, Encoding.UTF8, detectEncodingFromByteOrderMarks: true))
            {
                metin = okuyucu.ReadToEnd();
            }
            return new GecmisYuklemesi(Sinirla(Coz(metin)), null);
        }
        catch (JsonException)
        {
            return new GecmisYuklemesi([], BozukDosyayiKenaraAl(kaynak));
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
        {
            throw new KayitHatasi($"Tahmin geçmişi okunamadı: {kaynak}\n{hata.Message}", hata);
        }
    }

    // Son EnFazlaKayit sonucu yazar (listenin sonu = en yeni).
    public void Kaydet(IReadOnlyList<TopluSonuc> sonuclar)
    {
        var dosya = new DosyaKaydi(Surum, Sinirla(sonuclar).Select(KayitYap).ToList());
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(Yol))!);
            using (var akis = new FileStream(GeciciYol, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                using (var yazici = new StreamWriter(akis, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), leaveOpen: true))
                {
                    yazici.Write(JsonSerializer.Serialize(dosya, Ayarlar));
                }
                akis.Flush(flushToDisk: true);   // elektrik kesilirse yarim dosya kalmasin
            }
            if (File.Exists(Yol))
            {
                File.Replace(GeciciYol, Yol, YedekYolu);
            }
            else
            {
                File.Move(GeciciYol, Yol, overwrite: true);
            }
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
        {
            throw new KayitHatasi($"Tahmin geçmişi kaydedilemedi: {Yol}\n{hata.Message}", hata);
        }
    }

    // "Listeyi temizle": gecmis bosaltilir ve .bak de silinir (silinen gecmis yedekte kalmasin).
    public void Temizle()
    {
        Kaydet([]);
        try
        {
            File.Delete(YedekYolu);
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
        {
            throw new KayitHatasi($"Tahmin geçmişinin yedeği silinemedi: {YedekYolu}\n{hata.Message}", hata);
        }
    }

    // Listenin son EnFazlaKayit elemani (en yeniler); fazlasi en eskiden atilir.
    public static IReadOnlyList<TopluSonuc> Sinirla(IReadOnlyList<TopluSonuc> sonuclar) =>
        sonuclar.Count <= EnFazlaKayit ? sonuclar : sonuclar.Skip(sonuclar.Count - EnFazlaKayit).ToList();

    // ================= Dosya bicimi =================
    // {"surum":1,"kayitlar":[{"dosya":..., "zaman":..., "kategori":..., "guven":..., "skorlar":[...], "hata":null}]}
    // Tahmin ya da hata alanlarindan tam olarak biri dolu olmali. Core'daki kayitlar JSON'u bilmez; ayri kayit siniflari.

    internal sealed record DosyaKaydi(int Surum, IReadOnlyList<SonucKaydi> Kayitlar);

    internal sealed record SonucKaydi(string Dosya, DateTimeOffset Zaman, string? Kategori, float? Guven,
        IReadOnlyList<SkorKaydi>? Skorlar, string? Hata);

    internal sealed record SkorKaydi(string Kategori, float Olasilik);

    private static SonucKaydi KayitYap(TopluSonuc s) => new(
        s.DosyaYolu, s.Zaman, s.Tahmin?.Kategori, s.Tahmin?.Guven,
        s.Tahmin?.Skorlar.Select(k => new SkorKaydi(k.Kategori, k.Olasilik)).ToList(), s.Hata);

    private static List<TopluSonuc> Coz(string metin)
    {
        DosyaKaydi dosya = JsonSerializer.Deserialize<DosyaKaydi>(metin, Ayarlar)
            ?? throw new JsonException("Dosya bos (null).");
        if (dosya.Surum != Surum)
        {
            throw new JsonException($"Bilinmeyen surum: {dosya.Surum}");
        }
        return dosya.Kayitlar.Select(Cevir).ToList();
    }

    private static TopluSonuc Cevir(SonucKaydi k)
    {
        bool tahminVar = k.Kategori is not null && k.Guven is not null && k.Skorlar is not null;
        bool tahminYarim = !tahminVar && (k.Kategori is not null || k.Guven is not null || k.Skorlar is not null);
        if (string.IsNullOrWhiteSpace(k.Dosya) || tahminYarim || tahminVar == (k.Hata is not null))
        {
            throw new JsonException("Gecersiz kayit: dosya bos ya da tahmin/hata alanlarindan tam olarak biri dolu degil.");
        }
        Tahmin? tahmin = tahminVar
            ? new Tahmin(k.Kategori!, k.Guven!.Value, k.Skorlar!.Select(s => new KategoriSkoru(s.Kategori, s.Olasilik)).ToList())
            : null;
        return new TopluSonuc(k.Dosya, tahmin, k.Hata, k.Zaman);
    }

    private string BozukDosyayiKenaraAl(string kaynak)
    {
        string klasor = Path.GetDirectoryName(Path.GetFullPath(Yol))!;
        string ad = $"{Path.GetFileNameWithoutExtension(Yol)}.bozuk-{DateTime.Now:yyyyMMdd-HHmmss}";
        string hedef = Path.Combine(klasor, ad + ".json");
        for (int n = 2; File.Exists(hedef); n++)
        {
            hedef = Path.Combine(klasor, $"{ad}-{n}.json");
        }
        try
        {
            File.Move(kaynak, hedef);
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
        {
            throw new KayitHatasi($"Bozuk tahmin geçmişi kenara alınamadı: {kaynak}\n{hata.Message}", hata);
        }
        return hedef;
    }
}

// Yukle'nin sonucu. BozukYedek dolu ise dosya bozuktu, o yola tasindi; gecmis bos basladi.
public sealed record GecmisYuklemesi(IReadOnlyList<TopluSonuc> Sonuclar, string? BozukYedek);
