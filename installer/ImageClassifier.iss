; ================================================================================
;  ImageClassifier kurulum betigi (Inno Setup)
;
;  En kolayi: repo kokunden  powershell -ExecutionPolicy Bypass -File installer\kurulum-olustur.ps1
;  Elle:
;    dotnet publish src/ImageClassifier.WinForms -c Release -r win-x64 --self-contained false -o publish/ImageClassifier
;    ISCC.exe installer\ImageClassifier.iss
;  Cikti: installer\Output\ImageClassifier-Kurulum-1.0.0.exe
;
;  Kuruluma girenler: uygulama, egitilmis model (models\), ResNet18 agi (DnnImageModels\, 61 MB; NuGet paketinden).
;  Kurulumdan sonra internet gerekmez.
;  Gereksinimler (yoksa indirilip sessizce kurulur; olmazsa kurulum hata verip durur):
;    - .NET 10 Desktop Runtime (x64)
;    - Microsoft Visual C++ 2015-2022 calisma zamani (x64): onnxruntime.dll MSVCP140, MSVCP140_1, VCRUNTIME140,
;      VCRUNTIME140_1 ister (yayin klasorundeki DLL'lerin import tablosundan bakildi, 02.12)
;  Kaldirinca: program klasoru silinir; %LocalAppData%\ImageClassifier (tahmin gecmisi + loglar) KALIR.
; ================================================================================

#define UygulamaAdi "ImageClassifier"
#define GorunenAd "ImageClassifier"
#define UygulamaSurumu "1.0.0"
#define Yayinci "Ali İstanbullu"
#define ExeAdi "ImageClassifier.exe"
#define YayinKlasoru "..\publish\ImageClassifier"

#define RuntimeUrl "https://aka.ms/dotnet/10.0/windowsdesktop-runtime-win-x64.exe"
#define RuntimeDosyasi "windowsdesktop-runtime-win-x64.exe"
#define VcUrl "https://aka.ms/vs/17/release/vc_redist.x64.exe"
#define VcDosyasi "vc_redist.x64.exe"

[Setup]
AppId={{416237DD-5E08-4473-82ED-39520B58A024}
AppName={#GorunenAd}
AppVersion={#UygulamaSurumu}
AppPublisher={#Yayinci}
DefaultDirName={autopf}\{#UygulamaAdi}
DefaultGroupName={#GorunenAd}
PrivilegesRequired=admin
; x64 Windows 10/11. Arm64 Windows reddedilir: orada x64 .NET "dotnet\x64" klasorune kurulur, test edilmedi.
ArchitecturesAllowed=x64compatible and not arm64
; .NET 10, Windows 7/8.1 desteklemez: kurulum orada hic baslamaz.
MinVersion=10.0
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=Output
OutputBaseFilename={#UygulamaAdi}-Kurulum-{#UygulamaSurumu}
SetupIconFile=..\assets\imageclassifier.ico
UninstallDisplayIcon={app}\{#ExeAdi}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes

[Languages]
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"

[Tasks]
Name: "masaustu"; Description: "Masaüstüne kısayol oluştur"; GroupDescription: "Kısayollar:"
Name: "baslatmenusu"; Description: "Başlat menüsüne kısayol oluştur"; GroupDescription: "Kısayollar:"

[Files]
; Hata ayiklama dosyalari (.pdb; libSkiaSharp.pdb tek basina 80 MB) ve ONNX Runtime'in C++ baglama dosyalari (.lib)
; calismak icin gerekmez, kuruluma girmez.
Source: "{#YayinKlasoru}\*"; DestDir: "{app}"; Excludes: "*.pdb,*.lib"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autodesktop}\{#GorunenAd}"; Filename: "{app}\{#ExeAdi}"; Tasks: masaustu
Name: "{group}\{#GorunenAd}"; Filename: "{app}\{#ExeAdi}"; Tasks: baslatmenusu
Name: "{group}\{#GorunenAd} Kaldır"; Filename: "{uninstallexe}"; Tasks: baslatmenusu

[UninstallDelete]
; Program klasoru TAMAMEN silinir. %LocalAppData%\ImageClassifier (gecmis + loglar) bilerek SILINMEZ.
Type: filesandordirs; Name: "{app}"

[Run]
Filename: "{app}\{#ExeAdi}"; Description: "ImageClassifier'ı başlat"; Flags: nowait postinstall skipifsilent

[Code]
var
  IndirmeSayfasi: TDownloadWizardPage;   // indirilen dosyalar {tmp}'ye gelir, kurulum bitince silinir

procedure InitializeWizard;
begin
  IndirmeSayfasi := CreateDownloadPage('Gerekli bileşenler indiriliyor',
    'ImageClassifier için gerekli bileşenler indiriliyor, lütfen bekleyin.', nil);
end;

// .NET 10 Desktop Runtime (x64) kurulu mu? Microsoft'un kurdugu klasorde 10.x surumu aranir.
function RuntimeKuruluMu: Boolean;
var
  Bulunan: TFindRec;
begin
  Result := FindFirst(ExpandConstant('{commonpf64}\dotnet\shared\Microsoft.WindowsDesktop.App\10.*'), Bulunan);
  if Result then
    FindClose(Bulunan);
end;

// Visual C++ 2015-2022 (x64) calisma zamani kurulu mu? Microsoft'un yazdigi kayit defteri degeri.
function VcKuruluMu: Boolean;
var
  Kurulu: Cardinal;
begin
  Result := RegQueryDWordValue(HKLM64, 'SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64', 'Installed', Kurulu)
            and (Kurulu = 1);
end;

// Indirilen kurulum programini sessizce calistirir. Basarisizsa False ve hata mesaji.
// 0 = basarili, 3010/1641 = basarili ama yeniden baslatma gerekli, 1638 = daha yeni surumu zaten kurulu.
function SessizKur(Dosya, Ad: String; var Hata: String): Boolean;
var
  Sayfa: TOutputMarqueeProgressWizardPage;
  CikisKodu: Integer;
begin
  Result := False;
  Sayfa := CreateOutputMarqueeProgressPage(Ad + ' kuruluyor', 'Bu birkaç dakika sürebilir, lütfen bekleyin.');
  Sayfa.Show;
  try
    Sayfa.Animate;
    if not Exec(ExpandConstant('{tmp}\') + Dosya, '/install /quiet /norestart', '', SW_HIDE, ewWaitUntilTerminated, CikisKodu) then
    begin
      Hata := Ad + ' kurulum programı çalıştırılamadı: ' + SysErrorMessage(CikisKodu);
      Exit;
    end;
    if (CikisKodu <> 0) and (CikisKodu <> 3010) and (CikisKodu <> 1641) and (CikisKodu <> 1638) then
    begin
      Hata := Ad + ' kurulumu başarısız oldu (çıkış kodu ' + IntToStr(CikisKodu) + ').';
      Exit;
    end;
    Result := True;
  finally
    Sayfa.Hide;
  end;
end;

// "Kur" dugmesine basilinca: eksik bilesenler indirilip kurulur. Hata olursa kurulum ilerlemez.
function NextButtonClick(CurPageID: Integer): Boolean;
var
  Hata: String;
  RuntimeGerekli, VcGerekli: Boolean;
begin
  Result := True;
  if CurPageID <> wpReady then
    Exit;
  RuntimeGerekli := not RuntimeKuruluMu;
  VcGerekli := not VcKuruluMu;
  if not (RuntimeGerekli or VcGerekli) then
    Exit;

  IndirmeSayfasi.Clear;
  if RuntimeGerekli then
    IndirmeSayfasi.Add('{#RuntimeUrl}', '{#RuntimeDosyasi}', '');
  if VcGerekli then
    IndirmeSayfasi.Add('{#VcUrl}', '{#VcDosyasi}', '');
  IndirmeSayfasi.Show;
  try
    try
      IndirmeSayfasi.Download;
    except
      if not IndirmeSayfasi.AbortedByUser then
        SuppressibleMsgBox('Gerekli bileşenler indirilemedi. İnternet bağlantınızı kontrol edip tekrar deneyin.' + #13#10#13#10 +
          AddPeriod(GetExceptionMessage), mbCriticalError, MB_OK, IDOK);
      Result := False;
      Exit;
    end;
  finally
    IndirmeSayfasi.Hide;
  end;

  if RuntimeGerekli then
  begin
    if not SessizKur('{#RuntimeDosyasi}', '.NET 10 Desktop Runtime', Hata) or not RuntimeKuruluMu then
    begin
      if Hata = '' then Hata := '.NET 10 Desktop Runtime kuruldu görünüyor ama bulunamadı.';
      SuppressibleMsgBox(Hata + #13#10#13#10 + 'ImageClassifier kurulamadı.', mbCriticalError, MB_OK, IDOK);
      Result := False;
      Exit;
    end;
  end;

  if VcGerekli then
  begin
    if not SessizKur('{#VcDosyasi}', 'Microsoft Visual C++ çalışma zamanı', Hata) or not VcKuruluMu then
    begin
      if Hata = '' then Hata := 'Microsoft Visual C++ çalışma zamanı kuruldu görünüyor ama bulunamadı.';
      SuppressibleMsgBox(Hata + #13#10#13#10 + 'ImageClassifier kurulamadı.', mbCriticalError, MB_OK, IDOK);
      Result := False;
    end;
  end;
end;
