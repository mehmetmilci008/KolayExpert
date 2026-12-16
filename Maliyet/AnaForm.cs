// KolayMaliyet - Ana pencere
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using SolidWorks.Interop.sldworks;

namespace KolayMaliyet
{
    public partial class AnaForm : Form
    {
        SldWorks sw;
        Ayarlar ay;
        Hesaplayici hes;
        List<Kalem> kalemler = new List<Kalem>();
        string montajAdi = "";

        DataGridView grid;
        TextBox txtDetay, txtElektrik, txtUsd, txtEur, txtEkIscilik;
        Label lblDurum, lblOzet, lblElektrikKaynak;
        ProgressBar pb;
        ContextMenuStrip satirMenu;
        Kalem menuKalem;
        bool yukleniyor;

        // sütun adları
        const string C_NO = "no", C_AD = "ad", C_KONFIG = "konfig", C_ADET = "adet", C_TIP = "tip", C_MALZ = "malz", C_STOK = "stok",
            C_KG = "kg", C_MTL = "mtl", C_DK = "dk", C_KWH = "kwh", C_ETL = "etl", C_SARF = "sarf", C_ISC = "isc", C_BIRIM = "birim", C_TOP = "top";

        public AnaForm(SldWorks swUyg)
        {
            sw = swUyg;
            string klasor = Path.Combine(Path.GetDirectoryName(typeof(AnaForm).Assembly.Location), "MaliyetAyarlar");
            ay = Ayarlar.Yukle(klasor);
            hes = new Hesaplayici(ay);
            ArayuzKur();
            Shown += delegate { if (ay.S("Elektrik", "OtomatikGuncelle", 1) > 0) InternetGuncelle(false); };
        }

        // ================================================================== ARAYÜZ
        void ArayuzKur()
        {
            Text = "KolayMaliyet — SolidWorks montaj maliyet hesabı (işçilik hariç)";
            Width = 1500; Height = 900;
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9f);

            ToolStrip ts = new ToolStrip();
            ts.GripStyle = ToolStripGripStyle.Hidden;
            ts.ImageScalingSize = new Size(16, 16);
            ToolStripButton bAnaliz = new ToolStripButton("▶  Montajı Analiz Et");
            bAnaliz.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            bAnaliz.Click += delegate { Analiz(); };
            ts.Items.Add(bAnaliz);
            ts.Items.Add(new ToolStripSeparator());
            Ekle(ts, "Elektrik / Kur Güncelle", delegate { InternetGuncelle(true); });
            Ekle(ts, "Faturadan Hesapla", delegate { FaturadanHesapla(); });
            ts.Items.Add(new ToolStripSeparator());
            Ekle(ts, "Yeniden Hesapla", delegate { AyarlariYenile(); });
            Ekle(ts, "Fiyatları Kaydet", delegate { FiyatlariKaydet(); });
            Ekle(ts, "Fiyat Listesi (Excel)", delegate { FiyatListesiAc(); });
            FiltreAracCubugu(ts);
            ts.Items.Add(new ToolStripSeparator());
            Ekle(ts, "Excel'e Aktar (CSV)", delegate { CsvAktar(); });
            Ekle(ts, "HTML Rapor", delegate { HtmlRapor(); });
            ts.Items.Add(new ToolStripSeparator());
            Ekle(ts, "Ayarlar Klasörü", delegate { Process.Start("explorer.exe", "\"" + ay.Klasor + "\""); });

            // Üst bilgi paneli
            FlowLayoutPanel ust = new FlowLayoutPanel();
            ust.Dock = DockStyle.Top; ust.Height = 34; ust.Padding = new Padding(6, 6, 6, 0);
            ust.Controls.Add(Etiket("Elektrik (TL/kWh):"));
            txtElektrik = Kutu(Sayi.Yaz(ay.ElektrikTL_kWh, 4), 70);
            txtElektrik.Leave += delegate { ElleDegerler(); };
            ust.Controls.Add(txtElektrik);
            lblElektrikKaynak = Etiket(ElektrikBilgi());
            lblElektrikKaynak.ForeColor = Color.DimGray;
            ust.Controls.Add(lblElektrikKaynak);
            ust.Controls.Add(Etiket("   USD:"));
            txtUsd = Kutu(Sayi.Yaz(ay.USD, 4), 65); txtUsd.Leave += delegate { ElleDegerler(); }; ust.Controls.Add(txtUsd);
            ust.Controls.Add(Etiket("EUR:"));
            txtEur = Kutu(Sayi.Yaz(ay.EUR, 4), 65); txtEur.Leave += delegate { ElleDegerler(); }; ust.Controls.Add(txtEur);
            ust.Controls.Add(Etiket("   Ek işçilik / genel gider (TL):"));
            txtEkIscilik = Kutu("0", 80); txtEkIscilik.Leave += delegate { OzetGuncelle(); }; ust.Controls.Add(txtEkIscilik);

