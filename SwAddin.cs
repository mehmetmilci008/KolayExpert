using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;
using SolidWorks.Interop.swpublished;
using KolayExpert.Commands;
using KolayExpert.Core;

namespace KolayExpert
{
    /// <summary>
    /// KolayExpert - SolidWorks eklentisi giriş noktası.
    /// Ribbon'a "KolayExpert" sekmesini ve 5 komut grubunu ekler.
    /// </summary>
    [Guid("f090114f-387e-4286-95d5-3d26dd4f9e4d")]
    [ComVisible(true)]
    [ProgId("KolayExpert.SwAddin")]
    public class SwAddin : ISwAddin
    {
        public const string AddinTitle = "KolayExpert";
        public const string AddinDescription = "Sac metal, toplu dışa aktarım, özellik ve montaj araçları";

        private SldWorks _swApp;
        private ICommandManager _cmdMgr;
        private int _cookie;
        private readonly List<int> _groupIds = new List<int>();

        /// <summary>
        /// SolidWorks komut grubu ikonlarını grup numarasına göre önbelleğe alır. İkonlar değiştiğinde
        /// bu sayı artırılır; böylece SolidWorks grupları yeni sayar ve ikonları yeniden yükler.
        /// v1.0–1.5.4: 0  →  v1.5.5 (resimli ikonlar): 100  →  v1.6 (sade ikonlar): 200  →  v1.7 (Maliyet ikonu): 300  →  400
        /// →  v2.5 (Stok Ölçüsü, Eksik Özellik, Nerede Kullanılıyor ikonları + Kesim grubu): 500
        /// </summary>
        private const int GroupIdBase = 500;
        private static readonly int[] OldGroupIds = { 1, 2, 3, 4, 5, 6, 101, 102, 103, 104, 105, 106, 201, 202, 203, 204, 205, 206, 301, 302, 303, 304, 305, 306,
                                                      401, 402, 403, 404, 405, 406 };

        // ------------------------------------------------------------------
        //  Komut tanımları
        // ------------------------------------------------------------------
        private class CmdDef
        {
            public string Name;
            public string Tip;
            public string Callback;
            public string Usage;
            public CmdDef(string name, string tip, string callback, string usage = "") { Name = name; Tip = tip; Callback = callback; Usage = usage; }

            /// <summary>Fareyle üzerine gelince görünen açıklama: ne yapar + nasıl kullanılır.</summary>
            public string Aciklama { get { return string.IsNullOrEmpty(Usage) ? Tip : Tip + "\n\n" + Usage; } }
        }

        private class GroupDef
        {
            public int Id;
            public string Title;
            public string IconKey;
            public CmdDef[] Cmds;
        }

