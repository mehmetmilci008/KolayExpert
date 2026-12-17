// KolayMaliyet - Maliyet motoru. SolidWorks'e bağımlı değildir: ParcaVerisi + Ayarlar -> Sonuc
// İşçilik bilerek dahil EDİLMEZ; tabloda elle girilir.
using System;
using System.Collections.Generic;
using System.Text;

namespace KolayMaliyet
{
    public static class Tipler
    {
        public const string TORNA = "TORNA", FREZE = "FREZE", SAC = "SAC", KAYNAK = "KAYNAK",
            SATINALMA = "SATINALMA", DOKUM = "DOKUM", HARIC = "HARIC";
        public static readonly string[] Hepsi = { TORNA, FREZE, SAC, KAYNAK, SATINALMA, DOKUM, HARIC };
        public static bool Gecerli(string t) { return Array.IndexOf(Hepsi, t) >= 0; }
    }

    public class Sonuc
    {
        public string Tip;
        public string Neden;           // tip neden seçildi
        public string MalzemeGrubu = "";
        public string Stok = "";
        public double StokKg;
        public double MalzemeTL;
        public double TezgahDk;        // makine süresi (bağlama/ayar hariç)
        public double AyarDk;          // bağlama/ayar (bilgi)
        public double EnerjiKWh;
        public double EnerjiTL;
        public double SarfTL;          // gaz, tel, fason kesim/büküm, satın alma bedeli
        public double IscilikTL;       // elle girilir
        public bool FiyatEksik;
        public bool InternetFiyati;    // fiyat internetten tahmini çekildi
        public double SatinAlmaTL;     // hazır parça bedeli (SarfTL'ye dahildir)
        public List<RotaAdimi> Rota = new List<RotaAdimi>();   // operasyon rotası (Testere → Torna → Freze → ...)
        public string RotaKaynagi = "";
        public bool SureEksik { get { foreach (RotaAdimi a in Rota) if (a.SureGerekli) return true; return false; } }
        public string Detay = "";

        public double BirimTL { get { return Guvenli(MalzemeTL) + Guvenli(EnerjiTL) + Guvenli(SarfTL) + Guvenli(IscilikTL); } }
        static double Guvenli(double d) { return double.IsNaN(d) || double.IsInfinity(d) ? 0 : d; }
    }

    public partial class Hesaplayici
    {
        readonly Ayarlar ay;
        public Hesaplayici(Ayarlar a) { ay = a; }

        double ElektrikFiyati { get { return ay.ElektrikTL_kWh * ay.S("Elektrik", "VergiCarpani", 1.0); } }

        // ------------------------------------------------------------------ tip
        public string TipBelirle(ParcaVerisi p, out string neden)
        {
            if (Tipler.Gecerli(p.OzelTip)) { neden = "özel özellik: " + p.OzelTip; return p.OzelTip; }
            if (SatinAlmaMi(p, ay, out neden)) return Tipler.SATINALMA;
            if (p.Montaj) { neden = "alt montaj"; return Tipler.SATINALMA; }
            if (p.GovdeSayisi == 0) { neden = "katı gövde yok"; return Tipler.HARIC; }
            if (p.SacMetal) { neden = "sac levha unsuru"; return Tipler.SAC; }
            if (p.Kaynakli) { neden = "kaynaklı yapı (weldment)"; return Tipler.KAYNAK; }
            Malzeme m = ay.MalzemeBul(p.MalzemeAdi);
            if (m.Ad.ToLowerInvariant().Contains("döküm") || m.Ad.ToLowerInvariant().Contains("dökme")) { neden = "döküm malzemesi"; return Tipler.DOKUM; }
            if (p.IthalGeometri && p.YuzeySayisi > 150) { neden = "ithal geometri, çok yüzeyli (muhtemelen hazır parça) — kontrol edin"; return Tipler.SATINALMA; }
            double sinir = ay.S("Genel", "TornaDonelOranSiniri", 0.80);
            if (p.Donel != null && p.Donel.Oran >= sinir && p.Donel.Rmax > 1)
            {
                neden = string.Format("dönel parça (hacim/zarf = %{0})", Sayi.Yaz(p.Donel.Oran * 100, 0));
                return Tipler.TORNA;
            }
            // Çok ince, geniş, işlem yüzeyi az parçalar: levhadan kesilmiş olabilir
            if (p.Kutu[0] > 0 && p.Kutu[0] <= 6 && p.Kutu[1] > 20 * p.Kutu[0] && p.Delikler.Count <= 8 && p.YuzeySayisi < 60)
            {
                neden = "ince düz levha parça (lazer kesim)"; return Tipler.SAC;
            }
            neden = p.Donel != null ? string.Format("prizmatik (dönel oran %{0})", Sayi.Yaz(p.Donel.Oran * 100, 0)) : "prizmatik";
            return Tipler.FREZE;
        }

        public Sonuc Hesapla(ParcaVerisi p, string tip) { return Hesapla(p, tip, null); }

        RotaAdimi Adim(Sonuc s, string islem, double dk, double ayar, double kwh, double tl, string not)
        {
            RotaAdimi a = new RotaAdimi(); a.Islem = islem; a.Dk = dk; a.AyarDk = ayar; a.KWh = kwh; a.TL = tl; a.Not = not ?? "";
            s.Rota.Add(a);
            return a;
        }

