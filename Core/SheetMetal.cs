using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace KolayExpert.Core
{
    /// <summary>Bir sac metal parçanın okunan bilgileri.</summary>
    public class SheetInfo
    {
        public bool IsSheetMetal;
        public double ThicknessMm = double.NaN;
        public string Material = "";
        public double FlatLengthMm = double.NaN;
        public double FlatWidthMm = double.NaN;
        public bool FlatSizeApprox;
        public int Bends;
        public double CutOuterMm = double.NaN;
        public double CutInnerMm = double.NaN;
        public double MassKg;
        public string Description = "";

        public double FlatAreaM2
        {
            get
            {
                if (double.IsNaN(FlatLengthMm) || double.IsNaN(FlatWidthMm)) return double.NaN;
                return FlatLengthMm * FlatWidthMm / 1e6;
            }
        }

        public double CutTotalMm
        {
            get
            {
                double a = double.IsNaN(CutOuterMm) ? 0 : CutOuterMm;
                double b = double.IsNaN(CutInnerMm) ? 0 : CutInnerMm;
                return (double.IsNaN(CutOuterMm) && double.IsNaN(CutInnerMm)) ? double.NaN : a + b;
            }
        }
    }

    public static class SheetMetal
    {
        /// <summary>Parçada sac metal özelliği var mı?</summary>
        public static bool IsSheetMetal(ModelDoc2 m)
        {
            if (!Sw.IsPart(m)) return false;
            return Sw.Features(m).Any(f => f.GetTypeName2() == "SheetMetal");
        }

        /// <summary>
        /// Sac bilgilerini toplar. Model istenen konfigürasyona geçirilir ve sonra geri alınır.
        /// </summary>
        public static SheetInfo Read(ModelDoc2 m, string config)
        {
            var info = new SheetInfo();
            if (!IsSheetMetal(m)) return info;
            info.IsSheetMetal = true;

            Sw.WithConfig(m, config, delegate
            {
                string cfg = Sw.ActiveConfigName(m);
                info.Material = Sw.Material(m, cfg);
                info.MassKg = Sw.MassKg(m);
                info.Description = Sw.Description(m, cfg);

                // 1) Kalınlık: sac metal özelliğinden
                Feature smFeat = Sw.FindFeatureByType(m, "SheetMetal");
                if (smFeat != null)
                {
                    try
                    {
                        var data = smFeat.GetDefinition() as SheetMetalFeatureData;
                        if (data != null) info.ThicknessMm = data.Thickness * 1000.0;
                    }
                    catch { }
                }

                // 2) Kesim listesi özellikleri (kalınlık, sınırlayıcı kutu, kesim boyu, büküm)
                ReadCutList(m, info);

                // 3) Büküm sayısı yoksa açınım alt özelliklerinden say
                if (info.Bends == 0)
                {
                    Feature fp = Sw.FindFeatureByType(m, "FlatPattern");
                    if (fp != null)
                        info.Bends = Sw.SubFeatures(fp).Count(f => f.GetTypeName2() == "UiBend");
                }

                // 4) Açınım ölçüsü bulunamadıysa açınımı açıp gövde kutusundan yaklaşık hesapla
                if (double.IsNaN(info.FlatLengthMm) || double.IsNaN(info.FlatWidthMm))
                    ReadFlatBox(m, info);
            });

            return info;
        }

        private static void ReadCutList(ModelDoc2 m, SheetInfo info)
        {
            double k = Sw.LengthUnitToMm(m);

            foreach (Feature f in Sw.Features(m))
            {
                if (f.GetTypeName2() != "SolidBodyFolder") continue;
                try
                {
                    var bf = f.GetSpecificFeature2() as BodyFolder;
                    if (bf != null) bf.UpdateCutList();
                }
                catch { }

                foreach (Feature sub in Sw.SubFeatures(f))
                {
                    if (sub.GetTypeName2() != "CutListFolder") continue;
                    CustomPropertyManager cpm = sub.CustomPropertyManager;
                    if (cpm == null) continue;

                    object namesObj = cpm.GetNames();
                    if (namesObj == null) continue;
                    string[] names = ((object[])namesObj).Select(x => x.ToString()).ToArray();

                    Func<Func<string, bool>, double> find = pred =>
                    {
                        foreach (string n in names)
                        {
                            if (!pred(n.ToLowerInvariant())) continue;
                            string val, res; bool wr;
                            cpm.Get5(n, false, out val, out res, out wr);
                            double d = Sw.ParseNumber(res);
                            if (!double.IsNaN(d)) return d;
                        }
                        return double.NaN;
                    };

                    // İngilizce ve Türkçe SolidWorks adlarını birlikte yakala
                    double thk = find(n => n.Contains("thickness") || n.Contains("kalınl") || n.Contains("kalinl"));
                    double bl = find(n => (n.Contains("bounding") || n.Contains("sınırlayıcı") || n.Contains("sinirlayici") || n.Contains("kutu"))
                                          && (n.Contains("length") || n.Contains("uzunluk")));
                    double bw = find(n => (n.Contains("bounding") || n.Contains("sınırlayıcı") || n.Contains("sinirlayici") || n.Contains("kutu"))
                                          && (n.Contains("width") || n.Contains("genişlik") || n.Contains("genislik")));
                    double co = find(n => (n.Contains("cutting") || n.Contains("kesme") || n.Contains("kesim"))
                                          && (n.Contains("outer") || n.Contains("dış") || n.Contains("dis")));
                    double ci = find(n => (n.Contains("cutting") || n.Contains("kesme") || n.Contains("kesim"))
                                          && (n.Contains("inner") || n.Contains("iç") || n.EndsWith("-ic") || n.EndsWith(" ic")));
                    double bends = find(n => n == "bends" || n.StartsWith("büküm") || n.StartsWith("bukum"));

                    // Sac olmayan kesim listesi klasörlerini atla
                    if (double.IsNaN(thk) && double.IsNaN(bl)) continue;

                    if (!double.IsNaN(thk)) info.ThicknessMm = thk * k;
                    if (!double.IsNaN(bl)) info.FlatLengthMm = bl * k;
                    if (!double.IsNaN(bw)) info.FlatWidthMm = bw * k;
                    if (!double.IsNaN(co)) info.CutOuterMm = co * k;
                    if (!double.IsNaN(ci)) info.CutInnerMm = ci * k;
                    if (!double.IsNaN(bends)) info.Bends = (int)Math.Round(bends);
                    return; // ilk sac kesim listesi yeterli
                }
            }
        }

        private static void ReadFlatBox(ModelDoc2 m, SheetInfo info)
        {
            Feature fp = Sw.FindFeatureByType(m, "FlatPattern");
            if (fp == null) return;
            bool wasSuppressed = fp.IsSuppressed();
            try
            {
                if (wasSuppressed)
                {
                    fp.SetSuppression2((int)swFeatureSuppressionAction_e.swUnSuppressFeature,
                        (int)swInConfigurationOpts_e.swThisConfiguration, null);
                    m.EditRebuild3();
                }

                var part = (PartDoc)m;
                object[] bodies = part.GetBodies2((int)swBodyType_e.swSolidBody, true) as object[];
                if (bodies == null || bodies.Length == 0) return;
                var box = ((Body2)bodies[0]).GetBodyBox() as double[];
                if (box == null || box.Length < 6) return;

                var d = new[]
                {
                    Math.Abs(box[3] - box[0]) * 1000.0,
                    Math.Abs(box[4] - box[1]) * 1000.0,
                    Math.Abs(box[5] - box[2]) * 1000.0
                }.OrderByDescending(x => x).ToArray();

                info.FlatLengthMm = d[0];
                info.FlatWidthMm = d[1];
                info.FlatSizeApprox = true;
            }
            catch { }
            finally
            {
                if (wasSuppressed)
                {
                    fp.SetSuppression2((int)swFeatureSuppressionAction_e.swSuppressFeature,
                        (int)swInConfigurationOpts_e.swThisConfiguration, null);
                    m.EditRebuild3();
                }
            }
        }

        // ------------------------------------------------------------------
        //  DXF
        // ------------------------------------------------------------------
        /// <summary>Şablona göre DXF dosya adı üretir.</summary>
        public static string BuildDxfName(CompInfo ci, SheetInfo si, bool forceConfig = false)
        {
            Settings st = Settings.Current;
            string t = st.DxfNameTemplate;
            if (string.IsNullOrWhiteSpace(t)) t = "{AD}";
            string sep = string.IsNullOrEmpty(st.DxfNameSeparator) ? "_" : st.DxfNameSeparator;
            // Birden çok konfigürasyon aktarılıyorsa dosyalar üst üste yazılmasın
            if (forceConfig && t.IndexOf("{KONF}", StringComparison.Ordinal) < 0) t += sep + "{KONF}";

            string name = t
                .Replace("{AD}", ci.FileName)
                .Replace("{KONF}", ci.Config ?? "")
                .Replace("{KALINLIK}", Sw.Num(si.ThicknessMm))
                .Replace("{MALZEME}", si.Material ?? "")
                .Replace("{ADET}", ci.Qty.ToString())
                .Replace("{TANIM}", si.Description ?? "");
            name = Fields.ExpandProps(name, ci.Model, ci.Config);

            // Boş alanlardan kalan ardışık ayırıcıları temizle
            if (sep.Trim().Length > 0)
            {
                string dbl = sep + sep;
                while (name.Contains(dbl)) name = name.Replace(dbl, sep);
                name = name.Trim().Trim(sep.ToCharArray());
            }
            name = name.Trim();
            if (name.Length == 0) name = ci.FileName;
            return Sw.SafeFileName(name) + (st.FlatFormat == CadFormat.DWG ? ".dwg" : ".dxf");
        }

        public static string ThicknessFolderName(SheetInfo si)
        {
            string mat = string.IsNullOrEmpty(si.Material) ? "MalzemeYok" : si.Material;
            return Sw.SafeFileName(Sw.Num(si.ThicknessMm) + "mm_" + mat);
        }

        /// <summary>
        /// Açınımı DXF'e aktarır.
        /// - Parça, elle "DXF/DWG'ye aktar" yapılmış gibi kısa süreliğine aktif edilir (büküm çizgileri
        ///   ancak bu şekilde güvenilir çıkıyor), dışa aktarımdan hemen sonra penceresi kapatılır.
        ///   Montajın bellekteki parçası kapanmaz, yalnızca açılan pencere kapanır → RAM şişmez.
        /// - Açınımdaki "Büküm Çizgileri" eskizi gizliyse geçici olarak gösterilir, sonra eski haline döner.
        /// </summary>
        /// <summary>Son açınım aktarımının teşhis raporu (hangi yöntem, kaç büküm çizgisi, hatalar).</summary>
        public static string LastDiag { get; private set; }
        private static System.Text.StringBuilder _diag = new System.Text.StringBuilder();
        private static void D(string line) { _diag.AppendLine(line); }

        public static bool ExportFlatDxf(ModelDoc2 m, string config, string outPath)
        {
            _diag = new System.Text.StringBuilder();
            try { return ExportFlatDxfCore(m, config, outPath); }
            finally { LastDiag = _diag.ToString(); }
        }

        private static bool ExportFlatDxfCore(ModelDoc2 m, string config, string outPath)
        {
            if (!(m is PartDoc)) return false;
            Settings s = Settings.Current;
            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            if (File.Exists(outPath)) { try { File.Delete(outPath); } catch { } }

            int partBends = 0;
            Feature fp = Sw.FindFeatureByType(m, "FlatPattern");
            if (fp != null) partBends = Sw.SubFeatures(fp).Count(f => f.GetTypeName2() == "UiBend");
            D("KolayExpert sürüm : " + typeof(SheetMetal).Assembly.GetName().Version);
            D("Parça             : " + Path.GetFileName(m.GetPathName()) + "  [" + config + "]");
            D("Açınımdaki büküm  : " + partBends + (fp == null ? "  (Flat-Pattern özelliği bulunamadı!)" : ""));
            D("Ayar büküm çizgisi: " + (s.DxfBendLines ? "AÇIK" : "KAPALI  ← Ayarlar'dan açın!") + "   Yöntem ayarı: " + (s.DxfViaDrawing ? "çizim üzerinden" : "doğrudan"));

            bool ok = false;
            if (s.DxfViaDrawing)
            {
                try { ok = ExportViaDrawing(m, config, outPath); }
                catch (Exception ex) { D("Çizim yöntemi HATA: " + ex.Message); ok = false; }
                if (ok) D("Kullanılan yöntem : ÇİZİM ÜZERİNDEN");
                else D("Çizim yöntemi başarısız → doğrudan yönteme geçiliyor");
            }
            if (!ok)
            {
                ok = ExportDirect(m, config, outPath);
                D("Kullanılan yöntem : DOĞRUDAN (ExportToDWG2) → " + (ok ? "başarılı" : "BAŞARISIZ"));
            }
            if (ok && (s.DxfBendGreen || s.DxfCleanViews) && outPath.EndsWith(".dxf", StringComparison.OrdinalIgnoreCase))
            {
                try { D("DXF düzenleme     : " + DxfTemizle.Uygula(outPath, s.DxfBendGreen, s.DxfCleanViews, s.DxfViewGapMm, double.NaN).Ozet()); }
                catch (Exception ex) { D("DXF düzenleme HATA: " + ex.Message); }
            }
            if (ok) DescribeDxf(outPath);
            return ok;
        }

        /// <summary>DXF içindeki katman ve çizgi tiplerini sayar (büküm çizgisi var mı anlamak için).</summary>
        private static void DescribeDxf(string path)
        {
            if (!path.EndsWith(".dxf", StringComparison.OrdinalIgnoreCase)) return;
            try
            {
                string[] lines = File.ReadAllLines(path);
                var layers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                var ltypes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                bool inEntities = false;
                for (int i = 0; i + 1 < lines.Length; i += 2)
                {
                    string code = lines[i].Trim(), val = lines[i + 1].Trim();
                    if (code == "2" && val == "ENTITIES") inEntities = true;
                    if (code == "0" && val == "ENDSEC") inEntities = false;
                    if (!inEntities) continue;
                    if (code == "8") { int c; layers.TryGetValue(val, out c); layers[val] = c + 1; }
                    if (code == "6") { int c; ltypes.TryGetValue(val, out c); ltypes[val] = c + 1; }
                }
                D("DXF katmanları    : " + string.Join(", ", layers.Select(k => k.Key + "(" + k.Value + ")")));
                D("DXF çizgi tipleri : " + (ltypes.Count == 0 ? "(hepsi düz)" : string.Join(", ", ltypes.Select(k => k.Key + "(" + k.Value + ")"))));
            }
            catch (Exception ex) { D("DXF okunamadı: " + ex.Message); }
        }

        // ------------------------------------------------------------------
        //  Yöntem 1: Geçici çizim üzerinden (büküm çizgileri + ek görünüşler)
        // ------------------------------------------------------------------
        private static readonly string[] IsoNames = { "*Isometric", "*İzometrik", "*Izometrik" };
        private static readonly string[] RightNames = { "*Right", "*Sağdan", "*Sagdan", "*Sağ" };
        private static readonly string[] TopNames = { "*Top", "*Üstten", "*Ustten", "*Üst" };

        private static bool ExportViaDrawing(ModelDoc2 m, string config, string outPath)
        {
            Settings s = Settings.Current;
            string tpl = Sw.App.GetUserPreferenceStringValue((int)swUserPreferenceStringValue_e.swDefaultTemplateDrawing);
            D("Çizim şablonu     : " + (string.IsNullOrEmpty(tpl) ? "(TANIMLI DEĞİL)" : tpl + (File.Exists(tpl) ? "" : "  (DOSYA YOK!)")));
            if (string.IsNullOrEmpty(tpl) || !File.Exists(tpl)) return false;

            // Kağıt boyutu: parçanın en büyük ölçüsüne göre (her şey 1:1 sığsın)
            double maxDim = 1.0;
            Sw.WithConfig(m, config, delegate
            {
                var box = ((PartDoc)m).GetPartBox(true) as double[];
                if (box != null && box.Length >= 6)
                    maxDim = new[] { Math.Abs(box[3] - box[0]), Math.Abs(box[4] - box[1]), Math.Abs(box[5] - box[2]) }.Max();
            });
            double gap = Math.Max(0.01, s.DxfViewGapMm / 1000.0);
            double flatGuess = maxDim * 2.5;                     // açınım katlı halden büyük olabilir
            double sheetW = flatGuess + 3 * maxDim * 1.8 + 6 * gap + 0.5;
            double sheetH = Math.Max(flatGuess, maxDim * 1.8) + 2 * gap + 0.5;

            var d = Sw.App.NewDocument(tpl, (int)swDwgPaperSizes_e.swDwgPapersUserDefined, sheetW, sheetH) as ModelDoc2;
            if (d == null) { D("Geçici çizim oluşturulamadı (NewDocument)"); return false; }
            var drw = (DrawingDoc)d;

            // Parçadaki gizli büküm çizgisi eskizlerini göster (görünüşe gizli gelmesin)
            List<Feature> shownSketches = s.DxfBendLines ? ShowBendLineSketches(m) : new List<Feature>();
            if (shownSketches.Count > 0) D("Parçada gizli büküm eskizi gösterildi: " + shownSketches.Count);

            int oldMulti = Sw.App.GetUserPreferenceIntegerValue((int)swUserPreferenceIntegerValue_e.swDxfMultiSheetOption);
            bool oldMap = Sw.App.GetUserPreferenceToggle((int)swUserPreferenceToggle_e.swDXFDontShowMap);
            // "Yeni çizim görünüşlerini otomatik ölçekle" seçeneği küçük parçaları 2:1, 5:1 gibi büyütüyor → geçici olarak kapat
            bool? oldAutoScale = GetAppToggle("swAutomaticScaling3ViewDrawings");
            SetAppToggle("swAutomaticScaling3ViewDrawings", false);
            try
            {
                // Antet / sayfa formatı olmayan, 1:1 ölçekli boş sayfa
                var sheet = drw.GetCurrentSheet() as Sheet;
                string sheetName = sheet != null ? sheet.GetName() : "Sheet1";
                drw.SetupSheet5(sheetName, (int)swDwgPaperSizes_e.swDwgPapersUserDefined, (int)swDwgTemplates_e.swDwgTemplateNone,
                    1, 1, true, "", sheetW, sheetH, "Default", true);

                // Görünüş oluşturulurken otomatik merkez işareti / eksen çizgisi eklenmesin (lazer dosyasını kirletir)
                foreach (string n in new[] { "swDetailingAutoInsertCenterMarksForHoles", "swDetailingAutoInsertCenterMarksForSlots",
                                             "swDetailingAutoInsertCenterMarksForFillets", "swDetailingAutoInsertCenterLines",
                                             "swDetailingAutoInsertDowelSymbols" })
                    SetDocToggle(d, n, false);

                // Çizimde "Eskizleri göster" kapalıysa büküm çizgileri (eskiz oldukları için) görünmez
                SetDocToggle(d, "swDisplaySketches", true);
                SetDocToggle(d, "swViewDisplayHideAllTypes", false);

                string modelPath = m.GetPathName();

                // 1) Açınım görünüşü – büküm çizgileri AÇIK
                View flat = drw.CreateFlatPatternViewFromModelView3(modelPath, config ?? "", sheetW * 0.2, sheetH * 0.5, 0,
                    !s.DxfBendLines, false);
                if (flat == null) { D("Açınım görünüşü oluşturulamadı (CreateFlatPatternViewFromModelView3)"); return false; }
                try { flat.ShowSheetMetalBendNotes = s.DxfBendNotes; } catch { }
                ForceFullScale(flat);
                try { D("Görünüşteki büküm çizgisi: " + flat.GetBendLineCount()); } catch (Exception ex) { D("GetBendLineCount hata: " + ex.Message); }

                // 2) Ek görünüşler
                var extra = new List<View>();
                if (s.DxfAddTop) AddModelView(drw, m, config, TopNames, extra);
                if (s.DxfAddRight) AddModelView(drw, m, config, RightNames, extra);
                if (s.DxfAddIsometric) AddModelView(drw, m, config, IsoNames, extra);
                D("Eklenen görünüş   : " + extra.Count + " (üstten/sağdan/izometrik)");

                // Tüm görünüşler kesin 1:1 (sayfa ölçeğine bağlı kalmasın)
                foreach (View v in extra) ForceFullScale(v);
                // Ek görünüşler sade: gizli çizgiler kaldırılmış, teğet kenarlar (büküm başlangıç/bitiş çizgileri) gizli
                if (s.DxfCleanViews) foreach (View v in extra) SadeGorunus(v);
                d.EditRebuild3();
                try { D("Ölçekler          : açınım " + Sw.Num(flat.ScaleDecimal, 3) + string.Concat(extra.Select(v => ", " + Sw.Num(v.ScaleDecimal, 3)))); } catch { }

                // 3) Yerleşim: açınım solda, diğerleri sağa doğru sıralı, dikey ortalı
                double[] fo = flat.GetOutline() as double[];
                if (fo != null && fo.Length >= 4)
                {
                    double cy = (fo[1] + fo[3]) / 2.0;
                    double x = fo[2] + gap;
                    foreach (View v in extra)
                    {
                        double[] o = v.GetOutline() as double[];
                        if (o == null || o.Length < 4) continue;
                        double w = o[2] - o[0];
                        MoveViewCenter(v, o, x + w / 2.0, cy);
                        x += w + gap;
                    }
                }
                d.ForceRebuild3(false);

                Sw.App.SetUserPreferenceIntegerValue((int)swUserPreferenceIntegerValue_e.swDxfMultiSheetOption, (int)swDxfMultisheet_e.swDxfActiveSheetOnly);
                Sw.App.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swDXFDontShowMap, true);
                bool saved = Sw.SaveAs(d, outPath, null) && File.Exists(outPath);
                if (!saved) D("Çizim DXF/DWG olarak kaydedilemedi");
                return saved;
            }
            finally
            {
                HideSketches(m, shownSketches);
                Sw.App.SetUserPreferenceIntegerValue((int)swUserPreferenceIntegerValue_e.swDxfMultiSheetOption, oldMulti);
                Sw.App.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swDXFDontShowMap, oldMap);
                if (oldAutoScale.HasValue) SetAppToggle("swAutomaticScaling3ViewDrawings", oldAutoScale.Value);
                try { Sw.App.CloseDoc(d.GetTitle()); } catch { }   // geçici çizim kaydedilmeden kapanır
            }
        }

        private static void AddModelView(DrawingDoc drw, ModelDoc2 m, string config, string[] candidates, List<View> list)
        {
            // Önce modelin kendi görünüş adlarında ara (Türkçe/İngilizce SolidWorks farkı için)
            var names = new List<string>();
            try
            {
                object o = m.GetModelViewNames();
                if (o != null)
                {
                    var modelNames = ((object[])o).Select(x => x.ToString()).ToList();
                    foreach (string c in candidates)
                        names.AddRange(modelNames.Where(n => string.Equals(n, c, StringComparison.CurrentCultureIgnoreCase)));
                }
            }
            catch { }
            names.AddRange(candidates);

            foreach (string n in names.Distinct())
            {
                View v = null;
                try { v = drw.CreateDrawViewFromModelView3(m.GetPathName(), n, 0.1, 0.1, 0); } catch { }
                if (v == null) continue;
                try { if (!string.IsNullOrEmpty(config)) v.ReferencedConfiguration = config; } catch { }
                list.Add(v);
                return;
            }
        }

        /// <summary>Görünüşü "gizli çizgiler kaldırılmış" moda alır ve teğet kenarları gizler (sürüm farkı için geç bağlama).</summary>
        private static void SadeGorunus(View v)
        {
            if (v == null) return;
            Type t = typeof(swUserPreferenceToggle_e).Assembly.GetType("SolidWorks.Interop.swconst.swDisplayMode_e");
            int hlr = EnumDegeri(t, "swHIDDEN", 2);
            try { v.GetType().InvokeMember("SetDisplayMode3", System.Reflection.BindingFlags.InvokeMethod, null, v, new object[] { false, hlr, false, true }); }
            catch (Exception ex) { D("Görünüş modu ayarlanamadı: " + ex.Message); }
            Type te = typeof(swUserPreferenceToggle_e).Assembly.GetType("SolidWorks.Interop.swconst.swDisplayTangentEdges_e");
            int gizli = EnumDegeri(te, "swTangentEdgesHidden", -1);
            if (gizli < 0) { D("Teğet kenar ayarı bu sürümde bulunamadı"); return; }
            try { v.GetType().InvokeMember("SetDisplayTangentEdges2", System.Reflection.BindingFlags.InvokeMethod, null, v, new object[] { gizli }); }
            catch (Exception ex) { D("Teğet kenarlar gizlenemedi: " + ex.Message); }
        }

        private static int EnumDegeri(Type t, string ad, int varsayilan)
        {
            try { if (t != null) return (int)Enum.Parse(t, ad); } catch { }
            return varsayilan;
        }

        /// <summary>Görünüşü sayfa ölçeğinden ayırıp kesin 1:1 yapar.</summary>
        private static void ForceFullScale(View v)
        {
            if (v == null) return;
            try { v.UseSheetScale = 0; } catch { }
            try { v.ScaleRatio = new double[] { 1.0, 1.0 }; } catch { }
            try { if (Math.Abs(v.ScaleDecimal - 1.0) > 1e-9) v.ScaleDecimal = 1.0; } catch { }
        }

        /// <summary>Sürüme göre adı değişebilecek sistem seçeneklerini güvenle okur/yazar.</summary>
        private static bool? GetAppToggle(string enumName)
        {
            try { return Sw.App.GetUserPreferenceToggle((int)Enum.Parse(typeof(swUserPreferenceToggle_e), enumName)); }
            catch { return null; }
        }

        private static void SetAppToggle(string enumName, bool value)
        {
            try { Sw.App.SetUserPreferenceToggle((int)Enum.Parse(typeof(swUserPreferenceToggle_e), enumName), value); }
            catch { }
        }

        private static void MoveViewCenter(View v, double[] outline, double cx, double cy)
        {
            var pos = v.Position as double[];
            if (pos == null || pos.Length < 2) return;
            double ox = (outline[0] + outline[2]) / 2.0, oy = (outline[1] + outline[3]) / 2.0;
            v.Position = new[] { pos[0] + (cx - ox), pos[1] + (cy - oy) };
        }

        /// <summary>Enum adı sürüme göre değişebilecek doküman ayarlarını güvenle uygular.</summary>
        private static void SetDocToggle(ModelDoc2 d, string enumName, bool value)
        {
            try
            {
                object e = Enum.Parse(typeof(swUserPreferenceToggle_e), enumName);
                d.Extension.SetUserPreferenceToggle((int)e, (int)swUserPreferenceOption_e.swDetailingNoOptionSpecified, value);
            }
            catch { }
        }

        // ------------------------------------------------------------------
        //  Yöntem 2: Doğrudan parçadan (yedek yöntem)
        // ------------------------------------------------------------------
        private static bool ExportDirect(ModelDoc2 m, string config, string outPath)
        {
            var part = (PartDoc)m;
            Settings s = Settings.Current;
            int opts = s.DxfOptionsMask();

            bool hadWindow = false;
            try { hadWindow = m.Visible; } catch { }

            bool ok = false;
            try
            {
                Sw.Activate(m);
                Sw.WithConfig(m, config, delegate
                {
                    List<Feature> shown = s.DxfBendLines ? ShowBendLineSketches(m) : new List<Feature>();
                    try
                    {
                        ok = part.ExportToDWG2(outPath, m.GetPathName(),
                            (int)swExportToDWG_e.swExportToDWG_ExportSheetMetal, true, null, false, false, opts, null);
                    }
                    finally { HideSketches(m, shown); }
                });
            }
            finally
            {
                if (!hadWindow) { try { Sw.App.CloseDoc(m.GetTitle()); } catch { } }
            }
            return ok && File.Exists(outPath);
        }

        private static bool IsBoundingBoxSketch(string name)
        {
            string n = (name ?? "").ToLowerInvariant();
            return n.Contains("bound") || n.Contains("sınır") || n.Contains("sinir") || n.Contains("kutu");
        }

        /// <summary>
        /// Açınım (Flat-Pattern) altındaki gizli büküm çizgisi eskizlerini gösterir.
        /// SolidWorks gizli büküm çizgisi eskizini DXF'e yazmaz.
        /// Gösterilen (önceden gizli olan) eskizleri döndürür.
        /// </summary>
        private static List<Feature> ShowBendLineSketches(ModelDoc2 m)
        {
            var shown = new List<Feature>();
            foreach (Feature fp in Sw.Features(m).Where(f => f.GetTypeName2() == "FlatPattern"))
            {
                foreach (Feature sub in Sw.SubFeatures(fp))
                {
                    if (sub.GetTypeName2() != "ProfileFeature" || IsBoundingBoxSketch(sub.Name)) continue;
                    try
                    {
                        if (sub.Visible == (int)swVisibilityState_e.swVisibilityStateShown) continue;
                        m.ClearSelection2(true);
                        if (sub.Select2(false, -1)) { m.UnblankSketch(); shown.Add(sub); }
                    }
                    catch { }
                }
            }
            m.ClearSelection2(true);
            return shown;
        }

        private static void HideSketches(ModelDoc2 m, List<Feature> sketches)
        {
            foreach (Feature f in sketches)
            {
                try
                {
                    m.ClearSelection2(true);
                    if (f.Select2(false, -1)) m.BlankSketch();
                }
                catch { }
            }
            m.ClearSelection2(true);
        }
    }
}
