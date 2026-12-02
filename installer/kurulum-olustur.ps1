# ================================================================================
#  Kurulum dosyasini olusturur (repo kokunden calistirilir):
#    installer\Output\ImageClassifier-Kurulum-<surum>.exe
#  Kullanim:
#    powershell -ExecutionPolicy Bypass -File installer\kurulum-olustur.ps1
#  Model (models\) ve ResNet18 (DnnImageModels\) yayin klasorune derlemeyle gelir, kuruluma gomulur.
# ================================================================================
param(
    [string]$Iscc = ""
)
$ErrorActionPreference = "Stop"

if (-not $Iscc) {
    $aday = @("$env:USERPROFILE\Desktop\Inno Setup 7\ISCC.exe") +
        (Get-ChildItem "C:\Program Files*\Inno Setup*\ISCC.exe" -ErrorAction SilentlyContinue | ForEach-Object FullName)
    $Iscc = $aday | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
    if (-not $Iscc) { throw "ISCC.exe bulunamadi. -Iscc ile yolunu verin." }
}

Write-Host "== ImageClassifier yayinlaniyor" -ForegroundColor Cyan
if (Test-Path publish\ImageClassifier) { Remove-Item publish\ImageClassifier -Recurse -Force }
dotnet publish src/ImageClassifier.WinForms -c Release -r win-x64 --self-contained false -o publish/ImageClassifier
if ($LASTEXITCODE -ne 0) { throw "dotnet publish basarisiz" }

# Kuruluma girmesi gereken dosyalar yayinda var mi? (yoksa kurulan uygulama modeli yukleyemez)
foreach ($dosya in @("ImageClassifier.exe", "onnxruntime.dll", "libSkiaSharp.dll", "models\siniflandirici.zip",
                     "models\egitim-raporu.json", "DnnImageModels\ResNet18Onnx\ResNet18.onnx",
                     "DnnImageModels\ResNetPrepOnnx\ResNetPreprocess.onnx")) {
    if (-not (Test-Path "publish\ImageClassifier\$dosya")) { throw "Yayinda eksik: $dosya" }
}

Write-Host "== Kurulum derleniyor" -ForegroundColor Cyan
& $Iscc "installer\ImageClassifier.iss"
if ($LASTEXITCODE -ne 0) { throw "Inno Setup derlemesi basarisiz" }

Get-ChildItem installer\Output\*.exe | ForEach-Object { "{0}  {1:N1} MB" -f $_.Name, ($_.Length / 1MB) }
