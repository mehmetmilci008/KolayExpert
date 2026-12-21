using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using KolayExpert.Core;

namespace KolayExpert.KesimTest
{
    /// <summary>SolidWorks gerektirmeyen çekirdek testleri. Çalıştırma: tools\kesim-test\test.bat</summary>
    internal static class Program
    {
        private static int _pass, _fail;

        private static int Main()
        {
            Run("Kesim: tam oturan parçalar fire bırakmaz", CutExact);
            Run("Kesim: testere payı hesaba katılır", CutKerf);
            Run("Kesim: stoktan uzun parça ayrı raporlanır", CutTooLong);
            Run("Kesim: bilinen en iyi çözüm bulunur", CutKnownOptimum);
            Run("Kesim: rastgele örneklerde kapasite ve adet doğru", CutRandomInvariants);
            Run("Kesim: kullanılabilir artık fire sayılmaz", CutUsableRemnant);
            Run("Kesim: birden çok stok boyundan verimli olan seçilir", CutMultiStock);
            Run("Kesim: 1500 parça birkaç saniyede biter", CutPerformance);
            Run("Yerleşim: tam ızgara tek saca sığar", NestGrid);
            Run("Yerleşim: döndürme izni", NestRotation);
            Run("Yerleşim: rastgele örneklerde çakışma yok, boşluklar korunur", NestRandomInvariants);
            Run("Yerleşim: sacdan büyük parça ayrı raporlanır", NestTooLarge);
            Run("Excel: dosya geçerli bir xlsx paketi", XlsxValid);
            Console.WriteLine();
            Console.WriteLine(_fail == 0 ? "TÜM TESTLER GEÇTİ (" + _pass + ")" : _fail + " TEST BAŞARISIZ, " + _pass + " geçti");
            return _fail == 0 ? 0 : 1;
        }

        private static void Run(string name, Action t)
        {
            try { t(); _pass++; Console.WriteLine("  ok    " + name); }
            catch (Exception ex) { _fail++; Console.WriteLine("  HATA  " + name + "\n        " + ex.Message); }
        }

        private static void Check(bool cond, string msg) { if (!cond) throw new Exception(msg); }

        // ------------------------------------------------------------------ kesim
        private static CutParams P(double kerf = 0, double trim = 0, params double[] stocks)
        {
            return new CutParams { StockLengths = stocks.Length == 0 ? new[] { 6000.0 } : stocks, Kerf = kerf, TrimStart = trim, TrimEnd = 0, MinUsableRemnant = 500 };
        }

        private static void CutExact()
        {
            CutResult r = CutOptimizer.Optimize(new[] { new CutPiece("A", 3000, 4) }, P());
            Check(r.Bars.Count == 2, "2 çubuk bekleniyordu, " + r.Bars.Count);
            Check(Math.Abs(r.Waste) < 1e-6, "fire 0 olmalı: " + r.Waste);
        }

        private static void CutKerf()
        {
            Check(CutOptimizer.Optimize(new[] { new CutPiece("A", 500, 2) }, P(5, 0, 1000)).Bars.Count == 2, "500+5+500 > 1000 iki çubuk olmalı");
            Check(CutOptimizer.Optimize(new[] { new CutPiece("A", 495, 2) }, P(5, 0, 1000)).Bars.Count == 1, "495+5+495 = 995 tek çubuk olmalı");
            Check(CutOptimizer.Optimize(new[] { new CutPiece("A", 495, 2) }, P(5, 10, 1000)).Bars.Count == 2, "uç kesimi 10 ile 1005 > 1000 iki çubuk olmalı");
        }

        private static void CutTooLong()
        {
            CutResult r = CutOptimizer.Optimize(new[] { new CutPiece("Uzun", 6500, 2), new CutPiece("K", 1000, 1) }, P());
            Check(r.TooLong.Count == 2, "2 uzun parça raporlanmalı");
            Check(r.Bars.Count == 1 && r.Bars[0].Cuts.Count == 1, "kısa parça kesilmeli");
        }

