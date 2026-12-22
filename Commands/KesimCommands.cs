using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;
using KolayExpert.Core;

namespace KolayExpert.Commands
{
    /// <summary>v2.5: Profil Kesim (1B kesim optimizasyonu) ve Sac Yerleşim (dikdörtgen yerleşim).</summary>
    public static class KesimCommands
    {
        public static void ProfileCut()
        {
            var f = new CutForm(CollectProfiles);
            ModelDoc2 m = Sw.Active;
            if (Sw.IsPart(m) || Sw.IsAssembly(m))
            {
                Cursor.Current = Cursors.WaitCursor;
                try { var rows = CollectProfiles(); if (rows != null && rows.Count > 0) f.AddRows(rows); }
                finally { Cursor.Current = Cursors.Default; }
            }
            f.Show(Ui.Owner);
        }

        public static void SheetNest()
        {
            var f = new NestForm(CollectSheets);
            ModelDoc2 m = Sw.Active;
            if (Sw.IsPart(m) || Sw.IsAssembly(m))
            {
                Cursor.Current = Cursors.WaitCursor;
                try { var rows = CollectSheets(); if (rows != null && rows.Count > 0) f.AddRows(rows); }
                finally { Cursor.Current = Cursors.Default; }
            }
            f.Show(Ui.Owner);
        }

        private static readonly Regex Suffix = new Regex(@"\s*\(\d+\)\s*$", RegexOptions.Compiled);

        /// <summary>Kaynaklı yapı kesim listelerinden profil, parça, boy, adet satırları.</summary>
        private static List<string[]> CollectProfiles()
        {
            ModelDoc2 m = AnalizCommands.RequireModel();
            if (m == null) return null;
            var rows = new List<string[]>();
            foreach (CompInfo pr in Sw.PartsOfActive(m, false))
            {
                Sw.WithConfig(pr.Model, pr.Config, delegate
                {
                    double k = Sw.LengthUnitToMm(pr.Model);
                    foreach (Feature folder in CutList.Folders(pr.Model))
                    {
                        var bf = folder.GetSpecificFeature2() as BodyFolder;
                        if (bf == null || bf.GetCutListType() != (int)swCutListType_e.swWeldmentCutlist) continue;
                        Dictionary<string, string> p = CutList.Props(folder);
                        string lenS = CutList.Find(p, n => n == "length" || n == "uzunluk");
                        if (lenS == "") lenS = CutList.Find(p, n => (n.Contains("length") || n.Contains("uzunlu")) && !CutList.IsBox(n) && !n.Contains("total") && !n.Contains("toplam"));
                        double len = Sw.ParseNumber(lenS) * k;
                        if (double.IsNaN(len) || len <= 0) continue;
                        string desc = CutList.Find(p, n => n == "description" || n == "aciklama" || n == "tanim");
                        if (desc == "") desc = Suffix.Replace(folder.Name, "");
                        string mat = CutList.Find(p, n => n == "material" || n == "malzeme");
                        int qty = Math.Max(1, bf.GetBodyCount()) * pr.Qty;
                        rows.Add(new[] { desc + (mat == "" ? "" : " / " + mat), AnalizCommands.Display(pr), AnalizCommands.Mm(len), qty.ToString() });
                    }
                });
            }
            if (rows.Count == 0) Ui.Warn("Aktif dokümanda boy bilgisi olan kaynaklı yapı (profil) kesim listesi bulunamadı. Listeyi elle girebilirsiniz.");
            // Aynı profil + parça + boy satırlarını birleştir
            return rows.GroupBy(r => r[0] + "|" + r[1] + "|" + r[2])
                       .Select(g => new[] { g.First()[0], g.First()[1], g.First()[2], g.Sum(r => int.Parse(r[3])).ToString() })
                       .OrderBy(r => r[0]).ThenByDescending(r => Ui.Num(r[2])).ToList();
        }

