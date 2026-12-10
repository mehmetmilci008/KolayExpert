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
    public static class ExportCommands
    {
        // ------------------------------------------------------------------
        //  Tek doküman PDF / DWG
        // ------------------------------------------------------------------
        public static void ExportPdf() { ExportDrawingOfActive("PDF", ".pdf"); }
        public static void ExportDwg() { ExportDrawingOfActive("DWG", ".dwg"); }

        private static void ExportDrawingOfActive(string kind, string ext)
        {
            ModelDoc2 m = Sw.Active;
            if (m == null) { Ui.Warn("Açık doküman yok."); return; }
            if (!Sw.RequireSaved(m)) return;

            ModelDoc2 drw = m;
            bool opened = false;
            if (!Sw.IsDrawing(m))
            {
                string modelPath = m.GetPathName();
                Component2 c = Sw.IsAssembly(m) ? Sw.SelectedComponent(m) : null;
                if (c != null) modelPath = c.GetPathName();

                string dp = Sw.DrawingPathFor(modelPath);
                if (dp == null) { Ui.Warn("Aynı adlı çizim bulunamadı:\r\n" + Path.ChangeExtension(modelPath, ".SLDDRW")); return; }
                drw = Sw.OpenSilent(dp, out opened);
                if (drw == null) { Ui.Warn("Çizim açılamadı:\r\n" + dp); return; }
            }

            try
            {
                string file = Path.Combine(Sw.OutputFolder(drw.GetPathName(), kind),
                    Path.GetFileNameWithoutExtension(drw.GetPathName()) + ext);
                bool ok = ext == ".pdf" ? SaveDrawingPdf(drw, file) : SaveDrawingCad(drw, file);
                if (ok)
                {
                    if (Ui.Ask(kind + " kaydedildi:\r\n" + file + "\r\n\r\nDosya açılsın mı?")) Ui.OpenFile(file);
                }
                else Ui.Warn(kind + " kaydedilemedi.");
            }
            finally { Sw.CloseIfOpened(drw, opened); }
        }

        public static bool SaveDrawingPdf(ModelDoc2 drw, string file)
        {
            var pdf = Sw.App.GetExportFileData((int)swExportDataFileType_e.swExportPdfData) as ExportPdfData;
            if (pdf != null)
            {
                object sheets = ((DrawingDoc)drw).GetSheetNames();
                pdf.SetSheets((int)swExportDataSheetsToExport_e.swExportData_ExportAllSheets, sheets);
                pdf.ViewPdfAfterSaving = false;
            }
            return Sw.SaveAs(drw, file, pdf);
        }

        public static bool SaveDrawingCad(ModelDoc2 drw, string file)
        {
            // Çok sayfalı çizimlerde her sayfayı ayrı dosyaya yaz
            int old = Sw.App.GetUserPreferenceIntegerValue((int)swUserPreferenceIntegerValue_e.swDxfMultiSheetOption);
            Sw.App.SetUserPreferenceIntegerValue((int)swUserPreferenceIntegerValue_e.swDxfMultiSheetOption, (int)swDxfMultisheet_e.swDxfSeparateSheets);
            try { return Sw.SaveAs(drw, file, null); }
            finally { Sw.App.SetUserPreferenceIntegerValue((int)swUserPreferenceIntegerValue_e.swDxfMultiSheetOption, old); }
        }

        // ------------------------------------------------------------------
        //  STEP
        // ------------------------------------------------------------------
        public static void ExportStep()
        {
            ModelDoc2 m = Sw.Active;
            if (!Sw.IsPart(m) && !Sw.IsAssembly(m)) { Ui.Warn("Bir parça veya montaj açın."); return; }
            if (!Sw.RequireSaved(m)) return;

            SetStepProtocol();
            string file = Path.Combine(Sw.OutputFolder(m.GetPathName(), "STEP"),
                Path.GetFileNameWithoutExtension(m.GetPathName()) + ".step");
            if (Sw.SaveAs(m, file, null))
            {
                if (Ui.Ask("STEP kaydedildi:\r\n" + file + "\r\n\r\nGezginde gösterilsin mi?")) Ui.SelectInExplorer(file);
            }
            else Ui.Warn("STEP kaydedilemedi.");
        }

        private static void SetStepProtocol()
        {
            int ap = Settings.Current.StepAP == 203 ? 203 : 214;
            Sw.App.SetUserPreferenceIntegerValue((int)swUserPreferenceIntegerValue_e.swStepAP, ap);
        }

        // ------------------------------------------------------------------
        //  Toplu çizim (klasör)
        // ------------------------------------------------------------------
        public static void BatchDrawings()
        {
            ModelDoc2 a = Sw.Active;
            string initial = (a != null && !string.IsNullOrEmpty(a.GetPathName())) ? Path.GetDirectoryName(a.GetPathName()) : "";

            string folder; bool pdf, dwg, dxf, rec;
            using (var f = new DrawingExportForm(initial))
            {
                if (f.ShowDialog(Ui.Owner) != System.Windows.Forms.DialogResult.OK) return;
                folder = f.Folder; pdf = f.Pdf; dwg = f.Dwg; dxf = f.Dxf; rec = f.Recursive;
            }
            if (!Directory.Exists(folder)) { Ui.Warn("Klasör bulunamadı."); return; }
            if (!pdf && !dwg && !dxf) { Ui.Warn("En az bir format seçin."); return; }

            string[] files = Directory.GetFiles(folder, "*.slddrw", rec ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly)
                .Where(p => !Path.GetFileName(p).StartsWith("~$")).OrderBy(p => p).ToArray();
            if (files.Length == 0) { Ui.Warn("Klasörde çizim (.SLDDRW) bulunamadı."); return; }

            var log = new StringBuilder();
            int ok = 0, fail = 0;
            string lastOut = null;

            // Not: Çizimler görünür açılır; gizli açılan çizimlerde bazı sürümlerde görünüşler boş PDF'e çıkabiliyor.
            using (var pf = new ProgressForm("Toplu Çizim", files.Length))
            {
                pf.Show(Ui.Owner);
                for (int i = 0; i < files.Length; i++)
                {
                    if (pf.Cancelled) { log.AppendLine("--- Kullanıcı iptal etti ---"); break; }
                    string p = files[i];
                    pf.Step(i, Path.GetFileName(p));
                    bool opened;
                    ModelDoc2 d = null;
                    try
                    {
                        d = Sw.OpenSilent(p, out opened);
                        if (d == null) { fail++; log.AppendLine("AÇILAMADI  " + p); continue; }
                        string name = Path.GetFileNameWithoutExtension(p);
                        try
                        {
                            if (pdf) Report(log, ref ok, ref fail, SaveDrawingPdf(d, lastOut = Path.Combine(Sw.OutputFolder(p, "PDF"), name + ".pdf")), lastOut);
                            if (dwg) Report(log, ref ok, ref fail, SaveDrawingCad(d, lastOut = Path.Combine(Sw.OutputFolder(p, "DWG"), name + ".dwg")), lastOut);
                            if (dxf) Report(log, ref ok, ref fail, SaveDrawingCad(d, lastOut = Path.Combine(Sw.OutputFolder(p, "DXF"), name + ".dxf")), lastOut);
                        }
                        finally { Sw.CloseIfOpened(d, opened); }
                    }
                    catch (Exception ex) { fail++; log.AppendLine("HATA  " + p + " : " + ex.Message); }
                }
                pf.Step(files.Length, "Bitti");
            }

            string outDir = lastOut != null ? Path.GetDirectoryName(lastOut) : folder;
            Ui.ShowLog("Toplu Çizim", "Başarılı: " + ok + "   Hatalı: " + fail + "\r\n\r\n" + log, outDir);
        }

        private static void Report(StringBuilder log, ref int ok, ref int fail, bool res, string file)
        {
            if (res) { ok++; log.AppendLine("OK    " + file); }
            else { fail++; log.AppendLine("HATA  " + file); }
        }

        // ------------------------------------------------------------------
        //  Toplu STEP
        // ------------------------------------------------------------------
        public static void BatchStep()
        {
            ModelDoc2 m = Sw.Active;
            var targets = new List<CompInfo>();
            string outRoot;

            if (Sw.IsAssembly(m))
            {
                if (!Sw.RequireSaved(m)) return;
                bool? withAsm = Ui.AskCancel("Montajdaki tüm parçalar STEP olarak kaydedilecek.\r\n\r\nAlt montajlar da ayrı STEP olarak kaydedilsin mi?");
                if (withAsm == null) return;
                targets = Sw.CollectComponents((AssemblyDoc)m, withAsm == true);
                outRoot = Sw.OutputFolder(m.GetPathName(), "STEP");
            }
            else
            {
                string folder = Ui.PickFolder("STEP'e çevrilecek parça/montajların bulunduğu klasörü seçin",
                    m != null && !string.IsNullOrEmpty(m.GetPathName()) ? Path.GetDirectoryName(m.GetPathName()) : "");
                if (folder == null) return;
                foreach (string p in Directory.GetFiles(folder, "*.*").Where(p =>
                    p.EndsWith(".sldprt", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".sldasm", StringComparison.OrdinalIgnoreCase)))
                {
                    if (!Path.GetFileName(p).StartsWith("~$")) targets.Add(new CompInfo { Path = p, Config = "", Qty = 1 });
                }
                outRoot = Path.Combine(folder, "STEP");
            }
            if (targets.Count == 0) { Ui.Warn("Dışa aktarılacak dosya bulunamadı."); return; }

            SetStepProtocol();
            var log = new StringBuilder();
            int ok = 0, fail = 0;
            Directory.CreateDirectory(outRoot);

            using (Sw.HideNewDocuments())
            using (var pf = new ProgressForm("Toplu STEP", targets.Count))
            {
                pf.Show(Ui.Owner);
                for (int i = 0; i < targets.Count; i++)
                {
                    if (pf.Cancelled) { log.AppendLine("--- Kullanıcı iptal etti ---"); break; }
                    CompInfo t = targets[i];
                    pf.Step(i, t.FileName);
                    bool opened = false;
                    ModelDoc2 d = t.Model;
                    try
                    {
                        if (d == null) d = Sw.OpenSilent(t.Path, out opened);
                        if (d == null) { fail++; log.AppendLine("AÇILAMADI  " + t.Path); continue; }

                        string suffix = string.IsNullOrEmpty(t.Config) || t.Config == "Default" || t.Config == "Varsayılan" ? "" : "_" + t.Config;
                        string file = Path.Combine(outRoot, Sw.SafeFileName(t.FileName + suffix) + ".step");
                        bool res = false;
                        ModelDoc2 dd = d;
                        Sw.WithConfig(dd, t.Config, delegate { res = Sw.SaveAs(dd, file, null); });
                        Report(log, ref ok, ref fail, res, file);
                    }
                    catch (Exception ex) { fail++; log.AppendLine("HATA  " + t.Path + " : " + ex.Message); }
                    finally { Sw.CloseIfOpened(d, opened); }
                }
                pf.Step(targets.Count, "Bitti");
            }
            if (m != null && Sw.IsAssembly(m)) Sw.Activate(m);
            Ui.ShowLog("Toplu STEP", "Başarılı: " + ok + "   Hatalı: " + fail + "\r\nKlasör: " + outRoot + "\r\n\r\n" + log, outRoot);
        }

        // ------------------------------------------------------------------
        //  Pack and Go
        // ------------------------------------------------------------------
        public static void PackAndGoCollect()
        {
            ModelDoc2 m = Sw.Active;
            if (!Sw.IsAssembly(m) && !Sw.IsPart(m)) { Ui.Warn("Bir montaj veya parça açın."); return; }
            if (!Sw.RequireSaved(m)) return;
            if (m.GetSaveFlag() && !Ui.Ask("Dokümanda kaydedilmemiş değişiklikler var. Diskteki son kayıt kopyalanacak. Devam edilsin mi?")) return;

            string target = Ui.PickFolder("Montajın toplanacağı hedef klasörü seçin", Path.GetDirectoryName(m.GetPathName()));
            if (target == null) return;
            if (Directory.GetFileSystemEntries(target).Length > 0 &&
                !Ui.Ask("Hedef klasör boş değil. Aynı adlı dosyaların üzerine yazılabilir. Devam edilsin mi?")) return;

            bool? drawings = Ui.AskCancel("Çizimler (.SLDDRW) de dahil edilsin mi?");
            if (drawings == null) return;

            var pg = m.Extension.GetPackAndGo() as PackAndGo;
            if (pg == null) { Ui.Warn("Pack and Go başlatılamadı."); return; }
            pg.IncludeDrawings = drawings == true;
            pg.IncludeSimulationResults = false;
            pg.IncludeToolboxComponents = true;
            pg.FlattenToSingleFolder = true;
            pg.SetSaveToName(true, target);

            object res = m.Extension.SavePackAndGo(pg);
            int[] st = res as int[];
            int bad = st == null ? 0 : st.Count(x => x != 0);
            if (bad == 0) Ui.Info("Montaj toplandı:\r\n" + target);
            else Ui.Warn("Toplama tamamlandı ancak " + bad + " dosyada sorun oluştu.\r\nKlasör: " + target);
            Ui.OpenFolder(target);
        }
    }
}
