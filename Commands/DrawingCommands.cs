using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using SolidWorks.Interop.sldworks;
using KolayExpert.Core;
using View = SolidWorks.Interop.sldworks.View;

namespace KolayExpert.Commands
{
    /// <summary>Teknik resim komutları: QR kod ekleme.</summary>
    public static class DrawingCommands
    {
        // ------------------------------------------------------------------
        //  QR (aktif çizim)
        // ------------------------------------------------------------------
        public static void AddQr()
        {
            ModelDoc2 m = Sw.Active;
            if (!Sw.IsDrawing(m)) { Ui.Warn("Bir teknik resim (çizim) açın."); return; }

            using (var f = new QrForm(m))
            {
                if (f.ShowDialog(Ui.Owner) != DialogResult.OK) return;
            }
            int n = InsertQr(m);
            if (n > 0) Ui.Info(n + " sayfaya QR kod eklendi.\r\nKaydetmeyi unutmayın.");
            else Ui.Warn("QR kod eklenemedi.");
        }

        // ------------------------------------------------------------------
        //  Toplu QR (klasördeki çizimler)
        // ------------------------------------------------------------------
        public static void BatchQr()
        {
            ModelDoc2 a = Sw.Active;
            string folder = Ui.PickFolder("QR kod eklenecek çizimlerin klasörünü seçin",
                a != null && !string.IsNullOrEmpty(a.GetPathName()) ? Path.GetDirectoryName(a.GetPathName()) : "");
            if (folder == null) return;
            string[] files = Directory.GetFiles(folder, "*.slddrw").Where(p => !Path.GetFileName(p).StartsWith("~$")).OrderBy(p => p).ToArray();
            if (files.Length == 0) { Ui.Warn("Klasörde çizim bulunamadı."); return; }

            using (var f = new QrForm(Sw.IsDrawing(a) ? a : null))
            {
                if (f.ShowDialog(Ui.Owner) != DialogResult.OK) return;
            }
            if (!Ui.Ask(files.Length + " çizime QR eklenip kaydedilecek. Devam edilsin mi?")) return;

            var log = new StringBuilder();
            int ok = 0, fail = 0;
            using (var pf = new ProgressForm("Toplu QR", files.Length))
            {
                pf.Show(Ui.Owner);
                for (int i = 0; i < files.Length; i++)
                {
                    if (pf.Cancelled) break;
                    pf.Step(i, Path.GetFileName(files[i]));
                    bool opened = false;
                    ModelDoc2 d = null;
                    try
                    {
                        d = Sw.OpenSilent(files[i], out opened);
                        if (d == null) { fail++; log.AppendLine("AÇILAMADI  " + files[i]); continue; }
                        Sw.Activate(d);
                        int n = InsertQr(d);
                        if (n > 0 && Sw.Save(d)) { ok++; log.AppendLine("OK    " + Path.GetFileName(files[i]) + "  (" + n + " sayfa)"); }
                        else { fail++; log.AppendLine("HATA  " + Path.GetFileName(files[i])); }
                    }
                    catch (Exception ex) { fail++; log.AppendLine("HATA  " + files[i] + " : " + ex.Message); }
                    finally { Sw.CloseIfOpened(d, opened); }
                }
            }
            Ui.ShowLog("Toplu QR", "Başarılı: " + ok + "   Hatalı: " + fail + "\r\n\r\n" + log, folder);
        }

        // ------------------------------------------------------------------
        //  Ortak
        // ------------------------------------------------------------------
        /// <summary>Çizimin referans modelini (ilk görünüşten) bulur.</summary>
        public static void ReferencedModel(ModelDoc2 drw, out ModelDoc2 model, out string config)
        {
            model = null; config = "";
            try
            {
                var sheetView = ((DrawingDoc)drw).GetFirstView() as View;
                var v = sheetView == null ? null : sheetView.GetNextView() as View;
                while (v != null && model == null)
                {
                    model = v.ReferencedDocument as ModelDoc2;
                    config = v.ReferencedConfiguration ?? "";
                    v = v.GetNextView() as View;
                }
            }
            catch { }
        }

