namespace ImageClassifier.WinForms.Platform;

// Log yazma sozlesmesi (uygulamasi SerilogGunlukcu). Resimler ve tam dosya yollari loglanmaz.
public interface IGunlukcu
{
    void Bilgi(string mesaj);
    void Uyari(string mesaj);
    void Hata(Exception hata, string mesaj);
}
