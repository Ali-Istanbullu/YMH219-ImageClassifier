using Microsoft.ML.OnnxRuntime;

namespace ImageClassifier.Core;

// Bilgisayarda bos bellek yetmedigi icin olusan hatalari tanir (Ali karari 02.12: bug degil, beklenen hata;
// kullaniciya ne yapacagi soylenir). Ali'nin bilgisayarinda (5,7 GB RAM) testler ayni anda calisirken goruldu:
//  - ONNX Runtime (ResNet18 yuklenirken / calisirken): OnnxRuntimeException "... bad allocation"
//    (ML.NET bunu InvalidOperationException icine sarar; bu yuzden ic hatalara da bakilir)
//  - SkiaSharp (resim cozulurken): duz System.Exception "Unable to allocate pixels for the bitmap."
//  - .NET'in kendisi: OutOfMemoryException
// Sadece bu kaliplar yakalanir; baska her hata yine bug olarak genel yakalayiciya gider.
internal static class BellekYetmezligi
{
    public static bool Mi(Exception hata)
    {
        for (Exception? e = hata; e is not null; e = e.InnerException)
        {
            if (e is OutOfMemoryException
                || e is OnnxRuntimeException && e.Message.Contains("bad allocation", StringComparison.OrdinalIgnoreCase)
                || e.GetType() == typeof(Exception) && e.Message.StartsWith("Unable to allocate pixels", StringComparison.Ordinal))
            {
                return true;
            }
        }
        return false;
    }
}