        /// <summary>QR içerik şablonunu çözer.</summary>
        public static string ResolveText(ModelDoc2 drw, string sheetName)
        {
            ModelDoc2 model; string cfg;
            ReferencedModel(drw, out model, out cfg);
            string path = drw.GetPathName() ?? "";
            string t = (Settings.Current.QrTemplate ?? "").Replace("\\n", "\n");
            t = t.Replace("{DOSYA}", Path.GetFileNameWithoutExtension(path))
                 .Replace("{YOL}", path)
                 .Replace("{KONF}", cfg)
                 .Replace("{TARIH}", DateTime.Now.ToString("dd.MM.yyyy"))
                 .Replace("{SAYFA}", sheetName ?? "");
            t = model != null ? Fields.ExpandProps(t, model, cfg, drw) : Fields.ExpandProps(t, drw, "");
            // Boş kalan "Etiket: " satırlarını temizle
            var lines = t.Split('\n').Select(l => l.TrimEnd()).Where(l => l.Length > 0 && !l.EndsWith(":")).ToArray();
            return string.Join("\n", lines);
        }

        /// <summary>Çizimin sayfalarına QR resmi ekler; eklenen sayfa sayısını döndürür.</summary>
        public static int InsertQr(ModelDoc2 m)
        {
            Settings s = Settings.Current;
            var drw = (DrawingDoc)m;
            var sheetNames = new List<string>();
            var cur = drw.GetCurrentSheet() as Sheet;
            string current = cur != null ? cur.GetName() : null;
            if (s.QrAllSheets)
            {
                object o = drw.GetSheetNames();
                if (o != null) sheetNames.AddRange(((object[])o).Select(x => x.ToString()));
            }
            else if (current != null) sheetNames.Add(current);

            string tmpDir = Path.Combine(Path.GetTempPath(), "KolayExpert_qr");
            Directory.CreateDirectory(tmpDir);
            int done = 0;
            double size = Math.Max(5, s.QrSizeMm) / 1000.0;
            double mx = Math.Max(0, s.QrMarginXmm) / 1000.0, my = Math.Max(0, s.QrMarginYmm) / 1000.0;

            foreach (string sn in sheetNames)
            {
                try
                {
                    drw.ActivateSheet(sn);
                    drw.EditSheet();
                    m.ClearSelection2(true);
                    var sheet = drw.GetCurrentSheet() as Sheet;
                    double w = 0.42, h = 0.297;
                    var props = sheet == null ? null : sheet.GetProperties2() as double[];
                    if (props != null && props.Length >= 7) { w = props[5]; h = props[6]; }

                    string text = ResolveText(m, sn);
                    if (string.IsNullOrWhiteSpace(text)) text = Path.GetFileNameWithoutExtension(m.GetPathName() ?? "cizim");
                    QrEncoder qr = QrEncoder.Encode(text);
                    string img = Path.Combine(tmpDir, "qr_" + Guid.NewGuid().ToString("N") + ".bmp");
                    qr.SaveImage(img, 8, 2);

                    SketchPicture pic = m.SketchManager.InsertSketchPicture(img);
                    if (pic == null) continue;
                    pic.SetSize(size, size, true);
                    double x = (s.QrPosition == QrCorner.SagUst || s.QrPosition == QrCorner.SagAlt) ? w - mx - size : mx;
                    double y = (s.QrPosition == QrCorner.SagUst || s.QrPosition == QrCorner.SolUst) ? h - my - size : my;
                    pic.SetOrigin(x, y);
                    done++;
                    try { File.Delete(img); } catch { }
                }
                catch { }
            }
            if (current != null) { try { drw.ActivateSheet(current); } catch { } }
            m.ClearSelection2(true);
            m.GraphicsRedraw2();
            return done;
        }
    }
}