        private static void CutKnownOptimum()
        {
            // Açgözlü (uzundan kısaya ilk sığan) yöntemin 4 çubuk kullandığı, en iyisinin 3 olduğu örnek:
            // 6000'lik çubuklara 3500, 3000, 2500, 2500, 2000, 1500, 1500, 1500 → en iyi: 3500+2500 | 3000+1500+1500 | 2500+2000+1500
            var pieces = new[] { 3500, 3000, 2500, 2500, 2000, 1500, 1500, 1500 }.Select((l, i) => new CutPiece("P" + i, l, 1));
            CutResult r = CutOptimizer.Optimize(pieces, P());
            Check(r.Bars.Count == 3, "3 çubuk bekleniyordu, " + r.Bars.Count);

            // 10 tam çubuğu rastgele bölüp karıştır: en iyi çözüm 10 çubuk
            var rnd = new Random(7);
            var list = new List<CutPiece>();
            for (int b = 0; b < 10; b++)
            {
                double left = 6000;
                while (left > 0)
                {
                    double l = left < 900 ? left : Math.Round(300 + rnd.NextDouble() * Math.Min(2500, left - 300));
                    if (left - l < 300 && left - l > 0) l = left;
                    list.Add(new CutPiece("R" + list.Count, l, 1));
                    left -= l;
                }
            }
            CutResult r2 = CutOptimizer.Optimize(list.OrderBy(x => rnd.Next()), P());
            Check(r2.Bars.Count <= 10, "10 çubukta çözülebilir örnekte " + r2.Bars.Count + " çubuk kullanıldı");
        }

        private static void CutRandomInvariants()
        {
            var rnd = new Random(1);
            for (int t = 0; t < 300; t++)
            {
                var stocks = rnd.Next(3) == 0 ? new[] { 6000.0, 12000.0 } : new[] { 6000.0 };
                var p = P(rnd.Next(0, 6), rnd.Next(0, 20), stocks);
                p.TrimEnd = rnd.Next(0, 10);
                var pieces = Enumerable.Range(0, rnd.Next(1, 25))
                    .Select(i => new CutPiece("P" + i, Math.Round(50 + rnd.NextDouble() * 6500), rnd.Next(1, 6))).ToList();
                CutResult r = CutOptimizer.Optimize(pieces, p);

                var expected = pieces.SelectMany(pc => Enumerable.Repeat(pc.Name + "|" + pc.Length, pc.Qty)).OrderBy(x => x).ToList();
                var got = r.Bars.SelectMany(b => b.Cuts).Concat(r.TooLong).Select(c => c.Name + "|" + c.Length).OrderBy(x => x).ToList();
                Check(expected.SequenceEqual(got), "örnek " + t + ": parçalar eksik veya fazla");
                foreach (CutBar b in r.Bars)
                {
                    double used = p.TrimStart + p.TrimEnd + b.PiecesLength + p.Kerf * Math.Max(0, b.Cuts.Count - 1);
                    Check(Math.Abs(used - b.UsedLength) < 1e-6, "örnek " + t + ": kullanılan uzunluk tutarsız");
                    Check(b.UsedLength <= b.StockLength + 1e-6, "örnek " + t + ": çubuk kapasitesi aşıldı");
                    Check(stocks.Contains(b.StockLength), "örnek " + t + ": bilinmeyen stok boyu");
                }
                foreach (CutPiece c in r.TooLong)
                    Check(c.Length > stocks.Max() - p.TrimStart - p.TrimEnd, "örnek " + t + ": sığan parça uzun sayıldı");
            }
        }

        private static void CutUsableRemnant()
        {
            CutResult r = CutOptimizer.Optimize(new[] { new CutPiece("A", 4000, 1) }, P());
            Check(Math.Abs(r.UsableRemnant - 2000) < 1e-6, "2000 mm kullanılabilir artık olmalı");
            Check(Math.Abs(r.Waste) < 1e-6, "kullanılabilir artık fire sayılmamalı");
            CutResult r2 = CutOptimizer.Optimize(new[] { new CutPiece("A", 5700, 1) }, P());
            Check(Math.Abs(r2.Waste - 300) < 1e-6, "500'den kısa artık fire olmalı");
        }

        private static void CutMultiStock()
        {
            // 7 × 1700: 6000'lik çubuğa 3 tane (5100) sığar, 12000'liğe 7 tane (11900). 12000 daha verimli.
            CutResult r = CutOptimizer.Optimize(new[] { new CutPiece("A", 1700, 7) }, P(0, 0, 6000, 12000));
            Check(r.Bars.Count == 1 && r.Bars[0].StockLength == 12000, "tek 12000'lik çubuk bekleniyordu");
        }

        private static void CutPerformance()
        {
            var rnd = new Random(11);
            var pieces = Enumerable.Range(0, 300).Select(i => new CutPiece("P" + i, Math.Round(100 + rnd.NextDouble() * 5000), 5)).ToList();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            CutResult r = CutOptimizer.Optimize(pieces, P(3, 10, 6000, 12000));
            sw.Stop();
            Check(sw.Elapsed.TotalSeconds < 10, "çok yavaş: " + sw.Elapsed.TotalSeconds.ToString("0.0") + " s");
            Check(r.Bars.Sum(b => b.Cuts.Count) == 1500, "tüm parçalar kesilmeli");
            Console.WriteLine("        (" + sw.Elapsed.TotalSeconds.ToString("0.00") + " s, " + r.Bars.Count + " çubuk, fire %" + r.WastePercent.ToString("0.0") + ")");
        }

