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
        Label lblElektrikKaynak;
        ToolStripStatusLabel lblDurum, lblOzet;
        ToolStripProgressBar pb;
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
            Text = "KolayMaliyet — Montaj Maliyet Analizi";
            Width = 1560; Height = 940;
            MinimumSize = new Size(1100, 650);
            StartPosition = FormStartPosition.CenterScreen;
            Font = Tema.Yazi(9f, FontStyle.Regular);
            BackColor = Tema.Zemin;
            Tema.CiftTampon(this);

            // ---------------------------------------------------------- başlık şeridi
            Panel baslik = new Panel(); baslik.Dock = DockStyle.Top; baslik.Height = 60; baslik.BackColor = Tema.Lacivert;
            baslik.Padding = new Padding(16, 0, 14, 0);
            Label lblLogo = new Label(); lblLogo.Text = "₺"; lblLogo.Font = Tema.Yazi(20f, FontStyle.Bold); lblLogo.ForeColor = Color.White;
            lblLogo.BackColor = Tema.Vurgu; lblLogo.Size = new Size(40, 40); lblLogo.Location = new Point(16, 10); lblLogo.TextAlign = ContentAlignment.MiddleCenter;
            Label lblBaslik = new Label(); lblBaslik.Text = "KolayMaliyet"; lblBaslik.Font = Tema.Yazi(15f, FontStyle.Bold); lblBaslik.ForeColor = Color.White;
            lblBaslik.AutoSize = true; lblBaslik.Location = new Point(64, 8); lblBaslik.BackColor = Color.Transparent;
            lblBaslikAlt = new Label(); lblBaslikAlt.Text = "Montaj maliyet analizi  •  malzeme, işleme, elektrik, satın alma  •  işçilik elle eklenir";
            lblBaslikAlt.Font = Tema.Yazi(8.5f, FontStyle.Regular); lblBaslikAlt.ForeColor = Color.FromArgb(170, 186, 210);
            lblBaslikAlt.AutoSize = true; lblBaslikAlt.Location = new Point(66, 36); lblBaslikAlt.BackColor = Color.Transparent;
            Button bAnaliz = new Button();
            bAnaliz.Text = "  Montajı Analiz Et"; bAnaliz.Font = Tema.Yazi(10.5f, FontStyle.Bold); bAnaliz.ForeColor = Color.White;
            bAnaliz.BackColor = Tema.Vurgu; bAnaliz.FlatStyle = FlatStyle.Flat; bAnaliz.FlatAppearance.BorderSize = 0;
            bAnaliz.FlatAppearance.MouseOverBackColor = Tema.VurguKoyu; bAnaliz.FlatAppearance.MouseDownBackColor = Tema.Lacivert2;
            bAnaliz.Size = new Size(210, 38); bAnaliz.Cursor = Cursors.Hand;
            bAnaliz.Image = Tema.Ikon(Tema.G_OYNAT, Color.White, 20); bAnaliz.ImageAlign = ContentAlignment.MiddleLeft;
            bAnaliz.TextImageRelation = TextImageRelation.ImageBeforeText; bAnaliz.Padding = new Padding(12, 0, 12, 0);
            bAnaliz.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            bAnaliz.Click += delegate { Analiz(); };
            bAnalizButon = bAnaliz;
            baslik.Controls.Add(lblLogo); baslik.Controls.Add(lblBaslik); baslik.Controls.Add(lblBaslikAlt); baslik.Controls.Add(bAnaliz);
            baslik.Resize += delegate { bAnaliz.Location = new Point(baslik.Width - bAnaliz.Width - 16, 11); };

            // ---------------------------------------------------------- araç çubuğu
            ToolStrip ts = new ToolStrip();
            ts.GripStyle = ToolStripGripStyle.Hidden;
            ts.Renderer = new TemaCizici();
            ts.ImageScalingSize = new Size(20, 20);
            ts.Padding = new Padding(8, 4, 8, 4);
            ts.Font = Tema.Yazi(9f, FontStyle.Regular);
            ts.Items.Add(GrupEtiketi("Fiyatlar"));
            EkleIkon(ts, "Elektrik / Kur", Tema.G_SIMSEK, "Elektrik birim fiyatını ve TCMB döviz kurunu internetten günceller", delegate { InternetGuncelle(true); });
            EkleIkon(ts, "Faturadan", Tema.G_FATURA, "Fabrika elektrik faturasından gerçek TL/kWh hesaplar", delegate { FaturadanHesapla(); });
            ts.Items.Add(new ToolStripSeparator());
            ts.Items.Add(GrupEtiketi("Satın alma"));
            EkleIkon(ts, "İnternet Fiyatı", Tema.G_DUNYA, "Fiyatı eksik satın alma kalemleri için internetten tahmini fiyat çeker (onay sorar)", delegate { InternetFiyatSor(true); });
            EkleIkon(ts, "Fiyat Listesi", Tema.G_LISTE, "Satın alma fiyat listesini Excel'de açar", delegate { FiyatListesiAc(); });
            EkleIkon(ts, "Kaydet", Tema.G_KAYDET, "Satın alma fiyatlarını kaydeder", delegate { FiyatlariKaydet(); });
            ts.Items.Add(new ToolStripSeparator());
            ts.Items.Add(GrupEtiketi("Tablo"));
            FiltreAracCubugu(ts);
            YonetimAracCubugu(ts);
            RotaAracCubugu(ts);
            EkleIkon(ts, "Yenile", Tema.G_YENILE, "Ayar dosyalarını yeniden okuyup SolidWorks'e bağlanmadan hesaplar", delegate { AyarlariYenile(); });
            ts.Items.Add(new ToolStripSeparator());
            ts.Items.Add(GrupEtiketi("Rapor"));
            EkleIkon(ts, "Excel", Tema.G_TABLO, "Görünen satırları Excel (CSV) olarak dışa aktarır", delegate { CsvAktar(); });
            EkleIkon(ts, "HTML Rapor", Tema.G_RAPOR, "Yazdırılabilir maliyet raporu (PDF'e yazdırılabilir)", delegate { HtmlRapor(); });
            ToolStripButton bAyar = EkleIkon(ts, "Ayarlar", Tema.G_AYAR, "Tezgah, malzeme, fiyat ve kesim boyu ayar dosyalarının klasörünü açar",
                delegate { Process.Start("explorer.exe", "\"" + ay.Klasor + "\""); });
            bAyar.Alignment = ToolStripItemAlignment.Right;

            // ---------------------------------------------------------- parametre şeridi
            FlowLayoutPanel ust = new FlowLayoutPanel();
            ust.Dock = DockStyle.Top; ust.Height = 38; ust.Padding = new Padding(4, 2, 8, 0); ust.BackColor = Color.White; ust.WrapContents = false;
            ust.Paint += delegate(object s, PaintEventArgs e) { using (Pen pn = new Pen(Tema.Cizgi)) e.Graphics.DrawLine(pn, 0, ust.Height - 1, ust.Width, ust.Height - 1); };
            ust.Controls.Add(Baslikli("Elektrik"));
            txtElektrik = SayiKutusu(Sayi.Yaz(ay.ElektrikTL_kWh, 4), 72);
            txtElektrik.Leave += delegate { ElleDegerler(); };
            ust.Controls.Add(txtElektrik);
            Label lTl = Baslikli("TL/kWh"); lTl.Margin = new Padding(2, 9, 2, 0); ust.Controls.Add(lTl);
            lblElektrikKaynak = Baslikli(ElektrikBilgi()); lblElektrikKaynak.Margin = new Padding(2, 9, 6, 0);
            lblElektrikKaynak.Font = Tema.Yazi(8f, FontStyle.Italic);
            ust.Controls.Add(lblElektrikKaynak);
            ust.Controls.Add(Baslikli("USD"));
            txtUsd = SayiKutusu(Sayi.Yaz(ay.USD, 4), 70); txtUsd.Leave += delegate { ElleDegerler(); }; ust.Controls.Add(txtUsd);
            ust.Controls.Add(Baslikli("EUR"));
            txtEur = SayiKutusu(Sayi.Yaz(ay.EUR, 4), 70); txtEur.Leave += delegate { ElleDegerler(); }; ust.Controls.Add(txtEur);
            ust.Controls.Add(Baslikli("Ek işçilik / genel gider"));
            txtEkIscilik = SayiKutusu("0", 90); txtEkIscilik.Leave += delegate { OzetGuncelle(); }; ust.Controls.Add(txtEkIscilik);
            Label lTl2 = Baslikli("TL"); lTl2.Margin = new Padding(2, 9, 2, 0); ust.Controls.Add(lTl2);

            // ---------------------------------------------------------- özet kartları
            FlowLayoutPanel kartlar = KartlariKur();
            KartFiltreleri();

            // ---------------------------------------------------------- tablo
            grid = new DataGridView();
            grid.Dock = DockStyle.Fill;
            grid.AllowUserToAddRows = false; grid.AllowUserToDeleteRows = false; grid.AllowUserToResizeRows = false;
            grid.RowHeadersVisible = false;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.MultiSelect = true;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
            grid.EditMode = DataGridViewEditMode.EditOnEnter;
            GridTemasi();
            Sutun(C_NO, "Sıra", 48, true);
            Sutun(C_AD, "Parça", 250, true);
            Sutun(C_KONFIG, "Konfig.", 95, true);
            Sutun(C_UST, "Üst montaj", 130, true);
            Sutun(C_ADET, "Adet", 52, true);
            DataGridViewComboBoxColumn ct = new DataGridViewComboBoxColumn();
            ct.Name = C_TIP; ct.HeaderText = "İmalat tipi"; ct.Width = 118; ct.FlatStyle = FlatStyle.Flat;
            ct.DisplayStyle = DataGridViewComboBoxDisplayStyle.Nothing;
            ct.Items.AddRange(Tipler.Hepsi); ct.SortMode = DataGridViewColumnSortMode.Programmatic;
            grid.Columns.Add(ct);
            Sutun(C_MALZ, "Malzeme", 150, true);
            Sutun(C_STOK, "Stok / ham ölçü", 200, true);
            Sutun(C_KG, "Stok kg", 70, true);
            Sutun(C_MTL, "Malzeme TL", 92, true);
            Sutun(C_DK, "Tezgah dk", 74, true);
            Sutun(C_KWH, "kWh", 62, true);
            Sutun(C_ETL, "Elektrik TL", 82, true);
            Sutun(C_SARF, "Sarf / Fason / Satın alma TL", 120, false);
            Sutun(C_ISC, "İşçilik TL (elle)", 92, false);
            Sutun(C_BIRIM, "Birim TL", 92, true);
            Sutun(C_TOP, "Toplam TL", 104, true);
            ResimSutunuKur();
            RotaSutunuKur();
            foreach (string c in new string[] { C_KG, C_MTL, C_DK, C_KWH, C_ETL, C_SARF, C_ISC, C_BIRIM, C_TOP, C_ADET, C_NO })
            {
                grid.Columns[c].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                grid.Columns[c].HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
            grid.Columns[C_NO].DefaultCellStyle.ForeColor = Tema.Lacivert2;
            grid.Columns[C_NO].DefaultCellStyle.Font = Tema.Yazi(10f, FontStyle.Bold);
            grid.Columns[C_NO].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            grid.Columns[C_NO].HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            grid.Columns[C_KONFIG].DefaultCellStyle.ForeColor = Tema.SoluK;
            grid.Columns[C_UST].DefaultCellStyle.ForeColor = Tema.SoluK;
            GizliSutunlariUygula();
            grid.Columns[C_ISC].DefaultCellStyle.BackColor = Tema.ElleHucre;
            grid.Columns[C_TOP].DefaultCellStyle.Font = Tema.Yazi(9f, FontStyle.Bold);
            grid.Columns[C_TOP].DefaultCellStyle.ForeColor = Tema.Lacivert;
            grid.Columns[C_AD].DefaultCellStyle.Font = Tema.Yazi(9f, FontStyle.Bold);
            grid.Columns[C_AD].Frozen = true;
            grid.SelectionChanged += delegate { DetayGoster(); };
            grid.ColumnHeaderMouseClick += BaslikTiklandi;
            grid.CellValueChanged += GridHucreDegisti;
            grid.CurrentCellDirtyStateChanged += delegate { if (grid.IsCurrentCellDirty && grid.CurrentCell is DataGridViewComboBoxCell) grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            grid.DataError += delegate(object s, DataGridViewDataErrorEventArgs e) { e.ThrowException = false; };

            // Sağ tık menüsü
            satirMenu = new ContextMenuStrip();
            satirMenu.Renderer = new TemaCizici();
            satirMenu.Font = Tema.Yazi(9f, FontStyle.Regular);
            ToolStripMenuItem miAc = new ToolStripMenuItem("SolidWorks'te aç", Tema.Ikon(Tema.G_AC, Tema.Vurgu, 16));
            miAc.Font = Tema.Yazi(9f, FontStyle.Bold);
            miAc.Click += delegate { if (menuKalem != null) ParcayiAc(menuKalem); };
            ToolStripMenuItem miKlasor = new ToolStripMenuItem("Dosya konumunu aç", Tema.Ikon(Tema.G_KLASOR, Tema.Lacivert2, 16));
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

            // tablo kartı (beyaz çerçeve)
            Panel tabloKart = new Panel(); tabloKart.Dock = DockStyle.Fill; tabloKart.BackColor = Tema.Cizgi; tabloKart.Padding = new Padding(1);
            tabloKart.Controls.Add(grid);
            Panel tabloDis = new Panel(); tabloDis.Dock = DockStyle.Fill; tabloDis.Padding = new Padding(12, 0, 12, 6); tabloDis.BackColor = Tema.Zemin;
            tabloDis.Controls.Add(tabloKart);

            // ---------------------------------------------------------- detay paneli
            txtDetay = new TextBox();
            txtDetay.Multiline = true; txtDetay.ReadOnly = true; txtDetay.ScrollBars = ScrollBars.Both; txtDetay.WordWrap = false;
            txtDetay.Font = new Font("Consolas", 9f); txtDetay.Dock = DockStyle.Fill; txtDetay.BackColor = Color.White;
            txtDetay.BorderStyle = BorderStyle.None; txtDetay.ForeColor = Tema.Metin;
            txtDetay.TabStop = false; txtDetay.HideSelection = true;
            txtDetay.TextChanged += delegate { txtDetay.SelectionStart = 0; txtDetay.SelectionLength = 0; };
            Label lblDetay = new Label(); lblDetay.Text = "HESAP DETAYI  —  seçili parçanın stok, takım yolu ve maliyet adımları";
            lblDetay.Dock = DockStyle.Top; lblDetay.Height = 26; lblDetay.Font = Tema.Yazi(8f, FontStyle.Bold); lblDetay.ForeColor = Tema.SoluK;
            lblDetay.TextAlign = ContentAlignment.MiddleLeft; lblDetay.Padding = new Padding(8, 0, 0, 0); lblDetay.BackColor = Color.White;
            Panel detayIc = new Panel(); detayIc.Dock = DockStyle.Fill; detayIc.Padding = new Padding(10, 0, 6, 6); detayIc.BackColor = Color.White;
            detayIc.Controls.Add(txtDetay);
            Panel detayKart = new Panel(); detayKart.Dock = DockStyle.Fill; detayKart.BackColor = Tema.Cizgi; detayKart.Padding = new Padding(1);
            Panel detayBeyaz = new Panel(); detayBeyaz.Dock = DockStyle.Fill; detayBeyaz.BackColor = Color.White;
            detayBeyaz.Controls.Add(detayIc); detayBeyaz.Controls.Add(lblDetay); detayBeyaz.Controls.Add(RotaPaneli()); detayBeyaz.Controls.Add(DetayResimPaneli());
            detayKart.Controls.Add(detayBeyaz);
            Panel detayDis = new Panel(); detayDis.Dock = DockStyle.Fill; detayDis.Padding = new Padding(12, 4, 12, 8); detayDis.BackColor = Tema.Zemin;
            detayDis.Controls.Add(detayKart);

            SplitContainer sc = new SplitContainer();
            sc.Dock = DockStyle.Fill; sc.Orientation = Orientation.Horizontal; sc.BackColor = Tema.Zemin; sc.SplitterWidth = 5;
            sc.Panel1.Controls.Add(tabloDis);
            sc.Panel2.Controls.Add(detayDis);

            // ---------------------------------------------------------- durum çubuğu
            StatusStrip ss = new StatusStrip();
            ss.Renderer = new TemaCizici(); ss.SizingGrip = true; ss.Font = Tema.Yazi(8.5f, FontStyle.Regular);
            lblDurum = new ToolStripStatusLabel("SolidWorks'te montajı açın ve  ▶ Montajı Analiz Et  butonuna basın.");
            lblDurum.Spring = true; lblDurum.TextAlign = ContentAlignment.MiddleLeft; lblDurum.ForeColor = Tema.SoluK;
            lblFiltre = new ToolStripStatusLabel(""); lblFiltre.ForeColor = Tema.Uyari; lblFiltre.Font = Tema.Yazi(8.5f, FontStyle.Bold);
            pb = new ToolStripProgressBar(); pb.Size = new Size(220, 14); pb.Visible = false;
            lblOzet = new ToolStripStatusLabel(""); lblOzet.ForeColor = Tema.SoluK;
            ss.Items.Add(lblDurum); ss.Items.Add(lblFiltre); ss.Items.Add(pb); ss.Items.Add(lblOzet);

            Controls.Add(sc);
            Controls.Add(kartlar);
            Panel ustDis = new Panel(); ustDis.Dock = DockStyle.Top; ustDis.Height = ust.Height; ustDis.BackColor = Color.White;
            ust.Dock = DockStyle.Fill;
            ustDis.Controls.Add(ust); ustDis.Controls.Add(AramaPaneli());
            ustDis.Paint += delegate(object s, PaintEventArgs e) { using (Pen pn = new Pen(Tema.Cizgi)) e.Graphics.DrawLine(pn, 0, ustDis.Height - 1, ustDis.Width, ustDis.Height - 1); };
            Controls.Add(ustDis);
            Controls.Add(ts);
            Controls.Add(baslik);
            Controls.Add(ss);
            Load += delegate { try { sc.SplitterDistance = (int)(sc.Height * 0.70); } catch { } OzetGuncelle(); ActiveControl = grid; };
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
            if (analizSuruyor) { iptalIstendi = true; return; }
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
            if (lblBaslikAlt != null) lblBaslikAlt.Text = "Montaj: " + montajAdi + "   •   " + DateTime.Now.ToString("dd.MM.yyyy HH:mm");
            ElleDegerler();
            List<string> uyarilar = new List<string>();
            Cursor = Cursors.WaitCursor;
            pb.Visible = true; pb.Value = 0;
            Stopwatch sure = Stopwatch.StartNew();
            List<ParcaVerisi> parcalar;
            try
            {
                iptalIstendi = false;
                AnalizButonuDurumu(true);
                Stopwatch arayuz = Stopwatch.StartNew();
                parcalar = Montaj.Tara(doc, ay, delegate(int i, int n, string ad)
                {
                    // büyük montajlarda arayüzü her bileşende değil ~10 kez/sn güncelle
                    if (i != n && arayuz.ElapsedMilliseconds < 100) return;
                    arayuz.Restart();
                    pb.Maximum = Math.Max(1, n); pb.Value = Math.Min(i, pb.Maximum);
                    double kalanSn = i > 5 ? sure.Elapsed.TotalSeconds / i * (n - i) : 0;
                    Durum(string.Format("İnceleniyor {0} / {1}  ({2})  {3}   •   Durdurmak için Esc", i, n, ad,
                        kalanSn > 1 ? "kalan ~" + (kalanSn > 90 ? Sayi.Yaz(kalanSn / 60, 0) + " dk" : Sayi.Yaz(kalanSn, 0) + " sn") : ""));
                }, uyarilar, delegate { return iptalIstendi; });
                AnalizButonuDurumu(false);
            }
            catch (Exception ex)
            {
                AnalizButonuDurumu(false);
                Cursor = Cursors.Default; pb.Visible = false;
                MessageBox.Show("Montaj okunurken hata: " + ex.Message, "KolayMaliyet"); return;
            }
            kalemler.Clear();
            foreach (Image im in kucukResim.Values) im.Dispose();
            kucukResim.Clear(); resimYok.Clear(); resimKuyruk.Clear(); resimBekleyen.Clear();
            foreach (ParcaVerisi p in parcalar)
            {
                Kalem k = new Kalem(); k.P = p;
                k.S = hes.Hesapla(p, null);   // satın alma parçalarında geometri zaten okunmadı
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
            filtreler.Clear(); siraSutun = null; sadeceEksik = false;
            grid.SuspendLayout();
            bool gorunur = grid.Visible;
            grid.Visible = false;   // doldururken her hücrede yeniden çizim olmasın (5000+ satır)
            grid.Rows.Clear();
            OzellikSutunlariKur();
            foreach (DataGridViewColumn c in grid.Columns) { c.HeaderText = c.HeaderText.TrimEnd(' ', '⧩'); c.HeaderCell.SortGlyphDirection = SortOrder.None; c.HeaderCell.Style.BackColor = Color.Empty; }
            grid.EnableHeadersVisualStyles = false;
            if (kalemler.Count > 0) grid.Rows.Add(kalemler.Count);
            for (int i = 0; i < kalemler.Count; i++)
            {
                DataGridViewRow row = grid.Rows[i];
                row.Tag = kalemler[i];
                kalemler[i].No = i + 1;
                row.Cells[C_NO].Value = i + 1;
                SatirYaz(row);
            }
            grid.ResumeLayout();
            grid.Visible = gorunur;
            yukleniyor = false;
            if (aramaMetni.Length > 0) FiltreUygula(); else Numarala();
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
            OzellikHucreleriniYaz(row, k);
            row.Cells[C_ADET].Value = k.P.Adet;
            row.Cells[C_TIP].Value = s.Tip;
            row.Cells[C_MALZ].Value = s.Tip == Tipler.SATINALMA ? "-" : s.MalzemeGrubu;
            row.Cells[C_STOK].Value = s.Stok;
            RotaHucresiniYaz(row, k);
            row.Cells[C_KG].Value = s.StokKg > 0 ? Sayi.Yaz(s.StokKg, 3) : "";
            row.Cells[C_MTL].Value = Para(s.MalzemeTL);
            row.Cells[C_DK].Value = s.TezgahDk > 0 ? Sayi.Yaz(s.TezgahDk, 2) : "";
            row.Cells[C_KWH].Value = s.EnerjiKWh > 0 ? Sayi.Yaz(s.EnerjiKWh, 3) : "";
            row.Cells[C_ETL].Value = Para(s.EnerjiTL);
            row.Cells[C_SARF].Value = Para(s.SarfTL);
            row.Cells[C_ISC].Value = k.ElleIscilik != 0 ? Sayi.Yaz(k.ElleIscilik, 2) : "";
            row.Cells[C_BIRIM].Value = Para(s.BirimTL);
            row.Cells[C_TOP].Value = Para(k.Toplam);
            // satın alma fiyatı bu hücreden girilir; rotada fason bedeli varsa hücre toplamı gösterir, fiyat rota panelinden/listeden değişir
            row.Cells[C_SARF].ReadOnly = s.Tip != Tipler.SATINALMA || Math.Abs(s.SarfTL - s.SatinAlmaTL) > 0.005;
            Color renk = Color.Empty;
            if (s.FiyatEksik) renk = Tema.EksikFiyat;
            else if (s.Tip == Tipler.HARIC) renk = Tema.Haric;
            // Renkler satır düzeyinde (hücre başına stil 5000 satırda çok yavaş)
            if (row.DefaultCellStyle.BackColor != renk) row.DefaultCellStyle.BackColor = renk;
            Color yazi = s.Tip == Tipler.HARIC ? Tema.SoluK : Color.Empty;
            if (row.DefaultCellStyle.ForeColor != yazi) row.DefaultCellStyle.ForeColor = yazi;
            DataGridViewCell sarf = row.Cells[C_SARF];
            Color sarfRenk = s.Tip != Tipler.SATINALMA ? Color.Empty : s.FiyatEksik ? Tema.EksikHucre : s.InternetFiyati ? Tema.InternetHucre : Tema.ElleHucre;
            if (sarfRenk != Color.Empty || sarf.HasStyle) sarf.Style.BackColor = sarfRenk;
            DataGridViewCell isc = row.Cells[C_ISC];
            if (renk != Color.Empty || isc.HasStyle) isc.Style.BackColor = renk == Color.Empty ? Color.Empty : Tema.ElleHucre;
            sarf.ToolTipText = s.Tip == Tipler.SATINALMA && s.FiyatEksik ? "Birim fiyatı buraya yazıp Enter'a basın (ör. 125  /  1.250,50  /  12 USD). Otomatik kaydedilir." : "";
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
                TipDegistir(k, sv);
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
                        if (d == k || Hesaplayici.SatinAlmaAnahtari(d.P) == sk.Anahtar) { d.S = hes.Hesapla(d.P, d.ElleTip, d.ElleRota); if (r != row) SatirYaz(r); }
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
            DetayResmiGuncelle();
            RotaPaneliniDoldur();
        }

        void OzetGuncelle()
        {
            if (kToplam == null) return;
            double mal = 0, enerji = 0, sarf = 0, isc = 0, top = 0, dk = 0, kwh = 0, satin = 0;
            int eksik = 0, adet = 0, internet = 0;
            foreach (Kalem k in kalemler)
            {
                Sonuc s = k.S; int n = k.P.Adet;
                mal += G(s.MalzemeTL) * n; enerji += G(s.EnerjiTL) * n; isc += k.ElleIscilik * n;
                if (s.Tip == Tipler.SATINALMA) satin += G(s.SarfTL) * n; else sarf += G(s.SarfTL) * n;
                top += k.Toplam; dk += s.TezgahDk * n; kwh += s.EnerjiKWh * n; adet += n;
                if (s.FiyatEksik) eksik++;
                if (s.InternetFiyati) internet++;
            }
            double ek = Sayi.Oku(txtEkIscilik.Text, 0);
            top += ek;
            Func<double, string> tl = delegate(double d) { return Sayi.Yaz(d, 2) + " ₺"; };
            Func<double, string> oran = delegate(double d) { return top > 0 ? "%" + Sayi.Yaz(100 * d / top, 1) : ""; };
            kToplam.Ayarla(tl(top), kalemler.Count > 0 ? (string.IsNullOrEmpty(montajAdi) ? "" : montajAdi) : "analiz bekleniyor", null);
            kMalzeme.Ayarla(tl(mal), oran(mal), null);
            kSatin.Ayarla(tl(satin), internet > 0 ? oran(satin) + "  •  " + internet + " internetten" : oran(satin), null);
            kElektrik.Ayarla(tl(enerji), Sayi.Yaz(kwh, 1) + " kWh", null);
            kSarf.Ayarla(tl(sarf), oran(sarf), null);
            kIscilik.Ayarla(tl(isc + ek), ek != 0 ? "ek gider dahil" : "tabloya elle girilir", null);
            kTezgah.Ayarla(Sayi.Yaz(dk / 60, 1) + " sa", Sayi.Yaz(dk, 0) + " dk", null);
            kKalem.Ayarla(kalemler.Count.ToString(), adet + " adet parça", null);
            kEksik.Ayarla(eksik.ToString(), eksik > 0 ? "sarı hücrelere fiyat girin" : "tamam", eksik > 0 ? Tema.Hata : Tema.Basari);
            if (FiltreVar)
            {
                double gt = 0; int gn = 0;
                foreach (Kalem k in GorunenKalemler()) { gt += k.Toplam; gn++; }
                lblFiltre.Text = string.Format("⧩ Filtre: {0} kalem görünüyor  •  {1}", gn, tl(gt));
            }
            else lblFiltre.Text = "";
            lblOzet.Text = string.Format("Elektrik {0} TL/kWh  •  USD {1}  •  EUR {2}", Sayi.Yaz(ay.ElektrikTL_kWh, 3), Sayi.Yaz(ay.USD, 2), Sayi.Yaz(ay.EUR, 2));
        }

        static double G(double d) { return double.IsNaN(d) ? 0 : d; }

        void YenidenHesaplaHepsi()
        {
            foreach (Kalem k in kalemler) k.S = hes.Hesapla(k.P, k.ElleTip, k.ElleRota);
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
            List<string> ozSutun = new List<string>();
            foreach (DataGridViewColumn c in grid.Columns) if (c.Name.StartsWith(OZ) && c.Visible) ozSutun.Add(c.Name);
            StringBuilder bas = new StringBuilder("Sıra;Parça;Konfig;Üst montaj;Adet;Tip;Operasyonlar;Malzeme;Stok;Stok kg;Malzeme TL;Tezgah dk;kWh;Elektrik TL;Sarf/Fason/Satın alma TL;İşçilik TL;Birim TL;Toplam TL");
            foreach (string c in ozSutun) bas.Append(";" + Csv(c.Substring(OZ.Length)));
            sb.AppendLine(bas.ToString());
            foreach (DataGridViewRow row in GorunenSatirlar())
            {
                Kalem k = (Kalem)row.Tag;
                Sonuc s = k.S;
                List<string> h = new List<string>(new string[] {
                    Convert.ToString(row.Cells[C_NO].Value), Csv(k.P.Ad), Csv(k.P.Konfig), Csv(k.P.UstMontaj), k.P.Adet.ToString(), s.Tip, Csv(Islemler.Metin(s.Rota, ay).Replace("›", ">")), Csv(s.MalzemeGrubu), Csv(s.Stok),
                    Sayi.Yaz(s.StokKg, 3), Sayi.Yaz(G(s.MalzemeTL), 2), Sayi.Yaz(s.TezgahDk, 2), Sayi.Yaz(s.EnerjiKWh, 3),
                    Sayi.Yaz(s.EnerjiTL, 2), Sayi.Yaz(s.SarfTL, 2), Sayi.Yaz(k.ElleIscilik, 2), Sayi.Yaz(s.BirimTL, 2), Sayi.Yaz(k.Toplam, 2) });
                foreach (string c in ozSutun) h.Add(Csv(row.Cells[c].Value == null ? "" : row.Cells[c].Value.ToString()));
                sb.AppendLine(string.Join(";", h.ToArray()));
            }
            sb.AppendLine(";;;;;;;;;;;;;;;Ek işçilik;;" + Sayi.Yaz(Sayi.Oku(txtEkIscilik.Text, 0), 2));
            File.WriteAllText(yol, sb.ToString(), new UTF8Encoding(true));
            try { Process.Start(yol); } catch { }
        }

        static string Csv(string s) { return (s ?? "").Replace(";", ",").Replace("\r", " ").Replace("\n", " "); }

        void HtmlRapor()
        {
            if (kalemler.Count == 0) { MessageBox.Show("Önce analiz yapın."); return; }
            string yol = DosyaSor("HTML|*.html", "html");
            if (yol == null) return;
            string html = Rapor.Html(montajAdi + (FiltreVar ? " (filtreli)" : ""), GorunenKalemler(), ay, ResimBase64, Sayi.Oku(txtEkIscilik.Text, 0));
            int detayYeri = html.IndexOf("<h3>Parça detayları");
            string yuk = TezgahYukuHtml(GorunenKalemler());
            html = detayYeri >= 0 ? html.Insert(detayYeri, yuk) : html.Replace("</body>", yuk + "</body>");
            File.WriteAllText(yol, html, new UTF8Encoding(true));
            try { Process.Start(yol); } catch { }
        }
    }
}
