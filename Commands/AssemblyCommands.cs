using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;
using KolayExpert.Core;

namespace KolayExpert.Commands
{
    public static class AssemblyCommands
    {
        // ------------------------------------------------------------------
        //  Malzeme listesi (BOM)
        // ------------------------------------------------------------------
        private static readonly FieldItem[] BomBuiltins =
        {
            new FieldItem("NO", "Sıra No"),
            new FieldItem("RESIM", "Resim (yalnız Excel)"),
            new FieldItem("DOSYA", "Dosya Adı"),
            new FieldItem("KONF", "Konfigürasyon"),
            new FieldItem("TIP", "Tip (Parça/Montaj)"),
            new FieldItem("ADET", "Adet"),
            new FieldItem("TANIM", "Tanım"),
            new FieldItem("MALZEME", "Malzeme"),
            new FieldItem("KALINLIK", "Sac Kalınlık (mm)"),
            new FieldItem("ACINIM", "Açınım Boy x En (mm)"),
            new FieldItem("BIRIMKG", "Birim Ağırlık (kg)"),
            new FieldItem("TOPLAMKG", "Toplam Ağırlık (kg)"),
            new FieldItem("YOL", "Dosya Yolu"),
        };

        private static string BomHeader(string key)
        {
            if (Fields.IsProp(key)) return Fields.PropName(key);
            switch (key)
            {
                case "NO": return "No";
                case "RESIM": return "Resim";
                case "DOSYA": return "Dosya Adı";
                case "KONF": return "Konfigürasyon";
                case "TIP": return "Tip";
                case "ADET": return "Adet";
                case "TANIM": return "Tanım";
                case "MALZEME": return "Malzeme";
                case "KALINLIK": return "Kalınlık (mm)";
                case "ACINIM": return "Açınım (mm)";
                case "BIRIMKG": return "Birim Ağırlık (kg)";
                case "TOPLAMKG": return "Toplam Ağırlık (kg)";
                case "YOL": return "Dosya Yolu";
                default: return key;
            }
        }

