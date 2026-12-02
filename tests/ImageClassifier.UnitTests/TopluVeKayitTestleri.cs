using System.Text;
using ImageClassifier.Core;

namespace ImageClassifier.UnitTests;

[TestClass]
public sealed class TopluVeKayitTestleri
{
    private static readonly DateTimeOffset SabitZaman = new(2026, 12, 2, 9, 30, 15, TimeSpan.FromHours(3));

    [TestMethod]
    public void Klasor_ResimleriTahminEder_BozukDosyaIsiDurdurmaz_ResimOlmayanAtlanir()
    {
        string klasor = TestOrtami.GeciciKlasor();
        try
        {
            foreach ((string dosya, _) in TestOrtami.OrnekResimler)
            {
                File.Copy(TestOrtami.Resim(dosya), Path.Combine(klasor, dosya));
            }
            File.WriteAllText(Path.Combine(klasor, "bozuk.JPG"), "resim degil");
            File.WriteAllText(Path.Combine(klasor, "notlar.txt"), "atlanmali");
            Directory.CreateDirectory(Path.Combine(klasor, "alt"));
            File.Copy(TestOrtami.Resim("gul.jpg"), Path.Combine(klasor, "alt", "gul.jpg"));   // alt klasor taranmaz

            using var siniflandirici = new ResimSiniflandirici(TestOrtami.ModelYolu);
            IReadOnlyList<string> dosyalar = TopluTahminci.Resimler(klasor);
            var bildirilen = new List<TopluSonuc>();
            IReadOnlyList<TopluSonuc> sonuclar = new TopluTahminci(siniflandirici, () => SabitZaman)
                .HepsiniTahminEt(dosyalar, new AnlikIlerleme(bildirilen), CancellationToken.None);

            Assert.HasCount(TestOrtami.OrnekResimler.Length + 1, sonuclar);
            Assert.HasCount(TestOrtami.OrnekResimler.Length + 1, bildirilen);
            TopluSonuc bozuk = sonuclar.Single(s => s.DosyaYolu.EndsWith("bozuk.JPG"));
            Assert.IsNull(bozuk.Tahmin);
            StringAssert.Contains(bozuk.Hata, "okunamadı");
            foreach ((string dosya, string kategori) in TestOrtami.OrnekResimler)
            {
                Assert.AreEqual(kategori, sonuclar.Single(s => s.DosyaYolu.EndsWith(dosya)).Tahmin!.Kategori);
            }
        }
        finally
        {
            TestOrtami.Sil(klasor);
        }
    }

    [TestMethod]
    public void Iptal_Durdurur_OlmayanKlasor_ResimHatasi()
    {
        using var siniflandirici = new ResimSiniflandirici(TestOrtami.ModelYolu);
        using var iptal = new CancellationTokenSource();
        iptal.Cancel();

        Assert.ThrowsExactly<OperationCanceledException>(() =>
            new TopluTahminci(siniflandirici).HepsiniTahminEt([TestOrtami.Resim("gul.jpg")], null, iptal.Token));
        Assert.ThrowsExactly<ResimHatasi>(() => TopluTahminci.Resimler(Path.Combine(Path.GetTempPath(), "yok-" + Guid.NewGuid())));
    }

    [TestMethod]
    public void Csv_BomluUtf8_NoktaliVirgul_OndalikVirgul_KacisKurallari()
    {
        string klasor = TestOrtami.GeciciKlasor();
        try
        {
            string[] kategoriler = ["Gül", "Lale"];
            var tahmin = new Tahmin("Gül", 0.9234f, [new KategoriSkoru("Gül", 0.9234f), new KategoriSkoru("Lale", 0.0766f)]);
            var emin = new Tahmin("Lale", 0.61f, [new KategoriSkoru("Lale", 0.61f), new KategoriSkoru("Gül", 0.39f)]);
            TopluSonuc[] sonuclar =
            [
                new(@"C:\Resimler\gül;1.jpg", tahmin, null, SabitZaman),
                new(@"C:\Resimler\lale.jpg", emin, null, SabitZaman),
                new(@"C:\Resimler\""tırnak"".png", null, "Resim okunamadı", SabitZaman),
            ];
            string yol = Path.Combine(klasor, "sonuçlar.csv");

            SonucKaydedici.Kaydet(sonuclar, kategoriler, yol);

            byte[] baytlar = File.ReadAllBytes(yol);
            CollectionAssert.AreEqual(new byte[] { 0xEF, 0xBB, 0xBF }, baytlar[..3]);
            string zaman = SabitZaman.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss");
            Assert.AreEqual(
                "Dosya;Tahmin;Güven (%);Emin değil;Gül (%);Lale (%);Zaman;Hata\r\n" +
                $"\"C:\\Resimler\\gül;1.jpg\";Gül;92,3;;92,3;7,7;{zaman};\r\n" +
                $"C:\\Resimler\\lale.jpg;Lale;61,0;Evet;39,0;61,0;{zaman};\r\n" +
                $"\"C:\\Resimler\\\"\"tırnak\"\".png\";;;;;;{zaman};Resim okunamadı\r\n",
                Encoding.UTF8.GetString(baytlar, 3, baytlar.Length - 3));
        }
        finally
        {
            TestOrtami.Sil(klasor);
        }
    }

    [TestMethod]
    public void Csv_YazilamayanYol_KayitHatasi()
    {
        Assert.ThrowsExactly<KayitHatasi>(() => SonucKaydedici.Kaydet([], ["Gül"], Path.Combine(Path.GetTempPath(), "yok-" + Guid.NewGuid(), "a.csv")));
    }

    private sealed class AnlikIlerleme(List<TopluSonuc> liste) : IProgress<TopluSonuc>
    {
        public void Report(TopluSonuc value) => liste.Add(value);
    }
}
