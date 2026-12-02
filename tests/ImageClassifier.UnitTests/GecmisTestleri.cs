using ImageClassifier.Core;

namespace ImageClassifier.UnitTests;

[TestClass]
public sealed class GecmisTestleri
{
    private static readonly DateTimeOffset SabitZaman = new(2026, 12, 2, 15, 47, 0, TimeSpan.FromHours(3));

    private static TopluSonuc Basarili(string dosya, int saniye = 0) => new(dosya,
        new Tahmin("Gül", 0.75f, [new KategoriSkoru("Gül", 0.75f), new KategoriSkoru("Lale", 0.25f)]), null, SabitZaman.AddSeconds(saniye));

    [TestMethod]
    public void KaydetYukle_TahminVeHataAyniGelir_TurkceHarfKacmaz()
    {
        string klasor = TestOrtami.GeciciKlasor();
        try
        {
            var depo = new GecmisDeposu(Path.Combine(klasor, "gecmis.json"));
            TopluSonuc[] sonuclar = [Basarili(@"C:\Resimler\gül.jpg"), new(@"C:\Resimler\bozuk.jpg", null, "Resim okunamadı", SabitZaman)];

            depo.Kaydet(sonuclar);
            GecmisYuklemesi yuklenen = depo.Yukle();

            Assert.IsNull(yuklenen.BozukYedek);
            Assert.HasCount(2, yuklenen.Sonuclar);
            TopluSonuc ilk = yuklenen.Sonuclar[0];
            Assert.AreEqual(@"C:\Resimler\gül.jpg", ilk.DosyaYolu);
            Assert.AreEqual("Gül", ilk.Tahmin!.Kategori);
            Assert.AreEqual(0.75f, ilk.Tahmin.Guven);
            Assert.IsTrue(ilk.Tahmin.EminDegil);
            CollectionAssert.AreEqual(sonuclar[0].Tahmin!.Skorlar.ToList(), ilk.Tahmin.Skorlar.ToList());
            Assert.AreEqual(SabitZaman, ilk.Zaman);
            Assert.IsNull(yuklenen.Sonuclar[1].Tahmin);
            Assert.AreEqual("Resim okunamadı", yuklenen.Sonuclar[1].Hata);
            StringAssert.Contains(File.ReadAllText(depo.Yol), "gül.jpg");
        }
        finally
        {
            TestOrtami.Sil(klasor);
        }
    }

    [TestMethod]
    public void SinirAsilinca_EnEskilerSilinir()
    {
        string klasor = TestOrtami.GeciciKlasor();
        try
        {
            var depo = new GecmisDeposu(Path.Combine(klasor, "gecmis.json"));
            List<TopluSonuc> sonuclar = Enumerable.Range(0, GecmisDeposu.EnFazlaKayit + 5).Select(i => Basarili($"r{i}.jpg", i)).ToList();

            depo.Kaydet(sonuclar);
            IReadOnlyList<TopluSonuc> yuklenen = depo.Yukle().Sonuclar;

            Assert.HasCount(GecmisDeposu.EnFazlaKayit, yuklenen);
            Assert.AreEqual("r5.jpg", yuklenen[0].DosyaYolu);
            Assert.AreEqual($"r{GecmisDeposu.EnFazlaKayit + 4}.jpg", yuklenen[^1].DosyaYolu);
        }
        finally
        {
            TestOrtami.Sil(klasor);
        }
    }

    [TestMethod]
    public void DosyaYok_BosGecmis()
    {
        string klasor = TestOrtami.GeciciKlasor();
        try
        {
            GecmisYuklemesi yuklenen = new GecmisDeposu(Path.Combine(klasor, "alt", "gecmis.json")).Yukle();

            Assert.IsEmpty(yuklenen.Sonuclar);
            Assert.IsNull(yuklenen.BozukYedek);
        }
        finally
        {
            TestOrtami.Sil(klasor);
        }
    }

    [TestMethod]
    [DataRow("json degil")]
    [DataRow("null")]
    [DataRow("""{"surum":2,"kayitlar":[]}""")]
    [DataRow("""{"surum":1}""")]
    [DataRow("""{"surum":1,"kayitlar":[{"dosya":"a.jpg","zaman":"2026-12-02T15:47:00+03:00","kategori":null,"guven":null,"skorlar":null,"hata":null}]}""")]
    [DataRow("""{"surum":1,"kayitlar":[{"dosya":"a.jpg","zaman":"2026-12-02T15:47:00+03:00","kategori":"Gül","guven":null,"skorlar":null,"hata":null}]}""")]
    public void BozukDosya_KenaraAlinir_BosGecmisleAcilir(string icerik)
    {
        string klasor = TestOrtami.GeciciKlasor();
        try
        {
            var depo = new GecmisDeposu(Path.Combine(klasor, "gecmis.json"));
            File.WriteAllText(depo.Yol, icerik);

            GecmisYuklemesi yuklenen = depo.Yukle();

            Assert.IsEmpty(yuklenen.Sonuclar);
            Assert.IsNotNull(yuklenen.BozukYedek);
            Assert.IsFalse(File.Exists(depo.Yol));
            Assert.AreEqual(icerik, File.ReadAllText(yuklenen.BozukYedek));   // kullanicinin verisi silinmedi
            StringAssert.StartsWith(Path.GetFileName(yuklenen.BozukYedek), "gecmis.bozuk-");
        }
        finally
        {
            TestOrtami.Sil(klasor);
        }
    }

    [TestMethod]
    public void IkinciKayittaYedekKalir_AsilYoksaYedektenYuklenir_TemizleYedegiDeSiler()
    {
        string klasor = TestOrtami.GeciciKlasor();
        try
        {
            var depo = new GecmisDeposu(Path.Combine(klasor, "gecmis.json"));
            depo.Kaydet([Basarili("eski.jpg")]);
            depo.Kaydet([Basarili("eski.jpg"), Basarili("yeni.jpg")]);
            Assert.IsTrue(File.Exists(depo.Yol + ".bak"));
            Assert.IsFalse(File.Exists(depo.Yol + ".tmp"));

            File.Delete(depo.Yol);
            Assert.AreEqual("eski.jpg", depo.Yukle().Sonuclar.Single().DosyaYolu);

            depo.Kaydet([Basarili("yeni.jpg")]);
            depo.Temizle();
            Assert.IsEmpty(depo.Yukle().Sonuclar);
            Assert.IsFalse(File.Exists(depo.Yol + ".bak"));
        }
        finally
        {
            TestOrtami.Sil(klasor);
        }
    }
}
