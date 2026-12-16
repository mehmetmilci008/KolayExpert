// KolayMaliyet - İnternetten elektrik birim fiyatı ve TCMB döviz kuru
using System;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace KolayMaliyet
{
    public static class WebFiyat
    {
        static WebFiyat()
        {
            try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | (SecurityProtocolType)768 | SecurityProtocolType.Tls; } catch { }
        }

        static string Indir(string url)
        {
            using (ZamanAsimliWebClient wc = new ZamanAsimliWebClient())
            {
                wc.Encoding = Encoding.UTF8;
                wc.Headers[HttpRequestHeader.UserAgent] = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) KolayMaliyet/1.0";
                return wc.DownloadString(url);
            }
        }

        class ZamanAsimliWebClient : WebClient
        {
            protected override WebRequest GetWebRequest(Uri address)
            {
                WebRequest r = base.GetWebRequest(address);
                if (r != null) r.Timeout = 8000;
                return r;
            }
        }

        public static string DuzMetin(string html)
        {
            string s = Regex.Replace(html, @"<(script|style)[^>]*>.*?</\1>", " ", RegexOptions.Singleline | RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"<[^>]+>", " ");
            s = WebUtility.HtmlDecode(s);
            s = Regex.Replace(s, @"\s+", " ");
            return s;
        }

        /// <summary>ayarlar.ini [Elektrik] KaynakN satırlarını sırayla dener. Başarılıysa TL/kWh döner, değilse NaN.</summary>
        public static double ElektrikGuncelle(Ayarlar ay, out string kaynak, out string hata)
        {
            kaynak = ""; hata = "";
            StringBuilder hatalar = new StringBuilder();
            for (int i = 1; i <= 20; i++)
            {
                string satir = ay.Y("Elektrik", "Kaynak" + i, null);
                if (string.IsNullOrEmpty(satir)) continue;
                int p1 = satir.IndexOf('|'), p2 = satir.LastIndexOf('|');
                if (p1 < 0 || p2 <= p1) { hatalar.AppendLine("Kaynak" + i + ": biçim URL|regex|birim olmalı"); continue; }
                string url = satir.Substring(0, p1).Trim();
                string desen = satir.Substring(p1 + 1, p2 - p1 - 1);
                string birim = satir.Substring(p2 + 1).Trim().ToLowerInvariant();
                try
                {
                    string metin = DuzMetin(Indir(url));
                    Match m = Regex.Match(metin, desen, RegexOptions.IgnoreCase);
                    if (!m.Success) { hatalar.AppendLine("Kaynak" + i + ": sayfada desen bulunamadı"); continue; }
                    double f = Sayi.Oku(m.Groups["fiyat"].Value, double.NaN);
                    if (double.IsNaN(f)) { hatalar.AppendLine("Kaynak" + i + ": fiyat okunamadı"); continue; }
                    if (m.Groups["dagitim"].Success) f += Sayi.Oku(m.Groups["dagitim"].Value, 0);
                    if (birim == "krs" || birim == "kurus" || birim == "kuruş") f /= 100.0;
                    // Akıl kontrolü: sanayi elektriği 0.5 - 50 TL/kWh aralığında olmalı
                    if (f < 0.5 || f > 50) { hatalar.AppendLine("Kaynak" + i + ": mantıksız değer " + f); continue; }
                    kaynak = url;
                    return f;
                }
                catch (Exception ex) { hatalar.AppendLine("Kaynak" + i + ": " + ex.Message); }
            }
            hata = hatalar.Length > 0 ? hatalar.ToString() : "Tanımlı kaynak yok";
            return double.NaN;
        }

        /// <summary>TCMB today.xml'den USD ve EUR döviz satış kuru</summary>
        public static bool KurGuncelle(Ayarlar ay, out double usd, out double eur, out string hata)
        {
            usd = 0; eur = 0; hata = "";
            try
            {
                string xml = Indir(ay.Y("Kur", "TCMB_URL", "https://www.tcmb.gov.tr/kurlar/today.xml"));
                XmlDocument d = new XmlDocument();
                d.LoadXml(xml);
                foreach (XmlNode n in d.SelectNodes("//Currency"))
                {
                    string kod = n.Attributes["Kod"] != null ? n.Attributes["Kod"].Value : "";
                    XmlNode sat = n.SelectSingleNode("ForexSelling");
                    if (sat == null) continue;
                    double v = Sayi.Oku(sat.InnerText, 0);
                    if (kod == "USD") usd = v;
                    else if (kod == "EUR") eur = v;
                }
                if (usd > 0 && eur > 0) return true;
                hata = "TCMB yanıtında kur bulunamadı";
            }
            catch (Exception ex) { hata = ex.Message; }
            return false;
        }
    }
}