        /// <summary>elleRota: kullanıcının düzenlediği operasyon rotası (null = otomatik / ROTA özelliği)</summary>
        public Sonuc Hesapla(ParcaVerisi p, string tip, List<RotaTalimat> elleRota)
        {
            Sonuc s = new Sonuc();
            string neden = "";
            if (string.IsNullOrEmpty(tip)) tip = TipBelirle(p, out neden); else neden = "elle seçildi";
            s.Tip = tip; s.Neden = neden;
            Malzeme m = ay.MalzemeBul(p.MalzemeAdi);
            s.MalzemeGrubu = m.Ad;
            StringBuilder dt = new StringBuilder();
            dt.AppendLine(string.Format("{0}  [{1}]   tip: {2} ({3})", p.Ad, p.Konfig, tip, neden));
            dt.AppendLine(string.Format("Malzeme: '{0}' -> {1}   | net hacim {2} cm³, net {3} kg | kutu {4} x {5} x {6} mm",
                p.MalzemeAdi.Length > 0 ? p.MalzemeAdi : "(atanmamış)", m.Ad, Sayi.Yaz(p.Hacim / 1000, 1),
                Sayi.Yaz(p.Hacim * m.Yogunluk * 1e-6, 3), Sayi.Yaz(p.Kutu[0], 1), Sayi.Yaz(p.Kutu[1], 1), Sayi.Yaz(p.Kutu[2], 1)));
            if (!p.GeometriOkundu && tip != Tipler.SATINALMA && tip != Tipler.HARIC)
                dt.AppendLine("! Geometri okunmadı (satın alma olarak tespit edilmişti). SolidWorks montajı açıkken tipi tekrar seçin.");
            try
            {
                switch (tip)
                {
                    case Tipler.TORNA: Torna(p, m, s, dt); break;
                    case Tipler.FREZE: Freze(p, m, s, dt, false); break;
                    case Tipler.SAC: Sac(p, m, s, dt); break;
                    case Tipler.KAYNAK: Kaynak(p, m, s, dt); break;
                    case Tipler.SATINALMA: SatinAlma(p, s, dt); break;
                    case Tipler.DOKUM: Dokum(p, m, s, dt); break;
                    default: dt.AppendLine("Maliyete dahil edilmedi."); break;
                }
            }
            catch (Exception ex) { dt.AppendLine("HESAP HATASI: " + ex.Message); }
            if (tip != Tipler.HARIC)
            {
                try { RotaUygula(p, m, s, dt, elleRota); }
                catch (Exception ex) { dt.AppendLine("ROTA HATASI: " + ex.Message); }
            }
            s.EnerjiTL = s.EnerjiKWh * ElektrikFiyati;
            if (double.IsNaN(s.MalzemeTL)) { s.FiyatEksik = true; dt.AppendLine("! Döviz kuru alınamadı: USD/EUR fiyatlı malzeme TL'ye çevrilemedi"); }
            if (s.EnerjiKWh > 0)
                dt.AppendLine(string.Format("Elektrik: {0} kWh x {1} TL/kWh = {2} TL", Sayi.Yaz(s.EnerjiKWh, 3), Sayi.Yaz(ElektrikFiyati, 3), Sayi.Yaz(s.EnerjiTL, 2)));
            foreach (string u in p.Uyarilar) dt.AppendLine("! " + u);
            s.Detay = dt.ToString();
            return s;
        }

        /// <summary>
        /// Dairesel mil ve borularda kesim boyu payı: çap sınırı (varsayılan Ø100) ve altı +3 mm, üstü +6 mm.
        /// Örnek: 900 mm, Ø50 -> 903 mm kesim boyu.
        /// </summary>
        public double KesimPayi(double capMm)
        {
            const string B = "KesimBoyu";
            double sinir = ay.S(B, "CapSiniri_mm", 100);
            return capMm > sinir ? ay.S(B, "BuyukCapPayi_mm", 6) : ay.S(B, "KucukCapPayi_mm", 3);
        }

        /// <summary>Kesim listesi elemanı dairesel boru/mil mi? Dairesel ise dış çapı (mm) döner, değilse NaN.</summary>
        static double DaireselDisCap(ProfilUye u)
        {
            string a = (u.Aciklama ?? "").ToLowerInvariant();
            bool dairesel = System.Text.RegularExpressions.Regex.IsMatch(a, @"(boru|pipe|tube|tüp|\bmil\b|round|yuvarlak|ø|çap|\bdn\s*\d)");
            if (!dairesel) return double.NaN;
            // Açıklamada çap yazıyorsa onu al (ör. "Boru Ø48,3x2", "PIPE 60.3 X 3.91")
            System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(a, @"(?:ø|çap|pipe|boru|tube|mil)\s*(\d+(?:[.,]\d+)?)");
            if (m.Success) { double c = Sayi.Oku(m.Groups[1].Value, double.NaN); if (c > 3 && c < 2000) return c; }
            // Geometriden: çevre = pi(Do+Di), kesit = pi/4(Do^2-Di^2)  ->  Do = (S + 4A/(pi S))/2, S = çevre/pi
            double L = Math.Max(1, u.Boy);
            double A = u.Hacim / L;
            double cevre = Math.Max(1e-6, (u.Alan - 2 * A) / L);
            double S = cevre / Math.PI;
            double Dd = 4 * A / (Math.PI * S);
            return (S + Dd) / 2.0;
        }

        double MalzemeFiyatiTL(Malzeme m, double kg) { return ay.TL(m.Fiyat * kg, m.ParaBirimi); }

        // Elektrik: kesme enerjisi (kc * V) / verim + bekleme gücü * süre
        double Enerji(double kc, double talasMm3, double verim, double beklemeKW, double sureDk)
        {
            double kesmeJ = kc * talasMm3 * 1e-3;          // N/mm2 * mm3 = N.mm = 1e-3 J
            double kesmeKWh = kesmeJ / Math.Max(0.3, verim) / 3.6e6;
            return kesmeKWh + beklemeKW * sureDk / 60.0;
        }