        private static readonly GroupDef[] Groups =
        {
            new GroupDef
            {
                Id = 1, Title = "Sac Metal", IconKey = "sac",
                Cmds = new[]
                {
                    new CmdDef("Açınım", "Sac parçanın açınımını DXF/DWG olarak kaydeder (büküm çizgileri + görünüşler).", "Cmd_SacDxf", "Kullanım: Sac parçayı açın ya da montajda parçaya tıklayıp çalıştırın."),
                    new CmdDef("Toplu Açınım", "Montajdaki tüm sac parçaların açınımlarını adetleriyle kaydeder.", "Cmd_TopluDxf", "Kullanım: Montaj açıkken çalıştırın. Kalınlık klasörleri ve konfigürasyon seçimi Ayarlar'da."),
                    new CmdDef("Sac Raporu", "Kalınlık, malzeme, açınım ölçüsü, büküm, kesim boyu ve ağırlık raporu (Excel).", "Cmd_SacRapor", "Kullanım: Montaj veya sac parça açıkken çalıştırın."),
                    new CmdDef("Kalınlık", "Malzeme + kalınlık bazında toplam adet, m², kesim metresi ve kg (sac siparişi için).", "Cmd_KalinlikOzeti", "Kullanım: Montaj açıkken çalıştırın; sonuç ekranda gösterilir."),
                    new CmdDef("Sac Özellik", "Kalınlık, açınım boy/en, büküm sayısı ve kendi özelliklerinizi parçalara yazar.", "Cmd_SacOzellik", "Kullanım: Açılan tabloda yazılacakları işaretleyin; yeni satıra kendi özelliğinizi ekleyin."),
                    new CmdDef("Dosya Adı", "Açınım dosya adında görünecek alanları ve özel özellikleri seçer.", "Cmd_DxfAdi", "Kullanım: Alanları işaretleyip sıralayın, önizlemeye bakıp Tamam deyin."),
                }
            },
            new GroupDef
            {
                Id = 2, Title = "Dışa Aktar", IconKey = "exp",
                Cmds = new[]
                {
                    new CmdDef("PDF", "Çizimi tüm sayfalarıyla PDF kaydeder.", "Cmd_Pdf", "Kullanım: Çizim açıkken ya da parça/montajda (aynı adlı çizimi bulur)."),
                    new CmdDef("DWG", "Çizimi DWG kaydeder (çok sayfalıysa her sayfa ayrı dosya).", "Cmd_Dwg", "Kullanım: Çizim açıkken ya da parça/montajda (aynı adlı çizimi bulur)."),
                    new CmdDef("STEP", "Aktif parça veya montajı STEP kaydeder.", "Cmd_Step", "Kullanım: Parça/montaj açıkken çalıştırın. AP203/214 Ayarlar'da."),
                    new CmdDef("Toplu Çizim", "Klasördeki tüm çizimleri PDF / DWG / DXF yapar.", "Cmd_TopluCizim", "Kullanım: Klasörü ve formatları seçin."),
                    new CmdDef("Toplu STEP", "Montajdaki tüm parçaları (veya klasördeki modelleri) STEP yapar.", "Cmd_TopluStep", "Kullanım: Montaj açıkken çalıştırın ya da klasör seçin."),
                    new CmdDef("Topla", "Pack and Go: montajı parça ve çizimleriyle tek klasöre kopyalar.", "Cmd_Topla", "Kullanım: Montaj açıkken çalıştırıp hedef klasörü seçin."),
                }
            },
            new GroupDef
            {
                Id = 3, Title = "Özellikler", IconKey = "prp",
                Cmds = new[]
                {
                    new CmdDef("Özellikler", "Özel özellikleri tablo halinde ekler, düzenler, siler.", "Cmd_OzellikEditor", "Kullanım: Doküman açıkken çalıştırın; montajda bileşen seçiliyse onu düzenler."),
                    new CmdDef("Toplu Özellik", "Montajdaki tüm parçalara aynı özelliği tek seferde yazar.", "Cmd_TopluOzellik", "Kullanım: Montaj açıkken çalıştırın. {DOSYA}, {KONF} etiketleri kullanılabilir."),
                    new CmdDef("Standart", "Tanım, Parça No, Malzeme, Ağırlık gibi standart özellikleri eksik olanlara ekler.", "Cmd_StdOzellik", "Kullanım: Liste Ayarlar → Özellikler'den değiştirilebilir. Mevcut değerlere dokunmaz."),
                    new CmdDef("Stok Ölçüsü", "Parçaların sınır kutusunu (boy × en × yükseklik) hesaplar, pay ekleyip yuvarlar ve özel özelliklere yazar.", "Cmd_StokOlcusu", "Kullanım: Parça veya montaj açıkken çalıştırın. Özellik adları ve pay açılan pencerede."),
                    new CmdDef("Eksik Özellik", "Zorunlu özel özellikleri boş olan parçaları listeler (Excel'e aktarılabilir).", "Cmd_EksikOzellik", "Kullanım: Montaj açıkken çalıştırın; satıra çift tıklayınca parça açılır."),
                }
            },
            new GroupDef
            {
                Id = 4, Title = "Montaj", IconKey = "asm",
                Cmds = new[]
                {
                    new CmdDef("Liste", "Resimli, sütunları seçilebilen malzeme listesi (Excel/CSV).", "Cmd_Bom", "Kullanım: Montaj açıkken çalıştırın; sütunları ve özel özellikleri işaretleyin."),
                    new CmdDef("Renklendir", "Her farklı parçaya rastgele renk verir (aynı parçalar aynı renk).", "Cmd_Renk", "Kullanım: Montaj açıkken çalıştırın."),
                    new CmdDef("Renk Sil", "Bileşen seviyesindeki renkleri kaldırır.", "Cmd_RenkSil", "Kullanım: Montaj açıkken çalıştırın."),
                    new CmdDef("Göster", "Gizli bileşenleri gösterir; istenirse bastırılmışları geri yükler.", "Cmd_Goster", "Kullanım: Montaj açıkken çalıştırın."),
                    new CmdDef("Kütle", "Kütle, hacim, yüzey alanı ve ağırlık merkezi (sac ise açınım da).", "Cmd_Kutle", "Kullanım: Parça açıkken ya da montajda bileşen seçip çalıştırın."),
                    new CmdDef("Resmi Aç", "Parçanın aynı adlı teknik resmini açar.", "Cmd_CizimAc", "Kullanım: Parça açıkken ya da montajda bileşen seçip çalıştırın."),
                    new CmdDef("Renkler", "RAL kataloğu: renk seçip parçalara tıklayarak boyayın.", "Cmd_RenkKatalog", "Kullanım: Renk seçin, 'Boyama modu'nu açın, parçalara tıklayın."),
                    new CmdDef("Maliyet", "Montaj maliyeti: malzeme, torna/freze süresi (takım yolu simülasyonu), elektrik, sac, kaynak, satın alma. İşçilik elle girilir.", "Cmd_Maliyet", "Kullanım: Montaj açıkken çalıştırıp 'Montajı Analiz Et'e basın. Ayarlar: bin\\Release\\MaliyetAyarlar."),
                    new CmdDef("Nerede", "Nerede kullanılıyor: parçayı (veya montajda seçili bileşeni) kullanan montaj ve teknik resimleri klasörde, üst seviyeleriyle bulur.", "Cmd_NeredeKullaniliyor", "Kullanım: Parçayı açın, aranacak klasörü seçin. Dosyalar açılmadan taranır."),
                }
            },
            new GroupDef
            {
                Id = 7, Title = "Kesim", IconKey = "cut",
                Cmds = new[]
                {
                    new CmdDef("Profil Kesim", "Kaynaklı yapı profillerini stok boylarına en az fireyle böler; görsel kesim planı ve Excel çıktısı.", "Cmd_ProfilKesim", "Kullanım: Montaj açıkken çalıştırın ya da listeyi elle girin. Testere payı, uç kesimleri ve artık sınırı pencerede."),
                    new CmdDef("Sac Yerleşim", "Sac açınımlarını malzeme ve kalınlığa göre levhalara yerleştirir (dikdörtgen yerleşim); Excel ve PNG çıktısı.", "Cmd_SacYerlesim", "Kullanım: Montaj açıkken çalıştırın ya da ölçüleri elle girin."),
                }
            },
            new GroupDef
            {
                Id = 6, Title = "Teknik Resim", IconKey = "drw",
                Cmds = new[]
                {
                    new CmdDef("QR", "Teknik resme özel özelliklerden oluşan QR kod ekler.", "Cmd_QrEkle", "Kullanım: Çizim açıkken çalıştırın; içerik, köşe ve boyutu seçin."),
                    new CmdDef("Toplu QR", "Klasördeki tüm teknik resimlere QR kod ekleyip kaydeder.", "Cmd_TopluQr", "Kullanım: Klasörü seçin, QR ayarlarını onaylayın."),
                }
            },
            new GroupDef
            {
                Id = 5, Title = "Araçlar", IconKey = "tol",
                Cmds = new[]
                {
                    new CmdDef("Kaydet", "Klasördeki tüm SolidWorks dosyalarını yeniden kaydeder (sürüm yükseltme).", "Cmd_TopluKaydet", "Dikkat: Geri alınamaz, önce yedek alın."),
                    new CmdDef("Klasör", "Aktif dokümanın (veya seçili bileşenin) klasörünü açar.", "Cmd_KlasorAc", ""),
                    new CmdDef("Ayarlar", "Çıktı klasörleri, DXF seçenekleri, ribbon görünümü ve diğer ayarlar.", "Cmd_Ayarlar", ""),
                    new CmdDef("Hakkında", "KolayExpert sürüm ve komut bilgisi.", "Cmd_Hakkinda", ""),
                }
            },
        };

