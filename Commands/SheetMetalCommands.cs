using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using SolidWorks.Interop.sldworks;
using KolayExpert.Core;

namespace KolayExpert.Commands
{
    public static class SheetMetalCommands
    {
        private class SheetRow
        {
            public CompInfo Comp;
            public SheetInfo Info;
        }

        // ------------------------------------------------------------------
        //  Açınım DXF (tek parça)
        // ------------------------------------------------------------------
        public static void ExportActiveFlatPattern()
        {
            ModelDoc2 m = Sw.Active;
            if (m == null) { Ui.Warn("Açık doküman yok."); return; }

            CompInfo ci;
            if (Sw.IsAssembly(m))
            {
                Component2 c = Sw.SelectedComponent(m);
                if (c == null || !(c.GetModelDoc2() is ModelDoc2))
                {
                    Ui.Warn("Montajda açınımı alınacak sac parçayı seçin.\r\nTüm sac parçalar için 'Toplu DXF' komutunu kullanın.");
                    return;
                }
                ci = new CompInfo { Path = c.GetPathName(), Config = c.ReferencedConfiguration, Qty = 1, Model = (ModelDoc2)c.GetModelDoc2() };
            }
            else if (Sw.IsPart(m))
            {
                if (!Sw.RequireSaved(m)) return;
                ci = new CompInfo { Path = m.GetPathName(), Config = Sw.ActiveConfigName(m), Qty = 1, Model = m };
            }
            else { Ui.Warn("Bu komut parça veya montaj dokümanında çalışır."); return; }

            if (!SheetMetal.IsSheetMetal(ci.Model)) { Ui.Warn(ci.FileName + " bir sac metal parça değil."); return; }

            List<string> configs = ConfigsToExport(ci, true);
            if (configs == null || configs.Count == 0) return;
            bool multi = configs.Count > 1;

            var report = new StringBuilder();
            string lastFolder = null;
            int okCount = 0;
            foreach (string cfg in configs)
            {
                var cc = new CompInfo { Path = ci.Path, Config = cfg, Qty = ci.Qty, Model = ci.Model };
                SheetInfo si = SheetMetal.Read(cc.Model, cfg);
                string folder = Sw.OutputFolder(cc.Path, Settings.Current.FlatFormat.ToString());
                string file = Path.Combine(folder, SheetMetal.BuildDxfName(cc, si, multi));

                bool ok = SheetMetal.ExportFlatDxf(cc.Model, cfg, file);
                if (ok) { okCount++; lastFolder = folder; }
                report.AppendLine((ok ? "Kaydedildi: " + file : "AKTARILAMADI: " + cc.FileName + " [" + cfg + "]"));
                report.AppendLine("Kalınlık: " + Sw.Num(si.ThicknessMm) + " mm   Malzeme: " + si.Material +
                                  "   Açınım: " + Sw.Num(si.FlatLengthMm, 1) + " x " + Sw.Num(si.FlatWidthMm, 1) + " mm");
                if (!ok || !multi) report.AppendLine("\r\n----- Teşhis -----\r\n" + SheetMetal.LastDiag);
                report.AppendLine();
            }
            if (Sw.IsAssembly(m)) Sw.Activate(m);
            Ui.ShowLog("Açınım DXF", okCount + " / " + configs.Count + " konfigürasyon aktarıldı.\r\n\r\n" + report, lastFolder);
        }

        /// <summary>
        /// Ayardaki konfigürasyon moduna göre aktarılacak konfigürasyonları döndürür. İptalde null.
        /// </summary>
        private static List<string> ConfigsToExport(CompInfo ci, bool single)
        {
            Settings s = Settings.Current;
            switch (s.FlatConfigs)
            {
                case FlatConfigMode.AktifKonfigurasyon:
                    return new List<string> { Sw.ActiveConfigName(ci.Model) };
                case FlatConfigMode.TumKonfigurasyonlar:
                    return AllConfigs(ci.Model);
                case FlatConfigMode.HerSeferindeSor:
                    if (!single) return new List<string> { ci.Config };
                    List<string> all = AllConfigs(ci.Model);
                    if (all.Count <= 1) return all;
                    using (var f = new ConfigPickForm(ci.FileName, all, ci.Config))
                        return f.ShowDialog(Ui.Owner) == System.Windows.Forms.DialogResult.OK ? f.Selected : null;
                default:
                    return new List<string> { ci.Config };
            }
        }

