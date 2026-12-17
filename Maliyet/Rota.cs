// KolayMaliyet - Operasyon rotası: bir parçanın sırayla gördüğü işlemler
// (ör. Testere → CNC Torna → CNC Freze → Isıl işlem → Taşlama)
// Rota otomatik çıkar (geometri + özellik kuralları), ROTA özelliğiyle veya elle değiştirilebilir.
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace KolayMaliyet
{
    /// <summary>Rotadaki bir adımın hesaplanmış değerleri</summary>
    public class RotaAdimi
    {
        public string Islem;        // TESTERE, TORNA, FREZE, DELME, TASLAMA, LAZER, ABKANT, KAYNAK, ISIL, BOYA, ...
        public double Dk;           // tezgah süresi (ayar hariç)
        public double AyarDk;       // bağlama/ayar
        public double KWh;
        public double TL;           // fason / sarf (tel, gaz, fason kesim, ısıl işlem bedeli...)
        public string Not = "";
        public bool Elle;           // süre/fiyat elle girildi
        public bool SureGerekli;    // otomatik hesaplanamadı, süre girilmeli
        public double HamDk = double.NaN;   // kalibrasyon öncesi hesaplanan süre
        public double Katsayi = 1;          // uygulanan kalibrasyon katsayısı
        public string Yontem = "";          // süre nasıl bulundu: simülasyon / özellik / kaba tahmin / elle
    }

    /// <summary>Kullanıcının rota talimatı (elle düzenleme / ROTA özelliği)</summary>
    public class RotaTalimat
    {
        public string Islem;
        public double ElleDk = double.NaN;
        public double ElleTL = double.NaN;
        public RotaTalimat() { }
        public RotaTalimat(string islem) { Islem = islem; }
        public RotaTalimat Kopya() { RotaTalimat t = new RotaTalimat(Islem); t.ElleDk = ElleDk; t.ElleTL = ElleTL; return t; }
    }

    public static class Islemler
    {
        public const string TESTERE = "TESTERE", TORNA = "TORNA", FREZE = "FREZE", DELME = "DELME", TASLAMA = "TASLAMA",
            LAZER = "LAZER", ABKANT = "ABKANT", KAYNAK = "KAYNAK";
        public static readonly string[] Tezgahlar = { TESTERE, LAZER, TORNA, FREZE, DELME, ABKANT, KAYNAK, TASLAMA };

        /// <summary>Otomatik eklenen adımların doğal sırası (ısıl işlem taşlamadan önce, yüzey işlemleri en sonda)</summary>
        public static readonly string[] DogalSira = { TESTERE, LAZER, TORNA, FREZE, DELME, ABKANT, KAYNAK, "ISIL", TASLAMA, "KAPLAMA", "GALVANIZ", "BOYA" };

        public static string Ad(string islem, Ayarlar ay)
        {
            switch (islem)
            {
                case TESTERE: return "Testere";
                case TORNA: return "CNC Torna";
                case FREZE: return "CNC Freze";
                case DELME: return "Matkap";
                case TASLAMA: return "Taşlama";
                case LAZER: return "Lazer";
                case ABKANT: return "Abkant";
                case KAYNAK: return "Kaynak";
            }
            FasonTanim f = Fason(islem, ay);
            return f != null ? f.Ad : islem;
        }

        public static string KisaAd(string islem, Ayarlar ay)
        {
            switch (islem)
            {
                case TORNA: return "Torna";
                case FREZE: return "Freze";
            }
            string a = Ad(islem, ay);
            int i = a.IndexOf(' ');
            return islem == "ISIL" ? "Isıl işlem" : (i > 0 && a.Length > 14 ? a.Substring(0, i) : a);
        }

        public static bool TezgahMi(string islem) { return Array.IndexOf(Tezgahlar, islem) >= 0; }

        public static int Sira(string islem)
        {
            int i = Array.IndexOf(DogalSira, islem);
            return i < 0 ? DogalSira.Length : i;
        }

        // ---------------------------------------------------------------- fason işlemler (ayarlar.ini [FasonIslemler])
        public class FasonTanim { public string Kod, Birim, Ad; public double Fiyat; }

        public const string VarsayilanFason =
            "ISIL=kg;40;Isıl işlem (ıslah/sertleştirme)|BOYA=m2;150;Boya|GALVANIZ=kg;30;Sıcak daldırma galvaniz|KAPLAMA=m2;250;Kaplama (krom/nikel)|FASON=adet;0;Diğer fason işlem";

        public static List<FasonTanim> Fasonlar(Ayarlar ay)
        {
            List<FasonTanim> r = new List<FasonTanim>();
            foreach (string parca in ay.Y("FasonIslemler", "Liste", VarsayilanFason).Split('|'))
            {
                int e = parca.IndexOf('=');
                if (e <= 0) continue;
                string[] d = parca.Substring(e + 1).Split(';');
                FasonTanim f = new FasonTanim();
                f.Kod = parca.Substring(0, e).Trim().ToUpperInvariant();
                f.Birim = d.Length > 0 ? d[0].Trim().ToLowerInvariant() : "adet";
                f.Fiyat = d.Length > 1 ? Sayi.Oku(d[1], 0) : 0;
                f.Ad = d.Length > 2 && d[2].Trim().Length > 0 ? d[2].Trim() : f.Kod;
                r.Add(f);
            }
            return r;
        }

        public static FasonTanim Fason(string kod, Ayarlar ay)
        {
            foreach (FasonTanim f in Fasonlar(ay)) if (f.Kod == kod) return f;
            return null;
        }

        public static List<string> Hepsi(Ayarlar ay)
        {
            List<string> r = new List<string>(Tezgahlar);
            foreach (FasonTanim f in Fasonlar(ay)) r.Add(f.Kod);
            return r;
        }

        /// <summary>"TORNA > FREZE > ISIL İŞLEM > TAŞLAMA" gibi metni işlem kodlarına çevirir</summary>
        public static List<string> Coz(string metin, Ayarlar ay)
        {
            List<string> r = new List<string>();
            if (string.IsNullOrWhiteSpace(metin)) return r;
            foreach (string ham in Regex.Split(metin, @"\s*(?:>|→|›|,|;|\+|/|\|)\s*"))
            {
                string k = Normal(ham);
                if (k.Length == 0) continue;
                string kod = null;
                if (k.Contains("testere") || k == "kesim") kod = TESTERE;
                else if (k.Contains("torna")) kod = TORNA;
                else if (k.Contains("freze") || k.Contains("cnc isleme") || k.Contains("isleme merkezi")) kod = FREZE;
                else if (k.Contains("matkap") || k.Contains("delme") || k.Contains("kilavuz")) kod = DELME;
                else if (k.Contains("tasla")) kod = TASLAMA;
                else if (k.Contains("lazer") || k.Contains("laser")) kod = LAZER;
                else if (k.Contains("abkant") || k.Contains("bukum") || k.Contains("bukme")) kod = ABKANT;
                else if (k.Contains("kaynak")) kod = KAYNAK;
                else if (k.Contains("isil") || k.Contains("sertles") || k.Contains("islah") || k.Contains("induksiyon") || k.Contains("semente") || k.Contains("nitrur")) kod = "ISIL";
                else if (k.Contains("galvaniz")) kod = "GALVANIZ";
                else if (k.Contains("boya") || k.Contains("ral")) kod = "BOYA";
                else if (k.Contains("kaplama") || k.Contains("krom") || k.Contains("nikel") || k.Contains("eloksal")) kod = "KAPLAMA";
                else
                {
                    string buyuk = ham.Trim().ToUpperInvariant();
                    foreach (FasonTanim f in Fasonlar(ay)) if (f.Kod == buyuk || Normal(f.Ad) == k) { kod = f.Kod; break; }
                }
                if (kod != null && (r.Count == 0 || r[r.Count - 1] != kod)) r.Add(kod);
            }
            return r;
        }

        public static string Normal(string s)
        {
            return (s ?? "").ToLower(new System.Globalization.CultureInfo("tr-TR"))
                .Replace("ı", "i").Replace("ş", "s").Replace("ğ", "g").Replace("ü", "u").Replace("ö", "o").Replace("ç", "c").Trim();
        }

        public const string VarsayilanOzellikKurallari =
            "Isıl İşlem,Isil Islem,Sertlik,Sertleştirme,Islah=ISIL|Taşlama,Taslama=TASLAMA|Boya,RAL,Renk=BOYA|Galvaniz=GALVANIZ|Kaplama=KAPLAMA";

        /// <summary>Özellik kuralları: "Isıl İşlem" özelliği doluysa ISIL adımı eklenir vb.</summary>
        public static List<string> OzellikEkleri(ParcaVerisi p, Ayarlar ay)
        {
            List<string> r = new List<string>();
            if (p.Ozellikler.Count == 0) return r;
            foreach (string kural in ay.Y("Rota", "OzellikKurallari", VarsayilanOzellikKurallari).Split('|'))
            {
                int e = kural.IndexOf('=');
                if (e <= 0) continue;
                string kod = kural.Substring(e + 1).Trim().ToUpperInvariant();
                foreach (string ad in kural.Substring(0, e).Split(','))
                {
                    string v;
                    if (!p.Ozellikler.TryGetValue(ad.Trim(), out v)) continue;
                    string nv = Normal(v);
                    if (nv.Length == 0 || nv == "yok" || nv == "hayir" || nv == "-" || nv == "0" || nv == "no" || nv == "false" || nv == "gerekmez") continue;
                    if (!r.Contains(kod)) r.Add(kod);
                    break;
                }
            }
            return r;
        }

        public static string Metin(List<RotaAdimi> rota, Ayarlar ay)
        {
            List<string> a = new List<string>();
            foreach (RotaAdimi x in rota) a.Add(KisaAd(x.Islem, ay));
            return string.Join(" › ", a.ToArray());
        }
    }

    public partial class Hesaplayici
    {
        /// <summary>Tezgah adımları için genel güç/ayar değerleri (elle eklenen adımlarda kullanılır)</summary>
        void TezgahDegerleri(string islem, out double gucKW, out double beklemeKW, out double ayarDk)
        {
            gucKW = 3; beklemeKW = 1; ayarDk = 0;
            switch (islem)
            {
                case Islemler.TORNA: gucKW = ay.S("CNC_Torna", "MilGucu_kW", 11); beklemeKW = ay.S("CNC_Torna", "BeklemeGucu_kW", 3); ayarDk = ay.S("CNC_Torna", "BaglamaSuresi_dk", 3); break;
                case Islemler.FREZE: gucKW = ay.S("CNC_Freze", "MilGucu_kW", 15); beklemeKW = ay.S("CNC_Freze", "BeklemeGucu_kW", 3.5); ayarDk = ay.S("CNC_Freze", "BaglamaSuresi_dk", 5); break;
                case Islemler.TASLAMA: gucKW = ay.S("Taslama", "Guc_kW", 7.5); beklemeKW = ay.S("Taslama", "BeklemeGucu_kW", 2); ayarDk = ay.S("Taslama", "BaglamaSuresi_dk", 4); break;
                case Islemler.DELME: gucKW = ay.S("Matkap", "Guc_kW", 2.2); beklemeKW = ay.S("Matkap", "BeklemeGucu_kW", 0.4); ayarDk = ay.S("Matkap", "BaglamaSuresi_dk", 2); break;
                case Islemler.TESTERE: gucKW = ay.S("Testere", "Guc_kW", 1.5); beklemeKW = ay.S("Testere", "BeklemeGucu_kW", 0.4); break;
                case Islemler.LAZER: gucKW = ay.S("Sac", "LazerToplamGuc_kW", 18); beklemeKW = ay.S("Sac", "LazerBeklemeGucu_kW", 5); break;
                case Islemler.ABKANT: gucKW = ay.S("Sac", "AbkantGuc_kW", 7.5); beklemeKW = ay.S("Sac", "AbkantBeklemeGucu_kW", 1.5); break;
                case Islemler.KAYNAK: gucKW = 3.5; beklemeKW = ay.S("Kaynak", "BeklemeGucu_kW", 0.3); break;
            }
        }

        /// <summary>Hesaplanmış temel rotaya kullanıcının/özelliğin rota talimatlarını uygular ve toplamları adımlardan üretir</summary>
        void RotaUygula(ParcaVerisi p, Malzeme m, Sonuc s, StringBuilder dt, List<RotaTalimat> elle)
        {
            List<RotaAdimi> temel = s.Rota;
            List<RotaTalimat> spec = null;
            string kaynak = "otomatik";
            if (elle != null) { spec = elle; kaynak = "elle düzenlendi"; }
            else
            {
                string rotaOz = "";
                foreach (string ad in ay.Y("Rota", "OzellikAdlari", "ROTA|Rota|OPERASYONLAR|Operasyonlar|Operasyon|İŞ AKIŞI|İş Akışı").Split('|'))
                {
                    string v;
                    if (p.Ozellikler.TryGetValue(ad.Trim(), out v) && !string.IsNullOrWhiteSpace(v)) { rotaOz = v; kaynak = ad.Trim() + " özelliği"; break; }
                }
                List<string> kodlar = Islemler.Coz(rotaOz, ay);
                if (kodlar.Count > 0)
                {
                    spec = new List<RotaTalimat>();
                    // testere kesimi özellikte yazılmasa da korunur
                    if (!kodlar.Contains(Islemler.TESTERE) && temel.Exists(delegate(RotaAdimi a) { return a.Islem == Islemler.TESTERE; }))
                        spec.Add(new RotaTalimat(Islemler.TESTERE));
                    foreach (string k in kodlar) spec.Add(new RotaTalimat(k));
                }
                else
                {
                    List<string> ekler = Islemler.OzellikEkleri(p, ay);
                    if (ekler.Count > 0)
                    {
                        kaynak = "otomatik + özellik kuralı";
                        spec = new List<RotaTalimat>();
                        foreach (RotaAdimi a in temel) spec.Add(new RotaTalimat(a.Islem));
                        foreach (string k in ekler)
                            if (!spec.Exists(delegate(RotaTalimat t) { return t.Islem == k; }))
                            {
                                int yer = spec.Count;
                                for (int i = 0; i < spec.Count; i++) if (Islemler.Sira(spec[i].Islem) > Islemler.Sira(k)) { yer = i; break; }
                                spec.Insert(yer, new RotaTalimat(k));
                            }
                    }
                }
            }

            List<RotaAdimi> son = new List<RotaAdimi>();
            if (spec == null) son.AddRange(temel);
            else
            {
                bool[] kullanildi = new bool[temel.Count];
                foreach (RotaTalimat t in spec)
                {
                    RotaAdimi a = null;
                    for (int i = 0; i < temel.Count; i++)
                        if (!kullanildi[i] && temel[i].Islem == t.Islem) { a = temel[i]; kullanildi[i] = true; break; }
                    if (a == null) a = EkAdim(p, m, s, t.Islem);
                    if (!double.IsNaN(t.ElleDk))
                    {
                        double guc, bek, ayar; TezgahDegerleri(a.Islem, out guc, out bek, out ayar);
                        a.KWh = a.Dk > 0.001 ? a.KWh * t.ElleDk / a.Dk : (bek + guc * 0.5) * t.ElleDk / 60.0 + bek * 0.3 * a.AyarDk / 60.0;
                        a.Dk = t.ElleDk; a.Elle = true;
                        if (a.SureGerekli) { a.SureGerekli = false; a.Not = "süre elle girildi"; }
                    }
                    if (!double.IsNaN(t.ElleTL)) { a.TL = t.ElleTL; a.Elle = true; }
                    son.Add(a);
                }
            }
            Kalibre(son);
            s.Rota = son;
            s.RotaKaynagi = kaynak;

            // toplamlar adımlardan
            s.TezgahDk = 0; s.AyarDk = 0; s.EnerjiKWh = 0;
            double adimTL = 0;
            foreach (RotaAdimi a in son) { s.TezgahDk += a.Dk; s.AyarDk += a.AyarDk; s.EnerjiKWh += a.KWh; adimTL += a.TL; }
            s.SarfTL = s.SatinAlmaTL + adimTL;

            if (son.Count > 0)
            {
                dt.AppendLine(string.Format("OPERASYON ROTASI ({0}):", kaynak));
                int n = 1;
                foreach (RotaAdimi a in son)
                {
                    dt.AppendFormat("  {0}. {1,-24}", n++ * 10, Islemler.Ad(a.Islem, ay));
                    if (Islemler.TezgahMi(a.Islem))
                        dt.AppendFormat(" {0,8} dk + ayar {1,5} dk   {2,7} kWh", Sayi.Yaz(a.Dk, 2), Sayi.Yaz(a.AyarDk, 1), Sayi.Yaz(a.KWh, 3));
                    else dt.Append(new string(' ', 44));
                    if (a.TL > 0) dt.AppendFormat("   {0} TL", Sayi.Yaz(a.TL, 2));
                    if (a.Elle) dt.Append("   (elle)");
                    else if (Math.Abs(a.Katsayi - 1) > 0.001) dt.AppendFormat("   (hesap {0} dk x{1} kalibrasyon)", Sayi.Yaz(a.HamDk, 2), Sayi.Yaz(a.Katsayi, 2));
                    if (a.SureGerekli) dt.Append("   ! süre girin");
                    if (!string.IsNullOrEmpty(a.Not)) dt.Append("   " + a.Not);
                    dt.AppendLine();
                }
            }
        }

        /// <summary>Temel hesapta olmayan, sonradan eklenen adım (taşlama, fason, elle tezgah adımı)</summary>
        RotaAdimi EkAdim(ParcaVerisi p, Malzeme m, Sonuc s, string islem)
        {
            RotaAdimi a = new RotaAdimi(); a.Islem = islem;
            double netKg = p.Hacim * m.Yogunluk * 1e-6;
            if (islem == Islemler.TASLAMA)
            {
                // taşlanan yüzey: dönel parçada dış silindirik yüzeyin bir oranı, değilse toplam yüzeyin bir oranı
                double alanMm2;
                if (p.Donel != null && p.Donel.R != null)
                {
                    double dis = 0;
                    for (int i = 0; i < p.Donel.R.Length; i++) dis += 2 * Math.PI * p.Donel.R[i] * p.Donel.Dz;
                    alanMm2 = dis * ay.S("Taslama", "YuzeyOrani", 0.35);
                }
                else alanMm2 = p.Alan * ay.S("Taslama", "DuzYuzeyOrani", 0.15);
                double hiz = Math.Max(0.5, ay.S("Taslama", "Hiz_cm2_dk", 12));
                double guc, bek, ayar; TezgahDegerleri(islem, out guc, out bek, out ayar);
                a.Dk = alanMm2 / 100.0 / hiz;
                a.AyarDk = ayar;
                a.KWh = (bek + guc * ay.S("Taslama", "YukOrani", 0.6)) * a.Dk / 60.0 + bek * 0.3 * ayar / 60.0;
                a.Not = string.Format("taşlanan yüzey ≈ {0} cm²", Sayi.Yaz(alanMm2 / 100, 0));
                return a;
            }
            Islemler.FasonTanim f = Islemler.Fason(islem, ay);
            if (f != null)
            {
                double miktar; string birim;
                if (f.Birim == "kg") { miktar = netKg; birim = "kg"; }
                else if (f.Birim == "m2" || f.Birim == "m²") { miktar = p.Alan / 1e6; birim = "m²"; }
                else { miktar = 1; birim = "adet"; }
                a.TL = miktar * f.Fiyat;
                a.Not = string.Format("fason: {0} {1} x {2} TL", Sayi.Yaz(miktar, miktar < 10 ? 3 : 1), birim, Sayi.Yaz(f.Fiyat, 2));
                if (f.Fiyat <= 0) a.Not += " — fiyatı ayarlardan veya tablodan girin";
                return a;
            }
            // temel hesapta olmayan tezgah adımı: geometriden tahmin, olmazsa ağırlığa göre kaba tahmin
            return TahminiAdim(p, m, islem);
        }

        /// <summary>Rotaya sonradan eklenen tezgah adımının süresini otomatik bulur (elle süre girmeye gerek kalmaz)</summary>
        RotaAdimi TahminiAdim(ParcaVerisi p, Malzeme m, string islem)
        {
            Sonuc tmp = new Sonuc();
            StringBuilder t = new StringBuilder();
            RotaAdimi bulunan = null;
            try
            {
                bool geo = p.GeometriOkundu && p.Hacim > 0;
                switch (islem)
                {
                    case Islemler.TORNA:
                    case Islemler.TESTERE:
                        if (geo && p.Donel != null && p.Donel.R != null && p.Donel.R.Length > 0) Torna(p, m, tmp, t);
                        else if (geo && islem == Islemler.TESTERE) Freze(p, m, tmp, t, false);
                        break;
                    case Islemler.FREZE:
                        if (geo && p.Kutu != null) Freze(p, m, tmp, t, false);
                        break;
                    case Islemler.LAZER:
                    case Islemler.ABKANT:
                        if (geo && p.SacKalinlik > 0) Sac(p, m, tmp, t);
                        break;
                    case Islemler.KAYNAK:
                        if (geo) Kaynak(p, m, tmp, t);
                        break;
                    case Islemler.DELME:
                        if (geo && p.Delikler.Count > 0)
                        {
                            RotaAdimi d = new RotaAdimi(); d.Islem = islem;
                            double maxDevir = ay.S("Matkap", "MaxDevir_dk", 2500), ek = ay.S("Matkap", "DelikEkSure_sn", 20);
                            double kesme = 0;
                            foreach (Delik dl in p.Delikler) d.Dk += DelikSure(dl, m, maxDevir, ek);
                            foreach (Delik dl in p.Delikler) kesme += Math.PI * dl.Cap * dl.Cap / 4 * dl.Derinlik;
                            double g, b, ayar; TezgahDegerleri(islem, out g, out b, out ayar);
                            d.AyarDk = ayar;
                            d.KWh = Enerji(m.Kc, kesme, 0.75, b, d.Dk) + b * 0.3 * ayar / 60.0;
                            d.Not = p.Delikler.Count + " delik (modelden)";
                            bulunan = d;
                        }
                        break;
                }
            }
            catch { }
            if (bulunan == null)
                foreach (RotaAdimi x in tmp.Rota) if (x.Islem == islem && x.Dk > 0) { bulunan = x; break; }
            if (bulunan != null)
            {
                bulunan.Yontem = "modelden hesap";
                if (string.IsNullOrEmpty(bulunan.Not) || !bulunan.Not.Contains("modelden")) bulunan.Not = (bulunan.Not + " — modelden hesaplandı").Trim(' ', '—');
                return bulunan;
            }
            return KabaTahmin(p, m, islem);
        }

        public const string VarsayilanSureTahmini =
            "TESTERE=0.5;0.15|TORNA=4;2.5|FREZE=6;3|DELME=1;0.4|TASLAMA=3;1.5|LAZER=0.5;0.4|ABKANT=0.5;0.3|KAYNAK=3;1.5";

        /// <summary>Geometri yokken: süre = sabit + kg x katsayı (ayarlar.ini [SureTahmini]). Kalibrasyonla düzelir.</summary>
        RotaAdimi KabaTahmin(ParcaVerisi p, Malzeme m, string islem)
        {
            RotaAdimi a = new RotaAdimi(); a.Islem = islem;
            double sabit = 3, kgBasi = 1.5;
            foreach (string parca in ay.Y("SureTahmini", "Liste", VarsayilanSureTahmini).Split('|'))
            {
                int e = parca.IndexOf('=');
                if (e <= 0 || parca.Substring(0, e).Trim().ToUpperInvariant() != islem) continue;
                string[] d = parca.Substring(e + 1).Split(';');
                sabit = Sayi.Oku(d[0], sabit);
                if (d.Length > 1) kgBasi = Sayi.Oku(d[1], kgBasi);
            }
            double kg = p.Hacim > 0 && m != null ? p.Hacim * m.Yogunluk * 1e-6 : 0;
            if (kg <= 0 && p.Kutu != null && p.Kutu.Length == 3) kg = p.Kutu[0] * p.Kutu[1] * p.Kutu[2] * 7.85e-6 * 0.5;
            if (kg <= 0) kg = 1;
            double g, b, ayar; TezgahDegerleri(islem, out g, out b, out ayar);
            a.Dk = sabit + kgBasi * kg;
            if (islem == Islemler.ABKANT && p.BukumSayisi > 0) a.Dk = sabit + p.BukumSayisi * ay.S("Sac", "BukumSuresi_sn", 12) / 60.0;
            a.AyarDk = ayar;
            a.KWh = (b + g * 0.4) * a.Dk / 60.0 + b * 0.3 * ayar / 60.0;
            a.Yontem = "kaba tahmin";
            a.Not = string.Format("kaba tahmin: {0} + {1} x {2} kg (kalibrasyonla düzelir)", Sayi.Yaz(sabit, 1), Sayi.Yaz(kgBasi, 2), Sayi.Yaz(kg, 2));
            return a;
        }

        // ================================================================== kalibrasyon
        /// <summary>Tezgah başına katsayı: gerçek süre / hesaplanan süre (ayarlar.ini [Kalibrasyon]). Elle girilen adımlara uygulanmaz.</summary>
        public double Katsayi(string islem)
        {
            double k = ay.S("Kalibrasyon", islem, 1);
            return k > 0.05 && k < 20 ? k : 1;
        }

        void Kalibre(List<RotaAdimi> rota)
        {
            foreach (RotaAdimi a in rota)
            {
                if (double.IsNaN(a.HamDk)) a.HamDk = a.Dk;
                if (string.IsNullOrEmpty(a.Yontem)) a.Yontem = "simülasyon";
                if (a.Elle || !Islemler.TezgahMi(a.Islem) || a.Dk <= 0) { if (a.Elle) a.Yontem = "elle"; continue; }
                double f = Katsayi(a.Islem);
                if (Math.Abs(f - 1) < 0.001) continue;
                double g, b, ayar; TezgahDegerleri(a.Islem, out g, out b, out ayar);
                double ekKWh = b * a.Dk * (f - 1) / 60.0;       // uzayan/kısalan süre bekleme gücüyle
                a.KWh = Math.Max(a.KWh * 0.3, a.KWh + ekKWh);
                a.Dk *= f;
                a.Katsayi = f;
            }
        }
    }
}
