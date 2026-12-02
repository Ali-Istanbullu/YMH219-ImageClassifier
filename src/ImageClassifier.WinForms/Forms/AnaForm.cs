using System.Diagnostics;
using ImageClassifier.Core;
using ImageClassifier.WinForms.Platform;

namespace ImageClassifier.WinForms.Forms;

// Ana pencere, iki sekme:
//  "Resim": solda secilen resim (PictureBox), sagda tahmin (kategori + guven), tum kategorilerin olasilik cubuklari (O2)
//           ve model bilgisi (test dogrulugu, egitim ortami: models\egitim-raporu.json'dan).
//  "Sonuçlar": tahmin gecmisi (tek tek ve klasorden toplu, O3) tabloda; CSV'ye kaydet (O4).
//           Gecmis %LocalAppData%\ImageClassifier\gecmis.json'da kalici (Ali karari 02.12): acilista yuklenir,
//           en fazla 1000 kayit, asilinca en eskiler silinir. Satira cift tiklayinca resim (orijinal dosyadan) ve
//           kayitli skorlar "Resim" sekmesinde acilir.
// Model pencere acildiktan sonra arka planda yuklenir. Tahminler arka planda calisir, pencere donmaz.
// Model 5 cicek + "Diğer" bilir; guven %80'in altindaysa tahminin yaninda "Emin değil" uyarisi cikar (Ali karari 02.12:
// veri setinde olmayan bir cicek (spirea) %94,7 ile "Karahindiba" sanilmisti).
internal sealed class AnaForm : Form
{
    private readonly ModelKaynagi _modelKaynagi;
    private readonly IGunlukcu _gunlukcu;
    private readonly GecmisDeposu _gecmis;
    private readonly SemaphoreSlim _kayitKilidi = new(1, 1);   // ayni anda tek yazma
    private bool _gecmisKapali;          // dosya acilista okunamadiysa uzerine yazilmaz (eski gecmis kaybolmasin)
    private bool _kayitHatasiGosterildi; // ardisik kayit hatalarinda mesaj kutusu bir kez
    private ResimSiniflandirici? _siniflandirici;
    private CancellationTokenSource? _topluIptal;
    private readonly List<TopluSonuc> _sonuclar = [];

    private readonly TabControl _sekmeler = new() { Dock = DockStyle.Fill };

    // "Resim" sekmesi
    private readonly PictureBox _resimKutusu = new() { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.FromArgb(32, 32, 32) };
    private readonly Label _resimYok = new()
    {
        Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.Gainsboro, BackColor = Color.FromArgb(32, 32, 32),
        Text = "\"Resim Seç...\" ile bir resim seçin (jpg, png, bmp, gif, webp)."
    };
    private readonly Button _resimSec = Buton("Resim Seç...");
    private readonly Label _tahminEtiketi = new() { AutoSize = true, Font = new Font("Segoe UI", 20f, FontStyle.Bold), Margin = new Padding(3, 6, 3, 0) };
    private readonly Label _guvenEtiketi = new() { AutoSize = true, Font = new Font("Segoe UI", 11f), Margin = new Padding(3, 0, 3, 4) };
    private readonly Label _uyari = new() { AutoSize = true, ForeColor = Color.DarkOrange, Font = new Font("Segoe UI", 9.75f, FontStyle.Bold), Margin = new Padding(3, 0, 3, 8), Visible = false };
    private readonly TableLayoutPanel _skorTablosu = new() { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 3 };
    private readonly Label _modelBilgisi = new() { AutoSize = true, ForeColor = SystemColors.GrayText };
    private readonly TableLayoutPanel _sagPanel = new() { Dock = DockStyle.Right, Width = 380, ColumnCount = 1, Padding = new Padding(8), AutoScroll = true };
    private readonly List<(Label Ad, ProgressBar Cubuk, Label Yuzde)> _skorSatirlari = [];

