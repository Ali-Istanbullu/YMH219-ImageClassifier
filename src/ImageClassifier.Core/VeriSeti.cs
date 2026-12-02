namespace ImageClassifier.Core;

// Etiketli resim: dosya yolu + kategori (Turkce ad).
public sealed record EtiketliResim(string Yol, string Kategori);

// Veri seti klasoru: her alt klasor bir kategori (klasor adi -> KategoriAdlari ile Turkce ad), icindeki resimler o
// kategorinin ornekleri. Egitim/test bolmesi her kategoride ayni oranda ve TEKRARLANABILIR (sabit tohum):
// ayni veriyle her bilgisayarda ayni test resimleri secilir.
public static class VeriSeti
{
    public static IReadOnlyList<EtiketliResim> Oku(string klasor)
    {
        if (!Directory.Exists(klasor))
        {
            throw new ResimHatasi($"Veri seti klasörü bulunamadı: {klasor}");
        }
        var liste = new List<EtiketliResim>();
        foreach (string alt in Directory.GetDirectories(klasor).Order(StringComparer.Ordinal))
        {
            string kategori = KategoriAdlari.Cevir(Path.GetFileName(alt));
            liste.AddRange(Directory.GetFiles(alt)
                .Where(d => ResimSiniflandirici.Uzantilar.Contains(Path.GetExtension(d), StringComparer.OrdinalIgnoreCase))
                .Order(StringComparer.Ordinal)
                .Select(d => new EtiketliResim(d, kategori)));
        }
        if (liste.Select(r => r.Kategori).Distinct().Count() < 2)
        {
            throw new ResimHatasi("Veri setinde resim içeren en az 2 kategori klasörü olmalı.");
        }
        return liste;
    }

    // "Diger" sinifi: Caltech-101 klasorunden (101_ObjectCategories) her kategoriden en cok 8 resim; cicek olan
    // nilufer (lotus) ve su zambagi (water_lilly) kategorilerinin TAMAMI (modelin baska cicekleri de "Diger"
    // gormesi icin) ve BACKGROUND_Google'in TAMAMI (468 daginik/rastgele sahne; oda gibi kalabalik resimler icin,
    // Ali'nin denemesi 02.12: kitaplikli oda %39 "Gul" denmisti). Haric: sunflower (bizim Aycicegi ile cakisir), Faces/Faces_easy (kisi yuzleri),
    // garfield/snoopy (telifli karakterler).
    public static readonly string[] DigerHaric = ["sunflower", "Faces", "Faces_easy", "garfield", "snoopy"];
    public static readonly string[] DigerTumu = ["lotus", "water_lilly", "BACKGROUND_Google"];
    public const int DigerKategoriBasina = 8;

    public static IReadOnlyList<EtiketliResim> DigerOku(string klasor, int tohum)
    {
        if (!Directory.Exists(klasor))
        {
            throw new ResimHatasi($"\"Diğer\" veri klasörü bulunamadı: {klasor}");
        }
        var liste = new List<EtiketliResim>();
        foreach (string alt in Directory.GetDirectories(klasor).Order(StringComparer.Ordinal))
        {
            string ad = Path.GetFileName(alt);
            if (DigerHaric.Contains(ad, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }
            string[] dosyalar = Directory.GetFiles(alt)
                .Where(d => ResimSiniflandirici.Uzantilar.Contains(Path.GetExtension(d), StringComparer.OrdinalIgnoreCase))
                .Order(StringComparer.Ordinal)
                .ToArray();
            new Random(tohum).Shuffle(dosyalar);
            int adet = DigerTumu.Contains(ad, StringComparer.OrdinalIgnoreCase) ? dosyalar.Length : DigerKategoriBasina;
            liste.AddRange(dosyalar.Take(adet).Select(d => new EtiketliResim(d, KategoriAdlari.Diger)));
        }
        return liste;
    }

    public static (IReadOnlyList<EtiketliResim> Egitim, IReadOnlyList<EtiketliResim> Test) Bol(
        IReadOnlyList<EtiketliResim> veri, double testOrani, int tohum)
    {
        var egitim = new List<EtiketliResim>();
        var test = new List<EtiketliResim>();
        foreach (IGrouping<string, EtiketliResim> grup in veri.GroupBy(r => r.Kategori).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            EtiketliResim[] karisik = grup.OrderBy(r => r.Yol, StringComparer.Ordinal).ToArray();
            new Random(tohum).Shuffle(karisik);
            int testSayisi = Math.Max(1, (int)Math.Round(karisik.Length * testOrani));
            test.AddRange(karisik.Take(testSayisi));
            egitim.AddRange(karisik.Skip(testSayisi));
        }
        return (egitim, test);
    }
}
