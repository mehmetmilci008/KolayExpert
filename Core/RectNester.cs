using System;
using System.Collections.Generic;
using System.Linq;

namespace KolayExpert.Core
{
    /// <summary>Yerleştirilecek sac parça (açınımının dikdörtgen ölçüsü).</summary>
    public class NestPart
    {
        public string Name;
        public double Length;  // mm (uzun kenar olması gerekmez)
        public double Width;   // mm
        public int Qty;
        public NestPart(string name, double length, double width, int qty) { Name = name; Length = length; Width = width; Qty = qty; }
    }

    public class NestParams
    {
        public double SheetLength = 3000;  // X yönü
        public double SheetWidth = 1500;   // Y yönü
        /// <summary>Parçalar arası boşluk (mm).</summary>
        public double Gap = 10;
        /// <summary>Sac kenarından boşluk (mm).</summary>
        public double Margin = 10;
        public bool AllowRotation = true;
    }

    public class NestPlacement
    {
        public string Name;
        public double X, Y;        // sol alt köşe, sac kenarından (mm)
        public double W, H;        // yerleşmiş ölçü (dönmüşse yer değiştirmiş)
        public bool Rotated;
    }

    public class NestSheet
    {
        public double Length, Width;
        public readonly List<NestPlacement> Parts = new List<NestPlacement>();
        public double UsedArea { get { return Parts.Sum(p => p.W * p.H); } }
        public double Utilization { get { return Length * Width <= 0 ? 0 : UsedArea * 100.0 / (Length * Width); } }
        internal MaxRectsBin Bin;
    }

    public class NestResult
    {
        public readonly List<NestSheet> Sheets = new List<NestSheet>();
        public readonly List<NestPart> TooLarge = new List<NestPart>();
        public double Utilization
        {
            get
            {
                double total = Sheets.Sum(s => s.Length * s.Width);
                return total <= 0 ? 0 : Sheets.Sum(s => s.UsedArea) * 100.0 / total;
            }
        }
    }

    /// <summary>
    /// Dikdörtgen sac yerleşimi: MaxRects (en kısa kenar uyumu) ile parçaları büyükten küçüğe saclara dizer.
    /// Parçalar açınımlarının sınır dikdörtgeni olarak yerleştirilir; gerçek şekil boşlukları kullanılmaz.
    /// </summary>
    public static class RectNester
    {
        public static NestResult Nest(IEnumerable<NestPart> parts, NestParams p)
        {
            if (p.SheetLength <= 0 || p.SheetWidth <= 0) throw new ArgumentException("Sac ölçüleri sıfırdan büyük olmalı.");
            if (p.Gap < 0 || p.Margin < 0) throw new ArgumentException("Boşluklar negatif olamaz.");
            var result = new NestResult();
            // Boşluk için her parçayı gap kadar büyüt; kullanılabilir alanı da gap kadar büyüt ki son sütunda fazladan boşluk kalmasın
            double binW = p.SheetLength - 2 * p.Margin + p.Gap;
            double binH = p.SheetWidth - 2 * p.Margin + p.Gap;

            var items = new List<NestPart>();
            foreach (NestPart np in parts)
            {
                if (np.Qty <= 0 || np.Length <= 0 || np.Width <= 0) continue;
                double w = np.Length + p.Gap, h = np.Width + p.Gap;
                bool fits = (w <= binW + 1e-9 && h <= binH + 1e-9) || (p.AllowRotation && h <= binW + 1e-9 && w <= binH + 1e-9);
                for (int i = 0; i < np.Qty; i++)
                {
                    var one = new NestPart(np.Name, np.Length, np.Width, 1);
                    if (fits) items.Add(one); else result.TooLarge.Add(one);
                }
            }
            items = items.OrderByDescending(i => i.Length * i.Width).ThenByDescending(i => Math.Max(i.Length, i.Width)).ToList();

            foreach (NestPart it in items)
            {
                double w = it.Length + p.Gap, h = it.Width + p.Gap;
                NestSheet target = null; MaxRectsBin.Rect spot = null; bool rot = false;
                foreach (NestSheet s in result.Sheets)
                {
                    spot = s.Bin.Find(w, h, p.AllowRotation, out rot);
                    if (spot != null) { target = s; break; }
                }
                if (target == null)
                {
                    target = new NestSheet { Length = p.SheetLength, Width = p.SheetWidth, Bin = new MaxRectsBin(binW, binH) };
                    result.Sheets.Add(target);
                    spot = target.Bin.Find(w, h, p.AllowRotation, out rot);
                }
                target.Bin.Place(spot);
                target.Parts.Add(new NestPlacement
                {
                    Name = it.Name,
                    X = spot.X + p.Margin, Y = spot.Y + p.Margin,
                    W = rot ? it.Width : it.Length, H = rot ? it.Length : it.Width,
                    Rotated = rot
                });
            }
            return result;
        }
    }

