using ImageClassifier.Core;

namespace ImageClassifier.WinForms;

// Modelin bulundugu klasor. Model yuklemesi (~1-3 sn) pencere acildiktan sonra arka planda yapilir; bu yuzden DI'a
// ResimSiniflandirici'nin kendisi degil, onu yukleyecek bilgi kaydedilir.
public sealed record ModelKaynagi(string Klasor)
{
    public string ModelYolu => Path.Combine(Klasor, ResimSiniflandirici.ModelDosyaAdi);

    public ResimSiniflandirici Yukle() => new(ModelYolu);

    public EgitimRaporu? Rapor() => ModelEgitici.RaporuOku(Klasor);
}
