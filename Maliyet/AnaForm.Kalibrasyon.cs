// KolayMaliyet - Süre kalibrasyonu: üretimden bilinen birkaç parçanın gerçek süresiyle
// her tezgah için katsayı (gerçek / hesap) bulunur ve tüm montaja uygulanır.
// Böylece 5000 parçanın süresi tek tek girilmez.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace KolayMaliyet
{
    public partial class AnaForm
    {
        class Referans { public string Anahtar, Parca, Islem; public double HesapDk = double.NaN, GercekDk = double.NaN; }

        string KalibrasyonYolu { get { return Path.Combine(ay.Klasor, "kalibrasyon.csv"); } }

        static string RefAnahtar(Kalem k) { return (k.P.Ad ?? "") + "|" + (k.P.Konfig ?? ""); }

        List<Referans> ReferanslariOku()
        {
            List<Referans> r = new List<Referans>();
            try
            {
                if (!File.Exists(KalibrasyonYolu)) return r;
                foreach (string satir in File.ReadAllLines(KalibrasyonYolu, Encoding.UTF8))
                {
                    if (satir.StartsWith("#") || satir.Trim().Length == 0 || satir.StartsWith("Anahtar")) continue;
                    string[] d = satir.Split(';');
                    if (d.Length < 4) continue;
                    Referans x = new Referans();
                    x.Anahtar = d[0]; x.Parca = d[0].Split('|')[0]; x.Islem = d[1].Trim().ToUpperInvariant();
                    x.HesapDk = Sayi.Oku(d[2], double.NaN); x.GercekDk = Sayi.Oku(d[3], double.NaN);
                    r.Add(x);
                }
            }
            catch { }
            return r;
        }

        void ReferanslariYaz(List<Referans> liste)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# KolayMaliyet süre kalibrasyonu referansları: gerçek süre = üretimden ölçülen parça başı işleme süresi (ayar hariç)");
            sb.AppendLine("Anahtar;Islem;HesapDk;GercekDk");
            foreach (Referans x in liste)
                sb.AppendLine(string.Join(";", new string[] { x.Anahtar, x.Islem, double.IsNaN(x.HesapDk) ? "" : Sayi.Yaz(x.HesapDk, 3), double.IsNaN(x.GercekDk) ? "" : Sayi.Yaz(x.GercekDk, 2) }));
            File.WriteAllText(KalibrasyonYolu, sb.ToString(), new UTF8Encoding(true));
        }

        /// <summary>Referansın hesap süresini (kalibrasyonsuz) açık montajdan günceller</summary>
        void HesapSureleriniTazele(List<Referans> liste)
        {
            Dictionary<string, Kalem> harita = new Dictionary<string, Kalem>();
            foreach (Kalem k in kalemler) harita[RefAnahtar(k)] = k;
            foreach (Referans x in liste)
            {
                Kalem k;
                if (!harita.TryGetValue(x.Anahtar, out k)) continue;
                foreach (RotaAdimi a in k.S.Rota)
                    if (a.Islem == x.Islem && !a.Elle) { x.HesapDk = a.HamDk; break; }
            }
        }

        class KatsayiSonuc { public string Islem; public int N; public double Hesap, Gercek, Min = double.MaxValue, Max = 0; public double Katsayi { get { return Hesap > 0 ? Gercek / Hesap : 1; } } }

        static List<KatsayiSonuc> KatsayilariHesapla(List<Referans> liste)
        {
            Dictionary<string, KatsayiSonuc> d = new Dictionary<string, KatsayiSonuc>();
            foreach (Referans x in liste)
            {
                if (double.IsNaN(x.GercekDk) || double.IsNaN(x.HesapDk) || x.GercekDk <= 0 || x.HesapDk <= 0.01) continue;
                KatsayiSonuc k;
                if (!d.TryGetValue(x.Islem, out k)) { k = new KatsayiSonuc(); k.Islem = x.Islem; d[x.Islem] = k; }
                k.N++; k.Hesap += x.HesapDk; k.Gercek += x.GercekDk;
                double o = x.GercekDk / x.HesapDk;
                k.Min = Math.Min(k.Min, o); k.Max = Math.Max(k.Max, o);
            }
            List<KatsayiSonuc> r = new List<KatsayiSonuc>(d.Values);
            r.Sort(delegate(KatsayiSonuc a, KatsayiSonuc b) { return Islemler.Sira(a.Islem).CompareTo(Islemler.Sira(b.Islem)); });
            return r;
        }

        // ================================================================== pencere
        void KalibrasyonPenceresi()
        {
            if (kalemler.Count == 0 && !File.Exists(KalibrasyonYolu)) { MessageBox.Show(this, "Önce montajı analiz edin.", "KolayMaliyet"); return; }
            List<Referans> liste = ReferanslariOku();
            HesapSureleriniTazele(liste);

            Form f = KucukPencere("Süre kalibrasyonu — birkaç parçanın gerçek süresiyle tüm montajı düzelt", 1040, 700);
            f.MinimumSize = new Size(820, 520);
            Label bilgi = new Label(); bilgi.Dock = DockStyle.Top; bilgi.Height = 58; bilgi.ForeColor = Tema.Metin;
            bilgi.Text = "Program her işlemin süresini modelden otomatik hesaplar. Gerçek atölyenize uydurmak için üretimden bildiğiniz 5-10 parçanın "
                + "parça başı işleme süresini (ayar hariç) 'Gerçek dk' sütununa yazın. Her tezgah için Katsayı = toplam gerçek / toplam hesap bulunur "
                + "ve montajdaki TÜM parçalara uygulanır. Elle girilmiş süreler etkilenmez.";

            // ---- referans tablosu
            DataGridView g = KalibrasyonTablosu();
            g.Columns.Add("parca", "Parça"); g.Columns.Add("islem", "İşlem"); g.Columns.Add("hesap", "Hesap dk"); g.Columns.Add("gercek", "Gerçek dk"); g.Columns.Add("oran", "Gerçek / hesap");
            g.Columns["parca"].FillWeight = 260; g.Columns["islem"].FillWeight = 110;
            foreach (string c in new[] { "parca", "islem", "hesap", "oran" }) g.Columns[c].ReadOnly = true;
            foreach (string c in new[] { "hesap", "gercek", "oran" }) g.Columns[c].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            g.Columns["gercek"].DefaultCellStyle.BackColor = Tema.ElleHucre;
            g.Columns["gercek"].DefaultCellStyle.Font = Tema.Yazi(9.5f, FontStyle.Bold);

            // ---- katsayı tablosu
            DataGridView kg = KalibrasyonTablosu();
            kg.ReadOnly = true;
            kg.Columns.Add("islem", "Tezgah"); kg.Columns.Add("n", "Referans"); kg.Columns.Add("hesap", "Σ hesap dk"); kg.Columns.Add("gercek", "Σ gerçek dk");
            kg.Columns.Add("kat", "Katsayı"); kg.Columns.Add("eski", "Şu anki"); kg.Columns.Add("yay", "Dağılım (min–max)");
            foreach (DataGridViewColumn c in kg.Columns) if (c.Name != "islem") c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            kg.Columns["kat"].DefaultCellStyle.Font = Tema.Yazi(10f, FontStyle.Bold);
            kg.Columns["kat"].DefaultCellStyle.ForeColor = Tema.Lacivert2;

            bool dolduruluyor = false;
            Action katsayiYaz = delegate
            {
                kg.Rows.Clear();
                foreach (KatsayiSonuc k in KatsayilariHesapla(liste))
                {
                    int i = kg.Rows.Add(Islemler.Ad(k.Islem, ay), k.N, Sayi.Yaz(k.Hesap, 1), Sayi.Yaz(k.Gercek, 1), "x" + Sayi.Yaz(k.Katsayi, 2),
                        "x" + Sayi.Yaz(hes.Katsayi(k.Islem), 2), k.N > 1 ? Sayi.Yaz(k.Min, 2) + " – " + Sayi.Yaz(k.Max, 2) : "tek referans");
                    if (k.N > 1 && k.Max / Math.Max(0.01, k.Min) > 2.5) { kg.Rows[i].Cells["yay"].Style.ForeColor = Tema.TipRengi(Tipler.KAYNAK); kg.Rows[i].Cells["yay"].ToolTipText = "Oranlar çok dağınık: referanslardan biri yanlış girilmiş veya farklı yöntemle işleniyor olabilir."; }
                    if (k.N < 3) kg.Rows[i].Cells["n"].ToolTipText = "Daha güvenilir katsayı için bu tezgahtan en az 3 parça girin.";
                }
            };
            Action tabloYaz = delegate
            {
                dolduruluyor = true;
                g.Rows.Clear();
                foreach (Referans x in liste)
                {
                    int i = g.Rows.Add(x.Parca, Islemler.Ad(x.Islem, ay), double.IsNaN(x.HesapDk) ? "?" : Sayi.Yaz(x.HesapDk, 2),
                        double.IsNaN(x.GercekDk) ? "" : Sayi.Yaz(x.GercekDk, 2),
                        !double.IsNaN(x.GercekDk) && x.HesapDk > 0 ? Sayi.Yaz(x.GercekDk / x.HesapDk, 2) : "");
                    g.Rows[i].Tag = x;
                    if (double.IsNaN(x.HesapDk)) g.Rows[i].Cells["hesap"].ToolTipText = "Bu parça açık montajda yok; kaydedilmiş hesap süresi kullanılır.";
                }
                dolduruluyor = false;
                katsayiYaz();
            };
            g.CellEndEdit += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (dolduruluyor || e.RowIndex < 0 || g.Columns[e.ColumnIndex].Name != "gercek") return;
                Referans x = (Referans)g.Rows[e.RowIndex].Tag;
                object v = g.Rows[e.RowIndex].Cells[e.ColumnIndex].Value;
                string sv = v == null ? "" : v.ToString().Replace("dk", "").Trim();
                x.GercekDk = SureOku(sv);
                g.Rows[e.RowIndex].Cells["oran"].Value = !double.IsNaN(x.GercekDk) && x.HesapDk > 0 ? Sayi.Yaz(x.GercekDk / x.HesapDk, 2) : "";
                if (sv.Length > 0 && double.IsNaN(x.GercekDk)) g.Rows[e.RowIndex].Cells[e.ColumnIndex].Value = "";
                katsayiYaz();
            };

            // ---- düğmeler
            FlowLayoutPanel ust = new FlowLayoutPanel(); ust.Dock = DockStyle.Top; ust.Height = 40; ust.Padding = new Padding(0, 4, 0, 4);
            Button bSecili = TemaButon("+ Tablodaki seçili parçaları ekle", true);
            bSecili.Click += delegate
            {
                int n = 0;
                foreach (DataGridViewRow r in KalibrasyonSecili())
                {
                    Kalem k = (Kalem)r.Tag;
                    foreach (RotaAdimi a in k.S.Rota)
                    {
                        if (!Islemler.TezgahMi(a.Islem) || a.Elle || !(a.HamDk > 0.01)) continue;   // fason adım (kendi tezgahınızda süre yok) alınmaz
                        string an = RefAnahtar(k);
                        if (liste.Exists(delegate(Referans y) { return y.Anahtar == an && y.Islem == a.Islem; })) continue;
                        Referans x = new Referans(); x.Anahtar = an; x.Parca = k.P.Ad; x.Islem = a.Islem; x.HesapDk = a.HamDk;
                        liste.Add(x); n++;
                    }
                }
                if (n == 0) MessageBox.Show(f, "Ana tabloda birkaç parça seçin (Ctrl ile çoklu seçim), sonra bu düğmeye basın.\r\nHer parçanın rotasındaki tezgah işlemleri buraya satır olarak gelir.", "Kalibrasyon");
                tabloYaz();
            };
            Button bElle = TemaButon("Rota panelinde elle girilen süreleri al", false);
            bElle.Click += delegate
            {
                int n = 0;
                foreach (Kalem k in kalemler)
                {
                    if (k.ElleRota == null) continue;
                    Sonuc oto = hes.Hesapla(k.P, k.ElleTip, OtomatikSureli(k.ElleRota));
                    for (int i = 0; i < k.ElleRota.Count && i < oto.Rota.Count; i++)
                    {
                        RotaTalimat t = k.ElleRota[i];
                        if (double.IsNaN(t.ElleDk) || !Islemler.TezgahMi(t.Islem)) continue;
                        string an = RefAnahtar(k);
                        Referans x = liste.Find(delegate(Referans y) { return y.Anahtar == an && y.Islem == t.Islem; });
                        if (x == null) { x = new Referans(); x.Anahtar = an; x.Parca = k.P.Ad; x.Islem = t.Islem; liste.Add(x); }
                        x.HesapDk = oto.Rota[i].HamDk; x.GercekDk = t.ElleDk; n++;
                    }
                }
                tabloYaz();
                if (n == 0) MessageBox.Show(f, "Rota panelinde elle süre girilmiş adım bulunamadı.", "Kalibrasyon");
            };
            Button bCsv = TemaButon("Excel / CSV'den al...", false);
            bCsv.Click += delegate { int n = CsvdenReferans(f, liste); if (n >= 0) { tabloYaz(); MessageBox.Show(f, n + " referans süre alındı.", "Kalibrasyon"); } };
            Button bSil = TemaButon("Seçili satırı sil", false);
            bSil.Click += delegate
            {
                foreach (DataGridViewRow r in g.SelectedRows) liste.Remove((Referans)r.Tag);
                if (g.SelectedRows.Count == 0 && g.CurrentRow != null) liste.Remove((Referans)g.CurrentRow.Tag);
                tabloYaz();
            };
            ust.Controls.AddRange(new Control[] { bSecili, bElle, bCsv, bSil });

            FlowLayoutPanel alt = new FlowLayoutPanel(); alt.Dock = DockStyle.Bottom; alt.Height = 44; alt.FlowDirection = FlowDirection.RightToLeft; alt.Padding = new Padding(0, 8, 0, 0);
            Button bUygula = TemaButon("Katsayıları uygula ve kaydet", true);
            Button bSifirla = TemaButon("Katsayıları sıfırla (x1)", false);
            Button bKapat = TemaButon("Kapat", false);
            bKapat.Click += delegate { try { ReferanslariYaz(liste); } catch { } f.Close(); };
            bUygula.Click += delegate
            {
                List<KatsayiSonuc> ks = KatsayilariHesapla(liste);
                if (ks.Count == 0) { MessageBox.Show(f, "Gerçek süresi girilmiş referans yok.", "Kalibrasyon"); return; }
                foreach (KatsayiSonuc k in ks) ay.Ini.Yaz("Kalibrasyon", k.Islem, Sayi.Yaz(Math.Round(k.Katsayi, 3), 3).Replace(",", "."));
                try { ReferanslariYaz(liste); } catch (Exception ex) { MessageBox.Show(f, "Referanslar kaydedilemedi: " + ex.Message); }
                Cursor = Cursors.WaitCursor; YenidenHesaplaHepsi(); Cursor = Cursors.Default;
                katsayiYaz();
                Durum("Kalibrasyon uygulandı: " + string.Join(", ", ks.ConvertAll(delegate(KatsayiSonuc k) { return Islemler.KisaAd(k.Islem, ay) + " x" + Sayi.Yaz(k.Katsayi, 2); }).ToArray()) + " — tüm parçalar yeniden hesaplandı.");
            };
            bSifirla.Click += delegate
            {
                if (MessageBox.Show(f, "Tüm tezgah katsayıları 1'e dönsün mü? (Girdiğiniz referans süreler silinmez.)", "Kalibrasyon", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                foreach (string i in Islemler.Tezgahlar) if (ay.Ini.Al("Kalibrasyon", i, null) != null) ay.Ini.Yaz("Kalibrasyon", i, "1");
                Cursor = Cursors.WaitCursor; YenidenHesaplaHepsi(); Cursor = Cursors.Default;
                HesapSureleriniTazele(liste); tabloYaz();
            };
            alt.Controls.AddRange(new Control[] { bUygula, bSifirla, bKapat });

            Label l1 = BolumBasligi("REFERANS PARÇALAR  —  üretimden bilinen parça başı işleme süreleri (ayar hariç)");
            Label l2 = BolumBasligi("TEZGAH KATSAYILARI  —  montajdaki tüm parçalara uygulanır");
            SplitContainer sc = new SplitContainer(); sc.Dock = DockStyle.Fill; sc.Orientation = Orientation.Horizontal; sc.SplitterWidth = 8;
            sc.Panel1.Controls.Add(g); sc.Panel1.Controls.Add(ust); sc.Panel1.Controls.Add(l1);
            sc.Panel2.Controls.Add(kg); sc.Panel2.Controls.Add(l2);
            f.Controls.Add(sc); f.Controls.Add(alt); f.Controls.Add(bilgi);
            f.Shown += delegate { try { sc.SplitterDistance = (int)(sc.Height * 0.62); } catch { } };
            f.FormClosing += delegate { try { ReferanslariYaz(liste); } catch { } };
            tabloYaz();
            f.ShowDialog(this);
        }

        /// <summary>"12", "12,5", "1:30" (dk:sn) veya "1 sa 20 dk" gibi süreleri dakikaya çevirir</summary>
        static double SureOku(string s)
        {
            s = (s ?? "").Trim().ToLowerInvariant();
            if (s.Length == 0) return double.NaN;
            if (s.Contains(":"))
            {
                string[] d = s.Split(':');
                double a = Sayi.Oku(d[0], double.NaN), b = Sayi.Oku(d[1], double.NaN);
                return double.IsNaN(a) || double.IsNaN(b) ? double.NaN : a + b / 60.0;
            }
            System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(s, @"^(?:(\d+(?:[.,]\d+)?)\s*(?:sa|saat|h))?\s*(?:(\d+(?:[.,]\d+)?)\s*(?:dk|dakika|min)?)?$");
            if (m.Success && (m.Groups[1].Success || m.Groups[2].Success))
                return (m.Groups[1].Success ? Sayi.Oku(m.Groups[1].Value, 0) * 60 : 0) + (m.Groups[2].Success ? Sayi.Oku(m.Groups[2].Value, 0) : 0);
            return Sayi.Oku(s, double.NaN);
        }

        static List<RotaTalimat> OtomatikSureli(List<RotaTalimat> elle)
        {
            List<RotaTalimat> r = new List<RotaTalimat>();
            foreach (RotaTalimat t in elle) { RotaTalimat x = t.Kopya(); x.ElleDk = double.NaN; r.Add(x); }
            return r;
        }

        List<DataGridViewRow> KalibrasyonSecili()
        {
            List<DataGridViewRow> r = new List<DataGridViewRow>();
            foreach (DataGridViewRow row in grid.SelectedRows) if (row.Visible && row.Tag is Kalem) r.Add(row);
            if (r.Count == 0)
            {
                Dictionary<int, bool> gor = new Dictionary<int, bool>();
                foreach (DataGridViewCell c in grid.SelectedCells) if (!gor.ContainsKey(c.RowIndex)) { gor[c.RowIndex] = true; if (grid.Rows[c.RowIndex].Tag is Kalem) r.Add(grid.Rows[c.RowIndex]); }
            }
            r.Sort(delegate(DataGridViewRow a, DataGridViewRow b) { return a.Index.CompareTo(b.Index); });
            return r;
        }

        /// <summary>Üretimin verdiği listeden referans alır: Parça (veya stok kodu) ; İşlem ; Dakika</summary>
        int CsvdenReferans(IWin32Window sahip, List<Referans> liste)
        {
            OpenFileDialog d = new OpenFileDialog();
            d.Filter = "CSV / metin (*.csv;*.txt)|*.csv;*.txt";
            d.Title = "Üretim süre listesi: her satırda Parça adı veya stok kodu ; İşlem ; Dakika";
            if (d.ShowDialog(sahip) != DialogResult.OK) return -1;
            int n = 0, bulunamayan = 0;
            foreach (string satir in File.ReadAllLines(d.FileName, Encoding.UTF8))
            {
                string[] p = satir.Split(satir.Contains(";") ? ';' : (satir.Contains("\t") ? '\t' : ','));
                if (p.Length < 3) continue;
                double dk = SureOku(p[2]);
                List<string> islemler = Islemler.Coz(p[1], ay);
                if (double.IsNaN(dk) || islemler.Count != 1) continue;
                string ad = p[0].Trim();
                Kalem k = kalemler.Find(delegate(Kalem x)
                {
                    if (string.Equals(x.P.Ad, ad, StringComparison.OrdinalIgnoreCase)) return true;
                    string sk = Hesaplayici.StokKodu(x.P.Ad);
                    if (!string.IsNullOrEmpty(sk) && string.Equals(sk, ad, StringComparison.OrdinalIgnoreCase)) return true;
                    foreach (string v in x.P.Ozellikler.Values) if (string.Equals((v ?? "").Trim(), ad, StringComparison.OrdinalIgnoreCase)) return true;
                    return false;
                });
                if (k == null) { bulunamayan++; continue; }
                RotaAdimi a = k.S.Rota.Find(delegate(RotaAdimi y) { return y.Islem == islemler[0]; });
                string an = RefAnahtar(k);
                Referans r = liste.Find(delegate(Referans y) { return y.Anahtar == an && y.Islem == islemler[0]; });
                if (r == null) { r = new Referans(); r.Anahtar = an; r.Parca = k.P.Ad; r.Islem = islemler[0]; liste.Add(r); }
                r.HesapDk = a != null ? a.HamDk : double.NaN;
                r.GercekDk = dk; n++;
            }
            if (bulunamayan > 0) MessageBox.Show(sahip, bulunamayan + " satırın parçası montajda bulunamadı (ad veya stok kodu eşleşmedi).", "Kalibrasyon");
            return n;
        }

        static DataGridView KalibrasyonTablosu()
        {
            DataGridView g = new DataGridView(); g.Dock = DockStyle.Fill;
            g.AllowUserToAddRows = false; g.AllowUserToDeleteRows = false; g.RowHeadersVisible = false; g.AllowUserToResizeRows = false;
            g.BackgroundColor = Color.White; g.BorderStyle = BorderStyle.FixedSingle; g.GridColor = Tema.Cizgi;
            g.EnableHeadersVisualStyles = false; g.ColumnHeadersHeight = 30;
            g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            g.ColumnHeadersDefaultCellStyle.BackColor = Tema.Lacivert2; g.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            g.ColumnHeadersDefaultCellStyle.Font = Tema.Yazi(8.5f, FontStyle.Bold);
            g.DefaultCellStyle.Font = Tema.Yazi(9.5f, FontStyle.Regular); g.RowTemplate.Height = 26;
            g.DefaultCellStyle.SelectionBackColor = Tema.Secim; g.DefaultCellStyle.SelectionForeColor = Tema.Metin;
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            g.SelectionMode = DataGridViewSelectionMode.CellSelect; g.EditMode = DataGridViewEditMode.EditOnEnter;
            return g;
        }

        static Label BolumBasligi(string t)
        {
            Label l = new Label(); l.Dock = DockStyle.Top; l.Height = 26; l.Text = t; l.TextAlign = ContentAlignment.BottomLeft;
            l.Font = Tema.Yazi(8f, FontStyle.Bold); l.ForeColor = Tema.SoluK;
            return l;
        }
    }
}