    /// <summary>MaxRects serbest dikdörtgen listesi (Jukka Jylänki'nin yayımladığı yöntemin bağımsız uygulaması).</summary>
    internal class MaxRectsBin
    {
        internal class Rect
        {
            public double X, Y, W, H;
            public Rect(double x, double y, double w, double h) { X = x; Y = y; W = w; H = h; }
            public bool Contains(Rect o) { return o.X >= X - 1e-9 && o.Y >= Y - 1e-9 && o.X + o.W <= X + W + 1e-9 && o.Y + o.H <= Y + H + 1e-9; }
        }

        private readonly List<Rect> _free = new List<Rect>();
        public MaxRectsBin(double w, double h) { _free.Add(new Rect(0, 0, w, h)); }

        /// <summary>En kısa kenar uyumu: artan boşluğun kısa kenarı en küçük olan yeri seçer.</summary>
        public Rect Find(double w, double h, bool allowRotate, out bool rotated)
        {
            rotated = false;
            Rect best = null;
            double bestShort = double.MaxValue, bestLong = double.MaxValue;
            foreach (Rect f in _free)
            {
                Try(f, w, h, false, ref best, ref bestShort, ref bestLong, ref rotated);
                if (allowRotate) Try(f, h, w, true, ref best, ref bestShort, ref bestLong, ref rotated);
            }
            return best;
        }

        private static void Try(Rect f, double w, double h, bool rot, ref Rect best, ref double bestShort, ref double bestLong, ref bool rotated)
        {
            if (w > f.W + 1e-9 || h > f.H + 1e-9) return;
            double dw = f.W - w, dh = f.H - h;
            double s = Math.Min(dw, dh), l = Math.Max(dw, dh);
            // Eşitlikte alttaki/soldaki konumu tercih et (sac köşesinden başlayarak sıkı dizilim)
            bool better = s < bestShort - 1e-9 || (Math.Abs(s - bestShort) <= 1e-9 && l < bestLong - 1e-9) ||
                          (Math.Abs(s - bestShort) <= 1e-9 && Math.Abs(l - bestLong) <= 1e-9 && best != null &&
                           (f.Y < best.Y - 1e-9 || (Math.Abs(f.Y - best.Y) <= 1e-9 && f.X < best.X)));
            if (!better) return;
            best = new Rect(f.X, f.Y, w, h);
            bestShort = s; bestLong = l; rotated = rot;
        }

        public void Place(Rect r)
        {
            var add = new List<Rect>();
            for (int i = _free.Count - 1; i >= 0; i--)
            {
                Rect f = _free[i];
                if (r.X >= f.X + f.W - 1e-9 || r.X + r.W <= f.X + 1e-9 || r.Y >= f.Y + f.H - 1e-9 || r.Y + r.H <= f.Y + 1e-9) continue;
                _free.RemoveAt(i);
                if (r.X > f.X + 1e-9) add.Add(new Rect(f.X, f.Y, r.X - f.X, f.H));
                if (r.X + r.W < f.X + f.W - 1e-9) add.Add(new Rect(r.X + r.W, f.Y, f.X + f.W - r.X - r.W, f.H));
                if (r.Y > f.Y + 1e-9) add.Add(new Rect(f.X, f.Y, f.W, r.Y - f.Y));
                if (r.Y + r.H < f.Y + f.H - 1e-9) add.Add(new Rect(f.X, r.Y + r.H, f.W, f.Y + f.H - r.Y - r.H));
            }
            _free.AddRange(add);
            // Başka bir serbest dikdörtgenin içinde kalanları at
            for (int i = _free.Count - 1; i >= 0; i--)
                for (int j = 0; j < _free.Count; j++)
                    if (i != j && i < _free.Count && _free[j].Contains(_free[i])) { _free.RemoveAt(i); break; }
        }
    }
}