        /// <summary>Sac metal kesim listelerinden grup (malzeme + kalınlık), parça, açınım boy/en, adet.</summary>
        private static List<string[]> CollectSheets()
        {
            ModelDoc2 m = AnalizCommands.RequireModel();
            if (m == null) return null;
            var rows = new List<string[]>();
            var skipped = new List<string>();
            foreach (CompInfo pr in Sw.PartsOfActive(m, false))
            {
                Sw.WithConfig(pr.Model, pr.Config, delegate
                {
                    double k = Sw.LengthUnitToMm(pr.Model);
                    int sheets = 0, missing = 0, missingQty = 0;
                    foreach (Feature folder in CutList.Folders(pr.Model))
                    {
                        var bf = folder.GetSpecificFeature2() as BodyFolder;
                        if (bf == null || bf.GetCutListType() != (int)swCutListType_e.swSheetmetalCutlist) continue;
                        sheets++;
                        Dictionary<string, string> p = CutList.Props(folder);
                        double len = Sw.ParseNumber(CutList.Find(p, CutList.IsBoxLength)) * k;
                        double wid = Sw.ParseNumber(CutList.Find(p, CutList.IsBoxWidth)) * k;
                        double thk = Sw.ParseNumber(CutList.Find(p, CutList.IsThickness)) * k;
                        if (!(len > 0) || !(wid > 0))
                        {
                            missing++; missingQty = Math.Max(1, bf.GetBodyCount()) * pr.Qty;
                            Log.Write("Sac Yerleşim: açınım ölçüsü yok " + AnalizCommands.Display(pr) + " → " +
                                      string.Join("; ", p.Select(x => x.Key + "=" + x.Value)));
                            continue;
                        }
                        string mat = CutList.Find(p, n => n == "material" || n == "malzeme");
                        string grp = (mat == "" ? "Sac" : mat) + (double.IsNaN(thk) ? "" : " " + AnalizCommands.Mm(thk) + " mm");
                        int qty = Math.Max(1, bf.GetBodyCount()) * pr.Qty;
                        rows.Add(new[] { grp, AnalizCommands.Display(pr), AnalizCommands.Mm(len), AnalizCommands.Mm(wid), qty.ToString() });
                    }
                    if (missing == 0) return;
                    // Özellik yoksa: tek sac gövdeli parçada ölçüyü açınımın gövde kutusundan al
                    SheetInfo si = sheets == 1 ? SheetMetal.Read(pr.Model, pr.Config) : null;
                    if (si == null || !(si.FlatLengthMm > 0) || !(si.FlatWidthMm > 0)) { skipped.Add(AnalizCommands.Display(pr)); return; }
                    rows.Add(new[] { (string.IsNullOrEmpty(si.Material) ? "Sac" : si.Material) + (double.IsNaN(si.ThicknessMm) ? "" : " " + AnalizCommands.Mm(si.ThicknessMm) + " mm"),
                                     AnalizCommands.Display(pr), AnalizCommands.Mm(si.FlatLengthMm), AnalizCommands.Mm(si.FlatWidthMm), missingQty.ToString() });
                });
            }
            if (skipped.Count > 0)
                Ui.Warn("Şu sac parçalarda açınım ölçüsü bulunamadı, listeye alınmadı:\r\n\r\n" +
                        string.Join("\r\n", skipped.Distinct().Take(20)) + (skipped.Count > 20 ? "\r\n..." : "") +
                        "\r\n\r\nParçayı açıp kesim listesini güncelleyin veya ölçüleri elle girin.");
            else if (rows.Count == 0)
                Ui.Warn("Aktif dokümanda sac metal parça bulunamadı. Ölçüleri elle girebilirsiniz.");
            return rows.GroupBy(r => r[0] + "|" + r[1] + "|" + r[2] + "|" + r[3])
                       .Select(g => new[] { g.First()[0], g.First()[1], g.First()[2], g.First()[3], g.Sum(r => int.Parse(r[4])).ToString() })
                       .OrderBy(r => r[0]).ToList();
        }
    }
}
