using ImageClassifier.Core;

namespace ImageClassifier.UnitTests;

// Bellek yetmezligi gercek testte guvenilir sekilde olusturulamaz; tanima kurali, kutuphanelerin gercekte attigi
// hata bicimleriyle denenir (Ali'nin bilgisayarindaki test ciktisindan alindi, 02.12).
[TestClass]
public sealed class BellekYetmezligiTestleri
{
    [TestMethod]
    public void BellekHatalari_Taninir()
    {
        Assert.IsTrue(BellekYetmezligi.Mi(new OutOfMemoryException()));
        Assert.IsTrue(BellekYetmezligi.Mi(new Exception("Unable to allocate pixels for the bitmap.")));   // SkiaSharp
        Assert.IsTrue(BellekYetmezligi.Mi(new InvalidOperationException("Error initializing model", new OutOfMemoryException())));
        // ONNX Runtime: ML.NET'in sardigi bicim (InvalidOperationException icinde OnnxRuntimeException)
        Assert.IsTrue(BellekYetmezligi.Mi(new InvalidOperationException("Error initializing model",
            OnnxHatasi("Exception during initialization: bad allocation"))));
        Assert.IsFalse(BellekYetmezligi.Mi(OnnxHatasi("Load model failed: invalid protobuf")));
    }

    // OnnxRuntimeException'in kurucusu public degil (kutuphane kendisi olusturur); test icin yansimayla olusturulur.
    private static Exception OnnxHatasi(string mesaj)
    {
        Type tur = typeof(Microsoft.ML.OnnxRuntime.OnnxRuntimeException);
        Type kodTuru = tur.GetConstructors(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            .Single().GetParameters()[0].ParameterType;   // ErrorCode da public degil
        object kod = Enum.Parse(kodTuru, "RuntimeException");
        return (Exception)Activator.CreateInstance(tur, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance,
            null, [kod, mesaj], null)!;
    }

    [TestMethod]
    public void BaskaHatalar_Taninmaz_BugYutulmaz()
    {
        Assert.IsFalse(BellekYetmezligi.Mi(new InvalidOperationException("Error initializing model")));
        Assert.IsFalse(BellekYetmezligi.Mi(new Exception("Baska bir hata")));
        Assert.IsFalse(BellekYetmezligi.Mi(new ArgumentException("Unable to allocate pixels")));   // tur tutmuyor
        Assert.IsFalse(BellekYetmezligi.Mi(new NullReferenceException()));
    }
}
