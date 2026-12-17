// KolayMaliyet - Ayarlar, malzeme tablosu, lazer hız tablosu, satın alma fiyat listesi
// C# 5 uyumlu (Windows'taki csc.exe ile derlenir)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace KolayMaliyet
{
    public static class Sayi
    {
        public static readonly CultureInfo TR = new CultureInfo("tr-TR");

        public static double Oku(string s, double varsayilan)
        {
            if (string.IsNullOrWhiteSpace(s)) return varsayilan;
            s = s.Trim().Replace(" ", "");
            // 1.234,56 veya 1234.56 veya 1234,56 kabul et
            if (s.Contains(",") && s.Contains("."))
            {
                if (s.LastIndexOf(',') > s.LastIndexOf('.')) s = s.Replace(".", "").Replace(",", ".");
                else s = s.Replace(",", "");
            }
            else s = s.Replace(",", ".");
            double d;
            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return d;
            return varsayilan;
        }

        /// <summary>
        /// Kullanıcının yazdığı fiyat: "1.250", "1.250,50", "125 TL", "12,5 USD", "€ 40" gibi yazımları kabul eder.
        /// </summary>
        public static double FiyatOku(string s, out string paraBirimi)
        {
            paraBirimi = "TL";
            if (string.IsNullOrWhiteSpace(s)) return double.NaN;
            string k = s.ToLowerInvariant();
            if (k.Contains("usd") || k.Contains("$") || k.Contains("dolar")) paraBirimi = "USD";
            else if (k.Contains("eur") || k.Contains("€") || k.Contains("avro") || k.Contains("euro")) paraBirimi = "EUR";
            string sayi = Regex.Replace(s, @"[^0-9.,\-]", "");
            if (sayi.Length == 0) return double.NaN;
            // Sadece noktalı binlik yazımı: 1.250 / 12.500 / 1.250.000
            if (Regex.IsMatch(sayi, @"^[1-9]\d{0,2}(\.\d{3})+$")) sayi = sayi.Replace(".", "");
            return Oku(sayi, double.NaN);
        }

        public static string Yaz(double d, int basamak)
        {
            return d.ToString("N" + basamak, TR);
        }

        public static string Inv(double d)
        {
            return d.ToString("0.######", CultureInfo.InvariantCulture);
        }
    }

    /// <summary>Basit INI dosyası: [Bolum] Anahtar=Deger ; yorum</summary>
    public class Ini
    {
        private readonly Dictionary<string, Dictionary<string, string>> _veri =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> _satirlar = new List<string>();
        public string Yol;

        public static Ini Yukle(string yol)
        {
            Ini ini = new Ini();
            ini.Yol = yol;
            if (!File.Exists(yol)) return ini;
            string bolum = "";
            foreach (string ham in File.ReadAllLines(yol, Encoding.UTF8))
            {
                ini._satirlar.Add(ham);
                string s = ham.Trim();
                if (s.Length == 0 || s.StartsWith(";") || s.StartsWith("#")) continue;
                if (s.StartsWith("[") && s.EndsWith("]")) { bolum = s.Substring(1, s.Length - 2).Trim(); continue; }
                int esit = s.IndexOf('=');
                if (esit <= 0) continue;
                string anahtar = s.Substring(0, esit).Trim();
                string deger = s.Substring(esit + 1);
                // satır sonu yorumu (sadece " ;" ile başlıyorsa, URL'lerdeki ; bozulmasın)
                int yorum = deger.IndexOf(" ;", StringComparison.Ordinal);
                if (yorum >= 0) deger = deger.Substring(0, yorum);
                deger = deger.Trim();
                if (!ini._veri.ContainsKey(bolum)) ini._veri[bolum] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                ini._veri[bolum][anahtar] = deger;
            }
            return ini;
        }

        public string Al(string bolum, string anahtar, string varsayilan)
        {
            Dictionary<string, string> b;
            string d;
            if (_veri.TryGetValue(bolum, out b) && b.TryGetValue(anahtar, out d)) return d;
            return varsayilan;
        }

        public double Sayi(string bolum, string anahtar, double varsayilan)
        {
            return KolayMaliyet.Sayi.Oku(Al(bolum, anahtar, null), varsayilan);
        }

        public List<string> Anahtarlar(string bolum)
        {
            Dictionary<string, string> b;
            if (_veri.TryGetValue(bolum, out b)) return new List<string>(b.Keys);
            return new List<string>();
        }

        /// <summary>Değeri bellekte ve dosyada günceller; yorumları ve sırayı korur.</summary>
        public void Yaz(string bolum, string anahtar, string deger)
        {
            if (!_veri.ContainsKey(bolum)) _veri[bolum] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            _veri[bolum][anahtar] = deger;

            string aktif = "";
            int bolumSonu = -1;
            bool bulundu = false;
            for (int i = 0; i < _satirlar.Count; i++)
            {
                string s = _satirlar[i].Trim();
                if (s.StartsWith("[") && s.EndsWith("]"))
                {
                    if (string.Equals(aktif, bolum, StringComparison.OrdinalIgnoreCase)) bolumSonu = i;
                    aktif = s.Substring(1, s.Length - 2).Trim();
                    continue;
                }
                if (!string.Equals(aktif, bolum, StringComparison.OrdinalIgnoreCase)) continue;
                int esit = s.IndexOf('=');
                if (esit > 0 && string.Equals(s.Substring(0, esit).Trim(), anahtar, StringComparison.OrdinalIgnoreCase))
                {
                    _satirlar[i] = anahtar + "=" + deger;
                    bulundu = true;
                    break;
                }
            }
            if (!bulundu)
            {
                if (string.Equals(aktif, bolum, StringComparison.OrdinalIgnoreCase)) _satirlar.Add(anahtar + "=" + deger);
                else if (bolumSonu >= 0) _satirlar.Insert(bolumSonu, anahtar + "=" + deger);
                else { _satirlar.Add(""); _satirlar.Add("[" + bolum + "]"); _satirlar.Add(anahtar + "=" + deger); }
            }
            File.WriteAllLines(Yol, _satirlar.ToArray(), new UTF8Encoding(true));
        }
    }

    public class Malzeme
    {
        public string Ad;
        public List<string> Anahtarlar = new List<string>();
        public double Yogunluk;      // kg/dm3
        public double Fiyat;         // birim fiyat / kg
        public string ParaBirimi;    // TL, USD, EUR
        public double Kc;            // özgül kesme kuvveti N/mm2  (enerji = kc * hacim)
        public double TornaVcKaba, TornaFKaba, TornaApKaba;  // m/dk, mm/dev, mm
        public double TornaVcInce, TornaFInce;
        public double FrezeMRR;      // cm3/dk kaba talaş kaldırma
        public double FrezeInce;     // cm2/dk ince işleme yüzey hızı
        public double MatkapVc, MatkapF;  // m/dk, mm/dev
        public double TestereHiz;    // cm2/dk kesit
        public string LazerGrubu;    // CELIK, PASLANMAZ, ALUMINYUM, DIGER

        public bool Eslesir(string malzemeAdi)
        {
            if (string.IsNullOrEmpty(malzemeAdi)) return false;
            string ad = malzemeAdi.ToLowerInvariant();
            foreach (string a in Anahtarlar)
            {
                if (a == "*") continue;
                string desen = "(^|[^a-z0-9ğüşıöç])" + Regex.Escape(a.ToLowerInvariant()) + "($|[^a-z0-9ğüşıöç])";
                if (Regex.IsMatch(ad, desen)) return true;
            }
            return false;
        }
    }

    public class SatinAlmaKalemi
    {
        public string Anahtar;
        public double Fiyat;
        public string ParaBirimi;
        public string Aciklama;
    }

    public class Ayarlar
    {
        public string Klasor;
        public Ini Ini;
        public List<Malzeme> Malzemeler = new List<Malzeme>();
        public Dictionary<string, List<double[]>> LazerHizlari = new Dictionary<string, List<double[]>>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, SatinAlmaKalemi> SatinAlma = new Dictionary<string, SatinAlmaKalemi>(StringComparer.OrdinalIgnoreCase);

        // Güncel değerler (internet veya elle)
        public double ElektrikTL_kWh;
        public double USD, EUR;

        public string IniYolu { get { return Path.Combine(Klasor, "ayarlar.ini"); } }
        public string MalzemeYolu { get { return Path.Combine(Klasor, "malzemeler.csv"); } }
        public string LazerYolu { get { return Path.Combine(Klasor, "lazer_hizlari.csv"); } }
        public string SatinAlmaYolu { get { return Path.Combine(Klasor, "satinalma_fiyatlari.csv"); } }

        public static Ayarlar Yukle(string klasor)
        {
            Ayarlar a = new Ayarlar();
            a.Klasor = klasor;
            Directory.CreateDirectory(klasor);
            VarsayilanDosyalar.Olustur(klasor);
            a.Ini = Ini.Yukle(a.IniYolu);
            a.EksikAyarlariEkle();
            a.MalzemeleriOku();
            a.LazerOku();
            a.SatinAlmaOku();
            a.ElektrikTL_kWh = a.Ini.Sayi("Elektrik", "BirimFiyat_TL_kWh", 4.0);
            a.USD = a.Ini.Sayi("Kur", "USD", 0);
            a.EUR = a.Ini.Sayi("Kur", "EUR", 0);
            return a;
        }

        /// <summary>Eski sürümde oluşmuş ayarlar.ini'ye yeni sürümün ayarlarını ekler (mevcut değerlere dokunmaz).</summary>
        void EksikAyarlariEkle()
        {
            string[][] yeni = {
                new[] { "KesimBoyu", "CapSiniri_mm", "100" },
                new[] { "KesimBoyu", "KucukCapPayi_mm", "3" },
                new[] { "KesimBoyu", "BuyukCapPayi_mm", "6" },
                new[] { "CNC_Torna", "TornadaKesme", "0" },
                new[] { "InternetFiyat", "Kaynak1", "Akakçe|https://www.akakce.com/arama/?q={q}" },
                new[] { "InternetFiyat", "Kaynak2", "n11|https://www.n11.com/arama?q={q}" },
                new[] { "InternetFiyat", "Kaynak3", "Yandex Alışveriş|https://yandex.com.tr/shopping/search?text={q}" },
                new[] { "InternetFiyat", "KDVDus", "1" },
                new[] { "InternetFiyat", "KDVOrani", "0.20" },
                new[] { "CNC_Freze", "TornaSonrasiMRROrani", "0.6" },
                new[] { "Taslama", "Guc_kW", "7.5" },
                new[] { "Taslama", "BeklemeGucu_kW", "2" },
                new[] { "Taslama", "YukOrani", "0.6" },
                new[] { "Taslama", "BaglamaSuresi_dk", "4" },
                new[] { "Taslama", "Hiz_cm2_dk", "12" },
                new[] { "Taslama", "YuzeyOrani", "0.35" },
                new[] { "Taslama", "DuzYuzeyOrani", "0.15" },
                new[] { "Matkap", "Guc_kW", "2.2" },
                new[] { "Matkap", "BeklemeGucu_kW", "0.4" },
                new[] { "Matkap", "BaglamaSuresi_dk", "2" },
                new[] { "Matkap", "MaxDevir_dk", "2500" },
                new[] { "Matkap", "DelikEkSure_sn", "20" },
                new[] { "SureTahmini", "Liste", Hesaplayici.VarsayilanSureTahmini },
                new[] { "FasonIslemler", "Liste", Islemler.VarsayilanFason },
                new[] { "Rota", "OzellikAdlari", "ROTA|Rota|OPERASYONLAR|Operasyonlar|Operasyon|İŞ AKIŞI|İş Akışı" },
                new[] { "Rota", "OzellikKurallari", Islemler.VarsayilanOzellikKurallari },
            };
            try
            {
                // Kaynak satırlarından biri bile varsa kullanıcının listesine dokunma
                bool kaynakVardi = Ini.Anahtarlar("InternetFiyat").Exists(delegate(string x) { return x.StartsWith("Kaynak", StringComparison.OrdinalIgnoreCase); });
                foreach (string[] y in yeni)
                {
                    if (kaynakVardi && y[0] == "InternetFiyat" && y[1].StartsWith("Kaynak")) continue;
                    if (Ini.Al(y[0], y[1], null) == null) Ini.Yaz(y[0], y[1], y[2]);
                }
                // v1.7'deki tek boy payı artık kullanılmıyor (çapa göre [KesimBoyu])
                string eski = Ini.Al("CNC_Torna", "StokBoyPayi_mm", null);
                if (eski != null && !eski.StartsWith("kullan")) Ini.Yaz("CNC_Torna", "StokBoyPayi_mm", "kullanilmiyor - kesim payi [KesimBoyu] bolumunde");
            }
            catch { }
        }

        public double S(string bolum, string anahtar, double varsayilan) { return Ini.Sayi(bolum, anahtar, varsayilan); }
        public string Y(string bolum, string anahtar, string varsayilan) { return Ini.Al(bolum, anahtar, varsayilan); }

        public double TL(double tutar, string paraBirimi)
        {
            if (string.IsNullOrEmpty(paraBirimi)) return tutar;
            string p = paraBirimi.Trim().ToUpperInvariant();
            if (p == "USD" || p == "$") return USD > 0 ? tutar * USD : double.NaN;
            if (p == "EUR" || p == "€") return EUR > 0 ? tutar * EUR : double.NaN;
            return tutar;
        }

        private static List<string[]> CsvOku(string yol)
        {
            List<string[]> r = new List<string[]>();
            if (!File.Exists(yol)) return r;
            bool baslik = true;
            foreach (string ham in File.ReadAllLines(yol, Encoding.UTF8))
            {
                string s = ham.Trim();
                if (s.Length == 0 || s.StartsWith("#")) continue;
                if (baslik) { baslik = false; continue; }
                r.Add(s.Split(';'));
            }
            return r;
        }

        private static string H(string[] d, int i) { return i < d.Length ? d[i].Trim() : ""; }

        private void MalzemeleriOku()
        {
            foreach (string[] d in CsvOku(MalzemeYolu))
            {
                if (d.Length < 17) continue;
                Malzeme m = new Malzeme();
                m.Ad = H(d, 0);
                foreach (string a in H(d, 1).Split('|')) if (a.Trim().Length > 0) m.Anahtarlar.Add(a.Trim());
                m.Yogunluk = Sayi.Oku(H(d, 2), 7.85);
                m.Fiyat = Sayi.Oku(H(d, 3), 0);
                m.ParaBirimi = H(d, 4);
                m.Kc = Sayi.Oku(H(d, 5), 2000);
                m.TornaVcKaba = Sayi.Oku(H(d, 6), 180);
                m.TornaFKaba = Sayi.Oku(H(d, 7), 0.28);
                m.TornaApKaba = Sayi.Oku(H(d, 8), 2.5);
                m.TornaVcInce = Sayi.Oku(H(d, 9), 220);
                m.TornaFInce = Sayi.Oku(H(d, 10), 0.12);
                m.FrezeMRR = Sayi.Oku(H(d, 11), 30);
                m.FrezeInce = Sayi.Oku(H(d, 12), 150);
                m.MatkapVc = Sayi.Oku(H(d, 13), 22);
                m.MatkapF = Sayi.Oku(H(d, 14), 0.15);
                m.TestereHiz = Sayi.Oku(H(d, 15), 25);
                m.LazerGrubu = H(d, 16);
                Malzemeler.Add(m);
            }
        }

        public Malzeme MalzemeBul(string swMalzemeAdi)
        {
            foreach (Malzeme m in Malzemeler) if (m.Eslesir(swMalzemeAdi)) return m;
            foreach (Malzeme m in Malzemeler) if (m.Anahtarlar.Contains("*")) return m;
            if (Malzemeler.Count > 0) return Malzemeler[Malzemeler.Count - 1];
            Malzeme v = new Malzeme();
            v.Ad = "Varsayılan çelik"; v.Yogunluk = 7.85; v.Fiyat = 1; v.ParaBirimi = "USD"; v.Kc = 2000;
            v.TornaVcKaba = 180; v.TornaFKaba = 0.28; v.TornaApKaba = 2.5; v.TornaVcInce = 220; v.TornaFInce = 0.12;
            v.FrezeMRR = 30; v.FrezeInce = 150; v.MatkapVc = 22; v.MatkapF = 0.15; v.TestereHiz = 25; v.LazerGrubu = "CELIK";
            return v;
        }

        private void LazerOku()
        {
            foreach (string[] d in CsvOku(LazerYolu))
            {
                if (d.Length < 3) continue;
                string g = H(d, 0);
                if (!LazerHizlari.ContainsKey(g)) LazerHizlari[g] = new List<double[]>();
                LazerHizlari[g].Add(new double[] { Sayi.Oku(H(d, 1), 0), Sayi.Oku(H(d, 2), 0) });
            }
            foreach (List<double[]> l in LazerHizlari.Values) l.Sort(delegate(double[] x, double[] y) { return x[0].CompareTo(y[0]); });
        }

        /// <summary>Kalınlığa göre lineer enterpolasyonla kesme hızı (m/dk).</summary>
        public double LazerHizi(string grup, double kalinlikMm)
        {
            List<double[]> l;
            if (!LazerHizlari.TryGetValue(grup ?? "", out l) || l.Count == 0)
                if (!LazerHizlari.TryGetValue("CELIK", out l) || l.Count == 0) return 3.0;
            if (kalinlikMm <= l[0][0]) return l[0][1];
            for (int i = 1; i < l.Count; i++)
            {
                if (kalinlikMm <= l[i][0])
                {
                    double t = (kalinlikMm - l[i - 1][0]) / (l[i][0] - l[i - 1][0]);
                    return l[i - 1][1] + t * (l[i][1] - l[i - 1][1]);
                }
            }
            // tablonun dışında: son değeri kalınlıkla ters orantılı düşür
            double[] son = l[l.Count - 1];
            return son[1] * son[0] / kalinlikMm;
        }

        private void SatinAlmaOku()
        {
            foreach (string[] d in CsvOku(SatinAlmaYolu))
            {
                if (d.Length < 2) continue;
                SatinAlmaKalemi k = new SatinAlmaKalemi();
                k.Anahtar = H(d, 0);
                k.Fiyat = Sayi.Oku(H(d, 1), 0);
                k.ParaBirimi = H(d, 2).Length > 0 ? H(d, 2) : "TL";
                k.Aciklama = H(d, 3);
                if (k.Anahtar.Length > 0) SatinAlma[k.Anahtar] = k;
            }
        }

        public void SatinAlmaKaydet()
        {
            List<string> s = new List<string>();
            s.Add("Anahtar;Fiyat;ParaBirimi;Aciklama");
            s.Add("# Anahtar = dosya adı (uzantısız) veya dosyaadi|konfigürasyon. Fiyat birim (adet) fiyatıdır.");
            List<string> anahtarlar = new List<string>(SatinAlma.Keys);
            anahtarlar.Sort(StringComparer.OrdinalIgnoreCase);
            foreach (string a in anahtarlar)
            {
                SatinAlmaKalemi k = SatinAlma[a];
                s.Add(string.Format("{0};{1};{2};{3}", k.Anahtar, Sayi.Inv(k.Fiyat), k.ParaBirimi, (k.Aciklama ?? "").Replace(";", ",")));
            }
            File.WriteAllLines(SatinAlmaYolu, s.ToArray(), new UTF8Encoding(true));
        }

        public double[] ListeOku(string bolum, string anahtar, string varsayilan)
        {
            List<double> r = new List<double>();
            foreach (string p in Y(bolum, anahtar, varsayilan).Split(new char[] { ' ', '|', '/' }, StringSplitOptions.RemoveEmptyEntries))
            {
                double d = Sayi.Oku(p, double.NaN);
                if (!double.IsNaN(d)) r.Add(d);
            }
            r.Sort();
            return r.ToArray();
        }

        public static double StandartaYuvarla(double deger, double[] liste)
        {
            foreach (double d in liste) if (d >= deger - 1e-6) return d;
            // listenin üstündeyse 10'a yuvarla
            return Math.Ceiling(deger / 10.0) * 10.0;
        }
    }
}
