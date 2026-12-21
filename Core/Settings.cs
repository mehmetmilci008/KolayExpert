using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Xml.Serialization;

namespace KolayExpert.Core
{
    public enum OutputMode
    {
        [Description("Dokümanın klasörü")] DocumentFolder,
        [Description("Doküman klasörü içinde alt klasör")] SubFolder,
        [Description("Sabit klasör")] FixedFolder
    }

    public enum CadFormat { DXF, DWG }

    /// <summary>Açınım alınırken hangi konfigürasyon(lar)ın kullanılacağı.</summary>
    public enum FlatConfigMode
    {
        MontajdaKullanilan,   // montajdaki referans konfigürasyon; tek parçada aktif konfigürasyon
        AktifKonfigurasyon,   // parçanın aktif konfigürasyonu
        TumKonfigurasyonlar,  // parçanın tüm konfigürasyonları (SM-FLAT-PATTERN türevleri hariç)
        HerSeferindeSor       // tek parça açınımında listeden seç (toplu işlemde montajda kullanılan)
    }

    public enum ReportFormat { Excel, CSV }

    /// <summary>Ribbon düğme yazıları: Altinda = büyük ikon + altında ad (varsayılan), Yaninda = küçük ikon + sağında ad, Yok = sadece ikon.</summary>
    public enum RibbonLabelMode { Yok, Yaninda, Altinda }
    public enum QrCorner { SagUst, SagAlt, SolUst, SolAlt }

    /// <summary>Renk kataloğu öğesi.</summary>
    public class CatalogColor
    {
        public string Name { get; set; }
        public int R { get; set; }
        public int G { get; set; }
        public int B { get; set; }
        public CatalogColor() { }
        public CatalogColor(string n, int r, int g, int b) { Name = n; R = r; G = g; B = b; }
    }

    /// <summary>Özellik şablon satırı: yazılsın mı, özellik adı, değer/etiketler.</summary>
    public class PropTemplateRow
    {
        public bool Enabled { get; set; }
        public string Name { get; set; }
        public string Value { get; set; }
        public PropTemplateRow() { }
        public PropTemplateRow(bool enabled, string name, string value) { Enabled = enabled; Name = name; Value = value; }
    }

    /// <summary>
    /// Kullanıcı ayarları. %AppData%\KolayExpert\ayarlar.xml içinde saklanır.
    /// PropertyGrid ile düzenlendiği için kategoriler/açıklamalar Türkçe.
    /// </summary>
    public class Settings
    {
        // ---------------- Arayüz ----------------
        [Category("0 - Arayüz"), DisplayName("Ribbon düğme yazıları"),
         Description("Altinda: büyük resimli ikon + altında ad (varsayılan). Yaninda: küçük ikon + sağında ad. Yok: sadece ikon. Açıklama her durumda fareyle üzerine gelince görünür. Değişiklik SolidWorks yeniden başlatılınca uygulanır.")]
        public RibbonLabelMode RibbonTextMode { get; set; }

        // ---------------- Çıktı ----------------
        [Category("1 - Çıktı Klasörü"), DisplayName("Çıktı modu"),
         Description("DocumentFolder: dosyanın yanına, SubFolder: dosya klasöründe DXF/PDF/STEP gibi alt klasörlere, FixedFolder: aşağıdaki sabit klasöre")]
        public OutputMode Output { get; set; }

        [Category("1 - Çıktı Klasörü"), DisplayName("Sabit klasör"),
         Description("Çıktı modu FixedFolder ise tüm çıktılar bu klasörün altına (DXF, PDF... alt klasörleriyle) yazılır")]
        public string FixedFolder { get; set; }

        [Category("1 - Çıktı Klasörü"), DisplayName("İşlem sonunda klasörü aç"),
         Description("Toplu işlemler bittiğinde çıktı klasörü Windows Gezgini'nde açılsın")]
        public bool OpenFolderAfter { get; set; }

        // ---------------- DXF ----------------
        [Category("2 - Sac Açınım DXF"), DisplayName("Dosya adı şablonu"),
         Description("Kullanılabilir etiketler: {AD} dosya adı, {KONF} konfigürasyon, {KALINLIK} mm, {MALZEME}, {ADET}, {TANIM}, {P:Özellik Adı} (özel özellik). Kolay düzenleme için Sac Metal → 'DXF Adı' komutunu kullanın.")]
        public string DxfNameTemplate { get; set; }

