# ================================================================================
#  Egitim veri setini indirir (repoya GIRMEZ): TensorFlow cicek fotograflari, 5 kategori, 3.670 resim, CC-BY 2.0.
#  Kullanim (repo kokunden):  powershell -ExecutionPolicy Bypass -File scripts\veri-indir.ps1
#  Sonuc: veri\flower_photos\{daisy,dandelion,roses,sunflowers,tulips}\*.jpg  (+ LICENSE.txt: fotografcilar)
#  Indirilen dosyanin SHA-256'si dogrulanir; tutmazsa acilmaz.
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