        public static List<string> AllConfigs(ModelDoc2 m)
        {
            var r = new List<string>();
            object o = m.GetConfigurationNames();
            if (o != null)
                foreach (object n in (object[])o)
                {
                    string name = n.ToString();
                    if (name.IndexOf("SM-FLAT-PATTERN", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    r.Add(name);
                }
            if (r.Count == 0) r.Add(Sw.ActiveConfigName(m));
            return r;
        }

        // ------------------------------------------------------------------
        //  Toplu DXF (montaj)
        // ------------------------------------------------------------------
        public static void BatchFlatPatternDxf()
        {
            ModelDoc2 m = Sw.Active;
            if (!Sw.IsAssembly(m) && !Sw.IsPart(m)) { Ui.Warn("Bir montaj (veya parça) açın."); return; }
            if (!Sw.RequireSaved(m)) return;

            List<SheetRow> rows = CollectSheetRows(m, "Sac parçalar okunuyor");
            if (rows == null) return;
            if (rows.Count == 0) { Ui.Warn("Sac metal parça bulunamadı."); return; }

            Settings s = Settings.Current;
            rows = ExpandConfigs(rows);
            if (rows == null) return;
            bool multiCfg = s.FlatConfigs == FlatConfigMode.TumKonfigurasyonlar;
            string root = Sw.OutputFolder(m.GetPathName(), Settings.Current.FlatFormat.ToString());
            var log = new StringBuilder();
            int ok = 0, fail = 0;

            using (var pf = new ProgressForm("Toplu DXF", rows.Count))
            {
                pf.Show(Ui.Owner);
                for (int i = 0; i < rows.Count; i++)
                {
                    if (pf.Cancelled) { log.AppendLine("--- Kullanıcı iptal etti ---"); break; }
                    SheetRow r = rows[i];
                    pf.Step(i, r.Comp.FileName + " [" + r.Comp.Config + "]");

                    string folder = s.DxfGroupByThickness ? Path.Combine(root, SheetMetal.ThicknessFolderName(r.Info)) : root;
                    string file = Path.Combine(folder, SheetMetal.BuildDxfName(r.Comp, r.Info, multiCfg));
                    bool res = false;
                    try { res = SheetMetal.ExportFlatDxf(r.Comp.Model, r.Comp.Config, file); }
                    catch (Exception ex) { log.AppendLine("HATA  " + r.Comp.FileName + " : " + ex.Message); }

                    if (res) { ok++; log.AppendLine("OK    " + Path.GetFileName(file)); }
                    else { fail++; log.AppendLine("HATA  " + r.Comp.FileName + " [" + r.Comp.Config + "]"); }
                    foreach (string dl in (SheetMetal.LastDiag ?? "").Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries))
                        if (dl.StartsWith("Kullanılan") || dl.StartsWith("Görünüşteki") || dl.Contains("HATA") || dl.Contains("başarısız"))
                            log.AppendLine("      " + dl);
                }
                pf.Step(rows.Count, "Bitti");
            }

            Sw.Activate(m);
            string head = "Toplu DXF tamamlandı.\r\nBaşarılı: " + ok + "   Hatalı: " + fail + "\r\nKlasör: " + root + "\r\n\r\n";
            Ui.ShowLog("Toplu DXF", head + log, root);
        }

        /// <summary>Konfigürasyon ayarına göre satırları çoğaltır (tüm / aktif konfigürasyon).</summary>
        private static List<SheetRow> ExpandConfigs(List<SheetRow> rows)
        {
            FlatConfigMode mode = Settings.Current.FlatConfigs;
            if (mode == FlatConfigMode.MontajdaKullanilan || mode == FlatConfigMode.HerSeferindeSor) return rows;

            var result = new List<SheetRow>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var pf = new ProgressForm("Konfigürasyonlar okunuyor", rows.Count))
            {
                pf.Show(Ui.Owner);
                for (int i = 0; i < rows.Count; i++)
                {
                    if (pf.Cancelled) return null;
                    SheetRow r = rows[i];
                    pf.Step(i, r.Comp.FileName);
                    List<string> cfgs = mode == FlatConfigMode.AktifKonfigurasyon
                        ? new List<string> { Sw.ActiveConfigName(r.Comp.Model) }
                        : AllConfigs(r.Comp.Model);
                    foreach (string cfg in cfgs)
                    {
                        if (!seen.Add(r.Comp.Path + "|" + cfg)) continue;
                        if (string.Equals(cfg, r.Comp.Config, StringComparison.OrdinalIgnoreCase)) { result.Add(r); continue; }
                        var cc = new CompInfo { Path = r.Comp.Path, Config = cfg, Qty = 1, Model = r.Comp.Model };
                        try { result.Add(new SheetRow { Comp = cc, Info = SheetMetal.Read(cc.Model, cfg) }); } catch { }
                    }
                }
            }
            return result;
        }

