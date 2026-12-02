# ================================================================================
#  Egitim veri setlerini indirir (repoya GIRMEZ):
#   1) TensorFlow cicek fotograflari: 5 kategori, 3.670 resim, CC-BY 2.0 (218 MB)
#   2) Caltech-101 (Li, Fergus, Perona; CC BY 4.0, 137 MB): "Diger" sinifi icin (VeriSeti.DigerOku hangilerini alir)
#  Kullanim (repo kokunden):  powershell -ExecutionPolicy Bypass -File scripts\veri-indir.ps1
#  Sonuc: veri\flower_photos\{daisy,dandelion,roses,sunflowers,tulips}\*.jpg  (+ LICENSE.txt: fotografcilar)
#         veri\101_ObjectCategories\<102 kategori>\*.jpg
#  Indirilen dosyalarin SHA-256'si dogrulanir; tutmazsa acilmaz.
# ================================================================================
$ErrorActionPreference = "Stop"
$url = "https://storage.googleapis.com/download.tensorflow.org/example_images/flower_photos.tgz"
$beklenen = "4C54ACE7911AAFFE13A365C34F650E71DD5BF1BE0A58B464E5A7183E3E595D9C"
$klasor = "veri"
$arsiv = Join-Path $klasor "flower_photos.tgz"

New-Item -ItemType Directory -Force -Path $klasor | Out-Null
if (-not (Test-Path $arsiv) -or (Get-FileHash $arsiv -Algorithm SHA256).Hash -ne $beklenen) {
    Write-Host "== Indiriliyor (218 MB): $url" -ForegroundColor Cyan
    curl.exe -L --fail -o $arsiv $url
    if ($LASTEXITCODE -ne 0) { throw "Indirme basarisiz" }
}
$hash = (Get-FileHash $arsiv -Algorithm SHA256).Hash
if ($hash -ne $beklenen) { throw "SHA-256 tutmadi: $hash (beklenen $beklenen)" }
Write-Host "== SHA-256 dogru, aciliyor" -ForegroundColor Cyan
tar -xzf $arsiv -C $klasor
if ($LASTEXITCODE -ne 0) { throw "Arsiv acilamadi" }
Get-ChildItem (Join-Path $klasor "flower_photos") -Directory | ForEach-Object { "{0,-12} {1,5}" -f $_.Name, (Get-ChildItem $_.FullName -File).Count }

$caltechUrl = "https://data.caltech.edu/records/mzrjq-6wc02/files/caltech-101.zip?download=1"
$caltechBeklenen = "331234750FC7F77520E50D9565E8B6907B03565E30320DA1401130DB08C61F91"
$caltech = Join-Path $klasor "caltech-101.zip"
if (-not (Test-Path $caltech) -or (Get-FileHash $caltech -Algorithm SHA256).Hash -ne $caltechBeklenen) {
    Write-Host "== Indiriliyor (137 MB): Caltech-101" -ForegroundColor Cyan
    curl.exe -L --fail -o $caltech $caltechUrl
    if ($LASTEXITCODE -ne 0) { throw "Indirme basarisiz" }
}
$hash = (Get-FileHash $caltech -Algorithm SHA256).Hash
if ($hash -ne $caltechBeklenen) { throw "SHA-256 tutmadi: $hash (beklenen $caltechBeklenen)" }
Write-Host "== SHA-256 dogru, aciliyor" -ForegroundColor Cyan
tar -xf $caltech -C $klasor "caltech-101/101_ObjectCategories.tar.gz"
if ($LASTEXITCODE -ne 0) { throw "Caltech-101 arsivi acilamadi" }
tar -xzf (Join-Path $klasor "caltech-101\101_ObjectCategories.tar.gz") -C $klasor
if ($LASTEXITCODE -ne 0) { throw "101_ObjectCategories acilamadi" }
"Caltech-101: {0} kategori" -f (Get-ChildItem (Join-Path $klasor "101_ObjectCategories") -Directory).Count
