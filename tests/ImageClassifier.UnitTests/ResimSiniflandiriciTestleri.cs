using ImageClassifier.Core;

namespace ImageClassifier.UnitTests;

[TestClass]
public sealed class ResimSiniflandiriciTestleri
{
    private static ResimSiniflandirici _siniflandirici = null!;

    [ClassInitialize]
    public static void Hazirla(TestContext _) => _siniflandirici = new ResimSiniflandirici(TestOrtami.ModelYolu);

    [ClassCleanup]
    public static void Temizle() => _siniflandirici.Dispose();

    [TestMethod]
    public void Model_BesCicekVeDiger()
    {
        CollectionAssert.AreEquivalent(new[] { "Papatya", "Karahindiba", "Gül", "Ayçiçeği", "Lale", KategoriAdlari.Diger },
            _siniflandirici.Kategoriler.ToArray());
    }

    [TestMethod]
    public void EminDegil_GuvenYuzdeSeksenAltinda()
    {
        Assert.IsTrue(new Tahmin("Gül", 0.79f, []).EminDegil);
        Assert.IsFalse(new Tahmin("Gül", 0.80f, []).EminDegil);
    }

    // Egitimde gorulmemis gercek resimler dogru kategoriye gider; skorlar olasilik (toplam 1, buyukten kucuge).
    [TestMethod]
    public void GercekResimler_DogruKategori_SkorlarOlasilik()
    {
        foreach ((string dosya, string kategori) in TestOrtami.OrnekResimler)
        {
            Tahmin tahmin = _siniflandirici.TahminEt(TestOrtami.Resim(dosya));

            Assert.AreEqual(kategori, tahmin.Kategori, dosya);
            Assert.IsGreaterThan(0.5f, tahmin.Guven, dosya);
            Assert.HasCount(6, tahmin.Skorlar);
            Assert.AreEqual(1.0, tahmin.Skorlar.Sum(s => s.Olasilik), 1e-3);
            Assert.AreEqual(tahmin.Guven, tahmin.Skorlar[0].Olasilik);
            CollectionAssert.AreEqual(tahmin.Skorlar.OrderByDescending(s => s.Olasilik).ToList(), tahmin.Skorlar.ToList());
        }
    }

    [TestMethod]
    public void TurkceVeBoslukluYol_Calisir()
    {
        string klasor = TestOrtami.GeciciKlasor();
        try
        {
            string yol = Path.Combine(klasor, "güzel çiçek ışık.jpg");
            File.Copy(TestOrtami.Resim("gul.jpg"), yol);

            Assert.AreEqual("Gül", _siniflandirici.TahminEt(yol).Kategori);
        }
        finally
        {
            TestOrtami.Sil(klasor);
        }
    }

    [TestMethod]
    public void OlmayanBozukVeResimOlmayanDosya_ResimHatasi()
    {
        string klasor = TestOrtami.GeciciKlasor();
        try
        {
            string metin = Path.Combine(klasor, "not.jpg");
            File.WriteAllText(metin, "bu bir resim degil");
            string bos = Path.Combine(klasor, "bos.png");
            File.WriteAllBytes(bos, []);
            string yarim = Path.Combine(klasor, "yarim.jpg");
            byte[] gercek = File.ReadAllBytes(TestOrtami.Resim("lale.jpg"));
            File.WriteAllBytes(yarim, gercek[..64]);

            StringAssert.Contains(Assert.ThrowsExactly<ResimHatasi>(() => _siniflandirici.TahminEt(Path.Combine(klasor, "yok.jpg"))).Message, "bulunamadı");
            foreach (string dosya in new[] { metin, bos, yarim })
            {
                StringAssert.Contains(Assert.ThrowsExactly<ResimHatasi>(() => _siniflandirici.TahminEt(dosya)).Message, "okunamadı");
            }
        }
        finally
        {
            TestOrtami.Sil(klasor);
        }
    }

    [TestMethod]
    public void ModelYoksaVeyaBozuksa_ModelHatasi()
    {
        string klasor = TestOrtami.GeciciKlasor();
        try
        {
            StringAssert.Contains(Assert.ThrowsExactly<ModelHatasi>(() => new ResimSiniflandirici(Path.Combine(klasor, "yok.zip"))).Message,
                "bulunamadı");

            string bozuk = Path.Combine(klasor, "bozuk.zip");
            File.WriteAllBytes(bozuk, new byte[2000]);
            StringAssert.Contains(Assert.ThrowsExactly<ModelHatasi>(() => new ResimSiniflandirici(bozuk)).Message, "bozuk");
        }
        finally
        {
            TestOrtami.Sil(klasor);
        }
    }
}
