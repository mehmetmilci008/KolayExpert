// KolayMaliyet - Satın alma parçaları için internetten tahmini fiyat
// Parça adından arama sorgusu ve eşleşme anahtarı üretir (ör. "M10x16", "6207"),
// ayarlardaki sitelerde arar, paket fiyatını adete çevirir, sonuçların medyanını alır.
// Sonuç her zaman "tahmini"dir ve tabloda elle düzeltilebilir.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace KolayMaliyet
{
    public class FiyatSorgusu
    {
        public string Anahtar;        // satın alma listesindeki anahtar (stok kodu veya dosya adı)
        public string Sorgu;          // arama metni
        public string[] Eslesme;      // sonuç başlığında mutlaka geçmesi gereken parçalar (küçük harf)
        public string Tur;            // civata, somun, pul, rulman, diger
    }

    public class FiyatSonucu
    {
        public double Fiyat = double.NaN;  // TL / adet
        public int Adet;                    // kaç ilandan
        public string Kaynak = "";
        public string Ornek = "";           // örnek ilan başlığı
    }

    public static class InternetFiyat
    {
        static readonly CultureInfo TR = new CultureInfo("tr-TR");

        static string Kucuk(string s)
        {
            return (s ?? "").ToLower(TR).Replace("ı", "i").Replace("ş", "s").Replace("ğ", "g").Replace("ü", "u").Replace("ö", "o").Replace("ç", "c");
        }

        /// <summary>Parça adından sorgu üretir. Tanınmayan parçalar için null döner.</summary>
        public static FiyatSorgusu SorguOlustur(ParcaVerisi p)
        {
            string ad = p.Ad ?? "";
            string kod = Hesaplayici.StokKodu(ad);
            string temiz = kod != null ? ad.Substring(ad.IndexOf(' ') > 0 ? ad.IndexOf(' ') + 1 : 0) : ad;
            temiz = Regex.Replace(temiz, @"_(Varsayılan|Default)(\.step)?$", "", RegexOptions.IgnoreCase);
            temiz = temiz.Replace(";", "/");   // dosya adında "/" olamadığı için 1 1;4 -> 1 1/4
            string k = Kucuk(temiz);
            FiyatSorgusu q = new FiyatSorgusu();
            q.Anahtar = Hesaplayici.SatinAlmaAnahtari(p);

            Match m = Regex.Match(k, @"\bm\s*(\d{1,2})\s*[x\*]\s*(\d{1,3})\b");
            Match mTek = Regex.Match(k, @"\bm\s*(\d{1,2})\b");
            Match kalite = Regex.Match(k, @"\b(4\.6|5\.6|8\.8|10\.9|12\.9|a2|a4)\b");
            Match rulman = Regex.Match(k, @"\b(\d{4,5})\b(?:[\s\-]*(2rs|2z|zz|2rsh|2rs1|rs|z))?");
            Match conta2 = Regex.Match(k, @"\b(2rs1|2rsh|2rs|2z|zz)\b");
            bool paslanmaz = k.Contains("paslanmaz") || k.Contains("inox") || Regex.IsMatch(k, @"\b(a2|a4)\b");

            if ((k.Contains("civata") || k.Contains("cıvata") || k.Contains("vida") || k.Contains("bolt") || k.Contains("screw")) && m.Success)
            {
                string bas = k.Contains("imbus") || k.Contains("alyan") || k.Contains("912") ? "imbus civata"
                           : k.Contains("havsa") || k.Contains("7991") ? "havşa başlı imbus civata"
                           : "altıköşe civata";
                q.Tur = "civata";
                q.Sorgu = string.Format("M{0}x{1} {2}{3}{4}", m.Groups[1].Value, m.Groups[2].Value, bas,
                    kalite.Success ? " " + kalite.Value : "", paslanmaz ? " paslanmaz" : "");
                q.Eslesme = new string[] { "m" + m.Groups[1].Value + "x" + m.Groups[2].Value };
                return q;
            }
            if (k.Contains("somun") && mTek.Success)
            {
                q.Tur = "somun";
                q.Sorgu = "M" + mTek.Groups[1].Value + " somun" + (paslanmaz ? " paslanmaz" : "");
                q.Eslesme = new string[] { "m" + mTek.Groups[1].Value, "somun" };
                return q;
            }
            if (Regex.IsMatch(k, @"\bpul\b") && mTek.Success)
            {
                string tip = k.Contains("yaylı") || k.Contains("yayli") || k.Contains("grower") ? "yaylı pul" : "düz pul";
                q.Tur = "pul";
                q.Sorgu = "M" + mTek.Groups[1].Value + " " + tip + (paslanmaz ? " paslanmaz" : "");
                q.Eslesme = new string[] { "m" + mTek.Groups[1].Value, "pul" };
                return q;
            }
            if (k.Contains("rulman") && rulman.Success)
            {
                string conta = rulman.Groups[2].Success ? " " + rulman.Groups[2].Value.ToUpperInvariant()
                             : conta2.Success ? " " + conta2.Value.ToUpperInvariant() : "";
                q.Tur = "rulman";
                q.Sorgu = rulman.Groups[1].Value + conta + " rulman";
                q.Eslesme = new string[] { rulman.Groups[1].Value };
                return q;
            }
            if (k.Contains("segman") && Regex.IsMatch(k, @"\d{1,3}"))
            {
                string cap = Regex.Match(k, @"(\d{1,3})").Groups[1].Value;
                q.Tur = "segman";
                q.Sorgu = (k.Contains("delik") ? "delik segmanı " : "mil segmanı ") + cap + " mm";
                q.Eslesme = new string[] { cap, "segman" };
                return q;
            }
            Match kama = Regex.Match(k, @"\bkama\b.*?(\d{1,2})\s*x\s*(\d{1,2})\s*x\s*(\d{1,3})");
            if (kama.Success)
            {
                q.Tur = "kama";
                q.Sorgu = string.Format("{0}x{1}x{2} kama", kama.Groups[1].Value, kama.Groups[2].Value, kama.Groups[3].Value);
                q.Eslesme = new string[] { kama.Groups[1].Value + "x" + kama.Groups[2].Value + "x" + kama.Groups[3].Value };
                return q;
            }
            // Diğer hazır parçalar (vana, nipel, kelepçe, hortum...): adın anlamlı kelimeleriyle ara
            List<string> kelime = new List<string>();
            foreach (string w in Regex.Split(temiz, @"[\s_]+"))
            {
                string t = w.Trim();
                if ((t.Length >= 2 || char.IsDigit(t[0])) && !Regex.IsMatch(t, @"^(varsayılan|default|step|l=.*)$", RegexOptions.IgnoreCase)) kelime.Add(t);
            }
            if (kelime.Count < 2) return null;
            q.Tur = "diger";
            q.Sorgu = string.Join(" ", kelime.ToArray());
            // en az iki anlamlı kelime ilan başlığında geçmeli
            List<string> es = new List<string>();
            foreach (string w in kelime)
            {
                string kw = Kucuk(w);
                // yalnız harflerden oluşan anlamlı kelimeler (kod/numara değil)
                if (kw.Length >= 3 && Regex.IsMatch(kw, @"^[a-z]+$") && es.Count < 2) es.Add(kw);
            }
            q.Eslesme = es.ToArray();
            return q.Eslesme.Length >= 2 ? q : null;
        }

        // ------------------------------------------------------------------ ağ
        static string Indir(string url)
        {
            try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | (SecurityProtocolType)768 | SecurityProtocolType.Tls; } catch { }
            HttpWebRequest r = (HttpWebRequest)WebRequest.Create(url);
            r.Timeout = 10000;
            r.ReadWriteTimeout = 10000;
            r.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0 Safari/537.36";
            r.Accept = "text/html,application/xhtml+xml";
            r.Headers["Accept-Language"] = "tr-TR,tr;q=0.9";
            r.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            using (WebResponse resp = r.GetResponse())
            using (System.IO.StreamReader sr = new System.IO.StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                return sr.ReadToEnd();
        }

        static readonly Regex FiyatDeseni = new Regex(@"(?<!\d)(\d{1,3}(?:\.\d{3})+|\d+)(?:,(\d{1,2}))?\s*(?:TL|₺)", RegexOptions.Compiled);
        static readonly Regex PaketDeseni = new Regex(@"(\d{1,4})\s*(?:adet|ad\.|'?\s*l[iıuü]\s*(?:paket)?\b|pcs|lü paket|li paket|parça)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <summary>
        /// Bir sayfanın düz metninde: eşleşme parçalarını içeren her ilanın ardından gelen ilk TL fiyatını alır,
        /// başlıktaki paket adediyle böler. Set/takım ilanlarını atlar.
        /// </summary>
        static void MetindenTopla(string metin, FiyatSorgusu q, List<double> fiyatlar, List<string> basliklar)
        {
            string km = Kucuk(metin);
            string ilk = q.Eslesme[0];
            int bas = 0, guv = 0;
            while (guv++ < 300)
            {
                int i = km.IndexOf(ilk, bas, StringComparison.Ordinal);
                if (i < 0) break;
                bas = i + ilk.Length;
                // "m10x16" aranırken "m10x160" gibi uzun ölçüleri ve "16207" gibi kod parçalarını atla
                if (i + ilk.Length < km.Length && char.IsDigit(km[i + ilk.Length])) continue;
                if (i > 0 && char.IsDigit(km[i - 1])) continue;
                // eşleşmeden sonraki ilk fiyat (ilanın fiyatı)
                Match fm = FiyatDeseni.Match(metin, i);
                if (!fm.Success || fm.Index - i > 300) continue;
                // ilan başlığı: önceki ilanın fiyatından sonra başlar (en fazla 100 karakter geri)
                int geri = Math.Max(0, i - 100);
                int baslikBas = geri;
                foreach (Match onceki in FiyatDeseni.Matches(metin.Substring(geri, i - geri)))
                    baslikBas = geri + onceki.Index + onceki.Length;
                string baslik = metin.Substring(baslikBas, fm.Index - baslikBas).Trim();
                string kb = Kucuk(baslik);
                bool hepsi = true;
                foreach (string e in q.Eslesme) if (!kb.Contains(e)) { hepsi = false; break; }
                if (!hepsi) continue;
                if (Regex.IsMatch(kb, @"\b(set|seti|takim|takimi|kutu|kit)\b")) continue;
                double tl = double.Parse(fm.Groups[1].Value.Replace(".", ""), CultureInfo.InvariantCulture);
                if (fm.Groups[2].Success) tl += double.Parse("0," + fm.Groups[2].Value, TR);
                if (tl <= 0) continue;
                int paket = 1;
                Match pm = PaketDeseni.Match(baslik);
                if (pm.Success) { int a; if (int.TryParse(pm.Groups[1].Value, out a) && a > 1 && a <= 5000) paket = a; }
                fiyatlar.Add(tl / paket);
                basliklar.Add(baslik.Length > 90 ? baslik.Substring(0, 90) : baslik);
                bas = fm.Index + fm.Length;
            }
        }

        public static List<string[]> Kaynaklar(Ayarlar ay)
        {
            List<string[]> r = new List<string[]>();
            for (int i = 1; i <= 20; i++)
            {
                string s = ay.Y("InternetFiyat", "Kaynak" + i, null);
                if (string.IsNullOrEmpty(s)) continue;
                int p = s.IndexOf('|');
                if (p > 0) r.Add(new string[] { s.Substring(0, p).Trim(), s.Substring(p + 1).Trim() });
            }
            if (r.Count == 0)
            {
                r.Add(new string[] { "Akakçe", "https://www.akakce.com/arama/?q={q}" });
                r.Add(new string[] { "n11", "https://www.n11.com/arama?q={q}" });
                r.Add(new string[] { "Yandex Alışveriş", "https://yandex.com.tr/shopping/search?text={q}" });
            }
            return r;
        }

        /// <summary>Tüm kaynaklarda arar; adet fiyatlarının medyanını döner. KDV düşülür (ayarla).</summary>
        public static FiyatSonucu Ara(FiyatSorgusu q, Ayarlar ay, StringBuilder log)
        {
            FiyatSonucu s = new FiyatSonucu();
            List<double> tum = new List<double>();
            List<string> kaynaklar = new List<string>();
            foreach (string[] k in Kaynaklar(ay))
            {
                List<double> f = new List<double>();
                List<string> b = new List<string>();
                try
                {
                    string html = Indir(k[1].Replace("{q}", Uri.EscapeDataString(q.Sorgu)));
                    MetindenTopla(WebFiyat.DuzMetin(html), q, f, b);
                    // JSON içindeki "title"/"price" çiftleri (Yandex vb.)
                    foreach (Match jm in Regex.Matches(html, "\"title\"\\s*:\\s*\"(?<t>[^\"]{4,250})\"[\\s\\S]{0,1500}?\"current\"\\s*:\\s*\"?(?<p>\\d+(?:\\.\\d+)?)"))
                    {
                        string t = Regex.Unescape(jm.Groups["t"].Value);
                        string kt = Kucuk(t);
                        bool ok = true;
                        foreach (string e in q.Eslesme) if (!kt.Contains(e)) { ok = false; break; }
                        if (!ok || Regex.IsMatch(kt, @"\b(set|seti|takim)\b")) continue;
                        double tl = double.Parse(jm.Groups["p"].Value, CultureInfo.InvariantCulture);
                        int paket = 1;
                        Match pm = PaketDeseni.Match(t);
                        if (pm.Success) { int a; if (int.TryParse(pm.Groups[1].Value, out a) && a > 1 && a <= 5000) paket = a; }
                        f.Add(tl / paket); b.Add(t);
                    }
                    if (log != null) log.AppendLine(string.Format("  {0}: {1} ilan", k[0], f.Count));
                }
                catch (Exception ex) { if (log != null) log.AppendLine("  " + k[0] + ": " + ex.Message); }
                if (f.Count > 0) { tum.AddRange(f); kaynaklar.Add(k[0]); if (s.Ornek.Length == 0) s.Ornek = b[0]; }
                if (tum.Count >= 8) break;   // yeterli örnek
            }
            if (tum.Count == 0) return s;
            tum.Sort();
            // aşırı uçları at: alt ve üst %20
            int at = tum.Count >= 5 ? tum.Count / 5 : 0;
            List<double> orta = tum.GetRange(at, tum.Count - 2 * at);
            double med = orta[orta.Count / 2];
            if (orta.Count % 2 == 0) med = (orta[orta.Count / 2 - 1] + orta[orta.Count / 2]) / 2;
            double kdv = ay.S("InternetFiyat", "KDVOrani", 0.20);
            if (ay.S("InternetFiyat", "KDVDus", 1) > 0) med /= (1 + kdv);
            s.Fiyat = Math.Round(med, 2);
            s.Adet = tum.Count;
            s.Kaynak = string.Join(", ", kaynaklar.ToArray());
            return s;
        }
    }
}