        // ------------------------------------------------------------------ yerleşim
        private static void NestGrid()
        {
            var p = new NestParams { SheetLength = 1000, SheetWidth = 500, Gap = 0, Margin = 0 };
            NestResult r = RectNester.Nest(new[] { new NestPart("K", 250, 250, 8) }, p);
            Check(r.Sheets.Count == 1, "tek sac bekleniyordu, " + r.Sheets.Count);
            Check(Math.Abs(r.Sheets[0].Utilization - 100) < 1e-6, "%100 doluluk bekleniyordu");
        }

        private static void NestRotation()
        {
            var p = new NestParams { SheetLength = 1000, SheetWidth = 500, Gap = 0, Margin = 0, AllowRotation = true };
            NestResult r = RectNester.Nest(new[] { new NestPart("D", 400, 900, 1) }, p);
            Check(r.Sheets.Count == 1 && r.Sheets[0].Parts[0].Rotated, "parça döndürülerek yerleşmeli");
            p.AllowRotation = false;
            NestResult r2 = RectNester.Nest(new[] { new NestPart("D", 400, 900, 1) }, p);
            Check(r2.TooLarge.Count == 1 && r2.Sheets.Count == 0, "döndürme kapalıyken sığmamalı");
        }

        private static void NestRandomInvariants()
        {
            var rnd = new Random(3);
            for (int t = 0; t < 200; t++)
            {
                var p = new NestParams { SheetLength = 2000 + rnd.Next(2000), SheetWidth = 1000 + rnd.Next(1000), Gap = rnd.Next(0, 20), Margin = rnd.Next(0, 20), AllowRotation = rnd.Next(2) == 0 };
                var parts = Enumerable.Range(0, rnd.Next(1, 15))
                    .Select(i => new NestPart("N" + i, 20 + rnd.Next(1500), 20 + rnd.Next(900), rnd.Next(1, 5))).ToList();
                NestResult r = RectNester.Nest(parts, p);
                int placed = r.Sheets.Sum(s => s.Parts.Count) + r.TooLarge.Count;
                Check(placed == parts.Sum(x => x.Qty), "örnek " + t + ": adet tutmuyor");
                foreach (NestSheet s in r.Sheets)
                {
                    foreach (NestPlacement a in s.Parts)
                    {
                        Check(a.X >= p.Margin - 1e-6 && a.Y >= p.Margin - 1e-6 &&
                              a.X + a.W <= p.SheetLength - p.Margin + 1e-6 && a.Y + a.H <= p.SheetWidth - p.Margin + 1e-6,
                              "örnek " + t + ": parça sac kenar boşluğunu aşıyor");
                        foreach (NestPlacement b in s.Parts)
                        {
                            if (ReferenceEquals(a, b)) continue;
                            bool apart = a.X + a.W + p.Gap <= b.X + 1e-6 || b.X + b.W + p.Gap <= a.X + 1e-6 ||
                                         a.Y + a.H + p.Gap <= b.Y + 1e-6 || b.Y + b.H + p.Gap <= a.Y + 1e-6;
                            Check(apart, "örnek " + t + ": parçalar çakışıyor veya boşluk az");
                        }
                    }
                }
            }
        }

        private static void NestTooLarge()
        {
            var p = new NestParams { SheetLength = 1000, SheetWidth = 500, Gap = 10, Margin = 10 };
            NestResult r = RectNester.Nest(new[] { new NestPart("B", 1200, 100, 2), new NestPart("K", 100, 100, 1) }, p);
            Check(r.TooLarge.Count == 2 && r.Sheets.Count == 1, "2 büyük parça ayrılmalı, küçük parça yerleşmeli");
        }

        // ------------------------------------------------------------------ excel
        private static void XlsxValid()
        {
            string path = Path.Combine(Path.GetTempPath(), "ke_test_" + Guid.NewGuid().ToString("N") + ".xlsx");
            try
            {
                var w = new XlsxWriter { Title = "Deneme", SheetName = "Kesim" };
                w.SetHeaders(new[] { "Profil", "Boy" });
                w.AddRow(new object[] { "Kutu 40x40x3", 1200.0 });
                w.AddFooterLine("Toplam", "1200");
                w.Save(path);
                using (ZipArchive z = ZipFile.OpenRead(path))
                {
                    Check(z.GetEntry("xl/worksheets/sheet1.xml") != null, "sayfa yok");
                    using (var sr = new StreamReader(z.GetEntry("xl/worksheets/sheet1.xml").Open()))
                        Check(sr.ReadToEnd().Contains("Kutu 40x40x3"), "hücre içeriği yok");
                }
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }
    }
}