    // "Sonuçlar" sekmesi
    private readonly DataGridView _tablo = new()
    {
        Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        BackgroundColor = SystemColors.Window
    };
    private readonly Button _klasorTahmin = Buton("Klasörü Tahmin Et...");
    private readonly Button _iptal = Buton("İptal");
    private readonly Button _csvKaydet = Buton("CSV olarak kaydet...");
    private readonly Button _temizle = Buton("Geçmişi temizle");
    private readonly ProgressBar _ilerleme = new() { Dock = DockStyle.Fill, Visible = false };

    // Durum cubugu
    private readonly ToolStripStatusLabel _durum = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
    private readonly ToolStripStatusLabel _sure = new();

    public AnaForm(ModelKaynagi modelKaynagi, GecmisDeposu gecmis, IGunlukcu gunlukcu)
    {
        _modelKaynagi = modelKaynagi;
        _gecmis = gecmis;
        _gunlukcu = gunlukcu;

        Text = "ImageClassifier — ML.NET ile Çiçek Sınıflandırma";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 9.75f);
        Size = new Size(1100, 720);
        MinimumSize = new Size(760, 520);
        StartPosition = FormStartPosition.CenterScreen;

        _sekmeler.TabPages.Add(ResimSekmesi());
        _sekmeler.TabPages.Add(SonucSekmesi());
        Controls.Add(_sekmeler);
        var durumCubugu = new StatusStrip();
        durumCubugu.Items.AddRange([_durum, _sure]);
        Controls.Add(durumCubugu);

