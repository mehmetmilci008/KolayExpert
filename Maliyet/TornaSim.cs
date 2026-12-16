// KolayMaliyet - CNC torna takım yolu simülasyonu (G71 benzeri kaba boyuna paso + profil ince paso)
// Arka planda çalışır; her operasyonun süresini (dk) ve kaldırılan talaş hacmini (mm3) verir.
using System;
using System.Collections.Generic;
using System.Text;

namespace KolayMaliyet
{
    public class Operasyon
    {
        public string Ad;
        public double KesmeDk;      // takım malzemede
        public double BosDk;        // hızlı hareket, yanaşma, takım değişimi
        public double Hacim;        // mm3 talaş
        public int Paso;
        public string Not;
        public double ToplamDk { get { return KesmeDk + BosDk; } }
    }

    public class IslemeSonucu
    {
        public List<Operasyon> Ops = new List<Operasyon>();
        public double BaglamaDk;
        public int BaglamaSayisi;
        public bool GucSinirinaTakildi;

        public double KesmeDk { get { double t = 0; foreach (Operasyon o in Ops) t += o.KesmeDk; return t; } }
        public double BosDk { get { double t = 0; foreach (Operasyon o in Ops) t += o.BosDk; return t; } }
        public double ToplamDk { get { return KesmeDk + BosDk; } }
        public double Hacim { get { double v = 0; foreach (Operasyon o in Ops) v += o.Hacim; return v; } }

        public string Rapor()
        {
            StringBuilder sb = new StringBuilder();
            foreach (Operasyon o in Ops)
            {
                sb.AppendFormat("  • {0,-26} {1,7} dk kesme + {2,6} dk boş", o.Ad, Sayi.Yaz(o.KesmeDk, 2), Sayi.Yaz(o.BosDk, 2));
                if (o.Paso > 0) sb.AppendFormat("  ({0} paso)", o.Paso);
                if (o.Hacim > 0) sb.AppendFormat("  talaş {0} cm³", Sayi.Yaz(o.Hacim / 1000.0, 1));
                if (!string.IsNullOrEmpty(o.Not)) sb.Append("  " + o.Not);
                sb.AppendLine();
            }
            sb.AppendFormat("  TOPLAM tezgah süresi: {0} dk  (kesme {1} dk)", Sayi.Yaz(ToplamDk, 2), Sayi.Yaz(KesmeDk, 2));
            if (BaglamaSayisi > 0) sb.AppendFormat("  | {0} bağlama, ayar {1} dk (ayrı gösterilir)", BaglamaSayisi, Sayi.Yaz(BaglamaDk, 1));
            if (GucSinirinaTakildi) sb.Append("\r\n  ! İş mili gücü sınırı nedeniyle ilerleme düşürüldü");
            return sb.ToString();
        }
    }

    public class TornaParam
    {
        public double VcKaba, FKaba, ApKaba, VcInce, FInce, Kc;
        public double MatkapVc, MatkapF;
        public double MaxDevir, MilGucuKW, Verim;
        public double HizliMdk, TakimDegSn, Yanasma, IncePay, MinKabaDerinlik;
        public double MaxMatkap, KesmeGenislik, KesmeF;
        public bool CubuktanKes;   // false: stok testereyle kesim boyunda gelir, tornada kesme yok
        public double BaglamaDk;
    }

