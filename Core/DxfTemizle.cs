// KolayExpert - Açınım DXF'inin son işlenmesi (SolidWorks API'si kullanmaz, kendi başına test edilebilir)
//  * Açınım görünüşündeki büküm çizgileri (parça eskizi -> çizgi kalınlığı yok / kesikli) ve büküm notları YEŞİL yapılır.
//  * Ek görünüşlerde (üstten / sağdan / izometrik) parçadan gelen eskiz çizgileri (açınım büküm eskizi vb.)
//    ve gizli çizgiler silinir; bunlar 3B görünüşte havada duran kesikli çizgiler olarak görünüp kafa karıştırıyordu.
// Dosyanın baytları korunur (Latin-1 ile okunup yazılır; ANSI_1254 karakterler bozulmaz).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace KolayExpert.Core
{
    public static class DxfTemizle
    {
        public class Sonuc
        {
            public int Yesil, Silinen, Not, Gorunus;
            public string Ozet()
            {
                return string.Format("{0} görünüş, {1} büküm çizgisi yeşil, {2} not yeşil, {3} gereksiz çizgi silindi", Gorunus, Yesil, Not, Silinen);
            }
        }

        class Varlik
        {
            public List<string[]> Ciftler = new List<string[]>();   // {kod, değer} (orijinal satırlar, boşluklar dahil)
            public string Tip;
            public double XMin = double.MaxValue, XMax = double.MinValue;
            public bool Kalinlik;          // 370 kodu var mı (modelden gelen kenarlar SolidWorks'te kalınlıkla yazılır)
            public string CizgiTipi = "";
            public bool Sil;
            public int Kume = -1;
        }

        const int YESIL = 3;   // AutoCAD renk indeksi: yeşil

        /// <param name="yol">DXF dosyası</param>
        /// <param name="bosluk">görünüşler arası boşluk (mm), görünüşleri ayırmak için</param>
        /// <param name="acinimSagX">biliniyorsa açınım görünüşünün sağ kenarı (mm, DXF koordinatı); NaN = otomatik</param>
        public static Sonuc Uygula(string yol, bool yesilYap, bool ekGorunusleriTemizle, double bosluk, double acinimSagX)
        {
            Sonuc r = new Sonuc();
            Encoding enc = Encoding.GetEncoding(28591);           // bayt bayt korur
            string[] satir = File.ReadAllLines(yol, enc);
            if (satir.Length < 4) return r;

            // ENTITIES bölümünü bul
            int bas = -1, son = -1;
            for (int i = 0; i + 1 < satir.Length; i += 2)
            {
                string k = satir[i].Trim(), v = satir[i + 1].Trim();
                if (bas < 0 && k == "2" && v == "ENTITIES") bas = i + 2;
                else if (bas >= 0 && k == "0" && v == "ENDSEC") { son = i; break; }
            }
            if (bas < 0 || son < 0) return r;

            // varlıklara böl
            List<Varlik> liste = new List<Varlik>();
            Varlik cur = null;
            for (int i = bas; i + 1 < son + 1 && i < son; i += 2)
            {
                string k = satir[i].Trim(), v = satir[i + 1].Trim();
                if (k == "0") { cur = new Varlik(); cur.Tip = v; liste.Add(cur); }
                if (cur == null) continue;
                cur.Ciftler.Add(new[] { satir[i], satir[i + 1] });
                if (k == "370") cur.Kalinlik = true;
                if (k == "6") cur.CizgiTipi = v;
            }
            foreach (Varlik e in liste) Kutu(e);

            bool kalinlikVar = liste.Exists(delegate(Varlik e) { return e.Kalinlik && e.Tip != "MTEXT" && e.Tip != "TEXT"; });

            // görünüşleri x aralıklarına göre kümele (yazılar hariç)
            List<Varlik> geo = liste.FindAll(delegate(Varlik e) { return !Yazi(e) && e.XMin <= e.XMax; });
            geo.Sort(delegate(Varlik a, Varlik b) { return a.XMin.CompareTo(b.XMin); });
            double esik = Math.Max(1.0, Math.Min(bosluk * 0.4, 40.0));
            List<double[]> kumeler = new List<double[]>();
            foreach (Varlik e in geo)
            {
                if (kumeler.Count == 0 || e.XMin > kumeler[kumeler.Count - 1][1] + esik) kumeler.Add(new[] { e.XMin, e.XMax });
                else kumeler[kumeler.Count - 1][1] = Math.Max(kumeler[kumeler.Count - 1][1], e.XMax);
            }
            r.Gorunus = kumeler.Count;
            double acinimSag = kumeler.Count > 0 ? kumeler[0][1] : double.MaxValue;
            // API'den gelen açınım sınırı kümelemeyle çelişirse (görünüşler bitişikse) onu kullan
            if (!double.IsNaN(acinimSagX) && kumeler.Count <= 1) acinimSag = acinimSagX;

            Regex renkKodu = new Regex(@"\\[Cc]\d+;");
            foreach (Varlik e in liste)
            {
                bool eskiz = !Yazi(e) && ((kalinlikVar && !e.Kalinlik) || KesikliMi(e.CizgiTipi));
                bool acinimda = e.XMax <= acinimSag + 0.5 || e.XMin <= acinimSag - 0.5 && e.XMax <= acinimSag + esik;
                if (Yazi(e))
                {
                    if (yesilYap) { RenkVer(e); r.Not++; for (int i = 0; i < e.Ciftler.Count; i++) if (e.Ciftler[i][0].Trim() == "1" || e.Ciftler[i][0].Trim() == "3") e.Ciftler[i][1] = renkKodu.Replace(e.Ciftler[i][1], ""); }
                    continue;
                }
                if (!eskiz) continue;
                if (acinimda) { if (yesilYap) { RenkVer(e); r.Yesil++; } }
                else if (ekGorunusleriTemizle && kumeler.Count > 1) { e.Sil = true; r.Silinen++; }
            }

            // yaz
            List<string> cikti = new List<string>(satir.Length);
            for (int i = 0; i < bas; i++) cikti.Add(satir[i]);
            foreach (Varlik e in liste)
            {
                if (e.Sil) continue;
                foreach (string[] c in e.Ciftler) { cikti.Add(c[0]); cikti.Add(c[1]); }
            }
            for (int i = son; i < satir.Length; i++) cikti.Add(satir[i]);
            string gecici = yol + ".tmp";
            File.WriteAllText(gecici, string.Join("\r\n", cikti.ToArray()) + "\r\n", enc);
            File.Copy(gecici, yol, true);
            File.Delete(gecici);
            return r;
        }

        static bool Yazi(Varlik e) { return e.Tip == "MTEXT" || e.Tip == "TEXT"; }

        static bool KesikliMi(string lt)
        {
            if (string.IsNullOrEmpty(lt)) return false;
            string u = lt.ToUpperInvariant();
            return u != "CONTINUOUS" && u != "BYLAYER" && u != "BYBLOCK";
        }

        /// <summary>Rengi (62) yeşile çevirir; yoksa katman (8) satırından sonra ekler</summary>
        static void RenkVer(Varlik e)
        {
            for (int i = 0; i < e.Ciftler.Count; i++)
                if (e.Ciftler[i][0].Trim() == "62") { e.Ciftler[i][1] = Sag(YESIL.ToString(), e.Ciftler[i][1]); return; }
            for (int i = 0; i < e.Ciftler.Count; i++)
                if (e.Ciftler[i][0].Trim() == "8") { e.Ciftler.Insert(i + 1, new[] { " 62", "     " + YESIL }); return; }
        }

        static string Sag(string deger, string eski)
        {
            // SolidWorks 62 değerini sağa yaslı 6 karakter yazar; biçimi koru
            return eski.Length > deger.Length && eski.Trim().Length < eski.Length ? deger.PadLeft(eski.Length) : deger;
        }

        static double D(string s) { double v; return double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : double.NaN; }

        /// <summary>Varlığın yaklaşık x aralığı</summary>
        static void Kutu(Varlik e)
        {
            double cx = double.NaN, r = 0, ex = 0, ey = 0;
            Action<double> ekle = delegate(double x) { if (!double.IsNaN(x)) { e.XMin = Math.Min(e.XMin, x); e.XMax = Math.Max(e.XMax, x); } };
            foreach (string[] c in e.Ciftler)
            {
                string k = c[0].Trim();
                switch (e.Tip)
                {
                    case "CIRCLE":
                    case "ARC":
                        if (k == "10") cx = D(c[1]); else if (k == "40") r = D(c[1]);
                        break;
                    case "ELLIPSE":
                        if (k == "10") cx = D(c[1]); else if (k == "11") ex = D(c[1]); else if (k == "21") ey = D(c[1]);
                        break;
                    default:
                        if (k == "10" || k == "11") ekle(D(c[1]));
                        break;
                }
            }
            if (e.Tip == "CIRCLE" || e.Tip == "ARC") { ekle(cx - r); ekle(cx + r); }
            if (e.Tip == "ELLIPSE") { double a = Math.Sqrt(ex * ex + ey * ey); ekle(cx - a); ekle(cx + a); }
        }
    }
}
