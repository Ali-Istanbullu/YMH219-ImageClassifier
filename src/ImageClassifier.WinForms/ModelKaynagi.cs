using ImageClassifier.Core;

namespace ImageClassifier.WinForms;

// Modelin bulundugu klasor. Model yuklemesi (~1-3 sn) pencere acildiktan sonra arka planda yapilir; bu yuzden DI'a
// ResimSiniflandirici'nin kendisi degil, onu yukleyecek bilgi kaydedilir.
public sealed record ModelKaynagi(string Klasor)
{
    // onnxruntime.dll (ResNet18'i calistiran kisim) bunlari ister: yayin klasorundeki DLL'lerin import tablosundan
    // bakildi (02.12). Kurulum yoksa indirip kurar; kurulumsuz calistirmada (zip, kaynaktan) eksik olabilir.
    private static readonly string[] GerekenVcDosyalari = ["vcruntime140.dll", "vcruntime140_1.dll", "msvcp140.dll", "msvcp140_1.dll"];

    public string ModelYolu => Path.Combine(Klasor, ResimSiniflandirici.ModelDosyaAdi);

    public ResimSiniflandirici Yukle()
    {
        VcKontrolu();
        return new(ModelYolu);
    }

    public EgitimRaporu? Rapor() => ModelEgitici.RaporuOku(Klasor);

    // Eksikse ONNX Runtime yuklenirken anlasilmaz bir DllNotFound/TypeInitialization hatasi cikar; onun yerine
    // ne yapilacagini soyleyen ModelHatasi (pencere acik kalir, mesaj + log).
    private static void VcKontrolu()
    {
        string[] eksikler = GerekenVcDosyalari
            .Where(dosya => !File.Exists(Path.Combine(Environment.SystemDirectory, dosya)))
            .ToArray();
        if (eksikler.Length > 0)
        {
            throw new ModelHatasi("Görüntü tanıma için gereken Microsoft Visual C++ 2015-2022 (x64) bu bilgisayarda yok " +
                $"(eksik: {string.Join(", ", eksikler)}). ImageClassifier kurulumunu yeniden çalıştırın ya da " +
                "https://aka.ms/vs/17/release/vc_redist.x64.exe adresinden kurun.");
        }
    }
}
