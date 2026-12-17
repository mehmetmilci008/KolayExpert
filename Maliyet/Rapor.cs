// KolayMaliyet - HTML maliyet raporu (tarayıcıdan PDF'e yazdırılabilir)
using System;
using System.Collections.Generic;
using System.Net;
using System.Text;

namespace KolayMaliyet
{
    public static class Rapor
    {
        static string E(string s) { return WebUtility.HtmlEncode(s ?? ""); }
        static string P(double d) { return double.IsNaN(d) ? "-" : Sayi.Yaz(d, 2); }

        public static string Html(string montaj, List<Kalem> kalemler, Ayarlar ay, Func<Kalem, string> resim, double ekIscilik)
        {
            Dictionary<string, double> tipTop = new Dictionary<string, double>();
            double mal = 0, enerji = 0, sarf = 0, isc = 0, top = 0, dk = 0, kwh = 0;
            foreach (Kalem k in kalemler)
            {
                int n = k.P.Adet; Sonuc s = k.S;
                mal += G(s.MalzemeTL) * n; enerji += G(s.EnerjiTL) * n; sarf += G(s.SarfTL) * n; isc += k.ElleIscilik * n;
                top += k.Toplam; dk += s.TezgahDk * n; kwh += s.EnerjiKWh * n;
                if (!tipTop.ContainsKey(s.Tip)) tipTop[s.Tip] = 0;
                tipTop[s.Tip] += k.Toplam;
            }
            top += ekIscilik;

            StringBuilder h = new StringBuilder();
            h.Append("<!DOCTYPE html><html lang='tr'><head><meta charset='utf-8'><title>Maliyet - ").Append(E(montaj)).Append("</title><style>");
            h.Append("body{font-family:Segoe UI,Arial,sans-serif;margin:24px;color:#222}h1{font-size:20px;margin:0}small{color:#666}");
            h.Append(".kart{display:inline-block;border:1px solid #ddd;border-radius:6px;padding:8px 14px;margin:8px 8px 0 0;min-width:130px}");
            h.Append(".kart b{display:block;font-size:18px}.kart span{color:#666;font-size:12px}");
            h.Append("table{border-collapse:collapse;width:100%;margin-top:16px;font-size:12px}th,td{border:1px solid #ddd;padding:4px 6px}");
            h.Append("th{background:#f2f4f7;text-align:left}td.s{text-align:right;white-space:nowrap}td.r{padding:2px;text-align:center;width:60px}img{display:block;margin:auto}tr.eksik td{background:#fff6c8}");
            h.Append("details{margin:4px 0}pre{background:#fafaf5;border:1px solid #eee;padding:8px;font-size:11px;white-space:pre-wrap}");
            h.Append("@media print{details{display:none}}</style></head><body>");
            h.Append("<h1>Maliyet raporu: ").Append(E(montaj)).Append("</h1>");
            h.AppendFormat("<small>{0} • Elektrik {1} TL/kWh (vergi x{2}) • USD {3} • EUR {4} • İşçilik elle girilmiştir</small><br>",
                DateTime.Now.ToString("dd.MM.yyyy HH:mm"), Sayi.Yaz(ay.ElektrikTL_kWh, 4), Sayi.Yaz(ay.S("Elektrik", "VergiCarpani", 1), 2),
                Sayi.Yaz(ay.USD, 4), Sayi.Yaz(ay.EUR, 4));
            Kart(h, "Genel toplam (TL)", P(top));
            Kart(h, "Malzeme", P(mal));
            Kart(h, "Sarf / fason / satın alma", P(sarf));
            Kart(h, "Elektrik", P(enerji) + " <small>(" + Sayi.Yaz(kwh, 1) + " kWh)</small>");
            Kart(h, "İşçilik (elle)", P(isc + ekIscilik));
            Kart(h, "Tezgah süresi", Sayi.Yaz(dk / 60, 2) + " saat");
            h.Append("<br>");
            foreach (KeyValuePair<string, double> kv in tipTop) Kart(h, kv.Key, P(kv.Value));

            h.Append("<table><tr><th>Sıra</th><th>Görünüm</th><th>Parça</th><th>Konfig.</th><th>Adet</th><th>Tip</th><th>Operasyonlar</th><th>Malzeme</th><th>Stok</th><th>kg</th>");
            h.Append("<th>Malzeme TL</th><th>Tezgah dk</th><th>kWh</th><th>Elektrik TL</th><th>Sarf/Satın alma TL</th><th>İşçilik TL</th><th>Birim TL</th><th>Toplam TL</th></tr>");
            int no = 1;
            foreach (Kalem k in kalemler)
            {
                Sonuc s = k.S;
                string b64 = resim != null ? resim(k) : null;
                string img = b64 != null ? "<img src='data:image/png;base64," + b64 + "' width=56 height=56>" : "";
                h.AppendFormat("<tr{0}><td class=s><b>{1}</b></td><td class=r>" + img + "</td><td>{2}</td><td>{3}</td><td class=s>{4}</td><td>{5}</td><td>{8}</td><td>{6}</td><td>{7}</td>",
                    s.FiyatEksik ? " class=eksik" : "", no++, E(k.P.Ad), E(k.P.Konfig), k.P.Adet, s.Tip, E(s.Tip == Tipler.SATINALMA ? "-" : s.MalzemeGrubu), E(s.Stok), E(Islemler.Metin(s.Rota, ay)));
                h.AppendFormat("<td class=s>{0}</td><td class=s>{1}</td><td class=s>{2}</td><td class=s>{3}</td><td class=s>{4}</td><td class=s>{5}</td><td class=s>{6}</td><td class=s>{7}</td><td class=s><b>{8}</b></td></tr>",
                    Sayi.Yaz(s.StokKg, 3), P(s.MalzemeTL), Sayi.Yaz(s.TezgahDk, 2), Sayi.Yaz(s.EnerjiKWh, 3), P(s.EnerjiTL), P(s.SarfTL), P(k.ElleIscilik), P(s.BirimTL), P(k.Toplam));
            }
            if (ekIscilik != 0) h.AppendFormat("<tr><td colspan=17>Ek işçilik / genel gider</td><td class=s><b>{0}</b></td></tr>", P(ekIscilik));
            h.AppendFormat("<tr><th colspan=17 style='text-align:right'>GENEL TOPLAM</th><th class=s>{0}</th></tr></table>", P(top));

            h.Append("<h3>Parça detayları (takım yolu / hesap adımları)</h3>");
            foreach (Kalem k in kalemler)
                h.Append("<details><summary>").Append(E(k.P.Ad)).Append(" — ").Append(k.S.Tip).Append("</summary><pre>").Append(E(k.S.Detay)).Append("</pre></details>");
            h.Append("</body></html>");
            return h.ToString();
        }

        static void Kart(StringBuilder h, string baslik, string deger)
        {
            h.Append("<div class=kart><span>").Append(E(baslik)).Append("</span><b>").Append(deger).Append("</b></div>");
        }

        static double G(double d) { return double.IsNaN(d) ? 0 : d; }
    }
}