        [Category("2 - Sac Açınım DXF"), DisplayName("Dosya formatı"),
         Description("Açınım çıktısı DXF mi DWG mi olsun")]
        public CadFormat FlatFormat { get; set; }

        [Category("2 - Sac Açınım DXF"), DisplayName("Çizim üzerinden aktar (önerilir)"),
         Description("Açınım geçici bir çizime büküm çizgileri açık olarak yerleştirilip oradan DXF/DWG alınır. Büküm çizgileri bu yöntemle elle alınan çıktıdaki gibi gelir. Kapalıysa doğrudan parçadan aktarılır.")]
        public bool DxfViaDrawing { get; set; }

        [Category("2 - Sac Açınım DXF"), DisplayName("İzometrik görünüş ekle"),
         Description("Açınımın yanına 1:1 izometrik görünüş ekler (yalnızca çizim üzerinden aktarımda)")]
        public bool DxfAddIsometric { get; set; }

        [Category("2 - Sac Açınım DXF"), DisplayName("Sağdan görünüş ekle"),
         Description("Açınımın yanına 1:1 sağdan görünüş ekler (yalnızca çizim üzerinden aktarımda)")]
        public bool DxfAddRight { get; set; }

        [Category("2 - Sac Açınım DXF"), DisplayName("Üstten görünüş ekle"),
         Description("Açınımın yanına 1:1 üstten görünüş ekler (yalnızca çizim üzerinden aktarımda)")]
        public bool DxfAddTop { get; set; }

        [Category("2 - Sac Açınım DXF"), DisplayName("Görünüşler arası boşluk (mm)"),
         Description("Açınım ve görünüşler arasındaki yatay boşluk")]
        public double DxfViewGapMm { get; set; }

        [Category("2 - Sac Açınım DXF"), DisplayName("Büküm notları"),
         Description("Açınımda büküm yönü/açısı notlarını (YUKARI 90° R1 gibi) DXF'e yaz")]
        public bool DxfBendNotes { get; set; }

        [Category("2 - Sac Açınım DXF"), DisplayName("Büküm çizgileri ve notları yeşil"),
         Description("Açınımdaki büküm çizgilerini ve büküm notlarını DXF'te yeşil (renk 3) yazar; kesim konturu beyaz kalır")]
        public bool DxfBendGreen { get; set; }

        [Category("2 - Sac Açınım DXF"), DisplayName("Ek görünüşleri temizle"),
         Description("Üstten/sağdan/izometrik görünüşlerde teğet kenarları gizler, gizli çizgileri ve parçadan gelen eskiz/büküm çizgilerini siler (yalnız parça kenarları kalır)")]
        public bool DxfCleanViews { get; set; }

        [Category("2 - Sac Açınım DXF"), DisplayName("Konfigürasyon"),
         Description("MontajdaKullanilan: montajdaki konfigürasyon (tek parçada aktif). AktifKonfigurasyon: parçanın aktif konfigürasyonu. TumKonfigurasyonlar: her konfigürasyon için ayrı açınım. HerSeferindeSor: tek parça açınımında listeden seçersiniz.")]
        public FlatConfigMode FlatConfigs { get; set; }

        [Category("2 - Sac Açınım DXF"), DisplayName("Dosya adı ayırıcı"),
         Description("Dosya Adı Düzenleyici'de alanlar arasına konacak karakter")]
        public string DxfNameSeparator { get; set; }

        [Category("2 - Sac Açınım DXF"), DisplayName("Kalınlığa göre alt klasör"),
         Description("Toplu DXF'te her kalınlık+malzeme için ayrı klasör açar (örn. 2mm_DKP)")]
        public bool DxfGroupByThickness { get; set; }

        [Category("2 - Sac Açınım DXF"), DisplayName("Büküm çizgileri"), Description("Büküm çizgilerini DXF'e ekle")]
        public bool DxfBendLines { get; set; }

        [Category("2 - Sac Açınım DXF"), DisplayName("Gizli kenarlar"), Description("Gizli kenarları DXF'e ekle")]
        public bool DxfHiddenEdges { get; set; }

        [Category("2 - Sac Açınım DXF"), DisplayName("Eskizler"), Description("Açınımda görünen eskizleri ekle (gravür, markalama için)")]
        public bool DxfSketches { get; set; }

        [Category("2 - Sac Açınım DXF"), DisplayName("Düzlemsel yüzleri birleştir"), Description("Teğet/düzlemsel yüz çizgilerini birleştir (lazer için önerilir)")]
        public bool DxfMergeFaces { get; set; }