        // ------------------------------------------------------------------ TORNA
        void Torna(ParcaVerisi p, Malzeme m, Sonuc s, StringBuilder dt)
        {
            DonelProfil d = p.Donel;
            if (d == null) { dt.AppendLine("Dönel eksen bulunamadı, freze olarak hesaplandı."); Freze(p, m, s, dt, false); return; }
            const string B = "CNC_Torna";
            double[] caplar = ay.ListeOku(B, "StandartCaplar", "10 20 30 40 50 60 80 100");
            double D = Ayarlar.StandartaYuvarla(2 * d.Rmax + ay.S(B, "StokCapPayi_mm", 3), caplar);
            double boyPay = KesimPayi(D);
            double kesG = ay.S(B, "KesmeKalemGenisligi_mm", 3);
            double Ls = d.Uzunluk + boyPay;
            double fire = ay.S(B, "FireOrani", 0.03);
            s.StokKg = Math.PI / 4 * D * D * Ls * m.Yogunluk * 1e-6 * (1 + fire);
            s.Stok = string.Format("Ø{0} x {1} mm çubuk", Sayi.Yaz(D, 0), Sayi.Yaz(Ls, 0));
            s.MalzemeTL = MalzemeFiyatiTL(m, s.StokKg);
            dt.AppendLine(string.Format("Kesim boyu: {0} + {1} mm pay (Ø{2} {3} {4}) = {5} mm", Sayi.Yaz(d.Uzunluk, 1), Sayi.Yaz(boyPay, 0), Sayi.Yaz(D, 0),
                D > ay.S("KesimBoyu", "CapSiniri_mm", 100) ? ">" : "≤", Sayi.Yaz(ay.S("KesimBoyu", "CapSiniri_mm", 100), 0), Sayi.Yaz(Ls, 0)));
            dt.AppendLine(string.Format("Stok: {0}  ({1} kg, fire %{2})  -> {3} TL", s.Stok, Sayi.Yaz(s.StokKg, 3), Sayi.Yaz(fire * 100, 0), Sayi.Yaz(s.MalzemeTL, 2)));
            dt.AppendLine(string.Format("Profil: L={0} mm, Ømax={1} mm, {2} dilim (Δz={3} mm), dönel oran %{4}",
                Sayi.Yaz(d.Uzunluk, 1), Sayi.Yaz(2 * d.Rmax, 2), d.R.Length, Sayi.Yaz(d.Dz, 3), Sayi.Yaz(d.Oran * 100, 1)));

            TornaParam tp = new TornaParam();
            tp.VcKaba = m.TornaVcKaba; tp.FKaba = m.TornaFKaba; tp.ApKaba = m.TornaApKaba;
            tp.VcInce = m.TornaVcInce; tp.FInce = m.TornaFInce; tp.Kc = m.Kc;
            tp.MatkapVc = m.MatkapVc; tp.MatkapF = m.MatkapF;
            tp.MaxDevir = ay.S(B, "MaxDevir_dk", 3500); tp.MilGucuKW = ay.S(B, "MilGucu_kW", 11); tp.Verim = ay.S(B, "Verim", 0.8);
            tp.HizliMdk = ay.S(B, "HizliHareket_m_dk", 20); tp.TakimDegSn = ay.S(B, "TakimDegistirme_sn", 3);
            tp.Yanasma = ay.S(B, "YanasmaMesafesi_mm", 2); tp.IncePay = ay.S(B, "IncePasoPayi_mm", 0.3);
            tp.MinKabaDerinlik = ay.S(B, "MinKabaDerinlik_mm", 0.2);
            tp.MaxMatkap = ay.S(B, "MaxMatkapCapi_mm", 32); tp.KesmeGenislik = kesG; tp.KesmeF = ay.S(B, "KesmeIlerlemesi_mm_dev", 0.08);
            tp.BaglamaDk = ay.S(B, "BaglamaSuresi_dk", 3);

            tp.CubuktanKes = ay.S(B, "TornadaKesme", 0) > 0;
            // Testereyle kesim boyunda gelen stokta kesim payı iki alına eşit bölünür
            double alinPayi = Math.Max(0.2, (tp.CubuktanKes ? boyPay - kesG : boyPay) / 2.0);
            IslemeSonucu r = TornaSim.Calistir(d, D / 2.0, alinPayi, tp);

            // Testere ile stok kesimi
            double kesitCm2 = Math.PI / 4 * D * D / 100.0;
            double testereDk = kesitCm2 / Math.Max(1, m.TestereHiz);
            double testereKWh = Enerji(m.Kc, Math.PI / 4 * D * D * 1.5, ay.S("Testere", "Verim", 0.75), ay.S("Testere", "BeklemeGucu_kW", 0.4), testereDk);
            Adim(s, Islemler.TESTERE, testereDk, 0, testereKWh, 0, string.Format("Ø{0} çubuk kesimi", Sayi.Yaz(D, 0)));

            double tornaBekleme = ay.S(B, "BeklemeGucu_kW", 3.0);
            double tornaKWh = Enerji(m.Kc, r.Hacim, tp.Verim, tornaBekleme, r.ToplamDk) + tornaBekleme * 0.3 * r.BaglamaDk / 60.0;
            Adim(s, Islemler.TORNA, r.ToplamDk, r.BaglamaDk, tornaKWh, 0, r.BaglamaSayisi + " bağlama");
            dt.AppendLine("CNC torna takım yolu simülasyonu:");
            dt.AppendLine(r.Rapor());

            // 2. operasyon: tornada çıkmayan hacim (kama kanalı, düzlem, cep) ve eksen dışı delikler -> CNC FREZE
            FrezeParam fp = FrezeParametre();
            IslemeSonucu fr = new IslemeSonucu();
            double delikHacmi = 0;
            Operasyon dop = new Operasyon();
            Dictionary<double, bool> delikCap = new Dictionary<double, bool>();
            foreach (Delik dl in p.Delikler)
            {
                if (dl.Eksenel) continue;
                dop.KesmeDk += DelikSure(dl, m, fp.MaxDevir, 0);
                dop.BosDk += fp.DelikEkSn / 60.0;
                delikHacmi += Math.PI * dl.Cap * dl.Cap / 4 * dl.Derinlik;
                delikCap[Math.Round(dl.Cap, 1)] = true;
                dop.Paso++;
            }
            double kalan = d.ZarfHacmi - p.Hacim - delikHacmi;
            bool frezeVar = false;
            if (kalan > 0.01 * d.ZarfHacmi && kalan > 50)
            {
                double mrr = m.FrezeMRR * 1000.0 * ay.S("CNC_Freze", "TornaSonrasiMRROrani", 0.6);  // kanal/cepte tam MRR alınamaz
                double guc = m.Kc * mrr / 60.0 / 1e6;
                if (guc > fp.MilGucuKW * fp.Verim) { mrr *= fp.MilGucuKW * fp.Verim / guc; fr.GucSinirinaTakildi = true; }
                Operasyon fo = new Operasyon();
                fo.Ad = "Kanal / düzlem frezeleme";
                fo.KesmeDk = kalan / mrr; fo.BosDk = fo.KesmeDk * 0.15 + fp.TakimDegSn / 60.0; fo.Hacim = kalan;
                fo.Not = string.Format("MRR {0} cm³/dk", Sayi.Yaz(mrr / 1000, 0));
                fr.Ops.Add(fo);
                frezeVar = true;
            }
            if (dop.Paso > 0)
            {
                dop.Ad = string.Format("Radyal / eksen dışı delik ({0})", dop.Paso);
                dop.Hacim = delikHacmi;
                dop.BosDk += delikCap.Count * fp.TakimDegSn / 60.0;
                fr.Ops.Add(dop);
                frezeVar = true;
            }
            if (frezeVar)
            {
                fr.BaglamaSayisi = 1;
                fr.BaglamaDk = fp.BaglamaDk;
                double frezeKWh = Enerji(m.Kc, fr.Hacim, fp.Verim, fp.Bekleme, fr.ToplamDk) + fp.Bekleme * 0.3 * fr.BaglamaDk / 60.0;
                Adim(s, Islemler.FREZE, fr.ToplamDk, fr.BaglamaDk, frezeKWh, 0, "torna sonrası (kanal/düzlem/delik)");
                dt.AppendLine("CNC freze (2. operasyon):");
                dt.AppendLine(fr.Rapor());
            }
        }

