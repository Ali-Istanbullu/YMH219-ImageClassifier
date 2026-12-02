namespace ImageClassifier.Core;

// Beklenen hatalar: mesaj kullaniciya aynen gosterilir ve ne yapilacagini soyler. Bug'lar bu turlerle sarilmaz.

// Model dosyasi (siniflandirici.zip) ya da ResNet18 dosyalari yok/bozuk.
public sealed class ModelHatasi(string mesaj, Exception? ic = null) : Exception(mesaj, ic);

// Resim dosyasi yok, okunamiyor ya da resim degil.
public sealed class ResimHatasi(string mesaj, Exception? ic = null) : Exception(mesaj, ic);

// Sonuc dosyasi (CSV) ya da egitim ciktisi yazilamadi.
public sealed class KayitHatasi(string mesaj, Exception? ic = null) : Exception(mesaj, ic);