            grid = new DataGridView();
            grid.Dock = DockStyle.Fill;
            grid.AllowUserToAddRows = false; grid.AllowUserToDeleteRows = false;
            grid.RowHeadersVisible = false;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.MultiSelect = true;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
            grid.BackgroundColor = Color.White;
            grid.EditMode = DataGridViewEditMode.EditOnEnter;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            Sutun(C_NO, "#", 35, true);
            Sutun(C_AD, "Parça", 220, true);
            Sutun(C_KONFIG, "Konfig.", 90, true);
            Sutun(C_ADET, "Adet", 45, true);
            DataGridViewComboBoxColumn ct = new DataGridViewComboBoxColumn();
            ct.Name = C_TIP; ct.HeaderText = "İmalat tipi"; ct.Width = 95; ct.FlatStyle = FlatStyle.Flat;
            ct.Items.AddRange(Tipler.Hepsi); ct.SortMode = DataGridViewColumnSortMode.Programmatic;
            grid.Columns.Add(ct);
            Sutun(C_MALZ, "Malzeme", 140, true);
            Sutun(C_STOK, "Stok / ham ölçü", 190, true);
            Sutun(C_KG, "Stok kg", 65, true);
            Sutun(C_MTL, "Malzeme TL", 85, true);
            Sutun(C_DK, "Tezgah dk", 70, true);
            Sutun(C_KWH, "kWh", 60, true);
            Sutun(C_ETL, "Elektrik TL", 75, true);
            Sutun(C_SARF, "Sarf/Fason/Satın alma TL", 110, false);
            Sutun(C_ISC, "İşçilik TL (elle)", 85, false);
            Sutun(C_BIRIM, "Birim TL", 85, true);
            Sutun(C_TOP, "Toplam TL", 95, true);
            foreach (string c in new string[] { C_KG, C_MTL, C_DK, C_KWH, C_ETL, C_SARF, C_ISC, C_BIRIM, C_TOP, C_ADET, C_NO })
                grid.Columns[c].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            grid.Columns[C_ISC].DefaultCellStyle.BackColor = Color.FromArgb(235, 245, 255);
            grid.Columns[C_TOP].DefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            grid.SelectionChanged += delegate { DetayGoster(); };
            grid.ColumnHeaderMouseClick += BaslikTiklandi;
            grid.CellValueChanged += GridHucreDegisti;
            grid.CurrentCellDirtyStateChanged += delegate { if (grid.IsCurrentCellDirty && grid.CurrentCell is DataGridViewComboBoxCell) grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            grid.DataError += delegate(object s, DataGridViewDataErrorEventArgs e) { e.ThrowException = false; };

            // Sağ tık: parçayı SolidWorks'te aç
            satirMenu = new ContextMenuStrip();
            ToolStripMenuItem miAc = new ToolStripMenuItem("SolidWorks'te aç");
            miAc.Font = new Font(miAc.Font, FontStyle.Bold);
            miAc.Click += delegate { if (menuKalem != null) ParcayiAc(menuKalem); };
            ToolStripMenuItem miKlasor = new ToolStripMenuItem("Dosya konumunu aç");
            miKlasor.Click += delegate { if (menuKalem != null) KlasoruAc(menuKalem); };
            satirMenu.Items.Add(miAc);
            satirMenu.Items.Add(miKlasor);
            SatirMenusuTopluTip(satirMenu);
            grid.CellMouseDown += delegate(object s, DataGridViewCellMouseEventArgs e)
            {
                if (e.Button != MouseButtons.Right || e.RowIndex < 0) return;
                Kalem k = grid.Rows[e.RowIndex].Tag as Kalem;
                if (k == null) return;
                if (grid.IsCurrentCellInEditMode) grid.EndEdit();
                if (!grid.Rows[e.RowIndex].Selected)
                {
                    grid.ClearSelection();
                    grid.Rows[e.RowIndex].Selected = true;
                    try { grid.CurrentCell = grid.Rows[e.RowIndex].Cells[C_AD]; } catch { }
                }
                menuKalem = k;
                miAc.Text = "SolidWorks'te aç:  " + k.P.Ad + (string.IsNullOrEmpty(k.P.Konfig) ? "" : "  [" + k.P.Konfig + "]");
                satirMenu.Show(Cursor.Position);
            };

            txtDetay = new TextBox();
            txtDetay.Multiline = true; txtDetay.ReadOnly = true; txtDetay.ScrollBars = ScrollBars.Both; txtDetay.WordWrap = false;
            txtDetay.Font = new Font("Consolas", 9f); txtDetay.Dock = DockStyle.Fill; txtDetay.BackColor = Color.FromArgb(250, 250, 245);

            SplitContainer sc = new SplitContainer();
            sc.Dock = DockStyle.Fill; sc.Orientation = Orientation.Horizontal;
            sc.Panel1.Controls.Add(grid);
            sc.Panel2.Controls.Add(txtDetay);

            Panel alt = new Panel(); alt.Dock = DockStyle.Bottom; alt.Height = 68;
            lblOzet = new Label(); lblOzet.Dock = DockStyle.Fill; lblOzet.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            lblOzet.TextAlign = ContentAlignment.MiddleLeft; lblOzet.Padding = new Padding(8, 0, 0, 0);
            Panel durumP = new Panel(); durumP.Dock = DockStyle.Bottom; durumP.Height = 20;
            pb = new ProgressBar(); pb.Dock = DockStyle.Right; pb.Width = 250; pb.Visible = false;
            lblDurum = new Label(); lblDurum.Dock = DockStyle.Fill; lblDurum.ForeColor = Color.DimGray;
            lblDurum.Text = "SolidWorks'te montajı açın ve '▶ Montajı Analiz Et'e basın.";
            durumP.Controls.Add(lblDurum); durumP.Controls.Add(pb);
            alt.Controls.Add(lblOzet); alt.Controls.Add(durumP);

            Controls.Add(sc);
            Controls.Add(alt);
            Controls.Add(ust);
            Controls.Add(ts);
            Load += delegate { try { sc.SplitterDistance = (int)(sc.Height * 0.66); } catch { } };
        }