        // ------------------------------------------------------------------ FREZE
        class FrezeParam { public double MilGucuKW, Verim, Bekleme, TakimDegSn, BaglamaDk, StokPay, MatkapSiniri, DelikEkSn, MaxDevir, Fire; }

        FrezeParam FrezeParametre()
        {
            const string B = "CNC_Freze";
            FrezeParam f = new FrezeParam();
            f.MilGucuKW = ay.S(B, "MilGucu_kW", 15); f.Verim = ay.S(B, "Verim", 0.8); f.Bekleme = ay.S(B, "BeklemeGucu_kW", 3.5);
            f.TakimDegSn = ay.S(B, "TakimDegistirme_sn", 6); f.BaglamaDk = ay.S(B, "BaglamaSuresi_dk", 5);
            f.StokPay = ay.S(B, "StokPayi_mm", 4); f.MatkapSiniri = ay.S(B, "MatkapSiniri_mm", 30);
            f.DelikEkSn = ay.S(B, "DelikEkSure_sn", 4); f.MaxDevir = 8000; f.Fire = ay.S(B, "FireOrani", 0.05);
            return f;
        }

        double DelikSure(Delik dl, Malzeme m, double maxDevir, double ekSn)
        {
            double d = Math.Max(1, dl.Cap);
            double f = Math.Max(0.03, Math.Min(0.4, m.MatkapF * d / 10.0));
            double n = TornaSim.Devir(m.MatkapVc, d, maxDevir);
            double gag = dl.Derinlik > 3 * d ? 1.25 : 1.0;
            double t = (dl.Derinlik + 0.3 * d + 2) / (f * n) * gag;
            if (d >= 6) t += 0.1;  // punta
            return t + ekSn / 60.0;
        }