        // ------------------------------------------------------------------
        //  DXF dosya adı düzenleyici
        // ------------------------------------------------------------------
        private static readonly FieldItem[] NameBuiltins =
        {
            new FieldItem("AD", "Dosya adı"),
            new FieldItem("KONF", "Konfigürasyon"),
            new FieldItem("KALINLIK", "Kalınlık (…mm)"),
            new FieldItem("MALZEME", "Malzeme"),
            new FieldItem("ADET", "Adet (…AD)"),
            new FieldItem("TANIM", "Tanım"),
        };

        public static void DxfNameEditor()
        {
            Settings s = Settings.Current;
            ModelDoc2 m = Sw.Active;

            // Örnek parça ve özellik adları
            List<CompInfo> comps = new List<CompInfo>();
            if (Sw.IsAssembly(m) || Sw.IsPart(m))
                comps = Sw.PartsOfActive(m, false).Where(c => SheetMetal.IsSheetMetal(c.Model)).ToList();
            List<string> props = Fields.CollectPropertyNames(comps);
            CompInfo sample = comps.FirstOrDefault();
            SheetInfo sampleInfo = sample != null ? SheetMetal.Read(sample.Model, sample.Config) : null;

            List<string> selected = TemplateToKeys(s.DxfNameTemplate);
            string help = "Dosya adında görünmesini istediğiniz alanları işaretleyin ve sıralayın. Sağdaki listeden özel özellik de ekleyebilirsiniz.\r\n" +
                          (sample == null ? "(Önizleme için bir sac parça veya montaj açın.)" : "Önizleme parçası: " + sample.FileName);

            using (var f = new FieldPickerForm("DXF Dosya Adı", help, NameBuiltins, props, selected, keys =>
            {
                string tpl = KeysToTemplate(keys, s.DxfNameSeparator);
                if (sample == null) return tpl;
                string old = s.DxfNameTemplate;
                s.DxfNameTemplate = tpl;
                try { return SheetMetal.BuildDxfName(sample, sampleInfo, false) + "      (" + tpl + ")"; }
                finally { s.DxfNameTemplate = old; }
            }))
            {
                var sepLbl = new System.Windows.Forms.Label { Text = "Ayırıcı karakter (örn. _  -  boşluk):", Width = 230, Height = 20 };
                var sep = new System.Windows.Forms.TextBox { Text = s.DxfNameSeparator, Width = 60 };
                f.AddOption(sepLbl);
                sep.Left = 250; sep.Top = sepLbl.Top - 2;
                f.Options.Controls.Add(sep);
                sep.TextChanged += (o, e) => { s.DxfNameSeparator = sep.Text; f.UpdatePreview(); };

                string oldSep = s.DxfNameSeparator;
                if (f.ShowDialog(Ui.Owner) != System.Windows.Forms.DialogResult.OK) { s.DxfNameSeparator = oldSep; return; }
                s.DxfNameTemplate = KeysToTemplate(f.SelectedKeys, s.DxfNameSeparator);
                s.Save();
                Ui.Info("DXF dosya adı şablonu kaydedildi:\r\n" + s.DxfNameTemplate);
            }
        }

        private static string KeysToTemplate(List<string> keys, string sep)
        {
            return string.Join(sep ?? "_", keys.Select(k =>
                k == "KALINLIK" ? "{KALINLIK}mm" :
                k == "ADET" ? "{ADET}AD" :
                "{" + k + "}"));
        }

