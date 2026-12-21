using System;
using System.Collections.Generic;
using System.Linq;

namespace KolayExpert.Core
{
    /// <summary>Kesilecek bir profil parçası (adet kadar tekrarlanır).</summary>
    public class CutPiece
    {
        public string Name;
        public double Length;   // mm
        public int Qty;
        public CutPiece(string name, double length, int qty) { Name = name; Length = length; Qty = qty; }
    }

    public class CutParams
    {
        /// <summary>Kullanılabilir stok boyları (mm), ör. 6000 ve 12000.</summary>
        public double[] StockLengths = { 6000 };
        /// <summary>Testere/kesim kalınlığı (mm); her kesimde kaybolan pay.</summary>
        public double Kerf = 3;
        /// <summary>Çubuğun başından atılan uç kesimi (mm).</summary>
        public double TrimStart = 10;
        /// <summary>Çubuğun sonundan atılan uç kesimi (mm).</summary>
        public double TrimEnd = 0;
        /// <summary>Bu uzunluktan büyük artıklar fire değil, kullanılabilir artık sayılır (mm).</summary>
        public double MinUsableRemnant = 500;
    }

    public class CutBar
    {
        public double StockLength;
        public readonly List<CutPiece> Cuts = new List<CutPiece>();   // her eleman Qty=1
        public double UsedLength;     // parçalar + kesim payları + uç kesimleri
        public double Remaining { get { return StockLength - UsedLength; } }
        public double PiecesLength { get { return Cuts.Sum(c => c.Length); } }
    }

    public class CutResult
    {
        public readonly List<CutBar> Bars = new List<CutBar>();
        public readonly List<CutPiece> TooLong = new List<CutPiece>();
        public CutParams Params;

        public double TotalStock { get { return Bars.Sum(b => b.StockLength); } }
        public double TotalPieces { get { return Bars.Sum(b => b.PiecesLength); } }
        public double UsableRemnant { get { return Bars.Where(b => b.Remaining >= Params.MinUsableRemnant).Sum(b => b.Remaining); } }
        /// <summary>Gerçek fire: kesim payları + uç kesimleri + kullanılamayacak kadar kısa artıklar.</summary>
        public double Waste { get { return TotalStock - TotalPieces - UsableRemnant; } }
        public double WastePercent { get { return TotalStock <= 0 ? 0 : Waste * 100.0 / TotalStock; } }
    }

    /// <summary>
    /// 1 boyutlu kesim optimizasyonu. Her yeni çubuk için her stok boyu denenir; çubuğa en iyi oturan parça
    /// birleşimi (uzundan kısaya, boşluğu en az bırakacak şekilde) seçilir ve en verimli stok boyu kullanılır.
    /// Sonra fazla boş kalan çubuklar boşaltılmaya çalışılır.
    /// </summary>
    public static class CutOptimizer
    {
        public static CutResult Optimize(IEnumerable<CutPiece> pieces, CutParams p)
        {
            if (p.StockLengths == null || p.StockLengths.Length == 0) throw new ArgumentException("En az bir stok boyu girin.");
            if (p.StockLengths.Any(s => s <= 0)) throw new ArgumentException("Stok boyları sıfırdan büyük olmalı.");
            var result = new CutResult { Params = p };
            double maxUsable = p.StockLengths.Max() - p.TrimStart - p.TrimEnd;

            var remaining = new List<CutPiece>();
            foreach (CutPiece pc in pieces)
            {
                if (pc.Qty <= 0 || pc.Length <= 0) continue;
                for (int i = 0; i < pc.Qty; i++)
                {
                    var one = new CutPiece(pc.Name, pc.Length, 1);
                    if (pc.Length > maxUsable + 1e-9) result.TooLong.Add(one);
                    else remaining.Add(one);
                }
            }
            remaining = remaining.OrderByDescending(x => x.Length).ToList();

            while (remaining.Count > 0)
            {
                CutBar best = null;
                double bestScore = double.MinValue;
                foreach (double stock in p.StockLengths.Distinct().OrderBy(s => s))
                {
                    CutBar bar = FillBar(remaining, stock, p);
                    if (bar.Cuts.Count == 0) continue;
                    // Verim: parça uzunluğu / stok; kullanılabilir artık fire sayılmaz
                    double usable = bar.Remaining >= p.MinUsableRemnant ? bar.Remaining : 0;
                    double score = (bar.PiecesLength + usable) / stock;
                    if (best == null || score > bestScore + 1e-9 ||
                        (Math.Abs(score - bestScore) <= 1e-9 && bar.StockLength > best.StockLength))
                    {
                        best = bar; bestScore = score;
                    }
                }
                if (best == null) break; // olmamalı: TooLong ayrıldı
                foreach (CutPiece c in best.Cuts) remaining.Remove(c);
                result.Bars.Add(best);
            }

            Improve(result, p);
            foreach (CutBar b in result.Bars)
            {
                // Çubuktaki kesimleri uzundan kısaya sırala (okunaklı kesim planı)
                var sorted = b.Cuts.OrderByDescending(c => c.Length).ToList();
                b.Cuts.Clear();
                b.Cuts.AddRange(sorted);
            }
            result.Bars.Sort((a, b) => b.PiecesLength.CompareTo(a.PiecesLength));
            return result;
        }