        void Freze(ParcaVerisi p, Malzeme m, Sonuc s, StringBuilder dt, bool dokum)
        {
            FrezeParam fp = FrezeParametre();
            double[] kal = ay.ListeOku("CNC_Freze", "StandartKalinliklar", "2 3 4 5 6 8 10 12 15 20 25 30 40 50");
            double a = p.Kutu[0], b = p.Kutu[1], c = p.Kutu[2];
            double sa, sb, sc;
            bool levhaKalinligi = false;
            double hacimStok;
            double talas;
            if (dokum)
            {
                double oran = ay.S("Dokum", "DokumIslemeOrani", 0.05);
                sa = a; sb = b; sc = c;
                talas = p.Hacim * oran;
                hacimStok = p.Hacim + talas;
                s.StokKg = hacimStok * m.Yogunluk * 1e-6;
                s.Stok = "döküm ham parça";
            }
            else
            {
                double yakin = Ayarlar.StandartaYuvarla(a - 0.05, kal);
                if (Math.Abs(yakin - a) <= 0.1) { sa = yakin; levhaKalinligi = true; }
                else sa = Ayarlar.StandartaYuvarla(a + fp.StokPay, kal);
                sb = Math.Ceiling(b + fp.StokPay);
                sc = Math.Ceiling(c + fp.StokPay);
                hacimStok = sa * sb * sc;
                talas = Math.Max(0, hacimStok - p.Hacim);
                s.StokKg = hacimStok * m.Yogunluk * 1e-6 * (1 + fp.Fire);
                s.Stok = string.Format("{0} x {1} x {2} mm blok{3}", Sayi.Yaz(sa, 1), Sayi.Yaz(sb, 0), Sayi.Yaz(sc, 0), levhaKalinligi ? " (levha kalınlığı)" : "");
            }
            s.MalzemeTL = MalzemeFiyatiTL(m, s.StokKg);
            dt.AppendLine(string.Format("Stok: {0}  ({1} kg) -> {2} TL", s.Stok, Sayi.Yaz(s.StokKg, 3), Sayi.Yaz(s.MalzemeTL, 2)));

            IslemeSonucu r = new IslemeSonucu();
            // Delikler
            double delikHacmi = 0, delikAlan = 0;
            Operasyon dop = new Operasyon(); dop.Ad = "Delme";
            Dictionary<double, bool> caplar = new Dictionary<double, bool>();
            foreach (Delik dl in p.Delikler)
            {
                if (dl.Cap > fp.MatkapSiniri) continue;   // büyük delikler frezeyle (kaba hacimde)
                dop.KesmeDk += DelikSure(dl, m, fp.MaxDevir, 0);
                dop.BosDk += fp.DelikEkSn / 60.0;
                delikHacmi += Math.PI * dl.Cap * dl.Cap / 4 * dl.Derinlik;
                delikAlan += Math.PI * dl.Cap * dl.Derinlik;
                caplar[Math.Round(dl.Cap, 1)] = true;
                dop.Paso++;
            }
            dop.Hacim = delikHacmi;
            dop.BosDk += caplar.Count * fp.TakimDegSn / 60.0;
            if (dop.Paso > 0) dop.Not = caplar.Count + " farklı çap";

            // Kaba: kalan talaş / MRR (güç sınırı kontrollü)
            double kabaHacim = Math.Max(0, talas - delikHacmi);
            double mrr = m.FrezeMRR * 1000.0;                       // mm3/dk
            double guc = m.Kc * mrr / 60.0 / 1e6;                    // kW = kc * Q[mm3/s] / 1e6
            if (guc > fp.MilGucuKW * fp.Verim) { mrr *= fp.MilGucuKW * fp.Verim / guc; r.GucSinirinaTakildi = true; }
            Operasyon kaba = new Operasyon();
            kaba.Ad = "Kaba frezeleme";
            kaba.KesmeDk = kabaHacim / mrr;
            kaba.BosDk = kaba.KesmeDk * 0.12 + fp.TakimDegSn / 60.0;  // takım geri çekilme/geçiş kaybı ~%12
            kaba.Hacim = kabaHacim;
            kaba.Not = string.Format("MRR {0} cm³/dk", Sayi.Yaz(mrr / 1000.0, 0));
            if (kaba.Hacim > 0) r.Ops.Add(kaba);

            // İnce: işlenen yüzey alanı / ince işleme hızı
            double inceAlan = p.Alan - delikAlan - (levhaKalinligi ? p.DuzlemAlanKalinlikYonu : 0);
            if (dokum) inceAlan *= 0.3;   // dökümde sadece fonksiyonel yüzeyler
            inceAlan = Math.Max(0, inceAlan);
            Operasyon ince = new Operasyon();
            ince.Ad = "İnce frezeleme";
            ince.KesmeDk = inceAlan / 100.0 / Math.Max(1, m.FrezeInce);
            ince.BosDk = ince.KesmeDk * 0.15 + fp.TakimDegSn / 60.0;
            ince.Hacim = inceAlan * 0.3;   // 0.3 mm ince paso payı
            ince.Not = string.Format("yüzey {0} cm²", Sayi.Yaz(inceAlan / 100, 0));
            r.Ops.Add(ince);
            if (dop.Paso > 0) r.Ops.Add(dop);

            r.BaglamaSayisi = p.BaglamaYonSayisi;
            r.BaglamaDk = r.BaglamaSayisi * fp.BaglamaDk;
            if (!dokum)
            {
                double kesitCm2 = sa * sb / 100.0;
                double testereDk = kesitCm2 / Math.Max(1, m.TestereHiz);
                double testereKWh = Enerji(m.Kc, sa * sb * 1.5, ay.S("Testere", "Verim", 0.75), ay.S("Testere", "BeklemeGucu_kW", 0.4), testereDk);
                Adim(s, Islemler.TESTERE, testereDk, 0, testereKWh, 0, "blok kesimi");
            }
            double frezeKWh = Enerji(m.Kc, r.Hacim, fp.Verim, fp.Bekleme, r.ToplamDk) + fp.Bekleme * 0.3 * r.BaglamaDk / 60.0;
            Adim(s, Islemler.FREZE, r.ToplamDk, r.BaglamaDk, frezeKWh, 0, r.BaglamaSayisi + " bağlama");
            dt.AppendLine("CNC freze işlem planı:");
            dt.AppendLine(r.Rapor());
        }