        private static List<string> TemplateToKeys(string tpl)
        {
            var r = new List<string>();
            foreach (System.Text.RegularExpressions.Match mt in
                     System.Text.RegularExpressions.Regex.Matches(tpl ?? "", @"\{(P:[^}]+|[A-ZÇĞİÖŞÜ]+)\}"))
                r.Add(mt.Groups[1].Value);
            if (r.Count == 0) r.Add("AD");
            return r;
        }

        // ------------------------------------------------------------------
        //  Sac raporu (CSV)
        // ------------------------------------------------------------------
        public static void SheetMetalReport()
        {
            ModelDoc2 m = Sw.Active;
            if (!Sw.IsAssembly(m) && !Sw.IsPart(m)) { Ui.Warn("Bir montaj (veya parça) açın."); return; }
            if (!Sw.RequireSaved(m)) return;

            List<SheetRow> rows = CollectSheetRows(m, "Sac raporu hazırlanıyor");
            if (rows == null) return;
            if (rows.Count == 0) { Ui.Warn("Sac metal parça bulunamadı."); return; }

            var headers = new[]
            {
                "No", "Parça Adı", "Konfigürasyon", "Tanım", "Adet", "Malzeme", "Kalınlık (mm)",
                "Açınım Boy (mm)", "Açınım En (mm)", "Birim Alan (m²)", "Toplam Alan (m²)",
                "Büküm Sayısı", "Toplam Büküm", "Dış Kesim (mm)", "İç Kesim (mm)", "Birim Kesim (mm)", "Toplam Kesim (m)",
                "Birim Ağırlık (kg)", "Toplam Ağırlık (kg)", "Not", "Dosya Yolu"
            };

            var data = new List<IList<string>>();
            int no = 1;
            foreach (SheetRow r in rows)
            {
                SheetInfo i = r.Info;
                int q = r.Comp.Qty;
                data.Add(new[]
                {
                    (no++).ToString(), r.Comp.FileName, r.Comp.Config, i.Description, q.ToString(), i.Material,
                    Sw.Num(i.ThicknessMm), Sw.Num(i.FlatLengthMm, 1), Sw.Num(i.FlatWidthMm, 1),
                    Sw.Num(i.FlatAreaM2, 4), Sw.Num(i.FlatAreaM2 * q, 4),
                    i.Bends.ToString(), (i.Bends * q).ToString(),
                    Sw.Num(i.CutOuterMm, 1), Sw.Num(i.CutInnerMm, 1), Sw.Num(i.CutTotalMm, 1), Sw.Num(i.CutTotalMm * q / 1000.0, 2),
                    Sw.Num(i.MassKg, 3), Sw.Num(i.MassKg * q, 3),
                    i.FlatSizeApprox ? "Açınım ölçüsü yaklaşık" : "",
                    r.Comp.Path
                });
            }

            var footer = new List<string[]>
            {
                new[] { "ÖZET (Malzeme + Kalınlık)" },
                new[] { "Malzeme", "Kalınlık (mm)", "Toplam Adet", "Toplam Alan (m²)", "Toplam Kesim (m)", "Toplam Büküm", "Toplam Ağırlık (kg)" }
            };
            foreach (var g in Summaries(rows))
                footer.Add(new[] { g.Material, Sw.Num(g.Thickness), g.Qty.ToString(), Sw.Num(g.Area, 3), Sw.Num(g.CutM, 2), g.Bends.ToString(), Sw.Num(g.Mass, 2) });
            footer.Add(new[] { "" });
            footer.Add(new[] { "Kaynak", m.GetPathName() });
            footer.Add(new[] { "Tarih", DateTime.Now.ToString("dd.MM.yyyy HH:mm") });

            string folder = Sw.OutputFolder(m.GetPathName(), "RAPOR");
            string baseName = Path.Combine(folder, Path.GetFileNameWithoutExtension(m.GetPathName()) + "_SacRaporu_" + DateTime.Now.ToString("yyyyMMdd_HHmm"));
            string csv = Ui.WriteReport(baseName, Path.GetFileNameWithoutExtension(m.GetPathName()) + " - Sac Raporu", headers, data, footer);
            Sw.Activate(m);
            Ui.AfterReport(csv);
        }

