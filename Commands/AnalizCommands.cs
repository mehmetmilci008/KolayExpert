using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using SolidWorks.Interop.sldworks;
using KolayExpert.Core;

namespace KolayExpert.Commands
{
    /// <summary>v2.5: Stok Ölçüsü, Eksik Özellik, Nerede Kullanılıyor.</summary>
    public static class AnalizCommands
    {
        internal static ModelDoc2 RequireModel()
        {
            ModelDoc2 m = Sw.Active;
            if (!Sw.IsPart(m) && !Sw.IsAssembly(m)) { Ui.Warn("Bir parça veya montaj açın."); return null; }
            return m;
        }

        internal static string Display(CompInfo c)
        {
            return string.IsNullOrEmpty(c.Config) ? c.FileName : c.FileName + " [" + c.Config + "]";
        }

        internal static string Mm(double v) { return Sw.Num(v, 1); }

        // ==================================================================
        //  Stok ölçüsü (sınır kutusu)
        // ==================================================================
        public static void StockSize()
        {
            ModelDoc2 m = RequireModel();
            if (m == null) return;
            Settings s = Settings.Current;
            string[] v = Ui.EditValues("Stok Ölçüsü",
                "Her parçanın sınır kutusu (parça eksenlerine göre) hesaplanır, büyükten küçüğe sıralanıp özelliklere yazılır.",
                new[] { "Her ölçüye ek pay (mm)", "Yukarı yuvarla (mm)", "Boy özelliği", "En özelliği", "Yükseklik özelliği", "Ölçü metni özelliği" },
                new[] { Ui.Fmt(s.BoxAllowance), Ui.Fmt(s.BoxRoundTo), s.BoxPropLength, s.BoxPropWidth, s.BoxPropHeight, s.BoxPropSize });
            if (v == null) return;
            double allow = Ui.Num(v[0]), round = Ui.Num(v[1]);
            if (double.IsNaN(allow) || allow < 0 || double.IsNaN(round) || round < 0) { Ui.Warn("Pay ve yuvarlama sıfır veya pozitif olmalı."); return; }
            s.BoxAllowance = allow; s.BoxRoundTo = round;
            s.BoxPropLength = v[2].Trim(); s.BoxPropWidth = v[3].Trim(); s.BoxPropHeight = v[4].Trim(); s.BoxPropSize = v[5].Trim();
            s.Save();

            var form = new ListeForm("Stok Ölçüsü", "Değerler parçalara yazıldı (dokümanlar değişti olarak işaretlenir; kalıcı olması için kaydedin).",
                new[] { "Parça", "Konfigürasyon", "Adet", "Boy", "En", "Yükseklik", "Yazıldığı yer" });
            form.OpenAction = p => CutList.OpenVisible(p);
            int n = 0;
            Cursor.Current = Cursors.WaitCursor;
            try
            {
                foreach (CompInfo pr in Sw.PartsOfActive(m, false))
                {
                    n++;
                    double[] d = null;
                    string where = "";
                    Sw.WithConfig(pr.Model, pr.Config, delegate
                    {
                        var box = ((PartDoc)pr.Model).GetPartBox(true) as double[];
                        if (box == null || box.Length < 6) return;
                        d = new[] { box[3] - box[0], box[4] - box[1], box[5] - box[2] }
                            .Select(x => RoundUp(Math.Abs(x) * 1000.0 + allow, round)).OrderByDescending(x => x).ToArray();
                        // Birden çok konfigürasyonu olan parçada her konfigürasyonun ölçüsü ayrı tutulur
                        string cfg = CutList.ConfigCount(pr.Model) > 1 ? Sw.ActiveConfigName(pr.Model) : "";
                        where = cfg == "" ? "Dosya geneli" : "Konfigürasyon: " + cfg;
                        if (s.BoxPropLength != "") Sw.SetProp(pr.Model, s.BoxPropLength, Mm(d[0]), cfg);
                        if (s.BoxPropWidth != "") Sw.SetProp(pr.Model, s.BoxPropWidth, Mm(d[1]), cfg);
                        if (s.BoxPropHeight != "") Sw.SetProp(pr.Model, s.BoxPropHeight, Mm(d[2]), cfg);
                        if (s.BoxPropSize != "") Sw.SetProp(pr.Model, s.BoxPropSize, Mm(d[0]) + " x " + Mm(d[1]) + " x " + Mm(d[2]), cfg);
                    });
                    if (d == null) form.AddRow(pr.Path, pr.FileName, pr.Config, pr.Qty, "", "", "", "Gövde yok, atlandı");
                    else form.AddRow(pr.Path, pr.FileName, pr.Config, pr.Qty, d[0], d[1], d[2], where);
                }
            }
            finally { Cursor.Current = Cursors.Default; }
            if (n == 0) { form.Dispose(); Ui.Warn("Parça bulunamadı."); return; }
            form.Show(Ui.Owner);
        }