        IslemleriAc(false);
        Load += (_, _) => { EkranaSigdir(this); SagPaneliBoyutla(); };
        Resize += (_, _) => SagPaneliBoyutla();
        Shown += async (_, _) =>
        {
            await GecmisiYukleAsync();
            await ModeliYukleAsync();
        };
        FormClosing += (_, _) => KapanirkenKaydet();
        FormClosed += (_, _) => _siniflandirici?.Dispose();
    }

    // ============================ Yerlesim ============================

    private TabPage ResimSekmesi()
    {
        _skorTablosu.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _skorTablosu.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _skorTablosu.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _sagPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _sagPanel.Controls.Add(DugmeSatiri(_resimSec));
        _sagPanel.Controls.Add(Kutu("Tahmin", _tahminEtiketi, _guvenEtiketi, _uyari));
        _sagPanel.Controls.Add(Kutu("Tüm kategoriler (olasılık)", _skorTablosu));
        _sagPanel.Controls.Add(Kutu("Model", _modelBilgisi));
        _sagPanel.ClientSizeChanged += (_, _) =>
        {
            var enGenis = new Size(Math.Max(100, _sagPanel.ClientSize.Width - LogicalToDeviceUnits(40)), 0);
            _modelBilgisi.MaximumSize = enGenis;
            _uyari.MaximumSize = enGenis;
        };

        _resimSec.Click += async (_, _) => await ResimSecAsync();

        var sayfa = new TabPage("Resim");
        var resimAlani = new Panel { Dock = DockStyle.Fill };
        resimAlani.Controls.Add(_resimKutusu);
        resimAlani.Controls.Add(_resimYok);
        sayfa.Controls.Add(resimAlani);
        sayfa.Controls.Add(_sagPanel);
        return sayfa;
    }

    private TabPage SonucSekmesi()
    {
        _tablo.Columns.Add("Dosya", "Dosya");
        _tablo.Columns.Add("Tahmin", "Tahmin");
        _tablo.Columns.Add("Guven", "Güven (%)");
        _tablo.Columns.Add("Uyari", "Uyarı");
        _tablo.Columns.Add("Zaman", "Zaman");
        _tablo.Columns.Add("Hata", "Hata");
        _tablo.Columns["Dosya"]!.FillWeight = 40;
        _tablo.Columns["Tahmin"]!.FillWeight = 14;
        _tablo.Columns["Guven"]!.FillWeight = 10;
        _tablo.Columns["Zaman"]!.FillWeight = 14;
        _tablo.Columns["Hata"]!.FillWeight = 22;
        _tablo.Columns["Uyari"]!.FillWeight = 10;
        _tablo.Columns["Guven"]!.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        _tablo.CellDoubleClick += (_, e) => SatiriAc(e.RowIndex);

        var ust = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 5, Padding = new Padding(4) };
        for (int i = 0; i < 4; i++)
        {
            ust.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 18));
        }
        ust.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 28));
        ust.Controls.AddRange([_klasorTahmin, _iptal, _csvKaydet, _temizle, _ilerleme]);

        _klasorTahmin.Click += async (_, _) => await KlasoruTahminEtAsync();
        _iptal.Click += (_, _) => _topluIptal?.Cancel();
        _csvKaydet.Click += (_, _) => CsvKaydet();
        _temizle.Click += async (_, _) => await GecmisiTemizleAsync();

        var sayfa = new TabPage("Sonuçlar");
        sayfa.Controls.Add(_tablo);
        sayfa.Controls.Add(ust);
        return sayfa;
    }

    private static Button Buton(string metin) =>
        new() { Text = metin, AutoEllipsis = true, Dock = DockStyle.Fill, MinimumSize = new Size(0, 32), Margin = new Padding(2) };

    private static TableLayoutPanel DugmeSatiri(params Control[] kontroller)
    {
        var satir = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = kontroller.Length, Margin = new Padding(0) };
        foreach (Control kontrol in kontroller)
        {
            satir.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / kontroller.Length));
            satir.Controls.Add(kontrol);
        }
        return satir;
    }

    private static GroupBox Kutu(string baslik, params Control[] icerik)
    {
        var kutu = new GroupBox { Text = baslik, Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(6) };
        var duzen = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 1 };
        duzen.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (Control kontrol in icerik)
        {
            duzen.Controls.Add(kontrol);
        }
        kutu.Controls.Add(duzen);
        return kutu;
    }

    // Sag panel pencerenin %34'u; en az 320, en cok 460 mantiksal piksel (ekran olcegiyle buyur).
    private void SagPaneliBoyutla()
    {
        int enAz = LogicalToDeviceUnits(320), enCok = LogicalToDeviceUnits(460);
        _sagPanel.Width = Math.Min(Math.Clamp(ClientSize.Width * 34 / 100, enAz, enCok), Math.Max(enAz, ClientSize.Width - LogicalToDeviceUnits(200)));
    }

    // ============================ Model ============================

    private async Task ModeliYukleAsync()
    {
        DurumuGoster("Model yükleniyor...", hata: false);
        var sure = Stopwatch.StartNew();
        try
        {
            _siniflandirici = await Task.Run(_modelKaynagi.Yukle);
        }
        catch (ModelHatasi hata)
        {
            _gunlukcu.Hata(hata, "Model yuklenemedi.");
            DurumuGoster("✗ Model yüklenemedi, tahmin yapılamaz", hata: true);
            _modelBilgisi.Text = hata.Message;
            Uyar(hata.Message, MessageBoxIcon.Error);
            return;
        }
        _gunlukcu.Bilgi($"Model yuklendi: {_siniflandirici.Kategoriler.Count} kategori, {sure.ElapsedMilliseconds} ms.");
        SkorSatirlariniKur(_siniflandirici.Kategoriler);
        ModelBilgisiniGoster(_modelKaynagi.Rapor());
        IslemleriAc(true);
        DurumuGoster($"Hazır — {_siniflandirici.Kategoriler.Count} kategori", hata: false);
        _sure.Text = $"model {sure.ElapsedMilliseconds} ms'de yüklendi";
    }

    private void ModelBilgisiniGoster(EgitimRaporu? rapor)
    {
        string kategoriler = string.Join(", ", _siniflandirici!.Kategoriler.Where(k => k != KategoriAdlari.Diger)) +
            (_siniflandirici.Kategoriler.Contains(KategoriAdlari.Diger) ? $" + {KategoriAdlari.Diger} (çiçek değil / başka bir çiçek)" : "");
        _modelBilgisi.Text = rapor is null
            ? $"Kategoriler: {kategoriler}\nEğitim raporu bulunamadı."
            : $"Kategoriler: {kategoriler}\n" +
              $"Test doğruluğu: %{rapor.MikroDogruluk * 100:0.0} ({rapor.TestResmi} resim, eğitimde kullanılmadı)\n" +
              $"Eğitim: {rapor.EgitimResmi} resim, {rapor.EgitimSuresiSn:0} sn, {rapor.Tarih.ToLocalTime():dd.MM.yyyy}\n" +
              $"{rapor.Islemci} ({rapor.Cekirdek} çekirdek, GPU yok)\n" +
              "Özellik ağı: ResNet18 (ImageNet), sınıflandırıcı: ML.NET LbfgsMaximumEntropy\n" +
              $"Güven %{Tahmin.EminlikEsigi * 100:0}'in altındaysa \"Emin değil\" uyarısı gösterilir.";
    }

    private void SkorSatirlariniKur(IReadOnlyList<string> kategoriler)
    {
        _skorTablosu.SuspendLayout();
        foreach (string kategori in kategoriler)
        {
            var ad = new Label { Text = kategori, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 6, 6, 6) };
            var cubuk = new ProgressBar { Dock = DockStyle.Fill, Maximum = 1000, Margin = new Padding(3, 6, 3, 6), Height = LogicalToDeviceUnits(18) };
            var yuzde = new Label { Text = "", AutoSize = true, Anchor = AnchorStyles.Right, Margin = new Padding(6, 6, 3, 6), MinimumSize = new Size(LogicalToDeviceUnits(52), 0), TextAlign = ContentAlignment.MiddleRight };
            _skorTablosu.Controls.Add(ad);
            _skorTablosu.Controls.Add(cubuk);
            _skorTablosu.Controls.Add(yuzde);
            _skorSatirlari.Add((ad, cubuk, yuzde));
        }
        _skorTablosu.ResumeLayout();
    }

    // ============================ Tek resim ============================

    private async Task ResimSecAsync()
    {
        using var pencere = new OpenFileDialog
        {
            Title = "Sınıflandırılacak resmi seçin",
            Filter = "Resimler (*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.webp)|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.webp|Tüm dosyalar (*.*)|*.*",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)
        };
        if (pencere.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }
        await TekResmiTahminEtAsync(pencere.FileName);
    }

    private async Task TekResmiTahminEtAsync(string yol)
    {
        IslemleriAc(false);
        DurumuGoster($"Tahmin ediliyor: {Path.GetFileName(yol)}", hata: false);
        var sure = Stopwatch.StartNew();
        try
        {
            Tahmin tahmin = await Task.Run(() => _siniflandirici!.TahminEt(yol));
            sure.Stop();
            ResmiGoster(yol);
            TahminiGoster(tahmin);
            SonucEkle(new TopluSonuc(yol, tahmin, null, DateTimeOffset.Now));
            await GecmisiKaydetAsync();
            DurumuGoster($"{Path.GetFileName(yol)}: {tahmin.Kategori} (%{tahmin.Guven * 100:0.0})" + (tahmin.EminDegil ? " — ⚠ emin değil" : ""), hata: false);
            _sure.Text = $"tahmin {sure.ElapsedMilliseconds} ms";
            _gunlukcu.Bilgi($"Tahmin: {tahmin.Kategori} %{tahmin.Guven * 100:0.0}, {sure.ElapsedMilliseconds} ms.");
        }
        catch (ResimHatasi hata)
        {
            _gunlukcu.Uyari($"Resim tahmin edilemedi ({Path.GetExtension(yol)}): {hata.Message.Split('\n')[0].Replace(yol, Path.GetFileName(yol))}");
            DurumuGoster("✗ " + hata.Message, hata: true);
            Uyar(hata.Message, MessageBoxIcon.Warning);
        }
        finally
        {
            IslemleriAc(true);
        }
    }

    // PictureBox icin resim: dosya kilitlenmesin diye bellege okunur. GDI+ webp/avif gibi bicimleri
    // (uzantisi .jpg olsa bile) acamaz; o zaman tahminde kullanilan SkiaSharp cozucusuyle acilir.
    // Ikisi de acamazsa tahmin yine gosterilir, onizleme yerine bilgi yazilir.
    private void ResmiGoster(string yol)
    {
        bool dosyaVar = File.Exists(yol);
        Image? yeni = dosyaVar ? GdiIleAc(yol) ?? SkiaIleAc(yol) : null;
        if (yeni is null)
        {
            _resimYok.Text = dosyaVar
                ? $"Önizleme gösterilemiyor ({Path.GetExtension(yol)}), tahmin yapıldı."
                : $"Resim dosyası artık yerinde değil (taşınmış ya da silinmiş):\n{Path.GetFileName(yol)}\n\nKayıtlı tahmin sağda gösteriliyor.";
        }
        Image? eski = _resimKutusu.Image;
        _resimKutusu.Image = yeni;
        eski?.Dispose();
        _resimKutusu.Visible = yeni is not null;
        _resimYok.Visible = yeni is null;
    }

    private Image? GdiIleAc(string yol)
    {
        try
        {
            using var akis = new MemoryStream(File.ReadAllBytes(yol));
            using var okunan = Image.FromStream(akis);
            return new Bitmap(okunan);
        }
        catch (Exception hata) when (hata is ArgumentException or OutOfMemoryException or IOException or UnauthorizedAccessException or System.Runtime.InteropServices.ExternalException)
        {
            return null;
        }
    }

    private Image? SkiaIleAc(string yol)
    {
        try
        {
            using var resim = Microsoft.ML.Data.MLImage.CreateFromFile(yol);
            byte[] bgr = resim.GetBGRPixels;
            var bitmap = new Bitmap(resim.Width, resim.Height, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
            var alan = bitmap.LockBits(new Rectangle(0, 0, resim.Width, resim.Height),
                System.Drawing.Imaging.ImageLockMode.WriteOnly, bitmap.PixelFormat);
            try
            {
                int satir = resim.Width * 3; // GDI+ satirlari 4 bayta hizalar; satir satir kopyalanir.
                for (int y = 0; y < resim.Height; y++)
                {
                    System.Runtime.InteropServices.Marshal.Copy(bgr, y * satir, alan.Scan0 + y * alan.Stride, satir);
                }
            }
            finally
            {
                bitmap.UnlockBits(alan);
            }
            _gunlukcu.Bilgi($"Önizleme GDI+ ile açılamadı, SkiaSharp ile açıldı ({Path.GetExtension(yol)}).");
            return bitmap;
        }
        catch (Exception hata) when (hata is ArgumentException or InvalidOperationException or IOException or UnauthorizedAccessException or OutOfMemoryException)
        {
            _gunlukcu.Uyari($"Önizleme açılamadı ({Path.GetExtension(yol)}): {hata.GetType().Name}");
            return null;
        }
    }

    private void TahminiGoster(Tahmin tahmin)
    {
        _tahminEtiketi.Text = tahmin.Kategori;
        _guvenEtiketi.Text = $"Güven: %{tahmin.Guven * 100:0.0}";
        _uyari.Text = tahmin.EminDegil
            ? $"⚠ Emin değil: güven %{Tahmin.EminlikEsigi * 100:0}'in altında. Bu resim modelin tanıdığı kategorilere yeterince benzemiyor; tahmin yanlış olabilir."
            : tahmin.Kategori == KategoriAdlari.Diger
                ? "Bu resim modelin tanıdığı 5 çiçekten biri değil (çiçek olmayan bir şey ya da başka bir çiçek)."
                : "";
        _uyari.Visible = _uyari.Text.Length > 0;
        foreach ((Label ad, ProgressBar cubuk, Label yuzde) in _skorSatirlari)
        {
            // Gecmisteki kayit baska bir modelle (farkli kategorilerle) yapilmis olabilir: olmayan kategori 0.
            float olasilik = tahmin.Skorlar.FirstOrDefault(s => s.Kategori == ad.Text)?.Olasilik ?? 0f;
            cubuk.Value = Math.Clamp((int)Math.Round(olasilik * 1000), 0, 1000);
            yuzde.Text = $"%{olasilik * 100:0.0}";
            bool enYuksek = ad.Text == tahmin.Kategori;
            ad.Font = new Font(Font, enYuksek ? FontStyle.Bold : FontStyle.Regular);
            yuzde.Font = ad.Font;
        }
    }

    // ============================ Toplu (O3) ve CSV (O4) ============================

    private async Task KlasoruTahminEtAsync()
    {
        using var pencere = new FolderBrowserDialog
        {
            Description = "Resimleri tahmin edilecek klasörü seçin (alt klasörler dahil edilmez)",
            UseDescriptionForTitle = true,
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)
        };
        if (pencere.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }
        IReadOnlyList<string> dosyalar;
        try
        {
            dosyalar = TopluTahminci.Resimler(pencere.SelectedPath);
        }
        catch (ResimHatasi hata)
        {
            Uyar(hata.Message, MessageBoxIcon.Warning);
            return;
        }
        if (dosyalar.Count == 0)
        {
            Uyar("Bu klasörde desteklenen resim yok (jpg, jpeg, png, bmp, gif, webp).", MessageBoxIcon.Information);
            return;
        }

        IslemleriAc(false);
        _iptal.Enabled = true;
        _ilerleme.Maximum = dosyalar.Count;
        _ilerleme.Value = 0;
        _ilerleme.Visible = true;
        _topluIptal = new CancellationTokenSource();
        var ilerleme = new Progress<TopluSonuc>(sonuc =>
        {
            SonucEkle(sonuc);
            _ilerleme.Value = Math.Min(_ilerleme.Value + 1, _ilerleme.Maximum);
            DurumuGoster($"Toplu tahmin: {_ilerleme.Value} / {dosyalar.Count}", hata: false);
        });
        var sure = Stopwatch.StartNew();
        var tahminci = new TopluTahminci(_siniflandirici!);
        CancellationToken iptal = _topluIptal.Token;
        try
        {
            IReadOnlyList<TopluSonuc> sonuclar = await Task.Run(() => tahminci.HepsiniTahminEt(dosyalar, ilerleme, iptal), iptal);
            int hatali = sonuclar.Count(s => s.Tahmin is null);
            DurumuGoster($"✓ {sonuclar.Count} resim tahmin edildi" + (hatali > 0 ? $", {hatali} okunamadı" : ""), hata: false);
            _sure.Text = $"{sure.Elapsed.TotalSeconds:0.0} sn (resim başına {sure.ElapsedMilliseconds / sonuclar.Count} ms)";
            _gunlukcu.Bilgi($"Toplu tahmin: {sonuclar.Count} resim, {hatali} hata, {sure.ElapsedMilliseconds} ms.");
        }
        catch (OperationCanceledException)
        {
            DurumuGoster("Toplu tahmin iptal edildi (o ana kadarki sonuçlar listede).", hata: false);
        }
        finally
        {
            _topluIptal.Dispose();
            _topluIptal = null;
            _ilerleme.Visible = false;
            IslemleriAc(true);
        }
        await GecmisiKaydetAsync();   // toplu tahminde her resimde degil, sonda bir kez (iptal edilse de)
    }

    private void SonucEkle(TopluSonuc sonuc, bool kaydir = true)
    {
        _sonuclar.Add(sonuc);
        if (_sonuclar.Count > GecmisDeposu.EnFazlaKayit)
        {
            // Sinir asildi: en eski kayit listeden ve tablodan silinir (tablo kullanici tarafindan siralanmis olabilir,
            // bu yuzden satir sirayla degil kaydin kendisiyle bulunur).
            TopluSonuc enEski = _sonuclar[0];
            _sonuclar.RemoveAt(0);
            DataGridViewRow? eskiSatir = _tablo.Rows.Cast<DataGridViewRow>().FirstOrDefault(r => ReferenceEquals(r.Tag, enEski));
            if (eskiSatir is not null)
            {
                _tablo.Rows.Remove(eskiSatir);
            }
        }
        int satir = _tablo.Rows.Add(
            sonuc.DosyaYolu,
            sonuc.Tahmin?.Kategori ?? "",
            sonuc.Tahmin is null ? "" : $"{sonuc.Tahmin.Guven * 100:0.0}",
            sonuc.Tahmin is { EminDegil: true } ? "⚠ Emin değil" : "",
            sonuc.Zaman.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss"),
            sonuc.Hata ?? "");
        _tablo.Rows[satir].Tag = sonuc;
        if (sonuc.Hata is not null)
        {
            _tablo.Rows[satir].DefaultCellStyle.ForeColor = Color.Firebrick;
        }
        if (kaydir)
        {
            _tablo.FirstDisplayedScrollingRowIndex = satir;
        }
        DugmeleriGuncelle();
    }

    private void SatiriAc(int satir)
    {
        if (satir < 0 || _tablo.Rows[satir].Tag is not TopluSonuc { Tahmin: { } tahmin } sonuc)
        {
            return;
        }
        ResmiGoster(sonuc.DosyaYolu);
        TahminiGoster(tahmin);
        _sekmeler.SelectedIndex = 0;
    }

    private void CsvKaydet()
    {
        using var pencere = new SaveFileDialog
        {
            Title = "Sonuçları kaydet",
            Filter = "CSV (Excel) (*.csv)|*.csv",
            FileName = $"tahminler-{DateTime.Now:yyyyMMdd-HHmm}.csv",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        };
        if (pencere.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }
        try
        {
            SonucKaydedici.Kaydet(_sonuclar, _siniflandirici!.Kategoriler, pencere.FileName);
            DurumuGoster($"✓ {_sonuclar.Count} sonuç kaydedildi: {Path.GetFileName(pencere.FileName)}", hata: false);
        }
        catch (KayitHatasi hata)
        {
            _gunlukcu.Hata(hata, "CSV kaydedilemedi.");
            Uyar(hata.Message, MessageBoxIcon.Error);
        }
    }

    // ============================ Gecmis (kalici) ============================

    private async Task GecmisiYukleAsync()
    {
        GecmisYuklemesi yuklenen;
        try
        {
            yuklenen = await Task.Run(_gecmis.Yukle);
        }
        catch (KayitHatasi hata)
        {
            // Okunamadi (izin, kilit): bu oturumda gecmis dosyasina yazilmaz, eski gecmis korunur.
            _gecmisKapali = true;
            _gunlukcu.Hata(hata, "Tahmin gecmisi okunamadi; bu oturumda kaydedilmeyecek.");
            Uyar(hata.Message + "\n\nBu oturumdaki tahminler geçmişe kaydedilmeyecek (eski geçmiş korunuyor).", MessageBoxIcon.Warning);
            return;
        }
        if (yuklenen.BozukYedek is not null)
        {
            _gunlukcu.Uyari($"Tahmin gecmisi bozuktu, kenara alindi: {Path.GetFileName(yuklenen.BozukYedek)}");
            Uyar($"Tahmin geçmişi dosyası bozuktu; silinmedi, şu adla kenara alındı:\n{yuklenen.BozukYedek}\n\nGeçmiş boş başlıyor.",
                MessageBoxIcon.Warning);
        }
        _tablo.SuspendLayout();
        foreach (TopluSonuc sonuc in yuklenen.Sonuclar)
        {
            SonucEkle(sonuc, kaydir: false);
        }
        _tablo.ResumeLayout();
        if (_tablo.Rows.Count > 0)
        {
            _tablo.FirstDisplayedScrollingRowIndex = _tablo.Rows.Count - 1;
        }
        _gunlukcu.Bilgi($"Tahmin gecmisi yuklendi: {yuklenen.Sonuclar.Count} kayit.");
    }

    private async Task GecmisiKaydetAsync()
    {
        if (_gecmisKapali || IsDisposed)   // pencere kapandiysa kapanis kaydi zaten yapildi
        {
            return;
        }
        TopluSonuc[] anlik = [.. _sonuclar];
        await _kayitKilidi.WaitAsync();
        try
        {
            await Task.Run(() => _gecmis.Kaydet(anlik));
            _kayitHatasiGosterildi = false;
        }
        catch (KayitHatasi hata)
        {
            // Kayitlar bellekte kalir; bir sonraki tahminde yeniden denenir.
            _gunlukcu.Hata(hata, "Tahmin gecmisi kaydedilemedi.");
            DurumuGoster("✗ Tahmin geçmişi kaydedilemedi (sonuçlar listede duruyor)", hata: true);
            if (!_kayitHatasiGosterildi)
            {
                _kayitHatasiGosterildi = true;
                Uyar(hata.Message, MessageBoxIcon.Error);
            }
        }
        finally
        {
            _kayitKilidi.Release();
        }
    }

    private async Task GecmisiTemizleAsync()
    {
        if (MessageBox.Show(this, $"Tahmin geçmişindeki {_sonuclar.Count} kaydın hepsi silinsin mi? Bu geri alınamaz.\n" +
                "(Resim dosyalarınıza dokunulmaz.)", "ImageClassifier", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2) != DialogResult.Yes)
        {
            return;
        }
        _sonuclar.Clear();
        _tablo.Rows.Clear();
        DugmeleriGuncelle();
        await _kayitKilidi.WaitAsync();
        try
        {
            await Task.Run(_gecmis.Temizle);
            DurumuGoster("✓ Tahmin geçmişi temizlendi", hata: false);
            _gunlukcu.Bilgi("Tahmin gecmisi temizlendi.");
        }
        catch (KayitHatasi hata)
        {
            _gunlukcu.Hata(hata, "Tahmin gecmisi temizlenemedi.");
            Uyar(hata.Message, MessageBoxIcon.Error);
        }
        finally
        {
            _kayitKilidi.Release();
        }
    }

    // Kapanista: toplu tahmin suruyorsa durdurulur, o ana kadarki sonuclar beklemeden (senkron) yazilir.
    // Suren bir yazma varsa en cok 3 sn beklenir.
    private void KapanirkenKaydet()
    {
        _topluIptal?.Cancel();
        if (_gecmisKapali || !_kayitKilidi.Wait(TimeSpan.FromSeconds(3)))
        {
            return;
        }
        try
        {
            _gecmis.Kaydet([.. _sonuclar]);
        }
        catch (KayitHatasi hata)
        {
            _gunlukcu.Hata(hata, "Kapanista tahmin gecmisi kaydedilemedi.");
        }
        finally
        {
            _kayitKilidi.Release();
        }
    }

    // ============================ Yardimcilar ============================

    private void IslemleriAc(bool acik)
    {
        bool hazir = acik && _siniflandirici is not null;
        _resimSec.Enabled = hazir;
        _klasorTahmin.Enabled = hazir;
        _iptal.Enabled = false;
        DugmeleriGuncelle();
    }

    private void DugmeleriGuncelle()
    {
        _csvKaydet.Enabled = _siniflandirici is not null && _sonuclar.Count > 0 && _topluIptal is null;
        _temizle.Enabled = _sonuclar.Count > 0 && _topluIptal is null && !_gecmisKapali;
    }

    private void DurumuGoster(string metin, bool hata)
    {
        _durum.Text = metin.Split('\n')[0];
        _durum.ForeColor = hata ? Color.Firebrick : SystemColors.ControlText;
    }

    private void Uyar(string mesaj, MessageBoxIcon ikon) => MessageBox.Show(this, mesaj, "ImageClassifier", MessageBoxButtons.OK, ikon);

    internal static void EkranaSigdir(Form pencere)
    {
        Rectangle alan = Screen.FromControl(pencere).WorkingArea;
        pencere.MinimumSize = new Size(Math.Min(pencere.MinimumSize.Width, alan.Width), Math.Min(pencere.MinimumSize.Height, alan.Height));
        pencere.Size = new Size(Math.Min(pencere.Width, alan.Width), Math.Min(pencere.Height, alan.Height));
        pencere.Location = new Point(alan.Left + (alan.Width - pencere.Width) / 2, alan.Top + (alan.Height - pencere.Height) / 2);
    }
}