        // ------------------------------------------------------------------
        //  Kalınlık özeti (ekranda)
        // ------------------------------------------------------------------
        public static void ThicknessSummary()
        {
            ModelDoc2 m = Sw.Active;
            if (!Sw.IsAssembly(m) && !Sw.IsPart(m)) { Ui.Warn("Bir montaj (veya parça) açın."); return; }

            List<SheetRow> rows = CollectSheetRows(m, "Kalınlık özeti hazırlanıyor");
            if (rows == null) return;
            if (rows.Count == 0) { Ui.Warn("Sac metal parça bulunamadı."); return; }

            var sb = new StringBuilder();
            sb.AppendLine(m.GetTitle() + "  -  Sac Kalınlık Özeti");
            sb.AppendLine(new string('=', 92));
            sb.AppendLine(string.Format("{0,-22}{1,10}{2,10}{3,14}{4,14}{5,10}{6,12}", "Malzeme", "Kalınlık", "Adet", "Alan (m²)", "Kesim (m)", "Büküm", "Ağırlık kg"));
            sb.AppendLine(new string('-', 92));
            double tA = 0, tM = 0; int tQ = 0;
            foreach (var g in Summaries(rows))
            {
                sb.AppendLine(string.Format("{0,-22}{1,10}{2,10}{3,14}{4,14}{5,10}{6,12}",
                    Trunc(g.Material, 21), Sw.Num(g.Thickness), g.Qty, Sw.Num(g.Area, 3), Sw.Num(g.CutM, 2), g.Bends, Sw.Num(g.Mass, 2)));
                tA += g.Area; tM += g.Mass; tQ += g.Qty;
            }
            sb.AppendLine(new string('-', 92));
            sb.AppendLine(string.Format("{0,-22}{1,10}{2,10}{3,14}{4,14}{5,10}{6,12}", "TOPLAM", "", tQ, Sw.Num(tA, 3), "", "", Sw.Num(tM, 2)));
            sb.AppendLine();
            sb.AppendLine("Farklı sac parça sayısı: " + rows.Count);
            sb.AppendLine("Not: Alan, açınım sınırlayıcı kutusu (boy x en) üzerinden hesaplanır; fire dahil değildir.");
            Sw.Activate(m);
            Ui.ShowLog("Kalınlık Özeti", sb.ToString(), null);
        }

        // ------------------------------------------------------------------
        //  Sac özelliklerini yaz
        // ------------------------------------------------------------------
        public static void WriteSheetMetalProperties()
        {
            ModelDoc2 m = Sw.Active;
            if (!Sw.IsAssembly(m) && !Sw.IsPart(m)) { Ui.Warn("Bir montaj (veya parça) açın."); return; }

            // Montajda parça seçiliyse sadece onu, değilse tümünü işle
            List<SheetRow> rows;
            Component2 sel = Sw.IsAssembly(m) ? Sw.SelectedComponent(m) : null;
            if (sel != null && sel.GetModelDoc2() is ModelDoc2 && SheetMetal.IsSheetMetal((ModelDoc2)sel.GetModelDoc2()) &&
                Ui.Ask("Sadece seçili parçaya (" + Path.GetFileName(sel.GetPathName()) + ") yazılsın mı?\r\nHayır: montajdaki tüm sac parçalar."))
            {
                var ci = new CompInfo { Path = sel.GetPathName(), Config = sel.ReferencedConfiguration, Qty = 1, Model = (ModelDoc2)sel.GetModelDoc2() };
                rows = new List<SheetRow> { new SheetRow { Comp = ci, Info = SheetMetal.Read(ci.Model, ci.Config) } };
            }
            else
            {
                rows = CollectSheetRows(m, "Sac parçalar okunuyor");
                if (rows == null) return;
            }
            if (rows.Count == 0) { Ui.Warn("Sac metal parça bulunamadı."); return; }

            Settings s = Settings.Current;
            List<PropTemplateRow> tpl;
            bool cfgSpecific, save;
            using (var f = new SheetPropsForm(s, rows.Count))
            {
                if (f.ShowDialog(Ui.Owner) != System.Windows.Forms.DialogResult.OK) return;
                tpl = f.Rows; cfgSpecific = f.ConfigSpecific; save = f.SaveAfter;
            }

            // Kullanıcının listesi bir dahaki sefere hatırlansın
            s.SheetPropRows = tpl;
            s.SheetPropConfigSpecific = cfgSpecific;
            s.SheetPropSave = save;
            try { s.Save(); } catch { }

            var active = tpl.Where(t => t.Enabled).ToList();
            var saved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int n = 0;
            foreach (SheetRow r in rows)
            {
                ModelDoc2 pm = r.Comp.Model;
                string cfg = cfgSpecific ? r.Comp.Config : "";
                foreach (PropTemplateRow t in active)
                {
                    Sw.SetProp(pm, t.Name, ExpandSheetTokens(t.Value, r), cfg);
                    n++;
                }
                if (save && saved.Add(r.Comp.Path)) Sw.Save(pm);
            }
            Sw.Activate(m);
            Ui.Info(rows.Count + " sac parçaya toplam " + n + " özellik yazıldı." + (save ? "\r\n" + saved.Count + " dosya kaydedildi." : ""));
        }