        private static double RoundUp(double v, double step)
        {
            if (step <= 0) return Math.Round(v, 1);
            return Math.Round(Math.Ceiling(Math.Round(v / step, 6)) * step, 3);
        }

        // ==================================================================
        //  Eksik özellik denetimi
        // ==================================================================
        public static void MissingProps()
        {
            ModelDoc2 m = RequireModel();
            if (m == null) return;
            Settings s = Settings.Current;
            string[] v = Ui.EditValues("Eksik Özellik", "Bu özellikleri boş olan veya hiç olmayan parçalar listelenir (konfigürasyona özel ya da dosya geneli).",
                new[] { "Zorunlu özellikler (; ile)" }, new[] { s.RequiredPropertyNames });
            if (v == null) return;
            string[] req = Sw.Split(v[0]);
            if (req.Length == 0) { Ui.Warn("En az bir özellik adı girin."); return; }
            s.RequiredPropertyNames = string.Join(";", req); s.Save();

            List<CompInfo> parts;
            var rows = new List<object[]>();
            Cursor.Current = Cursors.WaitCursor;
            try
            {
                parts = Sw.PartsOfActive(m, false);
                foreach (CompInfo pr in parts)
                {
                    string[] missing = req.Where(r => string.IsNullOrWhiteSpace(Sw.GetPropAny(pr.Model, pr.Config, new[] { r }))).ToArray();
                    if (missing.Length > 0) rows.Add(new object[] { pr.Path, pr.FileName, pr.Config, pr.Qty, string.Join(", ", missing) });
                }
            }
            finally { Cursor.Current = Cursors.Default; }
            if (rows.Count == 0) { Ui.Info(parts.Count + " parçanın hepsinde zorunlu özellikler dolu."); return; }
            var form = new ListeForm("Eksik Özellik", parts.Count + " parçadan " + rows.Count + " tanesinde eksik var. Çift tıklayınca parça açılır.",
                new[] { "Parça", "Konfigürasyon", "Adet", "Eksik özellikler" });
            form.OpenAction = p => CutList.OpenVisible(p);
            foreach (object[] r in rows) form.AddRow((string)r[0], r.Skip(1).ToArray());
            form.Show(Ui.Owner);
        }