        void Ekle(ToolStrip ts, string ad, EventHandler h)
        {
            ToolStripButton b = new ToolStripButton(ad);
            // Araç çubuğu odak almadığı için hücrede yazılmakta olan değer önce işlensin
            b.Click += delegate(object s, EventArgs e) { try { if (grid != null && grid.IsCurrentCellInEditMode) grid.EndEdit(); } catch { } h(s, e); };
            ts.Items.Add(b);
        }
        static Label Etiket(string s) { Label l = new Label(); l.Text = s; l.AutoSize = true; l.Margin = new Padding(3, 4, 3, 0); return l; }
        static TextBox Kutu(string s, int w) { TextBox t = new TextBox(); t.Text = s; t.Width = w; t.TextAlign = HorizontalAlignment.Right; return t; }
        void Sutun(string ad, string baslik, int w, bool salt)
        {
            DataGridViewTextBoxColumn c = new DataGridViewTextBoxColumn();
            c.Name = ad; c.HeaderText = baslik; c.Width = w; c.ReadOnly = salt; c.SortMode = DataGridViewColumnSortMode.Programmatic;
            grid.Columns.Add(c);
        }

        string ElektrikBilgi()
        {
            return "(" + ay.Y("Elektrik", "SonGuncelleme", "-") + ", vergi x" + Sayi.Yaz(ay.S("Elektrik", "VergiCarpani", 1), 2) + ")";
        }

        void Durum(string s) { lblDurum.Text = s; Application.DoEvents(); }

