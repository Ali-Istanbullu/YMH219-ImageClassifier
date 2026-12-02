using System.Globalization;
using System.Text;

namespace ImageClassifier.Core;

// O4: tahmin sonuclarini CSV olarak kaydeder. Turkce Excel'in dogrudan acabilmesi icin: UTF-8 BOM, ';' ayirici,
// ondalik virgul (tr-TR). Sutunlar: Dosya; Tahmin; Güven (%); Emin değil; her kategorinin olasiligi (%); Zaman; Hata.
public static class SonucKaydedici
{
    private static readonly CultureInfo Turkce = CultureInfo.GetCultureInfo("tr-TR");

    public static void Kaydet(IEnumerable<TopluSonuc> sonuclar, IReadOnlyList<string> kategoriler, string yol)
    {
        try
        {
            using var yazici = new StreamWriter(yol, append: false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            yazici.NewLine = "\r\n";
            yazici.WriteLine(Satir(["Dosya", "Tahmin", "Güven (%)", "Emin değil", .. kategoriler.Select(k => k + " (%)"), "Zaman", "Hata"]));
            foreach (TopluSonuc s in sonuclar)
            {
                IEnumerable<string> olasiliklar = kategoriler.Select(k =>
                    s.Tahmin?.Skorlar.FirstOrDefault(x => x.Kategori == k) is { } skor ? Yuzde(skor.Olasilik) : "");
                yazici.WriteLine(Satir([
                    s.DosyaYolu,
                    s.Tahmin?.Kategori ?? "",
                    s.Tahmin is null ? "" : Yuzde(s.Tahmin.Guven),
                    s.Tahmin is { EminDegil: true } ? "Evet" : "",
                    .. olasiliklar,
                    s.Zaman.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss", Turkce),
                    s.Hata ?? ""]));
            }
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
        {
            throw new KayitHatasi($"Sonuçlar kaydedilemedi: {yol}\n{hata.Message}", hata);
        }
    }

    private static string Yuzde(float olasilik) => (olasilik * 100).ToString("0.0", Turkce);

    // Ayirici, tirnak ya da satir sonu iceren alan tirnak icine alinir, icindeki tirnak ikilenir (RFC 4180).
    internal static string Satir(IEnumerable<string> alanlar) => string.Join(";", alanlar.Select(a =>
        a.IndexOfAny([';', '"', '\r', '\n']) >= 0 ? "\"" + a.Replace("\"", "\"\"") + "\"" : a));
}