        [Category("2 - Sac Açınım DXF"), DisplayName("Kütüphane özellikleri"), Description("Kütüphane özelliklerini ekle")]
        public bool DxfLibraryFeatures { get; set; }

        [Category("2 - Sac Açınım DXF"), DisplayName("Şekillendirme araçları"), Description("Forming tool geometrisini ekle")]
        public bool DxfFormingTools { get; set; }

        [Category("2 - Sac Açınım DXF"), DisplayName("Sınırlayıcı kutu"), Description("Açınımın sınırlayıcı kutusunu ekle")]
        public bool DxfBoundingBox { get; set; }

        // ---------------- Raporlar ----------------
        [Category("3 - Raporlar"), DisplayName("CSV ayırıcı"),
         Description("Türkçe Excel için ; (noktalı virgül) önerilir")]
        public string CsvSeparator { get; set; }

        [Category("3 - Raporlar"), DisplayName("Raporu otomatik aç"), Description("Oluşturulan CSV raporu varsayılan programla (Excel) aç")]
        public bool OpenReportAfter { get; set; }

        [Category("3 - Raporlar"), DisplayName("BOM dışı bileşenleri atla"),
         Description("'Malzeme listesinden hariç tut' işaretli bileşenler rapor ve toplu işlemlere dahil edilmesin")]
        public bool SkipExcludedFromBom { get; set; }

        [Category("3 - Raporlar"), DisplayName("Tanım özellik adları"),
         Description("Tanım/açıklama okunurken sırayla denenecek özellik adları (; ile ayırın)")]
        public string DescriptionPropertyNames { get; set; }

        // ---------------- Özellikler ----------------
        [Category("4 - Özellikler"), DisplayName("Standart özellik listesi"),
         Description("Standart Özellikler komutunun ekleyeceği özellikler (; ile). 'Malzeme' ve 'Ağırlık' otomatik olarak SW-Material / SW-Mass bağlantısıyla, 'Parça No' dosya adıyla doldurulur.")]
        public string StandardPropertyNames { get; set; }

        /// <summary>Sac Özellik Yaz komutunun yazacağı özellik satırları (formdan düzenlenir).</summary>
        [Browsable(false)]
        public List<PropTemplateRow> SheetPropRows { get; set; }

        [Browsable(false)]
        public bool SheetPropConfigSpecific { get; set; }

        [Browsable(false)]
        public bool SheetPropSave { get; set; }

        public static List<PropTemplateRow> DefaultSheetPropRows()
        {
            return new List<PropTemplateRow>
            {
                new PropTemplateRow(true, "Kalınlık", "{KALINLIK}"),
                new PropTemplateRow(true, "Açınım Boy", "{BOY}"),
                new PropTemplateRow(true, "Açınım En", "{EN}"),
                new PropTemplateRow(true, "Büküm Sayısı", "{BUKUM}"),
                new PropTemplateRow(false, "Malzeme", "{MALZEME}"),
                new PropTemplateRow(false, "Ağırlık", "{AGIRLIK}"),
                new PropTemplateRow(false, "Kesim Boyu", "{KESIM}"),
            };
        }

        // ---------------- Malzeme listesi ----------------
        [Browsable(false)] public List<string> BomFields { get; set; }
        [Category("3 - Raporlar"), DisplayName("Rapor formatı"), Description("Malzeme listesi ve sac raporu Excel (.xlsx) mi CSV mi olsun")]
        public ReportFormat ReportFormat { get; set; }
        [Category("3 - Raporlar"), DisplayName("Resim boyutu (piksel)"), Description("Excel malzeme listesindeki parça resimlerinin boyutu")]
        public int BomImageSizePx { get; set; }
        [Browsable(false)] public bool BomImages { get; set; }
        [Browsable(false)] public bool BomIncludeAssemblies { get; set; }

        public static List<string> DefaultBomFields()
        {
            return new List<string> { "NO", "RESIM", "DOSYA", "KONF", "ADET", "TANIM", "MALZEME", "KALINLIK", "BIRIMKG", "TOPLAMKG" };
        }

        // ---------------- Renk kataloğu ----------------
        [Browsable(false)] public List<CatalogColor> CustomColors { get; set; }
        [Category("6 - Renk Kataloğu"), DisplayName("Renk özellik adı"), Description("Renk adının yazılacağı özel özellik (malzeme listesinde kullanılabilir)")]
        public string ColorPropertyName { get; set; }