        // ================================================================== ANALİZ
        void Analiz()
        {
            ModelDoc2 doc = null;
            try
            {
                if (sw == null) sw = (SldWorks)Marshal.GetActiveObject("SldWorks.Application");
                doc = sw.ActiveDoc as ModelDoc2;
            }
            catch (Exception ex)
            {
                MessageBox.Show("SolidWorks'e bağlanılamadı. SolidWorks açık mı?\r\n\r\n" + ex.Message, "KolayMaliyet", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                sw = null; return;
            }
            if (doc == null) { MessageBox.Show("SolidWorks'te açık bir montaj (veya parça) yok.", "KolayMaliyet"); return; }
            montajAdi = doc.GetTitle();
            ElleDegerler();
            List<string> uyarilar = new List<string>();
            Cursor = Cursors.WaitCursor;
            pb.Visible = true; pb.Value = 0;
            Stopwatch sure = Stopwatch.StartNew();
            List<ParcaVerisi> parcalar;
            try
            {
                parcalar = Montaj.Tara(doc, ay, delegate(int i, int n, string ad)
                {
                    pb.Maximum = Math.Max(1, n); pb.Value = Math.Min(i, pb.Maximum);
                    Durum(string.Format("İnceleniyor {0}/{1}: {2}", i, n, ad));
                }, uyarilar);
            }
            catch (Exception ex)
            {
                Cursor = Cursors.Default; pb.Visible = false;
                MessageBox.Show("Montaj okunurken hata: " + ex.Message, "KolayMaliyet"); return;
            }
            kalemler.Clear();
            foreach (ParcaVerisi p in parcalar)
            {
                Kalem k = new Kalem(); k.P = p;
                k.S = hes.Hesapla(p, null);
                kalemler.Add(k);
            }
            kalemler.Sort(delegate(Kalem a, Kalem b)
            {
                int c = Array.IndexOf(Tipler.Hepsi, a.S.Tip).CompareTo(Array.IndexOf(Tipler.Hepsi, b.S.Tip));
                return c != 0 ? c : string.Compare(a.P.Ad, b.P.Ad, StringComparison.CurrentCultureIgnoreCase);
            });
            TabloDoldur();
            Cursor = Cursors.Default; pb.Visible = false;
            int toplamAdet = 0; foreach (Kalem k in kalemler) toplamAdet += k.P.Adet;
            Durum(string.Format("{0}: {1} farklı kalem, {2} adet parça, {3} sn'de incelendi.{4}", montajAdi, kalemler.Count, toplamAdet,
                Sayi.Yaz(sure.Elapsed.TotalSeconds, 1), uyarilar.Count > 0 ? "  " + uyarilar.Count + " uyarı (detay alanında)" : ""));
            if (uyarilar.Count > 0) txtDetay.Text = "UYARILAR:\r\n" + string.Join("\r\n", uyarilar.ToArray());
            InternetFiyatSor(false);
        }

        void TabloDoldur()
        {
            yukleniyor = true;
            filtreler.Clear(); siraSutun = null;
            grid.Rows.Clear();
            foreach (DataGridViewColumn c in grid.Columns) { c.HeaderText = c.HeaderText.TrimEnd(' ', '⧩'); c.HeaderCell.SortGlyphDirection = SortOrder.None; c.HeaderCell.Style.BackColor = Color.Empty; }
            grid.EnableHeadersVisualStyles = true;
            int no = 1;
            foreach (Kalem k in kalemler)
            {
                int r = grid.Rows.Add();
                grid.Rows[r].Tag = k;
                grid.Rows[r].Cells[C_NO].Value = no++;
                SatirYaz(grid.Rows[r]);
            }
            yukleniyor = false;
            OzetGuncelle();
        }

        void SatirYaz(DataGridViewRow row)
        {
            bool eski = yukleniyor; yukleniyor = true;
            Kalem k = (Kalem)row.Tag;
            Sonuc s = k.S;
            s.IscilikTL = k.ElleIscilik;
            row.Cells[C_AD].Value = k.P.Ad + (k.P.Montaj ? "  [montaj]" : "");
            row.Cells[C_KONFIG].Value = k.P.Konfig;
            row.Cells[C_ADET].Value = k.P.Adet;
            row.Cells[C_TIP].Value = s.Tip;
            row.Cells[C_MALZ].Value = s.Tip == Tipler.SATINALMA ? "-" : s.MalzemeGrubu;
            row.Cells[C_STOK].Value = s.Stok;
            row.Cells[C_KG].Value = s.StokKg > 0 ? Sayi.Yaz(s.StokKg, 3) : "";
            row.Cells[C_MTL].Value = Para(s.MalzemeTL);
            row.Cells[C_DK].Value = s.TezgahDk > 0 ? Sayi.Yaz(s.TezgahDk, 2) : "";
            row.Cells[C_KWH].Value = s.EnerjiKWh > 0 ? Sayi.Yaz(s.EnerjiKWh, 3) : "";
            row.Cells[C_ETL].Value = Para(s.EnerjiTL);
            row.Cells[C_SARF].Value = Para(s.SarfTL);
            row.Cells[C_ISC].Value = k.ElleIscilik != 0 ? Sayi.Yaz(k.ElleIscilik, 2) : "";
            row.Cells[C_BIRIM].Value = Para(s.BirimTL);
            row.Cells[C_TOP].Value = Para(k.Toplam);
            row.Cells[C_SARF].ReadOnly = s.Tip != Tipler.SATINALMA;
            Color renk = Color.White;
            if (s.FiyatEksik) renk = Color.FromArgb(255, 245, 170);
            else if (s.Tip == Tipler.HARIC) renk = Color.FromArgb(235, 235, 235);
            foreach (DataGridViewCell c in row.Cells) if (c.OwningColumn.Name != C_ISC) c.Style.BackColor = renk;
            if (s.Tip == Tipler.SATINALMA)
            {
                row.Cells[C_SARF].Style.BackColor = s.FiyatEksik ? Color.FromArgb(255, 220, 120) : s.InternetFiyati ? Color.FromArgb(205, 240, 205) : Color.FromArgb(235, 245, 255);
                row.Cells[C_SARF].ToolTipText = s.FiyatEksik ? "Birim fiyatı buraya yazıp Enter'a basın (ör. 125  /  1.250,50  /  12 USD). Otomatik kaydedilir." : "";
            }
            yukleniyor = eski;
        }

        static string Para(double d) { return double.IsNaN(d) ? "kur?" : (Math.Abs(d) < 0.005 ? "" : Sayi.Yaz(d, 2)); }

        void GridHucreDegisti(object sender, DataGridViewCellEventArgs e)
        {
            if (yukleniyor || e.RowIndex < 0) return;
            DataGridViewRow row = grid.Rows[e.RowIndex];
            Kalem k = row.Tag as Kalem;
            if (k == null) return;
            string col = grid.Columns[e.ColumnIndex].Name;
            object v = row.Cells[e.ColumnIndex].Value;
            string sv = v == null ? "" : v.ToString();
            if (col == C_TIP)
            {
                k.ElleTip = sv;
                k.S = hes.Hesapla(k.P, sv);
            }
            else if (col == C_ISC)
            {
                k.ElleIscilik = Sayi.Oku(sv, 0);
            }
            else if (col == C_SARF && k.S.Tip == Tipler.SATINALMA)
            {
                string pb;
                double f = Sayi.FiyatOku(sv, out pb);
                if (!double.IsNaN(f) && f >= 0)
                {
                    SatinAlmaKalemi sk = new SatinAlmaKalemi();
                    sk.Anahtar = Hesaplayici.SatinAlmaAnahtari(k.P); sk.Fiyat = f; sk.ParaBirimi = pb;
                    sk.Aciklama = string.IsNullOrEmpty(k.P.Aciklama) ? k.P.Ad : k.P.Aciklama;
                    ay.SatinAlma[sk.Anahtar] = sk;
                    // Aynı stok koduna/dosyaya sahip diğer satırlar da bu fiyatı alsın
                    foreach (DataGridViewRow r in grid.Rows)
                    {
                        Kalem d = r.Tag as Kalem;
                        if (d == null || d.S.Tip != Tipler.SATINALMA) continue;
                        if (d == k || Hesaplayici.SatinAlmaAnahtari(d.P) == sk.Anahtar) { d.S = hes.Hesapla(d.P, d.ElleTip); if (r != row) SatirYaz(r); }
                    }
                    try { ay.SatinAlmaKaydet(); lblDurum.Text = sk.Anahtar + " fiyatı kaydedildi: " + Sayi.Yaz(f, 2) + " " + pb; }
                    catch (Exception ex) { lblDurum.Text = "Fiyat girildi ama dosyaya kaydedilemedi: " + ex.Message; }
                }
                else lblDurum.Text = "Fiyat anlaşılamadı: '" + sv + "'. Örnek: 125  veya  1.250,50  veya  12 USD";
            }
            SatirYaz(row);
            OzetGuncelle();
            DetayGoster();
        }

        void DetayGoster()
        {
            if (grid.CurrentRow == null) return;
            Kalem k = grid.CurrentRow.Tag as Kalem;
            if (k == null) return;
            txtDetay.Text = k.S.Detay.Replace("\n", "\r\n").Replace("\r\r", "\r")
                + "\r\nDosya: " + k.P.DosyaYolu + (string.IsNullOrEmpty(k.P.UstMontaj) ? "" : "\r\nÜst montaj: " + k.P.UstMontaj);
        }

        void OzetGuncelle()
        {
            double mal = 0, enerji = 0, sarf = 0, isc = 0, top = 0, dk = 0, kwh = 0, satin = 0;
            int eksik = 0;
            foreach (Kalem k in kalemler)
            {
                Sonuc s = k.S; int n = k.P.Adet;
                mal += G(s.MalzemeTL) * n; enerji += G(s.EnerjiTL) * n; isc += k.ElleIscilik * n;
                if (s.Tip == Tipler.SATINALMA) satin += G(s.SarfTL) * n; else sarf += G(s.SarfTL) * n;
                top += k.Toplam; dk += s.TezgahDk * n; kwh += s.EnerjiKWh * n;
                if (s.FiyatEksik) eksik++;
            }
            double ek = Sayi.Oku(txtEkIscilik.Text, 0);
            top += ek;
            lblOzet.Text = string.Format("GENEL TOPLAM: {0} TL     |  Malzeme {1}  •  Satın alma {2}  •  Elektrik {3} ({4} kWh)  •  Sarf/fason {5}  •  İşçilik {6}  |  Tezgah {7} saat{8}",
                Sayi.Yaz(top, 2), Sayi.Yaz(mal, 2), Sayi.Yaz(satin, 2), Sayi.Yaz(enerji, 2), Sayi.Yaz(kwh, 1), Sayi.Yaz(sarf, 2),
                Sayi.Yaz(isc + ek, 2), Sayi.Yaz(dk / 60, 2), eksik > 0 ? "   |  ⚠ " + eksik + " kalemde fiyat eksik (sarı)" : "");
            if (FiltreVar)
            {
                double gt = 0; int gn = 0;
                foreach (Kalem k in GorunenKalemler()) { gt += k.Toplam; gn++; }
                lblOzet.Text += string.Format("\r\nFİLTRELİ GÖRÜNEN: {0} kalem, {1} TL", gn, Sayi.Yaz(gt, 2));
            }
            lblOzet.ForeColor = eksik > 0 ? Color.DarkRed : Color.DarkGreen;
        }

        static double G(double d) { return double.IsNaN(d) ? 0 : d; }

        void YenidenHesaplaHepsi()
        {
            foreach (Kalem k in kalemler) k.S = hes.Hesapla(k.P, k.ElleTip);
            foreach (DataGridViewRow r in grid.Rows) SatirYaz(r);
            OzetGuncelle();
            DetayGoster();
        }

        // ================================================================== PARÇA AÇMA
        void ParcayiAc(Kalem k)
        {
            string yol = k.P.DosyaYolu;
            if (string.IsNullOrEmpty(yol) || !File.Exists(yol))
            {
                MessageBox.Show(this, "Dosya bulunamadı:\r\n" + yol, "KolayMaliyet", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try
            {
                if (sw == null) sw = (SldWorks)Marshal.GetActiveObject("SldWorks.Application");
                int tip = yol.EndsWith(".sldasm", StringComparison.OrdinalIgnoreCase) ? 2 : 1;
                int hata = 0, uyari = 0;
                // Montajda zaten yüklü olduğu için hızlı açılır; konfigürasyon montajdaki ile aynı
                ModelDoc2 d = sw.OpenDoc6(yol, tip, 1 /* sessiz */, k.P.Konfig ?? "", ref hata, ref uyari);
                if (d == null)
                {
                    MessageBox.Show(this, "Parça açılamadı (hata kodu " + hata + ").\r\n" + yol, "KolayMaliyet", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                int ae = 0;
                object r = sw.ActivateDoc3(d.GetPathName(), false, 1 /* yeniden oluşturma */, ref ae);
                if (r == null) sw.ActivateDoc3(d.GetTitle(), false, 1, ref ae);
                if (!string.IsNullOrEmpty(k.P.Konfig)) { try { d.ShowConfiguration2(k.P.Konfig); } catch { } }
                Durum(k.P.Ad + " SolidWorks'te açıldı.");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "SolidWorks'te açılamadı:\r\n" + ex.Message, "KolayMaliyet", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        void KlasoruAc(Kalem k)
        {
            string yol = k.P.DosyaYolu;
            if (string.IsNullOrEmpty(yol)) return;
            try
            {
                if (File.Exists(yol)) Process.Start("explorer.exe", "/select,\"" + yol + "\"");
                else Process.Start("explorer.exe", "\"" + Path.GetDirectoryName(yol) + "\"");
            }
            catch { }
        }

        // ================================================================== FİYATLAR
        void ElleDegerler()
        {
            double e = Sayi.Oku(txtElektrik.Text, ay.ElektrikTL_kWh);
            double u = Sayi.Oku(txtUsd.Text, ay.USD);
            double r = Sayi.Oku(txtEur.Text, ay.EUR);
            bool degisti = Math.Abs(e - ay.ElektrikTL_kWh) > 1e-9 || Math.Abs(u - ay.USD) > 1e-9 || Math.Abs(r - ay.EUR) > 1e-9;
            if (!degisti) return;
            if (Math.Abs(e - ay.ElektrikTL_kWh) > 1e-9)
            {
                ay.ElektrikTL_kWh = e;
                ay.Ini.Yaz("Elektrik", "BirimFiyat_TL_kWh", Sayi.Inv(e));
                ay.Ini.Yaz("Elektrik", "SonGuncelleme", DateTime.Now.ToString("dd.MM.yyyy") + " elle");
                lblElektrikKaynak.Text = ElektrikBilgi();
            }
            ay.USD = u; ay.EUR = r;
            ay.Ini.Yaz("Kur", "USD", Sayi.Inv(u)); ay.Ini.Yaz("Kur", "EUR", Sayi.Inv(r));
            YenidenHesaplaHepsi();
        }

        void InternetGuncelle(bool mesajGoster)
        {
            Cursor = Cursors.WaitCursor;
            Durum("İnternetten elektrik tarifesi ve TCMB kurları alınıyor...");
            StringBuilder rapor = new StringBuilder();
            string kaynak, hata;
            double e = WebFiyat.ElektrikGuncelle(ay, out kaynak, out hata);
            if (!double.IsNaN(e))
            {
                ay.ElektrikTL_kWh = e;
                ay.Ini.Yaz("Elektrik", "BirimFiyat_TL_kWh", Sayi.Inv(e));
                ay.Ini.Yaz("Elektrik", "SonGuncelleme", DateTime.Now.ToString("dd.MM.yyyy HH:mm"));
                ay.Ini.Yaz("Elektrik", "Kaynak", kaynak);
                rapor.AppendLine("Elektrik: " + Sayi.Yaz(e, 4) + " TL/kWh  (" + kaynak + ")");
            }
            else rapor.AppendLine("Elektrik fiyatı alınamadı, son kayıtlı değer kullanılıyor: " + Sayi.Yaz(ay.ElektrikTL_kWh, 4) +
                " TL/kWh (" + ay.Y("Elektrik", "SonGuncelleme", "-") + ")\r\n" + hata);
            double u, r; string kh;
            if (WebFiyat.KurGuncelle(ay, out u, out r, out kh))
            {
                ay.USD = u; ay.EUR = r;
                ay.Ini.Yaz("Kur", "USD", Sayi.Inv(u)); ay.Ini.Yaz("Kur", "EUR", Sayi.Inv(r));
                ay.Ini.Yaz("Kur", "SonGuncelleme", DateTime.Now.ToString("dd.MM.yyyy HH:mm"));
                rapor.AppendLine("TCMB: USD " + Sayi.Yaz(u, 4) + "  EUR " + Sayi.Yaz(r, 4));
            }
            else rapor.AppendLine("TCMB kuru alınamadı: " + kh);
            yukleniyor = true;
            txtElektrik.Text = Sayi.Yaz(ay.ElektrikTL_kWh, 4);
            txtUsd.Text = Sayi.Yaz(ay.USD, 4); txtEur.Text = Sayi.Yaz(ay.EUR, 4);
            yukleniyor = false;
            lblElektrikKaynak.Text = ElektrikBilgi();
            Cursor = Cursors.Default;
            Durum(rapor.ToString().Split('\n')[0].Trim());
            YenidenHesaplaHepsi();
            if (mesajGoster || double.IsNaN(e)) txtDetay.Text = rapor.ToString();
            if (mesajGoster) MessageBox.Show(rapor.ToString(), "Fiyat güncelleme");
        }

        void FaturadanHesapla()
        {
            string tl = Sor("Faturadan hesapla", "Fatura toplam tutarı (KDV hariç, TL):", "");
            if (tl == null) return;
            string kwh = Sor("Faturadan hesapla", "Aynı faturadaki tüketim (kWh):", "");
            if (kwh == null) return;
            double a = Sayi.Oku(tl, 0), b = Sayi.Oku(kwh, 0);
            if (a <= 0 || b <= 0) { MessageBox.Show("Geçerli değer girin."); return; }
            double f = a / b;
            ay.ElektrikTL_kWh = f;
            ay.Ini.Yaz("Elektrik", "BirimFiyat_TL_kWh", Sayi.Inv(f));
            ay.Ini.Yaz("Elektrik", "VergiCarpani", "1");   // faturada vergiler zaten var
            ay.Ini.Yaz("Elektrik", "SonGuncelleme", DateTime.Now.ToString("dd.MM.yyyy") + " faturadan");
            ay.Ini.Yaz("Elektrik", "OtomatikGuncelle", "0");
            txtElektrik.Text = Sayi.Yaz(f, 4);
            lblElektrikKaynak.Text = ElektrikBilgi();
            YenidenHesaplaHepsi();
            MessageBox.Show("Birim fiyat " + Sayi.Yaz(f, 4) + " TL/kWh olarak kaydedildi.\r\nFatura vergileri içerdiği için vergi çarpanı 1 yapıldı, otomatik internet güncellemesi kapatıldı (ayarlar.ini'den açabilirsiniz).", "KolayMaliyet");
        }

        static string Sor(string baslik, string soru, string varsayilan)
        {
            Form f = new Form();
            f.Text = baslik; f.Width = 380; f.Height = 150; f.FormBorderStyle = FormBorderStyle.FixedDialog; f.StartPosition = FormStartPosition.CenterParent;
            f.MaximizeBox = false; f.MinimizeBox = false;
            Label l = new Label(); l.Text = soru; l.Left = 10; l.Top = 10; l.Width = 350;
            TextBox t = new TextBox(); t.Text = varsayilan; t.Left = 10; t.Top = 35; t.Width = 340;
            Button ok = new Button(); ok.Text = "Tamam"; ok.Left = 190; ok.Top = 68; ok.DialogResult = DialogResult.OK;
            Button ip = new Button(); ip.Text = "İptal"; ip.Left = 275; ip.Top = 68; ip.DialogResult = DialogResult.Cancel;
            f.Controls.AddRange(new Control[] { l, t, ok, ip });
            f.AcceptButton = ok; f.CancelButton = ip;
            return f.ShowDialog() == DialogResult.OK ? t.Text : null;
        }

        void FiyatlariKaydet()
        {
            try { ay.SatinAlmaKaydet(); MessageBox.Show("Satın alma fiyatları kaydedildi:\r\n" + ay.SatinAlmaYolu, "KolayMaliyet"); }
            catch (Exception ex) { MessageBox.Show("Kaydedilemedi: " + ex.Message); }
        }

        void FiyatListesiAc()
        {
            try { ay.SatinAlmaKaydet(); Process.Start(ay.SatinAlmaYolu); Durum("Fiyat listesi açıldı. Düzenleyip kaydettikten sonra 'Yeniden Hesapla'ya basın."); }
            catch (Exception ex) { MessageBox.Show(this, "Açılamadı: " + ex.Message, "KolayMaliyet"); }
        }

        void AyarlariYenile()
        {
            Ayarlar yeni = Ayarlar.Yukle(ay.Klasor);
            // kullanıcının oturumda girdiği satın alma fiyatlarını koru
            foreach (KeyValuePair<string, SatinAlmaKalemi> kv in ay.SatinAlma) if (!yeni.SatinAlma.ContainsKey(kv.Key)) yeni.SatinAlma[kv.Key] = kv.Value;
            ay = yeni; hes = new Hesaplayici(ay);
            txtElektrik.Text = Sayi.Yaz(ay.ElektrikTL_kWh, 4); txtUsd.Text = Sayi.Yaz(ay.USD, 4); txtEur.Text = Sayi.Yaz(ay.EUR, 4);
            lblElektrikKaynak.Text = ElektrikBilgi();
            YenidenHesaplaHepsi();
            Durum("Ayar dosyaları yeniden okundu, SolidWorks'e tekrar bağlanmadan hesaplandı.");
        }

        // ================================================================== RAPORLAR
        string DosyaSor(string filtre, string uzanti)
        {
            SaveFileDialog d = new SaveFileDialog();
            d.Filter = filtre; d.DefaultExt = uzanti;
            d.FileName = (string.IsNullOrEmpty(montajAdi) ? "maliyet" : Path.GetFileNameWithoutExtension(montajAdi)) + "_maliyet_" + DateTime.Now.ToString("yyyyMMdd") + "." + uzanti;
            return d.ShowDialog() == DialogResult.OK ? d.FileName : null;
        }

        void CsvAktar()
        {
            if (kalemler.Count == 0) { MessageBox.Show("Önce analiz yapın."); return; }
            string yol = DosyaSor("CSV (Excel)|*.csv", "csv");
            if (yol == null) return;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Parça;Konfig;Adet;Tip;Malzeme;Stok;Stok kg;Malzeme TL;Tezgah dk;kWh;Elektrik TL;Sarf/Fason/Satın alma TL;İşçilik TL;Birim TL;Toplam TL");
            foreach (Kalem k in GorunenKalemler())
            {
                Sonuc s = k.S;
                sb.AppendLine(string.Join(";", new string[] {
                    Csv(k.P.Ad), Csv(k.P.Konfig), k.P.Adet.ToString(), s.Tip, Csv(s.MalzemeGrubu), Csv(s.Stok),
                    Sayi.Yaz(s.StokKg, 3), Sayi.Yaz(G(s.MalzemeTL), 2), Sayi.Yaz(s.TezgahDk, 2), Sayi.Yaz(s.EnerjiKWh, 3),
                    Sayi.Yaz(s.EnerjiTL, 2), Sayi.Yaz(s.SarfTL, 2), Sayi.Yaz(k.ElleIscilik, 2), Sayi.Yaz(s.BirimTL, 2), Sayi.Yaz(k.Toplam, 2) }));
            }
            sb.AppendLine(";;;;;;;;;;;;Ek işçilik;;" + Sayi.Yaz(Sayi.Oku(txtEkIscilik.Text, 0), 2));
            File.WriteAllText(yol, sb.ToString(), new UTF8Encoding(true));
            try { Process.Start(yol); } catch { }
        }

        static string Csv(string s) { return (s ?? "").Replace(";", ",").Replace("\r", " ").Replace("\n", " "); }

        void HtmlRapor()
        {
            if (kalemler.Count == 0) { MessageBox.Show("Önce analiz yapın."); return; }
            string yol = DosyaSor("HTML|*.html", "html");
            if (yol == null) return;
            File.WriteAllText(yol, Rapor.Html(montajAdi + (FiltreVar ? " (filtreli)" : ""), GorunenKalemler(), ay, Sayi.Oku(txtEkIscilik.Text, 0)), new UTF8Encoding(true));
            try { Process.Start(yol); } catch { }
        }
    }
}
