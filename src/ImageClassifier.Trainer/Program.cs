using System.Text;
using ImageClassifier.Core;

// ================================================================================
//  Kullanim (repo kokunden):
//    dotnet run --project src/ImageClassifier.Trainer -c Release -- veri\flower_photos models veri\101_ObjectCategories
//  1. arguman: cicek veri seti klasoru (her alt klasor bir kategori). 2. arguman: modelin yazilacagi klasor.
//  3. arguman (istege bagli): Caltech-101 klasoru -> "Diğer" sinifi (VeriSeti.DigerOku).
//  Bolme: her kategorinin %20'si test (tohum 1, tekrarlanabilir). Test resimleri egitimde kullanilmaz.
// ================================================================================
Console.OutputEncoding = Encoding.UTF8;
if (args.Length < 2)
{
    Console.Error.WriteLine("Kullanım: ImageClassifier.Trainer <çiçek veri seti klasörü> <model klasörü> [Caltech-101 klasörü]");
    return 2;
}
const double TestOrani = 0.2;
const int Tohum = 1;

try
{
    var veri = new List<EtiketliResim>(VeriSeti.Oku(args[0]));
    if (args.Length >= 3)
    {
        veri.AddRange(VeriSeti.DigerOku(args[2], Tohum));
    }
    (IReadOnlyList<EtiketliResim> egitim, IReadOnlyList<EtiketliResim> test) = VeriSeti.Bol(veri, TestOrani, Tohum);
    Console.WriteLine($"Veri: {veri.Count} resim, {veri.Select(r => r.Kategori).Distinct().Count()} kategori. " +
        $"Eğitim {egitim.Count}, test {test.Count}.");
    foreach (IGrouping<string, EtiketliResim> grup in veri.GroupBy(r => r.Kategori))
    {
        Console.WriteLine($"  {grup.Key,-12} {grup.Count(),5}");
    }

    var (model, sema, rapor) = ModelEgitici.Egit(egitim, test, TestOrani, Tohum, new KonsolIlerleme());
    ModelEgitici.Kaydet(model, sema, rapor, args[1]);

    Console.WriteLine();
    Console.WriteLine($"Eğitim süresi: {rapor.EgitimSuresiSn:0.0} sn ({rapor.Islemci}, {rapor.Cekirdek} çekirdek)");
    Console.WriteLine($"Test doğruluğu: mikro %{rapor.MikroDogruluk * 100:0.0}, makro %{rapor.MakroDogruluk * 100:0.0}, log kaybı {rapor.LogKayip:0.000}");
    Console.WriteLine();
    Console.WriteLine("Karışıklık tablosu (satır: gerçek, sütun: tahmin):");
    Console.WriteLine("".PadRight(13) + string.Concat(rapor.Kategoriler.Select(k => k[..Math.Min(k.Length, 10)].PadLeft(11))));
    for (int i = 0; i < rapor.Kategoriler.Count; i++)
    {
        Console.WriteLine(rapor.Kategoriler[i].PadRight(13) + string.Concat(rapor.KarisiklikMatrisi[i].Select(n => n.ToString().PadLeft(11))) +
            $"   %{rapor.Siniflar[i].Duyarlilik * 100:0.0}");
    }
    Console.WriteLine();
    Console.WriteLine($"Model: {Path.GetFullPath(Path.Combine(args[1], ResimSiniflandirici.ModelDosyaAdi))}");
    return 0;
}
catch (Exception hata) when (hata is ResimHatasi or ModelHatasi or KayitHatasi)
{
    Console.Error.WriteLine("HATA: " + hata.Message);
    return 1;
}

// Mesajlari aninda ve sirayla yazar (Progress<T> thread havuzuna atar, sira karisabilir).
internal sealed class KonsolIlerleme : IProgress<string>
{
    public void Report(string value) => Console.WriteLine(value);
}
