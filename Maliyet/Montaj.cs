// KolayMaliyet - Açık montajı gezer, benzersiz parçaları ve adetlerini çıkarır (pencere açmadan)
using System;
using System.Collections.Generic;
using SolidWorks.Interop.sldworks;

namespace KolayMaliyet
{
    public class Kalem
    {
        public ParcaVerisi P;
        public Sonuc S;
        public string ElleTip;           // kullanıcı tabloda tip değiştirdiyse
        public double ElleIscilik;       // TL / adet
        public int No;                   // analizdeki kalem numarası (sıralamada eşitlik bozucu)
        public List<RotaTalimat> ElleRota;   // elle düzenlenmiş operasyon rotası (null = otomatik)
        public double Toplam { get { return S == null ? 0 : S.BirimTL * P.Adet; } }
    }

    public static class Montaj
    {
        public delegate void Ilerleme(int i, int n, string ad);

        public static List<ParcaVerisi> Tara(ModelDoc2 doc, Ayarlar ay, Ilerleme ilerle, List<string> uyarilar, Func<bool> iptalMi)
        {
            List<ParcaVerisi> liste = new List<ParcaVerisi>();
            int tip = doc.GetType();
            if (tip == 1)   // tek parça açıksa
            {
                ParcaVerisi p = TekParca(doc, ay);
                if (p != null) { p.Adet = 1; liste.Add(p); }
                return liste;
            }
            if (tip != 2) { uyarilar.Add("Etkin belge montaj veya parça değil."); return liste; }

            AssemblyDoc asm = (AssemblyDoc)doc;
            try { asm.ResolveAllLightWeightComponents(false); } catch { }
            object[] arr = asm.GetComponents(false) as object[];
            if (arr == null) return liste;

            List<Component2> bilesenler = new List<Component2>();
            foreach (object o in arr) if (o is Component2) bilesenler.Add((Component2)o);
            // Üst montajlar çocuklarından önce işlensin
            bilesenler.Sort(delegate(Component2 a, Component2 b) { return Derinlik(a).CompareTo(Derinlik(b)); });

            HashSet<string> atlanan = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, ParcaVerisi> harita = new Dictionary<string, ParcaVerisi>();
            bool altAc = ay.S("Genel", "AltMontajlariAc", 1) > 0;

            for (int i = 0; i < bilesenler.Count; i++)
            {
                Component2 c = bilesenler[i];
                string ad = "";
                try { ad = c.Name2; } catch { }
                if (ilerle != null) ilerle(i + 1, bilesenler.Count, ad);
                if (iptalMi != null && iptalMi()) { uyarilar.Add("Analiz kullanıcı tarafından durduruldu (" + i + " / " + bilesenler.Count + " bileşen)."); break; }
                try
                {
                    if (UstAtlandi(c, atlanan)) { atlanan.Add(ad); continue; }
                    if (c.IsSuppressed()) { atlanan.Add(ad); continue; }
                    bool bomDisi = false;
                    try { bomDisi = c.ExcludeFromBOM; } catch { }
                    if (bomDisi) { atlanan.Add(ad); continue; }

                    ModelDoc2 md = c.GetModelDoc2() as ModelDoc2;
                    if (md == null) { uyarilar.Add("Çözülemeyen bileşen atlandı: " + ad); continue; }

                    if (md.GetType() == 2)
                    {
                        ParcaVerisi m = new ParcaVerisi();
                        m.DosyaYolu = md.GetPathName();
                        m.Konfig = c.ReferencedConfiguration ?? "";
                        m.Ad = System.IO.Path.GetFileNameWithoutExtension(m.DosyaYolu);
                        m.Anahtar = (m.DosyaYolu + "|" + m.Konfig).ToLowerInvariant();
                        Geometri.OzellikleriOku(md, m, ay);
                        string yk = (m.DosyaYolu ?? "").ToLowerInvariant();
                        foreach (string k in ay.Y("Genel", "SatinAlmaKlasorleri", "").Split('|'))
                            if (k.Trim().Length > 1 && yk.Contains(k.Trim().ToLowerInvariant())) { m.SatinAlmaKlasoru = true; break; }

                        string sn;
                        bool tekKalem = m.OzelTip == Tipler.SATINALMA || m.SatinAlmaKlasoru || (!double.IsNaN(m.OzelFiyat) && m.OzelFiyat > 0) || !altAc
                                        || (!Tipler.Gecerli(m.OzelTip) && Hesaplayici.SatinAlmaMi(m, ay, out sn));
                        bool kaynakli = m.OzelTip == Tipler.KAYNAK;
                        if (tekKalem || kaynakli)
                        {
                            m.Montaj = true;
                            m.UstMontaj = UstAd(c);
                            if (kaynakli && double.IsNaN(m.OzelKaynakBoyu))
                                m.Uyarilar.Add("Kaynaklı montajda " + ay.Y("Genel", "OzellikKaynakBoyu", "KAYNAK_BOYU_MM") + " özelliği yok; dikiş maliyeti 0");
                            ParcaVerisi var0;
                            if (harita.TryGetValue(m.Anahtar, out var0)) var0.Adet++;
                            else { m.Adet = 1; harita[m.Anahtar] = m; liste.Add(m); }
                            if (tekKalem) atlanan.Add(ad);   // çocuklarını sayma
                        }
                        continue;   // normal alt montaj: çocukları ayrı ayrı sayılır
                    }

                    string anahtar = (md.GetPathName() + "|" + (c.ReferencedConfiguration ?? "")).ToLowerInvariant();
                    ParcaVerisi mevcut;
                    if (harita.TryGetValue(anahtar, out mevcut)) { mevcut.Adet++; continue; }
                    ParcaVerisi p = Geometri.Oku(c, md, ay);
                    p.Adet = 1;
                    p.UstMontaj = UstAd(c);
                    harita[anahtar] = p;
                    liste.Add(p);
                }
                catch (Exception ex) { uyarilar.Add(ad + ": " + ex.Message); }
            }
            return liste;
        }

        static ParcaVerisi TekParca(ModelDoc2 doc, Ayarlar ay)
        {
            // Parça belgesi açıkken: bileşen yok, gövdeleri belgeden al
            Configuration cfg = doc.GetActiveConfiguration() as Configuration;
            return Geometri.OkuBelge(doc, cfg != null ? cfg.Name : "", ay);
        }

        static int Derinlik(Component2 c)
        {
            int d = 0;
            try { Component2 u = c.GetParent() as Component2; while (u != null && d < 50) { d++; u = u.GetParent() as Component2; } } catch { }
            return d;
        }

        static bool UstAtlandi(Component2 c, HashSet<string> atlanan)
        {
            try
            {
                Component2 u = c.GetParent() as Component2;
                int g = 0;
                while (u != null && g++ < 50)
                {
                    if (atlanan.Contains(u.Name2)) return true;
                    u = u.GetParent() as Component2;
                }
            }
            catch { }
            return false;
        }

        static string UstAd(Component2 c)
        {
            try { Component2 u = c.GetParent() as Component2; return u != null ? u.Name2 : ""; } catch { return ""; }
        }
    }
}