        // ------------------------------------------------------------------ SAC
        void Sac(ParcaVerisi p, Malzeme m, Sonuc s, StringBuilder dt)
        {
            const string B = "Sac";
            double t = p.SacKalinlik > 0 ? p.SacKalinlik : p.Kutu[0];
            if (t <= 0) { dt.AppendLine("Sac kalınlığı bulunamadı."); return; }
            // Açınım alanı ve kesim çevresi: V = A*t , A_toplam = 2A + P*t
            double A = p.Hacim / t;
            double P = Math.Max(0, (p.Alan - 2 * A) / t);
            int delme = 1;
            foreach (Delik dl in p.Delikler) if (dl.Derinlik <= t * 1.3) delme++;
            double verim = Math.Max(0.3, ay.S(B, "YerlesimVerimi", 0.8));
            s.StokKg = A * t * m.Yogunluk * 1e-6 / verim;
            s.Stok = string.Format("{0} mm sac, açınım ≈ {1} m²", Sayi.Yaz(t, 1), Sayi.Yaz(A / 1e6, 4));
            s.MalzemeTL = MalzemeFiyatiTL(m, s.StokKg);
            dt.AppendLine(string.Format("Açınım alanı ≈ {0} cm², kesim boyu ≈ {1} mm, delme {2} adet, büküm {3} adet",
                Sayi.Yaz(A / 100, 1), Sayi.Yaz(P, 0), delme, p.BukumSayisi));
            dt.AppendLine(string.Format("Malzeme: net {0} kg / yerleşim verimi %{1} = {2} kg -> {3} TL",
                Sayi.Yaz(A * t * m.Yogunluk * 1e-6, 3), Sayi.Yaz(verim * 100, 0), Sayi.Yaz(s.StokKg, 3), Sayi.Yaz(s.MalzemeTL, 2)));

            double hiz = ay.LazerHizi(m.LazerGrubu, t);    // m/dk
            double kesDk = P / 1000.0 / Math.Max(0.05, hiz);
            double delDk = delme * (ay.S(B, "DelmeSuresi_sn", 1.0) + ay.S(B, "KesimArasiHareket_sn", 0.8)) / 60.0;
            double bukDk = p.BukumSayisi * ay.S(B, "BukumSuresi_sn", 12) / 60.0;
            string mod = ay.Y(B, "Mod", "FASON").ToUpperInvariant();
            dt.AppendLine(string.Format("Lazer: {0} m/dk ({1}) -> kesim {2} dk + delme/geçiş {3} dk ; abkant {4} dk",
                Sayi.Yaz(hiz, 2), m.LazerGrubu, Sayi.Yaz(kesDk, 2), Sayi.Yaz(delDk, 2), Sayi.Yaz(bukDk, 2)));
            if (mod == "FASON")
            {
                double refT = ay.S(B, "FasonReferansKalinlik_mm", 2);
                double carpan = Math.Max(1.0, t / Math.Max(0.1, refT));
                double kes = P / 1000.0 * ay.S(B, "FasonKesim_TL_m", 8) * carpan;
                double del = delme * ay.S(B, "FasonDelme_TL_adet", 0.5);
                double buk = p.BukumSayisi * ay.S(B, "FasonBukum_TL_adet", 6);
                // fason: sizin tezgahınızda süre/elektrik yok, sadece bedel
                Adim(s, Islemler.LAZER, 0, 0, 0, kes + del, string.Format("fason lazer (firmada ~{0} dk)", Sayi.Yaz(kesDk + delDk, 1)));
                if (p.BukumSayisi > 0) Adim(s, Islemler.ABKANT, 0, 0, 0, buk, string.Format("fason büküm ({0} büküm)", p.BukumSayisi));
                dt.AppendLine(string.Format("FASON: kesim {0} TL (x{1} kalınlık) + delme {2} TL + büküm {3} TL = {4} TL",
                    Sayi.Yaz(kes, 2), Sayi.Yaz(carpan, 2), Sayi.Yaz(del, 2), Sayi.Yaz(buk, 2), Sayi.Yaz(kes + del + buk, 2)));
            }
            else
            {
                double lazerKWh = ay.S(B, "LazerToplamGuc_kW", 18) * kesDk / 60.0 + ay.S(B, "LazerBeklemeGucu_kW", 5) * delDk / 60.0;
                double abkantKWh = ay.S(B, "AbkantGuc_kW", 7.5) * 0.4 * bukDk / 60.0 + ay.S(B, "AbkantBeklemeGucu_kW", 1.5) * bukDk / 60.0;
                double gaz = ay.S(B, "GazTuketimi_m3_saat", 12) * (kesDk + delDk) / 60.0 * ay.S(B, "GazFiyati_TL_m3", 25);
                Adim(s, Islemler.LAZER, kesDk + delDk, 0, lazerKWh, gaz, delme + " delme, yardımcı gaz dahil");
                if (p.BukumSayisi > 0) Adim(s, Islemler.ABKANT, bukDk, ay.S(B, "AbkantAyar_dk", 3), abkantKWh, 0, p.BukumSayisi + " büküm");
                dt.AppendLine(string.Format("İÇERİDE: lazer {0} kWh + abkant {1} kWh, yardımcı gaz {2} TL",
                    Sayi.Yaz(lazerKWh, 3), Sayi.Yaz(abkantKWh, 3), Sayi.Yaz(gaz, 2)));
            }
            double sacKaynak = !double.IsNaN(p.OzelKaynakBoyu) ? p.OzelKaynakBoyu : P * ay.S("Kaynak", "SacKaynakOrani", 0);
            if (sacKaynak > 0) KaynakDikisi(sacKaynak, s, dt, !double.IsNaN(p.OzelKaynakBoyu));
        }