        public static void BillOfMaterials()
        {
            ModelDoc2 m = Sw.Active;
            if (!Sw.IsAssembly(m)) { Ui.Warn("Bir montaj açın."); return; }
            if (!Sw.RequireSaved(m)) return;

            Settings s = Settings.Current;
            List<CompInfo> allComps = Sw.CollectComponents((AssemblyDoc)m, true);
            if (allComps.Count == 0) { Ui.Warn("Bileşen bulunamadı."); return; }
            List<string> props = Fields.CollectPropertyNames(allComps);

            List<string> keys;
            bool images, withAsm, excel;
            List<string> selected = s.BomFields != null && s.BomFields.Count > 0 ? s.BomFields : Settings.DefaultBomFields();
            using (var f = new FieldPickerForm("Malzeme Listesi Sütunları",
                "Listede olmasını istediğiniz sütunları işaretleyin ve sıralayın. Parçalardaki özel özellikler de listede ('Özellik: ...').",
                BomBuiltins, props, selected, k => string.Join("  |  ", k.Select(BomHeader))))
            {
                var cImg = new System.Windows.Forms.CheckBox { Text = "Parça resimlerini ekle (Excel, 'Resim' sütunu)", Checked = s.BomImages, Height = 22 };
                var cAsm = new System.Windows.Forms.CheckBox { Text = "Alt montajları da ayrı satır olarak listele", Checked = s.BomIncludeAssemblies, Height = 22 };
                var cXls = new System.Windows.Forms.CheckBox { Text = "Excel (.xlsx) olarak kaydet (kapalıysa CSV)", Checked = s.ReportFormat == ReportFormat.Excel, Height = 22 };
                f.AddOption(cImg); f.AddOption(cAsm); f.AddOption(cXls);
                if (f.ShowDialog(Ui.Owner) != System.Windows.Forms.DialogResult.OK) return;
                keys = f.SelectedKeys; images = cImg.Checked; withAsm = cAsm.Checked; excel = cXls.Checked;
            }
            s.BomFields = keys; s.BomImages = images; s.BomIncludeAssemblies = withAsm;
            s.ReportFormat = excel ? ReportFormat.Excel : ReportFormat.CSV;
            try { s.Save(); } catch { }

            List<CompInfo> comps = allComps.Where(c => withAsm || !c.IsAssembly).ToList();
            bool wantImg = excel && images && keys.Contains("RESIM");
            int imgCol = wantImg ? keys.IndexOf("RESIM") : -1;
            int imgSize = Math.Max(32, Math.Min(300, s.BomImageSizePx));

            var headers = keys.Select(BomHeader).ToList();
            var rows = new List<IList<string>>();
            var imgs = new Dictionary<int, byte[]>();
            double totalKg = 0;
            int totalQty = 0;
            string tmpDir = Path.Combine(Path.GetTempPath(), "KolayExpert_bom");
            Directory.CreateDirectory(tmpDir);

            using (var pf = new ProgressForm("Malzeme Listesi", comps.Count))
            {
                pf.Show(Ui.Owner);
                for (int i = 0; i < comps.Count; i++)
                {
                    if (pf.Cancelled) return;
                    CompInfo c = comps[i];
                    pf.Step(i, c.FileName);

                    var vals = new Dictionary<string, string>();
                    double mass = 0;
                    CompInfo cc = c;
                    Sw.WithConfig(c.Model, c.Config, delegate
                    {
                        if (keys.Contains("TANIM")) vals["TANIM"] = Sw.Description(cc.Model, cc.Config);
                        if (keys.Contains("MALZEME")) vals["MALZEME"] = Sw.Material(cc.Model, cc.Config);
                        if (keys.Contains("BIRIMKG") || keys.Contains("TOPLAMKG")) mass = Sw.MassKg(cc.Model);
                        else if (!cc.IsAssembly) mass = Sw.MassKg(cc.Model);
                        bool sheet = (keys.Contains("KALINLIK") || keys.Contains("ACINIM")) && SheetMetal.IsSheetMetal(cc.Model);
                        if (sheet)
                        {
                            if (keys.Contains("ACINIM"))
                            {
                                SheetInfo si = SheetMetal.Read(cc.Model, cc.Config);
                                vals["KALINLIK"] = Sw.Num(si.ThicknessMm);
                                vals["ACINIM"] = Sw.Num(si.FlatLengthMm, 1) + " x " + Sw.Num(si.FlatWidthMm, 1);
                            }
                            else
                            {
                                Feature smf = Sw.FindFeatureByType(cc.Model, "SheetMetal");
                                var data = smf == null ? null : smf.GetDefinition() as SheetMetalFeatureData;
                                if (data != null) vals["KALINLIK"] = Sw.Num(data.Thickness * 1000.0);
                            }
                        }
                        foreach (string k in keys.Where(Fields.IsProp))
                            vals[k] = Sw.GetPropAny(cc.Model, cc.Config, new[] { Fields.PropName(k) });
                    });

                    if (!c.IsAssembly) { totalKg += mass * c.Qty; totalQty += c.Qty; }
                    vals["NO"] = (rows.Count + 1).ToString();
                    vals["RESIM"] = "";
                    vals["DOSYA"] = c.FileName;
                    vals["KONF"] = c.Config;
                    vals["TIP"] = c.IsAssembly ? "Montaj" : "Parça";
                    vals["ADET"] = c.Qty.ToString();
                    vals["BIRIMKG"] = Sw.Num(mass, 3);
                    vals["TOPLAMKG"] = Sw.Num(mass * c.Qty, 3);
                    vals["YOL"] = c.Path;

                    rows.Add(keys.Select(k => { string v; return vals.TryGetValue(k, out v) ? v : ""; }).ToList());

                    if (wantImg)
                    {
                        byte[] png = PreviewPng(c.Path, c.Config, imgSize, tmpDir, rows.Count);
                        if (png != null) imgs[rows.Count - 1] = png;
                    }
                }
            }

            var footer = new List<string[]>
            {
                new[] { "Toplam parça adedi", totalQty.ToString() },
                new[] { "Toplam ağırlık (kg)", Sw.Num(totalKg, 2) },
                new[] { "Farklı bileşen sayısı", rows.Count.ToString() },
                new[] { "Kaynak", m.GetPathName() },
                new[] { "Tarih", DateTime.Now.ToString("dd.MM.yyyy HH:mm") },
            };

            string asmName = Path.GetFileNameWithoutExtension(m.GetPathName());
            string baseName = Path.Combine(Sw.OutputFolder(m.GetPathName(), "RAPOR"), asmName + "_BOM_" + DateTime.Now.ToString("yyyyMMdd_HHmm"));
            string file = Ui.WriteReport(baseName, asmName + " - Malzeme Listesi", headers, rows, footer, imgs, imgCol, imgSize);
            try { Directory.Delete(tmpDir, true); } catch { }
            Ui.AfterReport(file);
        }

        /// <summary>Dosyanın SolidWorks önizleme resmini kare PNG'ye çevirir (bulunamazsa null).</summary>
        private static byte[] PreviewPng(string path, string config, int size, string tmpDir, int n)
        {
            string bmp = Path.Combine(tmpDir, "p" + n + ".bmp");
            try
            {
                bool ok = false;
                try { ok = Sw.App.GetPreviewBitmapFile(path, config ?? "", bmp); } catch { }
                if (!ok || !File.Exists(bmp)) { try { ok = Sw.App.GetPreviewBitmapFile(path, "", bmp); } catch { } }
                if (!ok || !File.Exists(bmp)) return null;

                using (var src = System.Drawing.Image.FromFile(bmp))
                using (var dst = new System.Drawing.Bitmap(size, size))
                using (var g = System.Drawing.Graphics.FromImage(dst))
                {
                    g.Clear(System.Drawing.Color.White);
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    double k = Math.Min((double)size / src.Width, (double)size / src.Height);
                    int w = (int)(src.Width * k), h = (int)(src.Height * k);
                    g.DrawImage(src, (size - w) / 2, (size - h) / 2, w, h);
                    using (var ms = new MemoryStream())
                    {
                        dst.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                        return ms.ToArray();
                    }
                }
            }
            catch { return null; }
        }

