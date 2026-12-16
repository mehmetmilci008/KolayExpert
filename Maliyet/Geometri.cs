// KolayMaliyet - Geometri çıkarımı (SolidWorks API)
// Montajdaki her benzersiz parça (dosya + konfigürasyon) için bir kez çalışır, pencere AÇMAZ.
using System;
using System.Collections.Generic;
using System.IO;
using SolidWorks.Interop.sldworks;

namespace KolayMaliyet
{
    public struct V3
    {
        public double X, Y, Z;
        public V3(double x, double y, double z) { X = x; Y = y; Z = z; }
        public static V3 operator +(V3 a, V3 b) { return new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
        public static V3 operator -(V3 a, V3 b) { return new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
        public static V3 operator *(V3 a, double k) { return new V3(a.X * k, a.Y * k, a.Z * k); }
        public double Nokta(V3 b) { return X * b.X + Y * b.Y + Z * b.Z; }
        public V3 Capraz(V3 b) { return new V3(Y * b.Z - Z * b.Y, Z * b.X - X * b.Z, X * b.Y - Y * b.X); }
        public double Boy { get { return Math.Sqrt(X * X + Y * Y + Z * Z); } }
        public V3 Birim { get { double b = Boy; return b > 1e-12 ? new V3(X / b, Y / b, Z / b) : new V3(0, 0, 1); } }
        public V3 Dik()
        {
            V3 r = Math.Abs(X) < 0.9 ? new V3(1, 0, 0) : new V3(0, 1, 0);
            return Capraz(r).Birim;
        }
    }

    public class Eksen
    {
        public V3 O, A;   // nokta (mm) ve birim yön
        public double Agirlik;
        public bool AyniMi(V3 o, V3 a, double tolMm)
        {
            if (Math.Abs(Math.Abs(A.Nokta(a)) - 1.0) > 1e-4) return false;
            V3 d = o - O;
            V3 dik = d - A * d.Nokta(A);
            return dik.Boy < tolMm;
        }
        public double Z(V3 p) { return (p - O).Nokta(A); }
        public double R(V3 p) { V3 d = p - O; V3 dik = d - A * d.Nokta(A); return dik.Boy; }
    }

    public class Delik
    {
        public double Cap;        // mm
        public double Derinlik;   // mm
        public bool Eksenel;      // tornalama eksenine eş eksenli mi
        public V3 Yon;
    }

    public class ProfilUye
    {
        public string Aciklama;
        public double Boy;        // mm
        public double Hacim;      // mm3 (tek parça)
        public double Alan;       // mm2 (tek parça yüzey)
        public int Adet;
        public bool Profil;       // yapısal eleman mı (değilse plaka/lama)
    }

    /// <summary>Tornalama için dönel profil: z boyunca dış yarıçap R ve iç (delik) yarıçapı Rb</summary>
    public class DonelProfil
    {
        public Eksen Eksen;
        public double Dz;
        public double[] Zc, R, Rb;
        public double Uzunluk, Rmax;
        public double ZarfHacmi;          // mm3, delik çıkarılmış dönel zarf
        public double Oran;               // parça hacmi / zarf hacmi
        public bool UcgenVar;
    }

    public class ParcaVerisi
    {
        public string Anahtar, DosyaYolu, Konfig, Ad, Aciklama, UstMontaj;
        public int Adet;
        public bool Montaj;               // alt montaj olarak tek kalem (satın alma montajı / kaynaklı montaj)
        public string OzelTip;
        public double OzelFiyat = double.NaN;
        public string OzelParaBirimi;
        public double OzelKaynakBoyu = double.NaN;
        public bool Toolbox, SatinAlmaKlasoru, IthalGeometri;
        public string MalzemeAdi = "";
        public double Hacim, Alan;        // mm3, mm2
        public double[] Kutu = new double[3];   // sıralı boyutlar a<=b<=c (mm)
        public V3[] KutuEksen = new V3[3];
        public double DuzlemAlanKalinlikYonu; // kalınlık yönüne dik düzlemlerin en büyük ikisinin alanı (mm2)
        public int GovdeSayisi, YuzeySayisi;
        public bool SacMetal;
        public double SacKalinlik;        // mm
        public int BukumSayisi;
        public bool Kaynakli;
        public List<ProfilUye> Uyeler = new List<ProfilUye>();
        public DonelProfil Donel;
        public List<Delik> Delikler = new List<Delik>();
        public int BaglamaYonSayisi = 1;
        public List<string> Uyarilar = new List<string>();
        /// <summary>Tüm özel özellikler (dosya + konfigürasyon; konfigürasyondaki değer önceliklidir)</summary>
        public Dictionary<string, string> Ozellikler = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>false: satın alma olduğu için geometri okunmadı (gerekirse sonradan okunur)</summary>
        public bool GeometriOkundu = true;
        public object Bilesen, Belge;   // geometriyi sonradan okumak için (Component2, ModelDoc2)
    }

    public class YuzVeri
    {
        public Face2 Yuz;
        public int Tur;             // 0 diğer, 1 silindir, 2 koni, 3 tor, 4 düzlem
        public bool Disbukey;       // silindir için: dışa bakan (mil) mi, delik mi
        public V3 EksO, EksA;
        public double Yaricap;      // mm
        public double Alan;         // mm2
        public V3 Normal;           // düzlem için dış normal
        public List<V3> Noktalar = new List<V3>();
        public float[] Ucgen;       // mm cinsinden x1 y1 z1 x2 ... (9 / üçgen)
    }

    public static class Geometri
    {
        const double M = 1000.0;  // m -> mm

        public static ParcaVerisi Oku(Component2 comp, ModelDoc2 doc, Ayarlar ay)
        {
            return OkuIc(comp, doc, comp.ReferencedConfiguration ?? "", ay);
        }

        public static ParcaVerisi OkuBelge(ModelDoc2 doc, string konfig, Ayarlar ay)
        {
            return OkuIc(null, doc, konfig ?? "", ay);
        }

        static ParcaVerisi OkuIc(Component2 comp, ModelDoc2 doc, string konfig, Ayarlar ay)
        {
            ParcaVerisi p = new ParcaVerisi();
            p.DosyaYolu = doc.GetPathName();
            p.Konfig = konfig;
            p.Ad = Path.GetFileNameWithoutExtension(p.DosyaYolu);
            if (string.IsNullOrEmpty(p.Ad)) p.Ad = comp != null ? comp.Name2 : doc.GetTitle();
            p.Anahtar = (p.DosyaYolu + "|" + p.Konfig).ToLowerInvariant();

            OzellikleriOku(doc, p, ay);

            try { p.Toolbox = doc.Extension.ToolboxPartType != 0; } catch { }
            string yolKucuk = (p.DosyaYolu ?? "").ToLowerInvariant();
            foreach (string k in ay.Y("Genel", "SatinAlmaKlasorleri", "").Split('|'))
                if (k.Trim().Length > 1 && yolKucuk.Contains(k.Trim().ToLowerInvariant())) { p.SatinAlmaKlasoru = true; break; }

            if (doc.GetType() != 1) return p; // montaj: sadece özellikler

            // Satın alma parçası (kural/özellik/stok kodu/klasör): geometriyi okuma -> büyük montajlarda çok hızlı
            string neden;
            bool elleImalat = Tipler.Gecerli(p.OzelTip) && p.OzelTip != Tipler.SATINALMA;
            if (!elleImalat && ay.S("SatinAlmaTespit", "GeometriAtla", 1) > 0 &&
                (p.OzelTip == Tipler.SATINALMA || Hesaplayici.SatinAlmaMi(p, ay, out neden)))
            {
                p.Bilesen = comp; p.Belge = doc;
                p.GeometriOkundu = false;
                p.GovdeSayisi = 1;
                return p;
            }
            GeometriKismi(comp, doc, p, ay);
            return p;
        }

        /// <summary>Satın alma diye geometrisi atlanmış parçanın geometrisini sonradan okur (tip elle değiştirilince)</summary>
        public static bool GeometriTamamla(ParcaVerisi p, Ayarlar ay)
        {
            if (p.GeometriOkundu) return true;
            try
            {
                ModelDoc2 doc = p.Belge as ModelDoc2;
                if (doc == null) return false;
                p.GovdeSayisi = 0;
                GeometriKismi(p.Bilesen as Component2, doc, p, ay);
                p.GeometriOkundu = true;
                return true;
            }
            catch (Exception ex) { p.Uyarilar.Add("Geometri sonradan okunamadı (montaj kapalı olabilir): " + ex.Message); return false; }
        }

        static void GeometriKismi(Component2 comp, ModelDoc2 doc, ParcaVerisi p, Ayarlar ay)
        {
            PartDoc part = (PartDoc)doc;
            try
            {
                string db;
                p.MalzemeAdi = part.GetMaterialPropertyName2(p.Konfig, out db) ?? "";
                if (p.MalzemeAdi.Length == 0) p.MalzemeAdi = part.GetMaterialPropertyName2("", out db) ?? "";
            }
            catch { }

            OznitelikleriTara(doc, p);

            // Gövdeler: bileşenden alınır (doğru konfigürasyon)
            List<Body2> govdeler = new List<Body2>();
            object bi;
            object[] gArr = null;
            if (comp != null) { try { gArr = comp.GetBodies3(0, out bi) as object[]; } catch { } }
            if (gArr == null) { try { gArr = part.GetBodies2(0, true) as object[]; } catch { } }
            if (gArr != null) foreach (object o in gArr) if (o is Body2) govdeler.Add((Body2)o);
            p.GovdeSayisi = govdeler.Count;
            if (govdeler.Count == 0) { p.Uyarilar.Add("Katı gövde bulunamadı"); return; }

            List<YuzVeri> yuzler = new List<YuzVeri>();
            foreach (Body2 g in govdeler)
            {
                double[] mp = g.GetMassProperties(1.0) as double[];
                if (mp != null && mp.Length > 4) { p.Hacim += mp[3] * 1e9; p.Alan += mp[4] * 1e6; }
                object[] fArr = g.GetFaces() as object[];
                if (fArr == null) continue;
                foreach (object fo in fArr) { YuzVeri y = YuzOku((Face2)fo); if (y != null) yuzler.Add(y); }
            }
            p.YuzeySayisi = yuzler.Count;

            List<V3> tumNoktalar = new List<V3>();
            bool ucgenVar = false;
            foreach (YuzVeri y in yuzler) { tumNoktalar.AddRange(y.Noktalar); if (y.Ucgen != null) ucgenVar = true; }
            if (!ucgenVar) p.Uyarilar.Add("Görsel tesselasyon yok, kenar örneklemesi kullanıldı (daha az hassas)");

            KutuHesapla(tumNoktalar, yuzler, p);
            if (p.SacMetal) SacGeometrisi(yuzler, p);
            if (p.Kaynakli) KaynakUyeleri(doc, p, ay);

            Eksen eks = DonelEksenBul(yuzler);
            if (eks != null) p.Donel = ProfilCikar(eks, yuzler, p.Hacim);
            DelikleriBul(yuzler, p);
            p.BaglamaYonSayisi = BaglamaYonleri(yuzler, p);
        }

        // ---------------------------------------------------------------- özellikler
        public static string Ozellik(ModelDoc2 doc, string konfig, string ad)
        {
            if (string.IsNullOrEmpty(ad)) return "";
            string[] konfigler = new string[] { konfig ?? "", "" };
            foreach (string k in konfigler)
            {
                try
                {
                    CustomPropertyManager cpm = doc.Extension.get_CustomPropertyManager(k);
                    if (cpm == null) continue;
                    string val, res;
                    cpm.Get4(ad, false, out val, out res);
                    string s = !string.IsNullOrEmpty(res) ? res : val;
                    if (!string.IsNullOrEmpty(s)) return s.Trim();
                }
                catch { }
            }
            return "";
        }

        /// <summary>Dosya ve konfigürasyon özelliklerinin hepsini okur (Property Tab Builder alanları dahil)</summary>
        public static void TumOzellikler(ModelDoc2 doc, ParcaVerisi p)
        {
            foreach (string k in new string[] { "", p.Konfig ?? "" })
            {
                try
                {
                    CustomPropertyManager cpm = doc.Extension.get_CustomPropertyManager(k);
                    if (cpm == null) continue;
                    string[] adlar = cpm.GetNames() as string[];
                    if (adlar == null) continue;
                    foreach (string ad in adlar)
                    {
                        if (string.IsNullOrEmpty(ad)) continue;
                        string val, res;
                        cpm.Get4(ad, false, out val, out res);
                        string v = !string.IsNullOrEmpty(res) ? res : (val ?? "");
                        if (k.Length > 0 || !p.Ozellikler.ContainsKey(ad)) p.Ozellikler[ad.Trim()] = v.Trim();
                    }
                }
                catch { }
            }
        }

        public static void OzellikleriOku(ModelDoc2 doc, ParcaVerisi p, Ayarlar ay)
        {
            TumOzellikler(doc, p);
            p.OzelTip = Ozellik(doc, p.Konfig, ay.Y("Genel", "OzellikTip", "IMALAT")).ToUpperInvariant()
                .Replace("İ", "I").Replace("Ş", "S").Replace("Ç", "C").Replace("Ö", "O").Replace("Ü", "U").Replace("Ğ", "G").Replace(" ", "");
            if (p.OzelTip == "SATINALMA" || p.OzelTip == "SATIN" || p.OzelTip == "HAZIR") p.OzelTip = "SATINALMA";
            string f = Ozellik(doc, p.Konfig, ay.Y("Genel", "OzellikFiyat", "FIYAT"));
            if (f.Length > 0) p.OzelFiyat = Sayi.Oku(f, double.NaN);
            p.OzelParaBirimi = Ozellik(doc, p.Konfig, ay.Y("Genel", "OzellikParaBirimi", "PARA_BIRIMI"));
            string kb = Ozellik(doc, p.Konfig, ay.Y("Genel", "OzellikKaynakBoyu", "KAYNAK_BOYU_MM"));
            if (kb.Length > 0) p.OzelKaynakBoyu = Sayi.Oku(kb, double.NaN);
            p.Aciklama = Ozellik(doc, p.Konfig, "Description");
            if (p.Aciklama.Length == 0) p.Aciklama = Ozellik(doc, p.Konfig, "ACIKLAMA");
            if (p.Aciklama.Length == 0) p.Aciklama = Ozellik(doc, p.Konfig, "Açıklama");
        }

        // ---------------------------------------------------------------- unsurlar
        static void OznitelikleriTara(ModelDoc2 doc, ParcaVerisi p)
        {
            int bukumUnsur = 0;
            bool ilkKati = true;
            Feature f = null;
            try { f = doc.FirstFeature() as Feature; } catch { }
            int guvenlik = 0;
            while (f != null && guvenlik++ < 20000)
            {
                string tip = "";
                try { tip = f.GetTypeName2(); } catch { }
                if (tip == "SheetMetal")
                {
                    p.SacMetal = true;
                    try
                    {
                        SheetMetalFeatureData smd = f.GetDefinition() as SheetMetalFeatureData;
                        if (smd != null && smd.Thickness > 0) p.SacKalinlik = smd.Thickness * M;
                    }
                    catch { }
                }
                else if (tip == "WeldMemberFeat" || tip == "WeldmentFeature" || tip == "Weldment")
                    p.Kaynakli = true;
                else if (ilkKati && (tip == "BaseBody" || tip == "ImportedBody" || tip == "Imported"))
                    p.IthalGeometri = true;
                if (tip == "Extrusion" || tip == "Revolution" || tip == "BaseBody" || tip == "SheetMetal" || tip == "WeldMemberFeat" || tip == "Imported")
                    ilkKati = false;

                Feature alt = null;
                try { alt = f.GetFirstSubFeature() as Feature; } catch { }
                int g2 = 0;
                while (alt != null && g2++ < 5000)
                {
                    string at = "";
                    try { at = alt.GetTypeName2(); } catch { }
                    if (at == "OneBend" || at == "SketchBend") bukumUnsur++;
                    try { alt = alt.GetNextSubFeature() as Feature; } catch { alt = null; }
                }
                try { f = f.GetNextFeature() as Feature; } catch { f = null; }
            }
            p.BukumSayisi = bukumUnsur;
        }

        // ---------------------------------------------------------------- yüzler
        static YuzVeri YuzOku(Face2 f)
        {
            YuzVeri y = new YuzVeri();
            y.Yuz = f;
            try { y.Alan = f.GetArea() * 1e6; } catch { }
            Surface s = null;
            try { s = f.GetSurface() as Surface; } catch { }
            bool yon = true;
            try { yon = f.FaceInSurfaceSense(); } catch { }
            if (s != null)
            {
                try
                {
                    if (s.IsCylinder())
                    {
                        double[] c = s.CylinderParams as double[];
                        y.Tur = 1;
                        y.EksO = new V3(c[0] * M, c[1] * M, c[2] * M);
                        y.EksA = new V3(c[3], c[4], c[5]).Birim;
                        y.Yaricap = c[6] * M;
                        y.Disbukey = yon;
                    }
                    else if (s.IsCone())
                    {
                        double[] c = s.ConeParams as double[];
                        y.Tur = 2;
                        y.EksO = new V3(c[0] * M, c[1] * M, c[2] * M);
                        y.EksA = new V3(c[3], c[4], c[5]).Birim;
                        y.Yaricap = c[6] * M;
                        y.Disbukey = yon;
                    }
                    else if (s.IsTorus())
                    {
                        double[] c = s.TorusParams as double[];
                        y.Tur = 3;
                        y.EksO = new V3(c[0] * M, c[1] * M, c[2] * M);
                        y.EksA = new V3(c[3], c[4], c[5]).Birim;
                        y.Yaricap = c[6] * M;
                        y.Disbukey = yon;
                    }
                    else if (s.IsPlane())
                    {
                        double[] c = s.PlaneParams as double[];
                        y.Tur = 4;
                        V3 n = new V3(c[0], c[1], c[2]).Birim;
                        y.Normal = yon ? n : n * -1.0;
                    }
                }
                catch { }
            }

            // Noktalar: önce tesselasyon, yoksa kenar örneklemesi
            try
            {
                float[] t = f.GetTessTriangles(true) as float[];
                if (t != null && t.Length >= 9)
                {
                    y.Ucgen = new float[t.Length];
                    for (int i = 0; i < t.Length; i++) y.Ucgen[i] = (float)(t[i] * M);
                    for (int i = 0; i + 2 < t.Length; i += 3) y.Noktalar.Add(new V3(t[i] * M, t[i + 1] * M, t[i + 2] * M));
                }
            }
            catch { }
            if (y.Noktalar.Count == 0) KenarOrnekle(f, y.Noktalar);
            return y;
        }

        static void KenarOrnekle(Face2 f, List<V3> liste)
        {
            object[] kenarlar = null;
            try { kenarlar = f.GetEdges() as object[]; } catch { }
            if (kenarlar == null) return;
            foreach (object eo in kenarlar)
            {
                try
                {
                    Edge e = (Edge)eo;
                    Curve c = e.GetCurve() as Curve;
                    double[] cp = e.GetCurveParams2() as double[];
                    if (c == null || cp == null || cp.Length < 8) continue;
                    double t0 = cp[6], t1 = cp[7];
                    const int N = 24;
                    for (int i = 0; i <= N; i++)
                    {
                        double[] pt = c.Evaluate2(t0 + (t1 - t0) * i / N, 0) as double[];
                        if (pt != null && pt.Length >= 3) liste.Add(new V3(pt[0] * M, pt[1] * M, pt[2] * M));
                    }
                }
                catch { }
            }
        }

        // ---------------------------------------------------------------- sınır kutusu
        static void KutuHesapla(List<V3> pts, List<YuzVeri> yuzler, ParcaVerisi p)
        {
            if (pts.Count == 0) return;
            // Aday eksen takımları: global XYZ ve PCA. En küçük hacimli olanı seç.
            List<V3[]> adaylar = new List<V3[]>();
            adaylar.Add(new V3[] { new V3(1, 0, 0), new V3(0, 1, 0), new V3(0, 0, 1) });
            V3[] pca = PCA(pts);
            if (pca != null) adaylar.Add(pca);
            // Düzlemsel yüz normallerinden de aday üret (en büyük düzlem + ona dik en büyük düzlem)
            YuzVeri enB = null, ikinci = null;
            foreach (YuzVeri y in yuzler) if (y.Tur == 4 && (enB == null || y.Alan > enB.Alan)) enB = y;
            if (enB != null)
            {
                foreach (YuzVeri y in yuzler)
                    if (y.Tur == 4 && Math.Abs(y.Normal.Nokta(enB.Normal)) < 0.01 && (ikinci == null || y.Alan > ikinci.Alan)) ikinci = y;
                if (ikinci != null) adaylar.Add(new V3[] { enB.Normal, ikinci.Normal, enB.Normal.Capraz(ikinci.Normal).Birim });
            }

            double enKucuk = double.MaxValue;
            foreach (V3[] e in adaylar)
            {
                double[] olc = new double[3];
                for (int k = 0; k < 3; k++)
                {
                    double mn = double.MaxValue, mx = double.MinValue;
                    foreach (V3 q in pts) { double d = q.Nokta(e[k]); if (d < mn) mn = d; if (d > mx) mx = d; }
                    olc[k] = mx - mn;
                }
                double hac = olc[0] * olc[1] * olc[2];
                if (hac < enKucuk)
                {
                    enKucuk = hac;
                    int[] idx = new int[] { 0, 1, 2 };
                    Array.Sort((double[])olc.Clone(), idx);
                    for (int k = 0; k < 3; k++) { p.Kutu[k] = olc[idx[k]]; p.KutuEksen[k] = e[idx[k]]; }
                }
            }
            // Kalınlık yönüne dik düzlemlerin en büyük ikisi (standart levhadan gelen işlenmeyen yüzler)
            List<double> alanlar = new List<double>();
            foreach (YuzVeri y in yuzler)
                if (y.Tur == 4 && Math.Abs(Math.Abs(y.Normal.Nokta(p.KutuEksen[0])) - 1) < 1e-3) alanlar.Add(y.Alan);
            alanlar.Sort();
            alanlar.Reverse();
            for (int i = 0; i < alanlar.Count && i < 2; i++) p.DuzlemAlanKalinlikYonu += alanlar[i];
        }

        static V3[] PCA(List<V3> pts)
        {
            if (pts.Count < 4) return null;
            V3 c = new V3();
            foreach (V3 q in pts) c = c + q;
            c = c * (1.0 / pts.Count);
            double xx = 0, xy = 0, xz = 0, yy = 0, yz = 0, zz = 0;
            foreach (V3 q in pts)
            {
                V3 d = q - c;
                xx += d.X * d.X; xy += d.X * d.Y; xz += d.X * d.Z; yy += d.Y * d.Y; yz += d.Y * d.Z; zz += d.Z * d.Z;
            }
            double[,] m = new double[,] { { xx, xy, xz }, { xy, yy, yz }, { xz, yz, zz } };
            V3 e1 = GucIterasyonu(m, new V3(1, 0.3, 0.1));
            // e1'i çıkarıp ikinci vektör
            double l1 = Rayleigh(m, e1);
            double[,] m2 = (double[,])m.Clone();
            double[] v = { e1.X, e1.Y, e1.Z };
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) m2[i, j] -= l1 * v[i] * v[j];
            V3 e2 = GucIterasyonu(m2, e1.Dik());
            e2 = (e2 - e1 * e2.Nokta(e1)).Birim;
            V3 e3 = e1.Capraz(e2).Birim;
            return new V3[] { e1, e2, e3 };
        }

        static V3 GucIterasyonu(double[,] m, V3 b)
        {
            V3 v = b.Birim;
            for (int it = 0; it < 100; it++)
            {
                V3 n = new V3(m[0, 0] * v.X + m[0, 1] * v.Y + m[0, 2] * v.Z,
                              m[1, 0] * v.X + m[1, 1] * v.Y + m[1, 2] * v.Z,
                              m[2, 0] * v.X + m[2, 1] * v.Y + m[2, 2] * v.Z);
                if (n.Boy < 1e-12) return v;
                v = n.Birim;
            }
            return v;
        }

        static double Rayleigh(double[,] m, V3 v)
        {
            V3 n = new V3(m[0, 0] * v.X + m[0, 1] * v.Y + m[0, 2] * v.Z,
                          m[1, 0] * v.X + m[1, 1] * v.Y + m[1, 2] * v.Z,
                          m[2, 0] * v.X + m[2, 1] * v.Y + m[2, 2] * v.Z);
            return v.Nokta(n);
        }

        // ---------------------------------------------------------------- sac
        static void SacGeometrisi(List<YuzVeri> yuzler, ParcaVerisi p)
        {
            if (p.SacKalinlik <= 0) p.SacKalinlik = p.Kutu[0];
            double t = p.SacKalinlik;
            // Geometrik büküm sayısı: dışbükey silindir + eş eksenli (R - t) içbükey silindir çifti
            int geo = 0;
            List<YuzVeri> dis = new List<YuzVeri>(), ic = new List<YuzVeri>();
            foreach (YuzVeri y in yuzler) if (y.Tur == 1) { if (y.Disbukey) dis.Add(y); else ic.Add(y); }
            bool[] kullanildi = new bool[ic.Count];
            foreach (YuzVeri d in dis)
            {
                for (int i = 0; i < ic.Count; i++)
                {
                    if (kullanildi[i]) continue;
                    YuzVeri c = ic[i];
                    if (Math.Abs(d.Yaricap - c.Yaricap - t) > 0.05 * t + 0.02) continue;
                    Eksen e = new Eksen(); e.O = d.EksO; e.A = d.EksA;
                    if (!e.AyniMi(c.EksO, c.EksA, 0.05)) continue;
                    kullanildi[i] = true; geo++; break;
                }
            }
            if (geo > 0) p.BukumSayisi = geo;
        }

        // ---------------------------------------------------------------- kaynaklı (weldment) üyeleri
        static void KaynakUyeleri(ModelDoc2 doc, ParcaVerisi p, Ayarlar ay)
        {
            Feature f = null;
            try { f = doc.FirstFeature() as Feature; } catch { }
            int guv = 0;
            while (f != null && guv++ < 20000)
            {
                string tip = "";
                try { tip = f.GetTypeName2(); } catch { }
                if (tip == "SolidBodyFolder") KesimListesiTara(f, p);
                try { f = f.GetNextFeature() as Feature; } catch { f = null; }
            }
            if (p.Uyeler.Count == 0) p.Uyarilar.Add("Kesim listesi okunamadı; kesim listesini güncelleyin");
        }

        static void KesimListesiTara(Feature klasor, ParcaVerisi p)
        {
            Feature alt = null;
            try { alt = klasor.GetFirstSubFeature() as Feature; } catch { }
            int guv = 0;
            while (alt != null && guv++ < 5000)
            {
                string tip = "";
                try { tip = alt.GetTypeName2(); } catch { }
                if (tip == "CutListFolder")
                {
                    try
                    {
                        BodyFolder bf = alt.GetSpecificFeature2() as BodyFolder;
                        object[] gs = bf != null ? bf.GetBodies() as object[] : null;
                        if (gs != null && gs.Length > 0)
                        {
                            Body2 g = (Body2)gs[0];
                            ProfilUye u = new ProfilUye();
                            u.Adet = gs.Length;
                            double[] mp = g.GetMassProperties(1.0) as double[];
                            if (mp != null) { u.Hacim = mp[3] * 1e9; u.Alan = mp[4] * 1e6; }
                            string boy = "", acik = "";
                            try
                            {
                                CustomPropertyManager cpm = alt.CustomPropertyManager;
                                string v, r;
                                foreach (string ad in new string[] { "LENGTH", "Length", "UZUNLUK", "Uzunluk", "BOY" })
                                { v = ""; r = ""; cpm.Get4(ad, false, out v, out r); boy = !string.IsNullOrEmpty(r) ? r : v; if (!string.IsNullOrEmpty(boy)) break; }
                                foreach (string ad in new string[] { "DESCRIPTION", "Description", "ACIKLAMA", "Açıklama" })
                                { v = ""; r = ""; cpm.Get4(ad, false, out v, out r); acik = !string.IsNullOrEmpty(r) ? r : v; if (!string.IsNullOrEmpty(acik)) break; }
                            }
                            catch { }
                            u.Boy = Sayi.Oku(SayiAyikla(boy), 0);
                            u.Profil = u.Boy > 0;
                            if (u.Boy <= 0) u.Boy = GovdeBoyu(g);
                            u.Aciklama = string.IsNullOrEmpty(acik) ? alt.Name : acik;
                            p.Uyeler.Add(u);
                        }
                    }
                    catch { }
                }
                try { alt = alt.GetNextSubFeature() as Feature; } catch { alt = null; }
            }
        }

        static string SayiAyikla(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(s, @"\d+([.,]\d+)?");
            return m.Success ? m.Value : "";
        }

        static double GovdeBoyu(Body2 g)
        {
            List<V3> pts = new List<V3>();
            object[] fs = g.GetFaces() as object[];
            if (fs != null) foreach (object fo in fs) { YuzVeri y = YuzOku((Face2)fo); pts.AddRange(y.Noktalar); }
            V3[] e = PCA(pts);
            if (e == null) return 0;
            double mn = double.MaxValue, mx = double.MinValue;
            foreach (V3 q in pts) { double d = q.Nokta(e[0]); if (d < mn) mn = d; if (d > mx) mx = d; }
            return mx - mn;
        }

        // ---------------------------------------------------------------- tornalama ekseni
        static Eksen DonelEksenBul(List<YuzVeri> yuzler)
        {
            List<Eksen> gruplar = new List<Eksen>();
            foreach (YuzVeri y in yuzler)
            {
                if (y.Tur < 1 || y.Tur > 3) continue;
                double w = y.Alan * (y.Disbukey ? 1.0 : 0.5);   // dış yüzeyler daha belirleyici
                Eksen bul = null;
                foreach (Eksen e in gruplar) if (e.AyniMi(y.EksO, y.EksA, 0.02)) { bul = e; break; }
                if (bul == null) { bul = new Eksen(); bul.O = y.EksO; bul.A = y.EksA; gruplar.Add(bul); }
                bul.Agirlik += w;
            }
            Eksen enIyi = null;
            foreach (Eksen e in gruplar) if (enIyi == null || e.Agirlik > enIyi.Agirlik) enIyi = e;
            return enIyi;
        }

        /// <summary>Dönel profil: her z diliminde katının eksene en uzak noktası (tornanın bırakabileceği zarf)</summary>
        public static DonelProfil ProfilCikar(Eksen eks, List<YuzVeri> yuzler, double parcaHacmi)
        {
            double zmin = double.MaxValue, zmax = double.MinValue;
            foreach (YuzVeri y in yuzler) foreach (V3 q in y.Noktalar) { double z = eks.Z(q); if (z < zmin) zmin = z; if (z > zmax) zmax = z; }
            double L = zmax - zmin;
            if (L <= 0.01) return null;
            DonelProfil d = new DonelProfil();
            d.Eksen = eks;
            int n = (int)Math.Max(60, Math.Min(3000, Math.Ceiling(L / 0.2)));
            d.Dz = L / n;
            d.Zc = new double[n]; d.R = new double[n]; d.Rb = new double[n];
            for (int i = 0; i < n; i++) { d.Zc[i] = (i + 0.5) * d.Dz; d.R[i] = -1; }
            d.Uzunluk = L;

            foreach (YuzVeri y in yuzler)
            {
                if (y.Ucgen != null)
                {
                    d.UcgenVar = true;
                    float[] t = y.Ucgen;
                    for (int k = 0; k + 8 < t.Length; k += 9)
                    {
                        V3 a = new V3(t[k], t[k + 1], t[k + 2]), b = new V3(t[k + 3], t[k + 4], t[k + 5]), c = new V3(t[k + 6], t[k + 7], t[k + 8]);
                        UcgenIsle(d, eks, zmin, a, b, c);
                    }
                }
                else
                {
                    foreach (V3 q in y.Noktalar)
                    {
                        int i = Dilim(d, eks.Z(q) - zmin);
                        double r = eks.R(q);
                        if (r > d.R[i]) d.R[i] = r;
                    }
                }
            }
            // boş dilimleri komşulardan doldur (kenar örneklemesi durumunda)
            int son = -1;
            for (int i = 0; i < n; i++)
            {
                if (d.R[i] >= 0)
                {
                    if (son >= 0 && i - son > 1)
                        for (int j = son + 1; j < i; j++) d.R[j] = Math.Max(d.R[son], d.R[i]);
                    else if (son < 0) for (int j = 0; j < i; j++) d.R[j] = d.R[i];
                    son = i;
                }
            }
            if (son < 0) return null;
            for (int j = son + 1; j < n; j++) d.R[j] = d.R[son];

            // Eş eksenli delikler (içbükey silindirler): Rb
            foreach (YuzVeri y in yuzler)
            {
                if (y.Tur != 1 || y.Disbukey) continue;
                if (!eks.AyniMi(y.EksO, y.EksA, 0.05)) continue;
                double a0 = double.MaxValue, a1 = double.MinValue;
                foreach (V3 q in y.Noktalar) { double z = eks.Z(q) - zmin; if (z < a0) a0 = z; if (z > a1) a1 = z; }
                for (int i = Dilim(d, a0); i <= Dilim(d, a1); i++)
                    if (d.Zc[i] >= a0 - d.Dz * 0.5 && d.Zc[i] <= a1 + d.Dz * 0.5 && y.Yaricap > d.Rb[i] && y.Yaricap < d.R[i]) d.Rb[i] = y.Yaricap;
            }

            double vz = 0;
            for (int i = 0; i < n; i++) { d.Rmax = Math.Max(d.Rmax, d.R[i]); vz += Math.PI * (d.R[i] * d.R[i] - d.Rb[i] * d.Rb[i]) * d.Dz; }
            d.ZarfHacmi = vz;
            d.Oran = vz > 0 ? parcaHacmi / vz : 0;
            return d;
        }

        static int Dilim(DonelProfil d, double z)
        {
            int i = (int)Math.Floor(z / d.Dz);
            if (i < 0) i = 0;
            if (i >= d.Zc.Length) i = d.Zc.Length - 1;
            return i;
        }

        static void UcgenIsle(DonelProfil d, Eksen eks, double zmin, V3 a, V3 b, V3 c)
        {
            double za = eks.Z(a) - zmin, zb = eks.Z(b) - zmin, zc = eks.Z(c) - zmin;
            // köşe noktaları
            V3[] k = { a, b, c };
            double[] zk = { za, zb, zc };
            for (int i = 0; i < 3; i++) { int s = Dilim(d, zk[i]); double r = eks.R(k[i]); if (r > d.R[s]) d.R[s] = r; }
            double z0 = Math.Min(za, Math.Min(zb, zc)), z1 = Math.Max(za, Math.Max(zb, zc));
            if (z1 - z0 < d.Dz * 0.5) return;
            int i0 = Dilim(d, z0), i1 = Dilim(d, z1);
            for (int i = i0; i <= i1; i++)
            {
                double z = d.Zc[i];
                if (z < z0 || z > z1) continue;
                // düzlemle kesişen kenar noktalarında r'nin maksimumu (r dışbükey -> uçlarda maksimum)
                for (int e = 0; e < 3; e++)
                {
                    int u = e, v = (e + 1) % 3;
                    double zu = zk[u], zv = zk[v];
                    if ((zu - z) * (zv - z) > 0 || Math.Abs(zv - zu) < 1e-9) continue;
                    double t = (z - zu) / (zv - zu);
                    V3 q = k[u] + (k[v] - k[u]) * t;
                    double r = eks.R(q);
                    if (r > d.R[i]) d.R[i] = r;
                }
            }
        }

        // ---------------------------------------------------------------- delikler
        static void DelikleriBul(List<YuzVeri> yuzler, ParcaVerisi p)
        {
            // içbükey silindirleri eksen + yarıçapa göre grupla (yarım silindir yüzleri birleşir)
            List<List<YuzVeri>> gruplar = new List<List<YuzVeri>>();
            foreach (YuzVeri y in yuzler)
            {
                if (y.Tur != 1 || y.Disbukey) continue;
                List<YuzVeri> bul = null;
                foreach (List<YuzVeri> g in gruplar)
                {
                    YuzVeri r = g[0];
                    if (Math.Abs(r.Yaricap - y.Yaricap) > 0.01) continue;
                    Eksen e = new Eksen(); e.O = r.EksO; e.A = r.EksA;
                    if (e.AyniMi(y.EksO, y.EksA, 0.02)) { bul = g; break; }
                }
                if (bul == null) { bul = new List<YuzVeri>(); gruplar.Add(bul); }
                bul.Add(y);
            }
            foreach (List<YuzVeri> g in gruplar)
            {
                Eksen e = new Eksen(); e.O = g[0].EksO; e.A = g[0].EksA;
                V3 ref1 = e.A.Dik(), ref2 = e.A.Capraz(ref1);
                bool[] sektor = new bool[36];
                double z0 = double.MaxValue, z1 = double.MinValue;
                foreach (YuzVeri y in g)
                    foreach (V3 q in y.Noktalar)
                    {
                        double z = e.Z(q);
                        if (z < z0) z0 = z; if (z > z1) z1 = z;
                        V3 dd = q - e.O - e.A * z;
                        double ang = Math.Atan2(dd.Nokta(ref2), dd.Nokta(ref1));
                        int s = (int)((ang + Math.PI) / (2 * Math.PI) * 36) % 36;
                        sektor[s] = true;
                    }
                int dolu = 0;
                foreach (bool b in sektor) if (b) dolu++;
                // Tesselasyon noktaları silindir üzerinde seyrek olabilir: >= %55 kapsama ve ölçeğe uygunsa delik say
                if (dolu < 20) continue;   // iç radyüs/fillet (çeyrek silindir) değil
                Delik dl = new Delik();
                dl.Cap = g[0].Yaricap * 2;
                dl.Derinlik = Math.Max(0, z1 - z0);
                dl.Yon = e.A;
                dl.Eksenel = p.Donel != null && p.Donel.Eksen.AyniMi(e.O, e.A, 0.05);
                if (dl.Derinlik > 0.05) p.Delikler.Add(dl);
            }
        }

        static int BaglamaYonleri(List<YuzVeri> yuzler, ParcaVerisi p)
        {
            // işlenen yüz yönleri: kutu eksenlerine göre ± yönler (en fazla 6)
            bool[] yon = new bool[6];
            foreach (YuzVeri y in yuzler)
            {
                if (y.Tur != 4) continue;
                for (int k = 0; k < 3; k++)
                {
                    double d = y.Normal.Nokta(p.KutuEksen[k]);
                    if (d > 0.999) yon[k * 2] = true;
                    else if (d < -0.999) yon[k * 2 + 1] = true;
                }
            }
            foreach (Delik d in p.Delikler)
                for (int k = 0; k < 3; k++)
                    if (Math.Abs(d.Yon.Nokta(p.KutuEksen[k])) > 0.999) yon[k * 2] = true;
            int n = 0;
            foreach (bool b in yon) if (b) n++;
            // Karşılıklı yüzler aynı bağlamada işlenemez; kaba tahmin: dolu yön sayısının yarısı, en az 1
            return Math.Max(1, Math.Min(6, (n + 1) / 2));
        }
    }
}