        // ------------------------------------------------------------------ KAYNAK
        void Kaynak(ParcaVerisi p, Malzeme m, Sonuc s, StringBuilder dt)
        {
            double fire = 0.03;
            double dikis = 0;
            double testereDk = 0, testereHacim = 0;
            dt.AppendLine("Kesim listesi:");
            foreach (ProfilUye u in p.Uyeler)
            {
                double L = Math.Max(1, u.Boy);
                double Acs = u.Hacim / L;
                double Do = u.Profil ? DaireselDisCap(u) : double.NaN;
                double kesimBoyu = double.IsNaN(Do) ? L : L + KesimPayi(Do);
                double kg = Acs * kesimBoyu * m.Yogunluk * 1e-6 * u.Adet * (1 + fire);
                s.StokKg += kg;
                double cevre = Math.Max(0, (u.Alan - 2 * Acs) / L);
                if (u.Profil)
                {
                    dikis += u.Adet * 2 * cevre * ay.S("Kaynak", "KaynakOrani", 0.6);
                    testereDk += u.Adet * 2 * (Acs / 100.0) / Math.Max(1, m.TestereHiz);
                    testereHacim += u.Adet * 2 * Acs * 2.0;   // 2 mm testere izi
                }
                dt.AppendLine(string.Format("  • {0} x{1}: L={2} mm{7}, kesit {3} cm², çevre {4} mm, {5} kg{6}",
                    u.Aciklama, u.Adet, Sayi.Yaz(u.Boy, 0), Sayi.Yaz(Acs / 100, 2), Sayi.Yaz(cevre, 0), Sayi.Yaz(kg, 2), u.Profil ? "" : " (plaka)",
                    double.IsNaN(Do) ? "" : string.Format(" → kesim {0} mm (Ø{1})", Sayi.Yaz(kesimBoyu, 0), Sayi.Yaz(Do, 1))));
            }
            if (p.Montaj)
            {
                s.Stok = "kaynaklı montaj (parçalar ayrı kalemlerde)";
                dt.AppendLine("  Montaj: malzeme alt parçalarda sayılır, burada sadece kaynak dikişi.");
            }
            else if (p.Uyeler.Count == 0)
            {
                s.StokKg = p.Hacim * m.Yogunluk * 1e-6 * (1 + fire);
                dt.AppendLine("  (kesim listesi yok — toplam hacimden hesaplandı)");
            }
            if (!p.Montaj) s.Stok = string.Format("{0} profil/plaka kalemi", p.Uyeler.Count);
            s.MalzemeTL = MalzemeFiyatiTL(m, s.StokKg);
            dt.AppendLine(string.Format("Malzeme: {0} kg -> {1} TL", Sayi.Yaz(s.StokKg, 2), Sayi.Yaz(s.MalzemeTL, 2)));
            bool ozel = !double.IsNaN(p.OzelKaynakBoyu);
            if (ozel) dikis = p.OzelKaynakBoyu;
            if (testereDk > 0)
                Adim(s, Islemler.TESTERE, testereDk, 0, Enerji(m.Kc, testereHacim, ay.S("Testere", "Verim", 0.75), ay.S("Testere", "BeklemeGucu_kW", 0.4), testereDk), 0, "profil kesimi");
            dt.AppendLine(string.Format("Profil kesimi (testere): {0} dk", Sayi.Yaz(testereDk, 2)));
            KaynakDikisi(dikis, s, dt, ozel);
        }

        /// <summary>Kaynak dikişi: tel, gaz, ark süresi ve elektrik. dikisMm = toplam dikiş boyu</summary>
        public void KaynakDikisi(double dikisMm, Sonuc s, StringBuilder dt, bool olculmus)
        {
            if (dikisMm <= 0) return;
            const string B = "Kaynak";
            string y = ay.Y(B, "Yontem", "TIG").ToUpperInvariant() == "MIG" ? "MIG" : "TIG";
            double a = ay.S(B, "DikisKalinligi_a_mm", 3);
            double biriktirmeKg = dikisMm * a * a * 1.1 * 7.85e-6;                // kg (çelik yoğunluğu)
            double telKg = biriktirmeKg / Math.Max(0.5, ay.S(B, "TelVerimi", 0.95));
            double arkSaat = biriktirmeKg / Math.Max(0.05, ay.S(B, y + "_Biriktirme_kg_saat", y == "TIG" ? 0.8 : 2.8));
            double arkKW = ay.S(B, y + "_Akim_A", 130) * ay.S(B, y + "_Gerilim_V", 13) / 1000.0;
            double kWh = arkKW * arkSaat / Math.Max(0.3, ay.S(B, "Verim", 0.85)) + ay.S(B, "BeklemeGucu_kW", 0.3) * arkSaat;
            double gazL = ay.S(B, y + "_GazDebisi_L_dk", 10) * arkSaat * 60;
            double telTL = telKg * ay.S(B, y + "_TelFiyati_TL_kg", 500);
            double gazTL = gazL * ay.S(B, "GazFiyati_TL_L", 0.25);
            Adim(s, Islemler.KAYNAK, arkSaat * 60, 0, kWh, telTL + gazTL, y + ", dikiş " + Sayi.Yaz(dikisMm, 0) + " mm, tel+gaz");
            dt.AppendLine(string.Format("Kaynak ({0}, a={1}): dikiş {2} mm{3} -> ark süresi {4} dk, tel {5} g ({6} TL), gaz {7} L ({8} TL), {9} kWh",
                y, Sayi.Yaz(a, 1), Sayi.Yaz(dikisMm, 0), olculmus ? " (özellikten)" : " (tahmini)", Sayi.Yaz(arkSaat * 60, 1),
                Sayi.Yaz(telKg * 1000, 0), Sayi.Yaz(telTL, 2), Sayi.Yaz(gazL, 0), Sayi.Yaz(gazTL, 2), Sayi.Yaz(kWh, 3)));
        }

        // ------------------------------------------------------------------ SATIN ALMA
        void SatinAlma(ParcaVerisi p, Sonuc s, StringBuilder dt)
        {
            s.Stok = "hazır parça";
            if (!double.IsNaN(p.OzelFiyat) && p.OzelFiyat > 0)
            {
                s.SatinAlmaTL = ay.TL(p.OzelFiyat, string.IsNullOrEmpty(p.OzelParaBirimi) ? "TL" : p.OzelParaBirimi);
                dt.AppendLine(string.Format("Fiyat parçanın FIYAT özelliğinden: {0} {1}", Sayi.Yaz(p.OzelFiyat, 2), p.OzelParaBirimi));
            }
            else
            {
                SatinAlmaKalemi k = SatinAlmaBul(p);
                if (k != null)
                {
                    s.SatinAlmaTL = ay.TL(k.Fiyat, k.ParaBirimi);
                    dt.AppendLine(string.Format("Fiyat listesinden ({0}): {1} {2}", k.Anahtar, Sayi.Yaz(k.Fiyat, 2), k.ParaBirimi));
                    if (!string.IsNullOrEmpty(k.Aciklama) && k.Aciklama.StartsWith("internet", StringComparison.OrdinalIgnoreCase))
                    {
                        s.InternetFiyati = true;
                        dt.AppendLine("  (" + k.Aciklama + " — tahmini, kontrol edip gerekirse düzeltin)");
                    }
                }
                else
                {
                    s.FiyatEksik = true;
                    dt.AppendLine("! Fiyat yok — tabloda 'Satın alma TL' hücresine yazıp 'Fiyatları Kaydet' deyin.");
                }
            }
            if (double.IsNaN(s.SatinAlmaTL)) { s.SatinAlmaTL = 0; s.FiyatEksik = true; dt.AppendLine("! Döviz kuru yok"); }
            s.SarfTL = s.SatinAlmaTL;
        }