        // ------------------------------------------------------------------
        //  Renk kataloğu
        // ------------------------------------------------------------------
        public static void ColorCatalog() { ColorCatalogForm.ShowSingle(); }

        // ------------------------------------------------------------------
        //  Renklendirme
        // ------------------------------------------------------------------
        public static void RandomColors()
        {
            ModelDoc2 m = Sw.Active;
            if (!Sw.IsAssembly(m)) { Ui.Warn("Bir montaj açın."); return; }

            var comps = AllPartComponents((AssemblyDoc)m);
            var colors = new Dictionary<string, double[]>(StringComparer.OrdinalIgnoreCase);
            var rnd = new Random();
            int n = 0;

            foreach (Component2 c in comps)
            {
                string key = c.GetPathName() + "|" + c.ReferencedConfiguration;
                double[] rgb;
                if (!colors.TryGetValue(key, out rgb))
                {
                    rgb = HsvToRgb(rnd.NextDouble() * 360.0, 0.55 + rnd.NextDouble() * 0.35, 0.65 + rnd.NextDouble() * 0.3);
                    colors[key] = rgb;
                }
                // R, G, B, Ambient, Diffuse, Specular, Shininess, Transparency, Emission
                var mat = new[] { rgb[0], rgb[1], rgb[2], 1.0, 1.0, 0.5, 0.4, 0.0, 0.0 };
                c.SetMaterialPropertyValues2(mat, (int)swInConfigurationOpts_e.swThisConfiguration, null);
                n++;
            }
            m.GraphicsRedraw2();
            Ui.Info(colors.Count + " farklı parçaya renk verildi (" + n + " bileşen).");
        }

        public static void RemoveColors()
        {
            ModelDoc2 m = Sw.Active;
            if (!Sw.IsAssembly(m)) { Ui.Warn("Bir montaj açın."); return; }
            int n = 0;
            foreach (Component2 c in AllPartComponents((AssemblyDoc)m))
                if (c.RemoveMaterialProperty2((int)swInConfigurationOpts_e.swThisConfiguration, null)) n++;
            m.GraphicsRedraw2();
            Ui.Info(n + " bileşenin rengi kaldırıldı.");
        }

        private static List<Component2> AllPartComponents(AssemblyDoc asm)
        {
            var list = new List<Component2>();
            object[] comps = asm.GetComponents(false) as object[];
            if (comps == null) return list;
            foreach (object o in comps)
            {
                var c = o as Component2;
                if (c == null || c.IsSuppressed()) continue;
                string p = c.GetPathName() ?? "";
                if (p.EndsWith(".sldasm", StringComparison.OrdinalIgnoreCase)) continue;
                list.Add(c);
            }
            return list;
        }

        private static double[] HsvToRgb(double h, double s, double v)
        {
            double c = v * s, x = c * (1 - Math.Abs(h / 60.0 % 2 - 1)), mm = v - c;
            double r, g, b;
            if (h < 60) { r = c; g = x; b = 0; }
            else if (h < 120) { r = x; g = c; b = 0; }
            else if (h < 180) { r = 0; g = c; b = x; }
            else if (h < 240) { r = 0; g = x; b = c; }
            else if (h < 300) { r = x; g = 0; b = c; }
            else { r = c; g = 0; b = x; }
            return new[] { r + mm, g + mm, b + mm };
        }

        // ------------------------------------------------------------------
        //  Tümünü göster
        // ------------------------------------------------------------------
        public static void ShowAll()
        {
            ModelDoc2 m = Sw.Active;
            if (!Sw.IsAssembly(m)) { Ui.Warn("Bir montaj açın."); return; }

            bool? unsuppress = Ui.AskCancel("Gizli bileşenler gösterilecek.\r\n\r\nBastırılmış bileşenler de geri yüklensin mi?");
            if (unsuppress == null) return;

            object[] comps = ((AssemblyDoc)m).GetComponents(false) as object[];
            int shown = 0, resolved = 0;
            if (comps != null)
            {
                foreach (object o in comps)
                {
                    var c = o as Component2;
                    if (c == null) continue;
                    if (unsuppress == true && c.IsSuppressed())
                    {
                        c.SetSuppression2((int)swComponentSuppressionState_e.swComponentFullyResolved);
                        resolved++;
                    }
                    if (c.Visible != (int)swComponentVisibilityState_e.swComponentVisible)
                    {
                        c.Visible = (int)swComponentVisibilityState_e.swComponentVisible;
                        shown++;
                    }
                }
            }
            m.EditRebuild3();
            m.GraphicsRedraw2();
            Ui.Info(shown + " bileşen gösterildi" + (unsuppress == true ? ", " + resolved + " bileşen geri yüklendi." : "."));
        }