    public static class TornaSim
    {
        /// <summary>
        /// Rs: stok yarıçapı (mm), alinPayi: her alın için kaldırılacak boy (mm)
        /// </summary>
        public static IslemeSonucu Calistir(DonelProfil d, double Rs, double alinPayi, TornaParam p)
        {
            IslemeSonucu s = new IslemeSonucu();
            int n = d.R.Length;
            double dz = d.Dz;
            double hizli = Math.Max(1, p.HizliMdk) * 1000.0; // mm/dk

            // ------------------------------------------------ 1) Alın tornalama (iki uç)
            Operasyon alin = new Operasyon();
            alin.Ad = "Alın tornalama (2 uç)";
            double rIc0 = d.Rb[0], rIc1 = d.Rb[n - 1];
            int alinPaso = Math.Max(1, (int)Math.Ceiling(alinPayi / p.ApKaba - 1e-9));
            for (int uc = 0; uc < 2; uc++)
            {
                double rIc = uc == 0 ? rIc0 : rIc1;
                for (int k = 0; k < alinPaso; k++)
                {
                    double ap = Math.Min(p.ApKaba, alinPayi - k * p.ApKaba);
                    double f = GucSiniri(p, p.FKaba, ap, p.VcKaba, s);
                    alin.KesmeDk += RadyalSure(Rs + p.Yanasma, rIc, f, p.VcKaba, p.MaxDevir);
                    alin.BosDk += (Rs - rIc + 2 * p.Yanasma) / hizli;
                    alin.Hacim += Math.PI * (Rs * Rs - rIc * rIc) * ap;
                    alin.Paso++;
                }
            }
            s.Ops.Add(alin);

            // ------------------------------------------------ 2) Dış kaba boyuna tornalama
            double[] hedef = new double[n];
            double hedefMin = double.MaxValue;
            for (int i = 0; i < n; i++)
            {
                hedef[i] = Math.Min(Rs, d.R[i] + p.IncePay);
                if (hedef[i] < hedefMin) hedefMin = hedef[i];
            }
            Operasyon kaba = new Operasyon();
            kaba.Ad = "Dış kaba tornalama";
            double xOnce = Rs;
            int guv = 0;
            while (xOnce - hedefMin > p.MinKabaDerinlik && guv++ < 2000)
            {
                double x = xOnce - p.ApKaba;
                bool pasoVar = false;
                int i = 0;
                while (i < n)
                {
                    // kesilecek ardışık dilim segmenti
                    if (xOnce - Math.Max(x, hedef[i]) <= p.MinKabaDerinlik) { i++; continue; }
                    int bas = i;
                    double segSure = 0, segHacim = 0;
                    while (i < n && xOnce - Math.Max(x, hedef[i]) > p.MinKabaDerinlik)
                    {
                        double ic = Math.Max(x, hedef[i]);
                        double ap = xOnce - ic;
                        double D = xOnce + ic;  // ortalama çap = 2 * (xOnce+ic)/2
                        double f = GucSiniri(p, p.FKaba, ap, p.VcKaba, s);
                        segSure += dz / (f * Devir(p.VcKaba, D, p.MaxDevir));
                        segHacim += Math.PI * (xOnce * xOnce - ic * ic) * dz;
                        i++;
                    }
                    double segBoy = (i - bas) * dz;
                    kaba.KesmeDk += segSure;
                    kaba.Hacim += segHacim;
                    // geri çekil, hızlı dönüş, yanaş
                    kaba.BosDk += (segBoy + 3 * p.Yanasma) / hizli;
                    pasoVar = true;
                    kaba.Paso++;
                }
                if (!pasoVar && x <= hedefMin) break;
                xOnce = x;
            }
            if (kaba.Paso > 0) s.Ops.Add(kaba);

            // ------------------------------------------------ 3) Dış ince profil pasosu
            Operasyon ince = new Operasyon();
            ince.Ad = "Dış ince profil pasosu";
            double yol = 0;
            for (int i = 0; i < n; i++)
            {
                double dr = i > 0 ? Math.Abs(d.R[i] - d.R[i - 1]) : 0;
                double ds = Math.Sqrt(dz * dz + dr * dr);
                yol += ds;
                ince.KesmeDk += ds / (p.FInce * Devir(p.VcInce, 2 * Math.Max(d.R[i], 0.5), p.MaxDevir));
                double ust = Math.Min(Rs, d.R[i] + p.IncePay);
                if (ust > d.R[i]) ince.Hacim += Math.PI * (ust * ust - d.R[i] * d.R[i]) * dz;
            }
            ince.BosDk = (2 * p.Yanasma + d.Rmax) / hizli + p.TakimDegSn / 60.0;
            ince.Paso = 1;
            ince.Not = "yol " + Sayi.Yaz(yol, 0) + " mm";
            s.Ops.Add(ince);

            // ------------------------------------------------ 4) Eksenel delik: delme + iç kaba + iç ince
            List<int[]> segler = new List<int[]>();
            for (int i = 0; i < n; )
            {
                if (d.Rb[i] <= 0) { i++; continue; }
                int b = i;
                while (i < n && d.Rb[i] > 0) i++;
                segler.Add(new int[] { b, i });
            }
            if (segler.Count > 0)
            {
                Operasyon delme = new Operasyon(); delme.Ad = "Punta + delme";
                Operasyon icKaba = new Operasyon(); icKaba.Ad = "İç kaba (delik büyütme)";
                Operasyon icInce = new Operasyon(); icInce.Ad = "İç ince paso";
                foreach (int[] sg in segler)
                {
                    double rMin = double.MaxValue, boy = (sg[1] - sg[0]) * dz;
                    for (int i = sg[0]; i < sg[1]; i++) rMin = Math.Min(rMin, d.Rb[i]);
                    double dMatkap = Math.Min(2 * rMin, p.MaxMatkap);
                    dMatkap = Math.Floor(dMatkap * 2) / 2.0;
                    if (dMatkap < 1) dMatkap = 2 * rMin;
                    double fMat = Math.Max(0.04, Math.Min(0.4, p.MatkapF * dMatkap / 10.0));
                    double nMat = Devir(p.MatkapVc, dMatkap, p.MaxDevir);
                    // delik derinliği 3D'den fazla ise gagalama kaybı %25
                    double gagalama = boy > 3 * dMatkap ? 1.25 : 1.0;
                    delme.KesmeDk += (boy + 0.3 * dMatkap + p.Yanasma) / (fMat * nMat) * gagalama;
                    delme.KesmeDk += 0.15; // punta
                    delme.BosDk += 2 * (boy + p.Yanasma) / hizli + 2 * p.TakimDegSn / 60.0;
                    double rm = dMatkap / 2;
                    delme.Hacim += Math.PI * rm * rm * boy;
                    delme.Paso++;

                    // iç kaba: matkap yarıçapından Rb - pay'a doğru
                    double vcIc = p.VcKaba * 0.8;
                    double xIc = rm;
                    int g2 = 0;
                    while (g2++ < 1000)
                    {
                        double x = xIc + p.ApKaba * 0.6;   // delik bıçağında daha düşük talaş derinliği
                        bool vardi = false;
                        double segSure = 0, segHacim = 0, segBoy = 0;
                        for (int i = sg[0]; i < sg[1]; i++)
                        {
                            double hedefIc = d.Rb[i] - p.IncePay;
                            if (hedefIc - xIc <= p.MinKabaDerinlik) continue;
                            double dis = Math.Min(x, hedefIc);
                            double ap = dis - xIc;
                            double f = GucSiniri(p, p.FKaba * 0.7, ap, vcIc, s);
                            segSure += dz / (f * Devir(vcIc, xIc + dis, p.MaxDevir));
                            segHacim += Math.PI * (dis * dis - xIc * xIc) * dz;
                            segBoy += dz;
                            vardi = true;
                        }
                        if (!vardi) break;
                        icKaba.KesmeDk += segSure; icKaba.Hacim += segHacim;
                        icKaba.BosDk += (segBoy + 3 * p.Yanasma) / hizli;
                        icKaba.Paso++;
                        xIc = x;
                    }
                    bool icInceGerekli = false;
                    for (int i = sg[0]; i < sg[1]; i++)
                    {
                        if (d.Rb[i] - rm < 0.05) continue;
                        icInceGerekli = true;
                        double alt = Math.Max(rm, d.Rb[i] - p.IncePay);
                        icInce.KesmeDk += dz / (p.FInce * Devir(p.VcInce * 0.8, 2 * d.Rb[i], p.MaxDevir));
                        icInce.Hacim += Math.PI * (d.Rb[i] * d.Rb[i] - alt * alt) * dz;
                    }
                    if (icInceGerekli) { icInce.Paso++; icInce.BosDk += (boy + 2 * p.Yanasma) / hizli; }
                }
                s.Ops.Add(delme);
                if (icKaba.Paso > 0) { icKaba.BosDk += p.TakimDegSn / 60.0; s.Ops.Add(icKaba); }
                if (icInce.Paso > 0) { icInce.BosDk += p.TakimDegSn / 60.0; s.Ops.Add(icInce); }
            }

            // ------------------------------------------------ 5) Kesme (parça boyu çubuktan ayrılır)
            if (p.CubuktanKes)
            {
            Operasyon kes = new Operasyon();
            kes.Ad = "Kesme (çubuktan ayırma)";
            double rKesIc = Math.Min(d.Rb[n - 1], d.Rb[0]);
            kes.KesmeDk = RadyalSure(Rs + p.Yanasma, rKesIc, p.KesmeF, p.VcKaba * 0.7, p.MaxDevir);
            kes.BosDk = (Rs + 2 * p.Yanasma) / hizli + p.TakimDegSn / 60.0;
            kes.Hacim = Math.PI * (Rs * Rs - rKesIc * rKesIc) * p.KesmeGenislik;
            kes.Paso = 1;
            s.Ops.Add(kes);
            }

            // ------------------------------------------------ bağlama sayısı
            // Profil her iki uçtan da işleniyorsa (her iki uçta da Rmax'tan küçük çap var) parça çevrilir.
            bool sol = false, sag = false;
            int ucBoy = Math.Max(1, n / 10);
            for (int i = 0; i < ucBoy; i++) if (d.R[i] < d.Rmax - 0.5) sol = true;
            for (int i = n - ucBoy; i < n; i++) if (d.R[i] < d.Rmax - 0.5) sag = true;
            s.BaglamaSayisi = (sol && sag) ? 2 : 1;
            s.BaglamaDk = s.BaglamaSayisi * p.BaglamaDk;
            return s;
        }