        // ---------------- QR ----------------
        [Category("7 - QR Kod"), DisplayName("QR içeriği"),
         Description("Etiketler: {DOSYA} {YOL} {KONF} {TARIH} {SAYFA} {P:Özellik}. Satır atlamak için \\n yazın.")]
        public string QrTemplate { get; set; }
        [Category("7 - QR Kod"), DisplayName("Köşe"), Description("QR kodun sayfadaki yeri")]
        public QrCorner QrPosition { get; set; }
        [Category("7 - QR Kod"), DisplayName("Boyut (mm)")] public double QrSizeMm { get; set; }
        [Category("7 - QR Kod"), DisplayName("Yatay kenar boşluğu (mm)")] public double QrMarginXmm { get; set; }
        [Category("7 - QR Kod"), DisplayName("Dikey kenar boşluğu (mm)")] public double QrMarginYmm { get; set; }
        [Category("7 - QR Kod"), DisplayName("Tüm sayfalara ekle")] public bool QrAllSheets { get; set; }

        // ---------------- STEP ----------------
        [Category("5 - STEP"), DisplayName("STEP protokolü"), Description("203 veya 214")]
        public int StepAP { get; set; }

        // ---------------- Kesim / stok ölçüsü (v2.5) ----------------
        [Category("8 - Kesim ve Stok Ölçüsü"), DisplayName("Profil stok boyları (mm)"), Description("Profil Kesim'de kullanılan stok boyları, ; ile ayrılır (örn. 6000;12000)")]
        public string CutStockLengths { get; set; }
        [Category("8 - Kesim ve Stok Ölçüsü"), DisplayName("Testere payı (mm)"), Description("Her kesimde kaybolan malzeme")]
        public double CutKerf { get; set; }
        [Category("8 - Kesim ve Stok Ölçüsü"), DisplayName("Baş kesim (mm)"), Description("Çubuğun başından atılan uç")]
        public double CutTrimStart { get; set; }
        [Category("8 - Kesim ve Stok Ölçüsü"), DisplayName("Son kesim (mm)"), Description("Çubuğun sonundan atılan uç")]
        public double CutTrimEnd { get; set; }
        [Category("8 - Kesim ve Stok Ölçüsü"), DisplayName("Kullanılabilir artık (mm)"), Description("Bundan uzun artıklar fire sayılmaz, depoya döner")]
        public double CutMinRemnant { get; set; }
        [Category("8 - Kesim ve Stok Ölçüsü"), DisplayName("Sac levha boyu (mm)")] public double NestSheetLength { get; set; }
        [Category("8 - Kesim ve Stok Ölçüsü"), DisplayName("Sac levha eni (mm)")] public double NestSheetWidth { get; set; }
        [Category("8 - Kesim ve Stok Ölçüsü"), DisplayName("Parça arası boşluk (mm)")] public double NestGap { get; set; }
        [Category("8 - Kesim ve Stok Ölçüsü"), DisplayName("Levha kenar payı (mm)")] public double NestMargin { get; set; }
        [Category("8 - Kesim ve Stok Ölçüsü"), DisplayName("Parça döndürme")] public bool NestAllowRotation { get; set; }
        [Category("8 - Kesim ve Stok Ölçüsü"), DisplayName("Stok ölçüsü ek pay (mm)"), Description("Stok Ölçüsü komutunda her ölçüye eklenir")]
        public double BoxAllowance { get; set; }
        [Category("8 - Kesim ve Stok Ölçüsü"), DisplayName("Stok ölçüsü yuvarlama (mm)"), Description("Ölçüler bu değerin katına yukarı yuvarlanır (0 = yuvarlama yok)")]
        public double BoxRoundTo { get; set; }
        [Category("8 - Kesim ve Stok Ölçüsü"), DisplayName("Stok boy özelliği")] public string BoxPropLength { get; set; }
        [Category("8 - Kesim ve Stok Ölçüsü"), DisplayName("Stok en özelliği")] public string BoxPropWidth { get; set; }
        [Category("8 - Kesim ve Stok Ölçüsü"), DisplayName("Stok yükseklik özelliği")] public string BoxPropHeight { get; set; }
        [Category("8 - Kesim ve Stok Ölçüsü"), DisplayName("Stok ölçü metni özelliği"), Description("\"Boy x En x Yükseklik\" metninin yazılacağı özellik (boş = yazma)")]
        public string BoxPropSize { get; set; }
        [Category("4 - Özellikler"), DisplayName("Zorunlu özellikler"), Description("Eksik Özellik komutunun denetlediği özellikler, ; ile ayrılır")]
        public string RequiredPropertyNames { get; set; }
        [Browsable(false)] public string WhereUsedFolder { get; set; }