        /// <summary>Özellik değerindeki etiketleri parçanın değerleriyle değiştirir.</summary>
        private static string ExpandSheetTokens(string value, SheetRow r)
        {
            SheetInfo i = r.Info;
            return (value ?? "")
                .Replace("{KALINLIK}", Sw.Num(i.ThicknessMm))
                .Replace("{BOY}", Sw.Num(i.FlatLengthMm, 1))
                .Replace("{EN}", Sw.Num(i.FlatWidthMm, 1))
                .Replace("{BUKUM}", i.Bends.ToString())
                .Replace("{MALZEME}", i.Material ?? "")
                .Replace("{AGIRLIK}", Sw.Num(i.MassKg, 3))
                .Replace("{ALAN}", Sw.Num(i.FlatAreaM2, 4))
                .Replace("{KESIM}", Sw.Num(i.CutTotalMm, 1))
                .Replace("{ADET}", r.Comp.Qty.ToString())
                .Replace("{DOSYA}", r.Comp.FileName)
                .Replace("{KONF}", r.Comp.Config ?? "")
                .Replace("{TARIH}", DateTime.Now.ToString("dd.MM.yyyy"));
        }

        // ------------------------------------------------------------------
        //  Ortak
        // ------------------------------------------------------------------
        /// <summary>Aktif dokümandaki sac parçaları okur. İptal edilirse null.</summary>
        private static List<SheetRow> CollectSheetRows(ModelDoc2 m, string title)
        {
            List<CompInfo> comps = Sw.PartsOfActive(m, false);
            var result = new List<SheetRow>();
            using (var pf = new ProgressForm(title, comps.Count))
            {
                pf.Show(Ui.Owner);
                for (int i = 0; i < comps.Count; i++)
                {
                    if (pf.Cancelled) return null;
                    CompInfo c = comps[i];
                    pf.Step(i, c.FileName);
                    if (!SheetMetal.IsSheetMetal(c.Model)) continue;
                    try { result.Add(new SheetRow { Comp = c, Info = SheetMetal.Read(c.Model, c.Config) }); }
                    catch { }
                }
            }
            return result;
        }

        private class Summary
        {
            public string Material; public double Thickness; public int Qty; public double Area; public double Mass; public double CutM; public int Bends;
        }

        private static IEnumerable<Summary> Summaries(List<SheetRow> rows)
        {
            return rows
                .GroupBy(r => new { Mat = r.Info.Material ?? "", Thk = Math.Round(r.Info.ThicknessMm, 3) })
                .Select(g => new Summary
                {
                    Material = string.IsNullOrEmpty(g.Key.Mat) ? "(Malzeme yok)" : g.Key.Mat,
                    Thickness = g.Key.Thk,
                    Qty = g.Sum(x => x.Comp.Qty),
                    Area = g.Sum(x => double.IsNaN(x.Info.FlatAreaM2) ? 0 : x.Info.FlatAreaM2 * x.Comp.Qty),
                    Mass = g.Sum(x => x.Info.MassKg * x.Comp.Qty),
                    CutM = g.Sum(x => double.IsNaN(x.Info.CutTotalMm) ? 0 : x.Info.CutTotalMm * x.Comp.Qty / 1000.0),
                    Bends = g.Sum(x => x.Info.Bends * x.Comp.Qty)
                })
                .OrderBy(x => x.Material).ThenBy(x => x.Thickness);
        }

        private static string Trunc(string s, int n)
        {
            s = s ?? "";
            return s.Length <= n ? s : s.Substring(0, n - 1) + "…";
        }
    }
}