        /// <summary>Bir parçanın çubukta kapladığı yer: parça + (ilk parça değilse) kesim payı.</summary>
        private static double Cost(CutBar bar, double len, CutParams p)
        {
            return len + (bar.Cuts.Count > 0 ? p.Kerf : 0);
        }

        private static CutBar NewBar(double stock, CutParams p)
        {
            return new CutBar { StockLength = stock, UsedLength = p.TrimStart + p.TrimEnd };
        }

        private static void Add(CutBar bar, CutPiece c, CutParams p)
        {
            bar.UsedLength += Cost(bar, c.Length, p);
            bar.Cuts.Add(c);
        }

        /// <summary>
        /// Çubuğu doldurur: önce uzundan kısaya açgözlü yerleştirme, sonra küçük bir arama ile boşluğu kapatmaya çalışır.
        /// </summary>
        private static CutBar FillBar(List<CutPiece> remaining, double stock, CutParams p)
        {
            CutBar greedy = NewBar(stock, p);
            foreach (CutPiece c in remaining)
                if (Cost(greedy, c.Length, p) <= greedy.Remaining + 1e-9) Add(greedy, c, p);

            // Farklı uzunluklar arasında sınırlı derinlikte arama: açgözlü sonuçtan daha az boşluk bırakan birleşim var mı?
            var distinct = remaining.GroupBy(r => r.Length).Select(g => new { Len = g.Key, Items = g.ToList() })
                                    .OrderByDescending(g => g.Len).ToList();

            var counts = new int[distinct.Count];
            var bestCounts = (int[])counts.Clone();
            double bestGap = greedy.Remaining;
            int nodes = 0;
            double cap = stock - p.TrimStart - p.TrimEnd;

            Action<int, double, int> search = null;
            search = (idx, used, n) =>
            {
                if (++nodes > 20000) return;
                double gap = cap - used;
                if (gap < bestGap - 1e-9) { bestGap = gap; Array.Copy(counts, bestCounts, counts.Length); }
                if (bestGap <= 1e-9 || idx >= distinct.Count) return;
                for (int i = idx; i < distinct.Count; i++)
                {
                    double add = distinct[i].Len + (n > 0 ? p.Kerf : 0);
                    if (add > gap + 1e-9 || counts[i] >= distinct[i].Items.Count) continue;
                    counts[i]++;
                    search(i, used + add, n + 1);
                    counts[i]--;
                    if (nodes > 20000 || bestGap <= 1e-9) return;
                }
            };
            search(0, 0, 0);

            if (bestGap >= greedy.Remaining - 1e-9) return greedy;
            CutBar bar = NewBar(stock, p);
            for (int i = 0; i < distinct.Count; i++)
                for (int k = 0; k < bestCounts[i]; k++) Add(bar, distinct[i].Items[k], p);
            return bar;
        }

        /// <summary>En boş çubukların parçalarını diğer çubukların boşluklarına taşıyarak çubuk sayısını azaltmaya çalışır.</summary>
        private static void Improve(CutResult r, CutParams p)
        {
            bool changed = true;
            while (changed)
            {
                changed = false;
                foreach (CutBar victim in r.Bars.OrderBy(b => b.PiecesLength).ToList())
                {
                    var others = r.Bars.Where(b => b != victim).ToList();
                    var plan = new List<KeyValuePair<CutPiece, CutBar>>();
                    var extra = others.ToDictionary(b => b, b => 0.0);
                    var extraCount = others.ToDictionary(b => b, b => 0);
                    bool ok = true;
                    foreach (CutPiece c in victim.Cuts.OrderByDescending(c => c.Length))
                    {
                        CutBar target = others
                            .Where(b => c.Length + ((b.Cuts.Count + extraCount[b]) > 0 ? p.Kerf : 0) <= b.Remaining - extra[b] + 1e-9)
                            .OrderBy(b => b.Remaining - extra[b])
                            .FirstOrDefault();
                        if (target == null) { ok = false; break; }
                        extra[target] += c.Length + ((target.Cuts.Count + extraCount[target]) > 0 ? p.Kerf : 0);
                        extraCount[target]++;
                        plan.Add(new KeyValuePair<CutPiece, CutBar>(c, target));
                    }
                    if (!ok) continue;
                    foreach (var kv in plan) Add(kv.Value, kv.Key, p);
                    r.Bars.Remove(victim);
                    changed = true;
                    break;
                }
            }
        }

        /// <summary>Çubuktaki kesimleri "1200 ×2 + 800" biçiminde özetler.</summary>
        public static string Describe(CutBar bar)
        {
            return string.Join(" + ", bar.Cuts.GroupBy(c => c.Length).OrderByDescending(g => g.Key)
                .Select(g => Fmt(g.Key) + (g.Count() > 1 ? " ×" + g.Count() : "")));
        }

        public static string Fmt(double mm)
        {
            return Math.Round(mm, 1).ToString("0.#", System.Globalization.CultureInfo.CurrentCulture);
        }
    }
}