        // ------------------------------------------------------------------
        //  ISwAddin
        // ------------------------------------------------------------------
        // DLL belleğe yüklendiği an (SolidWorks nesneyi oluşturduğunda) günlüğe yaz
        static SwAddin()
        {
            Log.Write("---- KolayExpert DLL yüklendi (v" + typeof(SwAddin).Assembly.GetName().Version + ")");
        }

        public SwAddin()
        {
            Log.Write("SwAddin nesnesi oluşturuldu");
        }

        public bool ConnectToSW(object ThisSW, int Cookie)
        {
            Log.Write("ConnectToSW çağrıldı");
            try { return Connect(ThisSW, Cookie); }
            catch (Exception ex)
            {
                Log.Write("ConnectToSW HATA: " + ex);
                MessageBox.Show("KolayExpert yüklenemedi:\r\n\r\n" + ex.Message + "\r\n\r\nAyrıntılar: " + Log.FilePath,
                    AddinTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return true;
            }
        }

        private bool Connect(object ThisSW, int Cookie)
        {
            _swApp = (SldWorks)ThisSW;
            _cookie = Cookie;
            Sw.App = _swApp;
            _swApp.SetAddinCallbackInfo2(0, this, _cookie);

            try { Application.EnableVisualStyles(); } catch { }

            Log.Write("KolayExpert v" + typeof(SwAddin).Assembly.GetName().Version + " yükleniyor");
            Log.Write("DLL: " + typeof(SwAddin).Assembly.Location);
            try { Log.Write("SolidWorks: " + _swApp.RevisionNumber()); } catch { }

            try
            {
                _cmdMgr = _swApp.GetCommandManager(_cookie);
                if (_cmdMgr == null) throw new Exception("GetCommandManager null döndü");
                AddCommandManager();
                Log.Write("Ribbon ve menüler oluşturuldu");
            }
            catch (Exception ex)
            {
                Log.Write("HATA: " + ex);
                MessageBox.Show("KolayExpert menüleri oluşturulamadı:\r\n\r\n" + ex.Message +
                                "\r\n\r\nAyrıntılar: " + Log.FilePath, AddinTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            return true;
        }

        public bool DisconnectFromSW()
        {
            try { RemoveCommandManager(); } catch { }
            if (_cmdMgr != null) Marshal.ReleaseComObject(_cmdMgr);
            _cmdMgr = null;
            Sw.App = null;
            if (_swApp != null) Marshal.ReleaseComObject(_swApp);
            _swApp = null;
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            return true;
        }

        // ------------------------------------------------------------------
        //  Ribbon / Command Manager
        // ------------------------------------------------------------------
        private void AddCommandManager()
        {
            string iconDir = Path.Combine(Path.GetDirectoryName(typeof(SwAddin).Assembly.Location), "Icons");
            int[] sizes = { 20, 32, 40, 64, 96, 128 };
            int menuToolbar = (int)swCommandItemType_e.swMenuItem | (int)swCommandItemType_e.swToolbarItem;

            var allIds = new List<int[]>();

            // Önceki sürümlerin (eski ikonlu) komut gruplarını kaldır
            foreach (int old in OldGroupIds)
            {
                try { _cmdMgr.RemoveCommandGroup2(old, true); } catch { }
            }

            foreach (GroupDef g in Groups)
            {
                int err = 0;
                int gid = GroupIdBase + g.Id;
                CommandGroup cg = _cmdMgr.CreateCommandGroup2(gid, AddinTitle + " - " + g.Title, g.Title, g.Title, -1, true, ref err);
                Log.Write("Grup " + gid + " (" + g.Title + "): " + (cg == null ? "OLUŞTURULAMADI, hata kodu " + err : "tamam"));
                if (cg == null) continue;

                var strip = new string[sizes.Length];
                var main = new string[sizes.Length];
                for (int i = 0; i < sizes.Length; i++)
                {
                    strip[i] = Path.Combine(iconDir, g.IconKey + "_" + sizes[i] + ".png");
                    main[i] = Path.Combine(iconDir, "main_" + sizes[i] + ".png");
                }
                cg.IconList = strip;
                cg.MainIconList = main;

                var idx = new int[g.Cmds.Length];
                for (int i = 0; i < g.Cmds.Length; i++)
                {
                    CmdDef c = g.Cmds[i];
                    // SolidWorks ribbon düğmesinin altındaki yazı ToolTip parametresinden alınır: kısa ad verilir.
                    // Uzun açıklama + kullanım HintString'e gider (üzerine gelince açıklama olarak görünür).
                    idx[i] = cg.AddCommandItem2(c.Name, -1, c.Aciklama, c.Name, i, c.Callback, "", gid * 100 + i, menuToolbar);
                    if (idx[i] < 0) Log.Write("  komut eklenemedi: " + c.Name);
                }
                foreach (string f in strip) if (!File.Exists(f)) Log.Write("  ikon dosyası YOK: " + f);

                cg.HasToolbar = true;
                cg.HasMenu = true;
                bool act = cg.Activate();
                if (!act) Log.Write("  Activate başarısız");
                _groupIds.Add(gid);

                var ids = new List<int>();
                for (int i = 0; i < idx.Length; i++) if (idx[i] >= 0) ids.Add(cg.get_CommandID(idx[i]));
                allIds.Add(ids.ToArray());
            }

            int[] docTypes =
            {
                (int)swDocumentTypes_e.swDocPART,
                (int)swDocumentTypes_e.swDocASSEMBLY,
                (int)swDocumentTypes_e.swDocDRAWING
            };

            foreach (int dt in docTypes)
            {
                CommandTab tab = _cmdMgr.GetCommandTab(dt, AddinTitle);
                if (tab != null) { _cmdMgr.RemoveCommandTab(tab); }
                tab = _cmdMgr.AddCommandTab(dt, AddinTitle);
                Log.Write("Sekme (doküman tipi " + dt + "): " + (tab == null ? "OLUŞTURULAMADI" : "tamam"));
                if (tab == null) continue;

                foreach (int[] ids in allIds)
                {
                    CommandTabBox box = tab.AddCommandTabBox();
                    var textTypes = new int[ids.Length];
                    for (int i = 0; i < ids.Length; i++)
                        textTypes[i] = RibbonTextType();
                    box.AddCommands(ids, textTypes);
                }
            }
        }

        /// <summary>Ayardaki ribbon yazı moduna karşılık gelen SolidWorks değeri.</summary>
        private static int RibbonTextType()
        {
            string name;
            switch (Settings.Current.RibbonTextMode)
            {
                case RibbonLabelMode.Yok: name = "swCommandTabButton_NoText"; break;
                case RibbonLabelMode.Yaninda: name = "swCommandTabButton_TextHorizontal"; break;
                default: name = "swCommandTabButton_TextBelow"; break;
            }
            try { return (int)Enum.Parse(typeof(swCommandTabButtonTextDisplay_e), name); }
            catch { return (int)swCommandTabButtonTextDisplay_e.swCommandTabButton_TextBelow; }
        }

        private void RemoveCommandManager()
        {
            if (_cmdMgr == null) return;
            foreach (int id in _groupIds) _cmdMgr.RemoveCommandGroup2(id, true);
            _groupIds.Clear();
        }

        // ------------------------------------------------------------------
        //  Komut geri çağırımları (SolidWorks bu public metotları adıyla çağırır)
        // ------------------------------------------------------------------
        private static void Run(Action a)
        {
            try { a(); }
            catch (Exception ex)
            {
                MessageBox.Show(Ui.Owner, "Beklenmeyen hata:\r\n\r\n" + ex.Message + "\r\n\r\n" + ex.StackTrace,
                    AddinTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // Sac Metal
        public void Cmd_SacDxf()        { Run(SheetMetalCommands.ExportActiveFlatPattern); }
        public void Cmd_TopluDxf()      { Run(SheetMetalCommands.BatchFlatPatternDxf); }
        public void Cmd_SacRapor()      { Run(SheetMetalCommands.SheetMetalReport); }
        public void Cmd_KalinlikOzeti() { Run(SheetMetalCommands.ThicknessSummary); }
        public void Cmd_SacOzellik()    { Run(SheetMetalCommands.WriteSheetMetalProperties); }
        public void Cmd_DxfAdi()        { Run(SheetMetalCommands.DxfNameEditor); }

        // Dışa aktarım
        public void Cmd_Pdf()        { Run(ExportCommands.ExportPdf); }
        public void Cmd_Dwg()        { Run(ExportCommands.ExportDwg); }
        public void Cmd_Step()       { Run(ExportCommands.ExportStep); }
        public void Cmd_TopluCizim() { Run(ExportCommands.BatchDrawings); }
        public void Cmd_TopluStep()  { Run(ExportCommands.BatchStep); }
        public void Cmd_Topla()      { Run(ExportCommands.PackAndGoCollect); }

        // Özellikler
        public void Cmd_OzellikEditor() { Run(PropertyCommands.PropertyEditor); }
        public void Cmd_TopluOzellik()  { Run(PropertyCommands.BatchProperty); }
        public void Cmd_StdOzellik()    { Run(PropertyCommands.StandardProperties); }
        public void Cmd_StokOlcusu()    { Run(AnalizCommands.StockSize); }
        public void Cmd_EksikOzellik()  { Run(AnalizCommands.MissingProps); }

        // Kesim
        public void Cmd_ProfilKesim()   { Run(KesimCommands.ProfileCut); }
        public void Cmd_SacYerlesim()   { Run(KesimCommands.SheetNest); }

        // Montaj
        public void Cmd_Bom()     { Run(AssemblyCommands.BillOfMaterials); }
        public void Cmd_Renk()    { Run(AssemblyCommands.RandomColors); }
        public void Cmd_RenkSil() { Run(AssemblyCommands.RemoveColors); }
        public void Cmd_Goster()  { Run(AssemblyCommands.ShowAll); }
        public void Cmd_Kutle()   { Run(AssemblyCommands.MassReport); }
        public void Cmd_CizimAc() { Run(AssemblyCommands.OpenDrawing); }
        public void Cmd_RenkKatalog() { Run(AssemblyCommands.ColorCatalog); }
        public void Cmd_NeredeKullaniliyor() { Run(AnalizCommands.WhereUsed); }
        public void Cmd_Maliyet() { Run(delegate { new KolayMaliyet.AnaForm(_swApp).Show(Ui.Owner); }); }

        // Teknik resim
        public void Cmd_QrEkle()  { Run(DrawingCommands.AddQr); }
        public void Cmd_TopluQr() { Run(DrawingCommands.BatchQr); }

        // Araçlar
        public void Cmd_TopluKaydet() { Run(ToolCommands.BatchResave); }
        public void Cmd_KlasorAc()    { Run(ToolCommands.OpenFolder); }
        public void Cmd_Ayarlar()     { Run(ToolCommands.ShowSettings); }
        public void Cmd_Hakkinda()    { Run(ToolCommands.About); }

        // ------------------------------------------------------------------
        //  COM kayıt (RegAsm /codebase çalıştırıldığında)
        // ------------------------------------------------------------------
        [ComRegisterFunction]
        public static void RegisterFunction(Type t)
        {
            string guid = "{" + t.GUID.ToString() + "}";
            using (RegistryKey hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            using (RegistryKey key = hklm.CreateSubKey(@"SOFTWARE\SolidWorks\Addins\" + guid))
            {
                key.SetValue(null, 1);
                key.SetValue("Description", AddinDescription);
                key.SetValue("Title", AddinTitle);
            }
            using (RegistryKey hkcu = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64))
            using (RegistryKey key = hkcu.CreateSubKey(@"Software\SolidWorks\AddInsStartup\" + guid))
            {
                key.SetValue(null, 1);
            }
        }

        [ComUnregisterFunction]
        public static void UnregisterFunction(Type t)
        {
            string guid = "{" + t.GUID.ToString() + "}";
            try
            {
                using (RegistryKey hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                    hklm.DeleteSubKey(@"SOFTWARE\SolidWorks\Addins\" + guid, false);
                using (RegistryKey hkcu = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64))
                    hkcu.DeleteSubKey(@"Software\SolidWorks\AddInsStartup\" + guid, false);
            }
            catch { }
        }
    }
}
