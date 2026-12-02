using ImageClassifier.Core;
using Microsoft.ML.Data;

namespace ImageClassifier.UnitTests;

[TestClass]
public sealed class EgitimTestleri
{
    [TestMethod]
    public void KategoriAdlari_Turkce_BilinmeyenAynen()
    {
        Assert.AreEqual("Papatya", KategoriAdlari.Cevir("daisy"));
        Assert.AreEqual("Ayçiçeği", KategoriAdlari.Cevir("Sunflowers"));
        Assert.AreEqual("kaktus", KategoriAdlari.Cevir("kaktus"));
    }

    // Bolme: her kategoride ayni oran, kesisim yok, ayni tohumla her seferinde ayni.
    [TestMethod]
    public void Bol_KategoriBasinaOran_KesisimYok_Tekrarlanabilir()
    {
        var veri = Enumerable.Range(0, 50).Select(i => new EtiketliResim($"a/{i:D3}.jpg", "A"))
            .Concat(Enumerable.Range(0, 10).Select(i => new EtiketliResim($"b/{i:D3}.jpg", "B"))).ToList();

        var (egitim, test) = VeriSeti.Bol(veri, 0.2, 1);
        var (_, test2) = VeriSeti.Bol(veri, 0.2, 1);

        Assert.AreEqual(10, test.Count(r => r.Kategori == "A"));
        Assert.AreEqual(2, test.Count(r => r.Kategori == "B"));
        Assert.AreEqual(60, egitim.Count + test.Count);
        Assert.IsEmpty(egitim.Intersect(test));
        CollectionAssert.AreEqual(test.ToList(), test2.ToList());
    }

    [TestMethod]
    public void VeriSeti_KlasorlerdenOkur_TekKategori_Hata()
    {
        string klasor = TestOrtami.GeciciKlasor();
        try
        {
            Directory.CreateDirectory(Path.Combine(klasor, "roses"));
            File.Copy(TestOrtami.Resim("gul.jpg"), Path.Combine(klasor, "roses", "1.jpg"));
            File.WriteAllText(Path.Combine(klasor, "roses", "LICENSE.txt"), "atlanir");
            Assert.ThrowsExactly<ResimHatasi>(() => VeriSeti.Oku(klasor));

            Directory.CreateDirectory(Path.Combine(klasor, "tulips"));
            File.Copy(TestOrtami.Resim("lale.jpg"), Path.Combine(klasor, "tulips", "1.jpg"));
            IReadOnlyList<EtiketliResim> veri = VeriSeti.Oku(klasor);

            CollectionAssert.AreEqual(new[] { "Gül", "Lale" }, veri.Select(r => r.Kategori).ToArray());
        }
        finally
        {
            TestOrtami.Sil(klasor);
        }
    }

    // Uctan uca egitim hatti: iki renk (kirmizi/mavi, gurultulu) -> egit -> kaydet -> yukle -> yeni resmi dogru bil.
    [TestMethod]
    public void Egit_Kaydet_Yukle_Tahmin()
    {
        string klasor = TestOrtami.GeciciKlasor();
        try
        {
            var rastgele = new Random(7);
            var veri = new List<EtiketliResim>();
            foreach ((string kategori, byte r, byte b) in new[] { ("Kırmızı", (byte)220, (byte)30), ("Mavi", (byte)30, (byte)220) })
            {
                for (int i = 0; i < 8; i++)
                {
                    string yol = Path.Combine(klasor, $"{kategori}-{i}.png");
                    RenkliResim(yol, r, b, rastgele);
                    veri.Add(new EtiketliResim(yol, kategori));
                }
            }
            var (egitim, test) = VeriSeti.Bol(veri, 0.25, 1);

            var (model, sema, rapor) = ModelEgitici.Egit(egitim, test, 0.25, 1);
            string modelKlasoru = Path.Combine(klasor, "model");
            ModelEgitici.Kaydet(model, sema, rapor, modelKlasoru);

            Assert.AreEqual(1.0, rapor.MikroDogruluk);
            Assert.AreEqual(12, rapor.EgitimResmi);
            Assert.AreEqual(4, rapor.TestResmi);
            CollectionAssert.AreEqual(new[] { new[] { 2, 0 }, new[] { 0, 2 } }, rapor.KarisiklikMatrisi.Select(s => s.ToArray()).ToArray());
            Assert.HasCount(rapor.Kategoriler.Count, ModelEgitici.RaporuOku(modelKlasoru)!.Kategoriler);

            string yeni = Path.Combine(klasor, "yeni.png");
            RenkliResim(yeni, 30, 220, rastgele);
            using var siniflandirici = new ResimSiniflandirici(Path.Combine(modelKlasoru, ResimSiniflandirici.ModelDosyaAdi));
            Assert.AreEqual("Mavi", siniflandirici.TahminEt(yeni).Kategori);
        }
        finally
        {
            TestOrtami.Sil(klasor);
        }
    }