        // ==================================================================
        //  Nerede kullanılıyor
        // ==================================================================
        public static void WhereUsed()
        {
            ModelDoc2 m = Sw.Active;
            if (m == null) { Ui.Warn("Aranacak parçayı veya montajı açın (montajda bir bileşen seçebilirsiniz)."); return; }
            string target = m.GetPathName();
            if (Sw.IsAssembly(m))
            {
                Component2 c = Sw.SelectedComponent(m);
                if (c != null) target = c.GetPathName();
            }
            if (string.IsNullOrEmpty(target)) { Ui.Warn("Doküman henüz kaydedilmemiş."); return; }

            Settings s = Settings.Current;
            string start = Directory.Exists(s.WhereUsedFolder) ? s.WhereUsedFolder : Path.GetDirectoryName(Path.GetDirectoryName(target) ?? "") ?? "";
            string folder = Ui.PickFolder("'" + Path.GetFileName(target) + "' hangi klasördeki montaj ve teknik resimlerde aransın?", start);
            if (folder == null) return;
            bool sub = Ui.Ask("Alt klasörler de taransın mı?");
            s.WhereUsedFolder = folder; s.Save();

            string[] files;
            try
            {
                files = Directory.EnumerateFiles(folder, "*.*", sub ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly)
                    .Where(f => f.EndsWith(".sldasm", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".slddrw", StringComparison.OrdinalIgnoreCase))
                    .Where(f => !Path.GetFileName(f).StartsWith("~$")).ToArray();
            }
            catch (Exception ex) { Ui.Warn("Klasör okunamadı:\r\n" + ex.Message); return; }
            if (files.Length == 0) { Ui.Warn("Klasörde montaj veya teknik resim yok."); return; }

            // Her dosyanın doğrudan referanslarını oku (dosyalar açılmadan), sonra ters dizin kur
            var parents = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);   // tam yol → kullananlar
            var byName = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);    // dosya adı → kullananlar
            int unreadable = 0;
            using (var pg = new ProgressForm("Nerede Kullanılıyor", files.Length))
            {
                pg.Show(Ui.Owner);
                for (int i = 0; i < files.Length; i++)
                {
                    pg.Step(i, (i + 1) + "/" + files.Length + "  " + Path.GetFileName(files[i]));
                    if (pg.Cancelled) return;
                    string[] deps = CutList.Dependencies(files[i]);
                    if (deps == null) { unreadable++; continue; }
                    foreach (string d in deps)
                    {
                        AddTo(parents, d, files[i]);
                        AddTo(byName, Path.GetFileName(d), files[i]);
                    }
                }
            }

            var form = new ListeForm("Nerede Kullanılıyor", Path.GetFileName(target) + " — " + files.Length + " dosya tarandı" +
                (unreadable > 0 ? ", " + unreadable + " dosya okunamadı" : "") + ". Çift tıklayınca dosya açılır.",
                new[] { "Dosya", "Tür", "Seviye", "Üzerinden", "Klasör", "Eşleşme" });
            form.OpenAction = p => CutList.OpenVisible(p);

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { target };
            var queue = new Queue<KeyValuePair<string, int>>();
            queue.Enqueue(new KeyValuePair<string, int>(target, 0));
            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                List<string> users;
                bool exact = parents.TryGetValue(cur.Key, out users);
                if (!exact && !byName.TryGetValue(Path.GetFileName(cur.Key), out users)) continue;
                foreach (string u in users.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    if (!seen.Add(u)) continue;
                    bool drw = u.EndsWith(".slddrw", StringComparison.OrdinalIgnoreCase);
                    int level = cur.Value + 1;
                    form.AddRow(u, Path.GetFileName(u), drw ? "Teknik resim" : "Montaj", level == 1 ? "Doğrudan" : level + ". seviye",
                        level == 1 ? "" : Path.GetFileName(cur.Key), Path.GetDirectoryName(u), exact ? "Tam yol" : "Yalnız dosya adı");
                    if (!exact) form.Highlight(form.RowCount - 1, Color.LightYellow);
                    if (!drw) queue.Enqueue(new KeyValuePair<string, int>(u, level));
                }
            }
            if (form.RowCount == 0) { form.Dispose(); Ui.Info(Path.GetFileName(target) + " bu klasördeki hiçbir montajda veya teknik resimde kullanılmıyor."); return; }
            form.Show(Ui.Owner);
        }

        private static void AddTo(Dictionary<string, List<string>> d, string key, string val)
        {
            List<string> l;
            if (!d.TryGetValue(key, out l)) { l = new List<string>(); d[key] = l; }
            l.Add(val);
        }
    }
}
