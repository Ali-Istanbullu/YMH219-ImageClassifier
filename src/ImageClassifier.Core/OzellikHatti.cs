using Microsoft.ML;
using Microsoft.ML.Transforms.Image;

namespace ImageClassifier.Core;

// Resmi sayilara ceviren ortak adimlar (egitimde ve tahminde AYNI): dosyadan yukle -> 224x224'e olcekle (en-boy
// korunur, ortadan kirpilir) -> pikselleri cikar -> hazir ResNet18 agi (ImageNet'te egitilmis) 512 sayilik bir
// "ozellik" vektoru uretir. Bu kisim egitilmez. Girdi: "Yol" sutunu (resim dosyasinin yolu).
internal static class OzellikHatti
{
    public const int Boyut = 224;
    public const string ResimSutunu = "Resim";
    public const string OzellikSutunu = "Features";
    public const string YolSutunu = "Yol";

    // ResNet18 dosyalari (NuGet paketi cikti klasorune kopyalar).
    public static string AgKlasoru => Path.Combine(AppContext.BaseDirectory, "DnnImageModels");

    public static IEstimator<ITransformer> Adimlar(MLContext ml)
    {
        string resnet = Path.Combine(AgKlasoru, "ResNet18Onnx", "ResNet18.onnx");
        string hazirlik = Path.Combine(AgKlasoru, "ResNetPrepOnnx", "ResNetPreprocess.onnx");
        if (!File.Exists(resnet) || !File.Exists(hazirlik))
        {
            throw new ModelHatasi("Görüntü tanıma ağı (ResNet18) bulunamadı. ImageClassifier'ı yeniden kurun.");
        }
        return ml.Transforms.LoadImages(ResimSutunu, imageFolder: null, YolSutunu)
            .Append(ml.Transforms.ResizeImages(ResimSutunu, Boyut, Boyut, resizing: ImageResizingEstimator.ResizingKind.IsoCrop))
            .Append(ml.Transforms.ExtractPixels("Pikseller", ResimSutunu))
            .Append(ml.Transforms.DnnFeaturizeImage(OzellikSutunu,
                m => m.ModelSelector.ResNet18(ml, m.OutputColumn, m.InputColumn, AgKlasoru), "Pikseller"));
    }
}