        // ------------------------------------------------------------------ satın alma tespit kuralları
        static string Normal(string s)
        {
            return (s ?? "").ToLower(new System.Globalization.CultureInfo("tr-TR"))
                .Replace("ı", "i").Replace("ş", "s").Replace("ğ", "g").Replace("ü", "u").Replace("ö", "o").Replace("ç", "c").Trim();
        }

        public const string VarsayilanOzellikAdlari = "Tedarik|Tedarik Tipi|Tedarik Şekli|Temin|Temin Şekli|Kaynak|Make/Buy|MakeBuy|Make or Buy|Üretim|Üretim Tipi|İmalat Tipi|Parça Tipi|Malzeme Tipi|Tip|Type|Kategori|Category|Sınıf|Grup|Procurement|Source";
        public const string VarsayilanDegerler = "satın alma|satinalma|satın alınan|satın alınacak|satin al|hazır|hazir|standart|standard|ticari|katalog|purchased|purchase|buy|bought|vendor|commercial|off-the-shelf|cots|tedarikçi|dış alım|ithal";
        public const string VarsayilanStokKodu = @"^S[A-ZÇĞİÖŞÜ]{3}\d{4}\b";

        /// <summary>
        /// Parça satın alma mı? Sırayla: Toolbox, satın alma klasörü, FIYAT özelliği, özellik değeri kuralı, stok kodu deseni.
        /// </summary>
        public static bool SatinAlmaMi(ParcaVerisi p, Ayarlar ay, out string neden)
        {
            neden = "";
            if (p.Toolbox && ay.S("Genel", "ToolboxSatinAlma", 1) > 0) { neden = "Toolbox parçası"; return true; }
            if (p.SatinAlmaKlasoru) { neden = "satın alma klasöründe"; return true; }
            if (!double.IsNaN(p.OzelFiyat) && p.OzelFiyat > 0) { neden = "FIYAT özelliği var"; return true; }
            const string B = "SatinAlmaTespit";
            if (ay.S(B, "OzellikKurali", 1) > 0 && p.Ozellikler.Count > 0)
            {
                string[] adlar = ay.Y(B, "OzellikAdlari", VarsayilanOzellikAdlari).Split('|');
                string[] degerler = ay.Y(B, "Degerler", VarsayilanDegerler).Split('|');
                bool herOzellik = Array.Exists(adlar, delegate(string a) { return a.Trim() == "*"; });
                foreach (KeyValuePair<string, string> oz in p.Ozellikler)
                {
                    if (string.IsNullOrEmpty(oz.Value)) continue;
                    string na = Normal(oz.Key);
                    bool adUygun = herOzellik || Array.Exists(adlar, delegate(string a) { return a.Trim().Length > 0 && Normal(a) == na; });
                    if (!adUygun) continue;
                    string nv = Normal(oz.Value);
                    foreach (string d in degerler)
                    {
                        string nd = Normal(d);
                        if (nd.Length < 2) continue;
                        // kelime olarak geçmeli ("buy" -> "buyuk" eşleşmesin)
                        if (System.Text.RegularExpressions.Regex.IsMatch(nv, "(^|[^a-z0-9])" + System.Text.RegularExpressions.Regex.Escape(nd) + "($|[^a-z0-9])"))
                        { neden = string.Format("özellik: {0} = {1}", oz.Key, oz.Value); return true; }
                    }
                }
            }
            if (ay.S(B, "StokKoduKurali", 1) > 0)
            {
                string desen = ay.Y(B, "StokKoduDeseni", VarsayilanStokKodu);
                try
                {
                    if (desen.Length > 0 && System.Text.RegularExpressions.Regex.IsMatch(p.Ad ?? "", desen))
                    { neden = "stok kodu deseni (" + StokKodu(p.Ad) + ")"; return true; }
                }
                catch { }
            }
            return false;
        }

        public SatinAlmaKalemi SatinAlmaBul(ParcaVerisi p)
        {
            SatinAlmaKalemi k;
            string kod = StokKodu(p.Ad);
            if (kod != null && ay.SatinAlma.TryGetValue(kod, out k)) return k;
            if (ay.SatinAlma.TryGetValue(p.Ad + "|" + p.Konfig, out k)) return k;
            if (ay.SatinAlma.TryGetValue(p.Ad, out k)) return k;
            if (!string.IsNullOrEmpty(p.Aciklama) && ay.SatinAlma.TryGetValue(p.Aciklama, out k)) return k;
            return null;
        }

        /// <summary>Dosya adının başındaki stok kodu (ör. "SCVT0008 CİVATA..." -> "SCVT0008"), yoksa null.</summary>
        public static string StokKodu(string ad)
        {
            if (string.IsNullOrEmpty(ad)) return null;
            System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(ad.Trim(), @"^([A-Za-zÇĞİÖŞÜçğıöşü]{3,5}\d{3,6})(?=\s|_|-|$)");
            return m.Success ? m.Groups[1].Value.ToUpperInvariant() : null;
        }

        public static string SatinAlmaAnahtari(ParcaVerisi p)
        {
            string kod = StokKodu(p.Ad);
            if (kod != null) return kod;
            return p.Toolbox && !string.IsNullOrEmpty(p.Konfig) ? p.Ad + "|" + p.Konfig : p.Ad;
        }

        // ------------------------------------------------------------------ DÖKÜM
        void Dokum(ParcaVerisi p, Malzeme m, Sonuc s, StringBuilder dt)
        {
            Freze(p, m, s, dt, true);
            dt.AppendLine("(Döküm: malzeme = ham döküm ağırlığı x kg fiyatı; işleme sadece fonksiyonel yüzeyler)");
        }
    }
}