        public Settings()
        {
            CutStockLengths = "6000;12000";
            CutKerf = 3;
            CutTrimStart = 10;
            CutTrimEnd = 0;
            CutMinRemnant = 500;
            NestSheetLength = 3000;
            NestSheetWidth = 1500;
            NestGap = 10;
            NestMargin = 10;
            NestAllowRotation = true;
            BoxAllowance = 0;
            BoxRoundTo = 1;
            BoxPropLength = "Stok Boy";
            BoxPropWidth = "Stok En";
            BoxPropHeight = "Stok Yükseklik";
            BoxPropSize = "Stok Ölçüsü";
            RequiredPropertyNames = "Tanım;Parça No;Malzeme";
            WhereUsedFolder = "";

            RibbonTextMode = RibbonLabelMode.Altinda;
            Output = OutputMode.SubFolder;
            FixedFolder = "";
            OpenFolderAfter = true;

            DxfNameTemplate = "{AD}_{KALINLIK}mm_{MALZEME}_{ADET}AD";
            DxfGroupByThickness = true;
            FlatFormat = CadFormat.DXF;
            DxfViaDrawing = true;
            DxfAddIsometric = true;
            DxfAddRight = true;
            DxfAddTop = true;
            DxfViewGapMm = 100;
            DxfBendNotes = false;
            DxfBendGreen = true;
            DxfCleanViews = true;
            DxfBendLines = true;
            DxfHiddenEdges = false;
            DxfSketches = false;
            DxfMergeFaces = true;
            DxfLibraryFeatures = false;
            DxfFormingTools = false;
            DxfBoundingBox = false;

            CsvSeparator = ";";
            OpenReportAfter = true;
            SkipExcludedFromBom = true;
            DescriptionPropertyNames = "Tanım;Tanim;Açıklama;Aciklama;Description";

            StandardPropertyNames = "Tanım;Parça No;Malzeme;Ağırlık;Çizen;Kontrol Eden;Proje;Revizyon;Yüzey İşlem";

            StepAP = 214;
            SheetPropConfigSpecific = true;
            FlatConfigs = FlatConfigMode.MontajdaKullanilan;
            DxfNameSeparator = "_";
            ReportFormat = ReportFormat.Excel;
            BomImageSizePx = 80;
            BomImages = true;
            BomIncludeAssemblies = false;
            ColorPropertyName = "Renk";
            QrTemplate = "{DOSYA}\\nTanım: {P:Tanım}\\nRev: {P:Revizyon}\\n{TARIH}";
            QrPosition = QrCorner.SagUst;
            QrSizeMm = 25;
            QrMarginXmm = 12;
            QrMarginYmm = 12;
            QrAllSheets = true;
            SheetPropSave = true;
            // SheetPropRows bilerek null bırakılır (XmlSerializer listeye ekleme yapıp çoğaltmasın)
        }

        /// <summary>ExportToDWG2 sac metal bit maskesi.</summary>
        public int DxfOptionsMask()
        {
            int m = 1;                       // açınım geometrisi
            if (DxfHiddenEdges) m |= 2;
            if (DxfBendLines) m |= 4;
            if (DxfSketches) m |= 8;
            if (DxfMergeFaces) m |= 16;
            if (DxfLibraryFeatures) m |= 32;
            if (DxfFormingTools) m |= 64;
            if (DxfBoundingBox) m |= 2048;
            return m;
        }

        // ---------------- Kalıcılık ----------------
        private static Settings _current;

        public static string FilePath
        {
            get
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "KolayExpert");
                Directory.CreateDirectory(dir);
                return Path.Combine(dir, "ayarlar.xml");
            }
        }

        public static Settings Current
        {
            get
            {
                if (_current == null) _current = Load();
                return _current;
            }
        }

        public static Settings Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var ser = new XmlSerializer(typeof(Settings));
                    using (var fs = File.OpenRead(FilePath))
                        return (Settings)ser.Deserialize(fs);
                }
            }
            catch { }
            return new Settings();
        }

        public void Save()
        {
            var ser = new XmlSerializer(typeof(Settings));
            using (var fs = File.Create(FilePath))
                ser.Serialize(fs, this);
            _current = this;
        }

        public Settings Clone()
        {
            var ser = new XmlSerializer(typeof(Settings));
            using (var ms = new MemoryStream())
            {
                ser.Serialize(ms, this);
                ms.Position = 0;
                return (Settings)ser.Deserialize(ms);
            }
        }
    }
}