        public static double Devir(double vc, double capMm, double maxDevir)
        {
            if (capMm < 0.5) capMm = 0.5;
            double nn = 1000.0 * vc / (Math.PI * capMm);
            return Math.Min(nn, maxDevir);
        }

        /// <summary>Radyal (alın/kesme) hareket süresi, sabit kesme hızı (G96) ve devir sınırıyla, dk</summary>
        public static double RadyalSure(double rDis, double rIc, double f, double vc, double maxDevir)
        {
            double t = 0;
            double adim = 0.25;
            for (double r = rDis; r > rIc; r -= adim)
            {
                double dr = Math.Min(adim, r - rIc);
                t += dr / (f * Devir(vc, 2 * r, maxDevir));
            }
            return t;
        }

        /// <summary>Kesme gücü iş mili gücünü aşıyorsa ilerlemeyi düşürür. P[kW] = kc*ap*f*Vc/60000</summary>
        public static double GucSiniri(TornaParam p, double f, double ap, double vc, IslemeSonucu s)
        {
            if (ap <= 0) return f;
            double P = p.Kc * ap * f * vc / 60000.0;
            double pMax = p.MilGucuKW * p.Verim;
            if (pMax > 0 && P > pMax)
            {
                s.GucSinirinaTakildi = true;
                return f * pMax / P;
            }
            return f;
        }
    }
}