    // "Diger": her kategoriden en cok 8; nilufer, su zambagi ve arka plan resimlerinin tamami; haric tutulanlar hic;
    // tekrarlanabilir.
    [TestMethod]
    public void DigerOku_KategoriBasinaSinir_HaricTutulanlarYok()
    {
        string klasor = TestOrtami.GeciciKlasor();
        try
        {
            foreach ((string ad, int adet) in new[] { ("chair", 20), ("lotus", 12), ("BACKGROUND_Google", 15), ("sunflower", 5), ("Faces", 5), ("cup", 3) })
            {
                Directory.CreateDirectory(Path.Combine(klasor, ad));
                for (int i = 0; i < adet; i++)
                {
                    File.WriteAllText(Path.Combine(klasor, ad, $"image_{i:D4}.jpg"), "");
                }
            }

            IReadOnlyList<EtiketliResim> diger = VeriSeti.DigerOku(klasor, 1);

            Assert.IsTrue(diger.All(r => r.Kategori == KategoriAdlari.Diger));
            Assert.AreEqual(8, diger.Count(r => r.Yol.Contains("chair")));
            Assert.AreEqual(12, diger.Count(r => r.Yol.Contains("lotus")));
            Assert.AreEqual(15, diger.Count(r => r.Yol.Contains("BACKGROUND_Google")));
            Assert.AreEqual(3, diger.Count(r => r.Yol.Contains("cup")));
            Assert.IsFalse(diger.Any(r => r.Yol.Contains("sunflower") || r.Yol.Contains("Faces")));
            CollectionAssert.AreEqual(diger.ToList(), VeriSeti.DigerOku(klasor, 1).ToList());
            Assert.ThrowsExactly<ResimHatasi>(() => VeriSeti.DigerOku(Path.Combine(klasor, "yok"), 1));
        }
        finally
        {
            TestOrtami.Sil(klasor);
        }
    }

    [TestMethod]
    public void RaporYoksaVeyaBozuksa_Null()
    {
        string klasor = TestOrtami.GeciciKlasor();
        try
        {
            Assert.IsNull(ModelEgitici.RaporuOku(klasor));
            File.WriteAllText(Path.Combine(klasor, ModelEgitici.RaporDosyaAdi), "{bozuk");
            Assert.IsNull(ModelEgitici.RaporuOku(klasor));
        }
        finally
        {
            TestOrtami.Sil(klasor);
        }
    }

    private static void RenkliResim(string yol, byte kirmizi, byte mavi, Random rastgele)
    {
        const int Boyut = 64;
        var pikseller = new byte[Boyut * Boyut * 4];
        for (int i = 0; i < Boyut * Boyut; i++)
        {
            int g = rastgele.Next(-25, 26);
            pikseller[i * 4] = (byte)Math.Clamp(mavi + g, 0, 255);       // BGRA
            pikseller[i * 4 + 1] = (byte)Math.Clamp(60 + g, 0, 255);
            pikseller[i * 4 + 2] = (byte)Math.Clamp(kirmizi + g, 0, 255);
            pikseller[i * 4 + 3] = 255;
        }
        using MLImage resim = MLImage.CreateFromPixels(Boyut, Boyut, MLPixelFormat.Bgra32, pikseller);
        resim.Save(yol);
    }
}