        // ------------------------------------------------------------------
        //  Kütle raporu
        // ------------------------------------------------------------------
        public static void MassReport()
        {
            ModelDoc2 m = Sw.Active;
            if (!Sw.IsPart(m) && !Sw.IsAssembly(m)) { Ui.Warn("Bir parça veya montaj açın."); return; }

            ModelDoc2 target = m;
            string cfg = Sw.ActiveConfigName(m);
            if (Sw.IsAssembly(m))
            {
                Component2 c = Sw.SelectedComponent(m);
                if (c != null && c.GetModelDoc2() is ModelDoc2) { target = (ModelDoc2)c.GetModelDoc2(); cfg = c.ReferencedConfiguration; }
            }

            var sb = new StringBuilder();
            ModelDoc2 t = target;
            Sw.WithConfig(t, cfg, delegate
            {
                var mp = t.Extension.CreateMassProperty() as MassProperty;
                if (mp == null) { sb.AppendLine("Kütle özellikleri hesaplanamadı."); return; }
                var cog = mp.CenterOfMass as double[];
                sb.AppendLine("Doküman      : " + t.GetTitle());
                sb.AppendLine("Konfigürasyon: " + Sw.ActiveConfigName(t));
                if (Sw.IsPart(t)) sb.AppendLine("Malzeme      : " + Sw.Material(t, Sw.ActiveConfigName(t)));
                sb.AppendLine();
                sb.AppendLine("Kütle        : " + Sw.Num(mp.Mass, 3) + " kg");
                sb.AppendLine("Hacim        : " + Sw.Num(mp.Volume * 1e9, 1) + " mm³   (" + Sw.Num(mp.Volume * 1e3, 4) + " dm³)");
                sb.AppendLine("Yüzey alanı  : " + Sw.Num(mp.SurfaceArea * 1e6, 1) + " mm²   (" + Sw.Num(mp.SurfaceArea, 4) + " m²)");
                if (mp.Volume > 0) sb.AppendLine("Yoğunluk     : " + Sw.Num(mp.Mass / mp.Volume, 1) + " kg/m³");
                if (cog != null && cog.Length >= 3)
                    sb.AppendLine("Ağırlık mrk. : X=" + Sw.Num(cog[0] * 1000, 2) + "  Y=" + Sw.Num(cog[1] * 1000, 2) + "  Z=" + Sw.Num(cog[2] * 1000, 2) + " mm");
                if (SheetMetal.IsSheetMetal(t))
                {
                    SheetInfo si = SheetMetal.Read(t, Sw.ActiveConfigName(t));
                    sb.AppendLine();
                    sb.AppendLine("Sac kalınlık : " + Sw.Num(si.ThicknessMm) + " mm");
                    sb.AppendLine("Açınım       : " + Sw.Num(si.FlatLengthMm, 1) + " x " + Sw.Num(si.FlatWidthMm, 1) + " mm" + (si.FlatSizeApprox ? " (yaklaşık)" : ""));
                    sb.AppendLine("Büküm sayısı : " + si.Bends);
                }
            });
            Ui.ShowLog("Kütle Raporu", sb.ToString(), null);
        }

        // ------------------------------------------------------------------
        //  Çizimi aç
        // ------------------------------------------------------------------
        public static void OpenDrawing()
        {
            ModelDoc2 m = Sw.Active;
            if (!Sw.IsPart(m) && !Sw.IsAssembly(m)) { Ui.Warn("Bir parça veya montaj açın."); return; }

            string path = m.GetPathName();
            Component2 c = Sw.IsAssembly(m) ? Sw.SelectedComponent(m) : null;
            if (c != null) path = c.GetPathName();

            string dp = Sw.DrawingPathFor(path);
            if (dp == null) { Ui.Warn("Aynı adlı çizim bulunamadı:\r\n" + Path.ChangeExtension(path, ".SLDDRW")); return; }

            int err = 0, warn = 0;
            ModelDoc2 d = Sw.App.OpenDoc6(dp, (int)swDocumentTypes_e.swDocDRAWING, (int)swOpenDocOptions_e.swOpenDocOptions_Silent, "", ref err, ref warn);
            if (d != null) Sw.Activate(d);
            else Ui.Warn("Çizim açılamadı (hata kodu " + err + ").");
        }
    }
}
