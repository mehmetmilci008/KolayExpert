// KolayMaliyet - Operasyon rotası arayüzü: tablo sütunu, detayda rota düzenleyici,
// görünen satırlara toplu işlem ekleme/kaldırma, tezgah yükü
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace KolayMaliyet
{
    public partial class AnaForm
    {
        const string C_ROTA = "rota";
        DataGridView rotaGrid;
        Label lblRotaBaslik;
        bool rotaYukleniyor;

        // ================================================================== tablo sütunu
        void RotaSutunuKur()
        {
            DataGridViewTextBoxColumn c = new DataGridViewTextBoxColumn();
            c.Name = C_ROTA; c.HeaderText = "Operasyonlar"; c.Width = 230; c.ReadOnly = true;
            c.SortMode = DataGridViewColumnSortMode.Programmatic;
            c.DefaultCellStyle.ForeColor = Tema.Lacivert2;
            c.HeaderCell.ToolTipText = "Parçanın sırayla gördüğü işlemler. Satırı seçip alttaki 'Operasyon rotası' panelinden düzenleyin.";
            grid.Columns.Insert(grid.Columns[C_TIP].Index + 1, c);
        }

        void RotaHucresiniYaz(DataGridViewRow row, Kalem k)
        {
            string m = Islemler.Metin(k.S.Rota, ay);
            if (k.S.SureEksik) m += "  ⚠";
            row.Cells[C_ROTA].Value = m;
            row.Cells[C_ROTA].ToolTipText = k.S.SureEksik ? "Bazı adımların süresi otomatik hesaplanamadı; rota panelinde süre girin." : "";
        }

        // ================================================================== tip değişince eklenen işlemleri koru
        /// <summary>Tip değişince otomatik rota yeniden çıkar; elle eklenmiş ek işlemler (ısıl işlem, taşlama, fason...) korunur</summary>
        void TipDegistir(Kalem k, string tip)
        {
            List<RotaTalimat> eski = k.ElleRota;
            k.ElleTip = tip;
            k.ElleRota = null;
            k.S = HesaplaKalem(k, tip);
            if (eski == null) return;
            List<RotaTalimat> yeni = MevcutTalimat(k);
            foreach (RotaTalimat t in eski)
            {
                if (t.Islem == Islemler.TESTERE || t.Islem == Islemler.TORNA || t.Islem == Islemler.FREZE ||
                    t.Islem == Islemler.LAZER || t.Islem == Islemler.ABKANT || t.Islem == Islemler.KAYNAK) continue;
                if (yeni.Exists(delegate(RotaTalimat x) { return x.Islem == t.Islem; })) continue;
                DogalYereEkle(yeni, t.Kopya());
            }
            k.ElleRota = yeni;
            k.S = HesaplaKalem(k, tip);
        }

        /// <summary>Kalemin şu anki rotası talimat listesi olarak (elle değerleri korunur)</summary>
        List<RotaTalimat> MevcutTalimat(Kalem k)
        {
            List<RotaTalimat> r = new List<RotaTalimat>();
            if (k.ElleRota != null) { foreach (RotaTalimat t in k.ElleRota) r.Add(t.Kopya()); return r; }
            foreach (RotaAdimi a in k.S.Rota) r.Add(new RotaTalimat(a.Islem));
            return r;
        }

        static void DogalYereEkle(List<RotaTalimat> liste, RotaTalimat t)
        {
            int yer = liste.Count;
            for (int i = 0; i < liste.Count; i++) if (Islemler.Sira(liste[i].Islem) > Islemler.Sira(t.Islem)) { yer = i; break; }
            liste.Insert(yer, t);
        }

        void RotaUygulaKalem(Kalem k, List<RotaTalimat> yeni)
        {
            k.ElleRota = yeni;
            k.S = HesaplaKalem(k, k.ElleTip);
            foreach (DataGridViewRow r in grid.Rows) if (r.Tag == k) { SatirYaz(r); break; }
            OzetGuncelle();
            DetayGoster();
        }

        // ================================================================== toplu işlem ekle / kaldır
        void RotaAracCubugu(ToolStrip ts)
        {
            ToolStripDropDownButton op = new ToolStripDropDownButton("Operasyon");
            Image im = Tema.Ikon("\uE90F", Tema.Lacivert2, 20);
            if (im != null) { op.Image = im; op.DisplayStyle = ToolStripItemDisplayStyle.ImageAndText; }
            op.ToolTipText = "Görünen satırların rotasına işlem ekle / kaldır (ör. tüm millere Isıl işlem + Taşlama), tezgah yükü";
            op.Padding = new Padding(4, 2, 4, 2);
            if (op.DropDown is ToolStripDropDownMenu) op.DropDown.Renderer = new TemaCizici();
            ToolStripMenuItem ekle = new ToolStripMenuItem("Görünen satırlara işlem ekle");
            ToolStripMenuItem kaldir = new ToolStripMenuItem("Görünen satırlardan işlem kaldır");
            ToolStripMenuItem kal = new ToolStripMenuItem("Süre kalibrasyonu (gerçek sürelerle düzelt)...");
            kal.Font = Tema.Yazi(9f, FontStyle.Bold);
            kal.Click += delegate { KalibrasyonPenceresi(); };
            ToolStripMenuItem yuk = new ToolStripMenuItem("Tezgah yükü (saat / kWh / fason)...");
            yuk.Click += delegate { TezgahYukuGoster(); };
            op.DropDownOpening += delegate { IslemMenusu(ekle.DropDownItems, true); IslemMenusu(kaldir.DropDownItems, false); };
            IslemMenusu(ekle.DropDownItems, true);
            IslemMenusu(kaldir.DropDownItems, false);
            op.DropDownItems.Add(kal);
            op.DropDownItems.Add(new ToolStripSeparator());
            op.DropDownItems.Add(ekle);
            op.DropDownItems.Add(kaldir);
            op.DropDownItems.Add(new ToolStripSeparator());
            op.DropDownItems.Add(yuk);
            ts.Items.Add(op);
        }

        void IslemMenusu(ToolStripItemCollection items, bool ekle)
        {
            items.Clear();
            foreach (string islem in Islemler.Hepsi(ay))
            {
                string i = islem;
                ToolStripMenuItem mi = new ToolStripMenuItem(Islemler.Ad(i, ay) + (Islemler.TezgahMi(i) ? "" : "  (fason)"));
                mi.Click += delegate { TopluIslem(i, ekle); };
                items.Add(mi);
            }
        }

        void TopluIslem(string islem, bool ekle)
        {
            List<DataGridViewRow> satirlar = new List<DataGridViewRow>();
            foreach (DataGridViewRow r in GorunenSatirlar())
            {
                Kalem k = (Kalem)r.Tag;
                if (k.S.Tip == Tipler.HARIC) continue;
                bool var = k.S.Rota.Exists(delegate(RotaAdimi a) { return a.Islem == islem; });
                if (ekle != var) satirlar.Add(r);
            }
            if (satirlar.Count == 0) { MessageBox.Show(this, ekle ? "Görünen satırların hepsinde bu işlem zaten var." : "Görünen satırların hiçbirinde bu işlem yok.", "KolayMaliyet"); return; }
            if (MessageBox.Show(this, string.Format("{0} görünen satırın rotasına '{1}' {2}?", satirlar.Count, Islemler.Ad(islem, ay), ekle ? "eklensin" : "rotasından çıkarılsın"),
                "Toplu işlem", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            Cursor = Cursors.WaitCursor;
            int sureEksik = 0;
            foreach (DataGridViewRow r in satirlar)
            {
                Kalem k = (Kalem)r.Tag;
                List<RotaTalimat> t = MevcutTalimat(k);
                if (ekle) DogalYereEkle(t, new RotaTalimat(islem));
                else t.RemoveAll(delegate(RotaTalimat x) { return x.Islem == islem; });
                k.ElleRota = t;
                k.S = HesaplaKalem(k, k.ElleTip);
                if (k.S.SureEksik) sureEksik++;
                SatirYaz(r);
            }
            Cursor = Cursors.Default;
            OzetGuncelle(); DetayGoster();
            Durum(string.Format("{0} satıra '{1}' {2}.{3}", satirlar.Count, Islemler.Ad(islem, ay), ekle ? "eklendi" : "kaldırıldı",
                sureEksik > 0 ? "  ⚠ " + sureEksik + " satırda süre otomatik hesaplanamadı — rota panelinden girin." : ""));
        }

        // ================================================================== detay panelinde rota düzenleyici
        Control RotaPaneli()
        {
            Panel p = new Panel(); p.Dock = DockStyle.Left; p.Width = 640; p.BackColor = Color.White; p.Padding = new Padding(0, 0, 10, 0);
            lblRotaBaslik = new Label(); lblRotaBaslik.Dock = DockStyle.Top; lblRotaBaslik.Height = 26;
            lblRotaBaslik.Text = "OPERASYON ROTASI"; lblRotaBaslik.Font = Tema.Yazi(8f, FontStyle.Bold); lblRotaBaslik.ForeColor = Tema.SoluK;
            lblRotaBaslik.TextAlign = ContentAlignment.MiddleLeft;

            FlowLayoutPanel arac = new FlowLayoutPanel(); arac.Dock = DockStyle.Top; arac.Height = 32; arac.WrapContents = false;
            Button bEkle = KucukButon("+ İşlem ekle", true);
            ContextMenuStrip ekleMenu = new ContextMenuStrip(); ekleMenu.Renderer = new TemaCizici();
            bEkle.Click += delegate
            {
                Kalem k = SeciliKalem(); if (k == null) return;
                ekleMenu.Items.Clear();
                foreach (string islem in Islemler.Hepsi(ay))
                {
                    string i = islem;
                    ToolStripMenuItem mi = new ToolStripMenuItem(Islemler.Ad(i, ay) + (Islemler.TezgahMi(i) ? "" : "  (fason)"));
                    mi.Click += delegate
                    {
                        List<RotaTalimat> t = MevcutTalimat(k);
                        int sec = rotaGrid.CurrentRow != null ? rotaGrid.CurrentRow.Index : -1;
                        if (sec >= 0 && sec < t.Count) t.Insert(sec + 1, new RotaTalimat(i)); else DogalYereEkle(t, new RotaTalimat(i));
                        RotaUygulaKalem(k, t);
                    };
                    ekleMenu.Items.Add(mi);
                }
                ekleMenu.Show(bEkle, new Point(0, bEkle.Height));
            };
            Button bSil = KucukButon("Sil", false);
            bSil.Click += delegate
            {
                Kalem k = SeciliKalem(); if (k == null || rotaGrid.CurrentRow == null) return;
                List<RotaTalimat> t = MevcutTalimat(k);
                int i = rotaGrid.CurrentRow.Index;
                if (i >= 0 && i < t.Count) { t.RemoveAt(i); RotaUygulaKalem(k, t); }
            };
            Button bYukari = KucukButon("▲", false); Button bAsagi = KucukButon("▼", false);
            EventHandler tasi = delegate(object s, EventArgs e)
            {
                Kalem k = SeciliKalem(); if (k == null || rotaGrid.CurrentRow == null) return;
                List<RotaTalimat> t = MevcutTalimat(k);
                int i = rotaGrid.CurrentRow.Index, j = s == bYukari ? i - 1 : i + 1;
                if (i < 0 || j < 0 || i >= t.Count || j >= t.Count) return;
                RotaTalimat x = t[i]; t[i] = t[j]; t[j] = x;
                RotaUygulaKalem(k, t);
                if (j < rotaGrid.Rows.Count) rotaGrid.CurrentCell = rotaGrid.Rows[j].Cells[1];
            };
            bYukari.Click += tasi; bAsagi.Click += tasi;
            Button bOto = KucukButon("Otomatiğe dön", false);
            bOto.Click += delegate { Kalem k = SeciliKalem(); if (k != null) RotaUygulaKalem(k, null); };
            arac.Controls.AddRange(new Control[] { bEkle, bSil, bYukari, bAsagi, bOto });

            rotaGrid = new DataGridView();
            rotaGrid.Dock = DockStyle.Fill;
            rotaGrid.AllowUserToAddRows = false; rotaGrid.AllowUserToDeleteRows = false; rotaGrid.AllowUserToResizeRows = false;
            rotaGrid.RowHeadersVisible = false; rotaGrid.MultiSelect = false;
            rotaGrid.SelectionMode = DataGridViewSelectionMode.CellSelect;
            rotaGrid.BackgroundColor = Color.White; rotaGrid.BorderStyle = BorderStyle.None; rotaGrid.GridColor = Tema.Cizgi;
            rotaGrid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            rotaGrid.EnableHeadersVisualStyles = false;
            rotaGrid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            rotaGrid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            rotaGrid.ColumnHeadersHeight = 26;
            rotaGrid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            rotaGrid.ColumnHeadersDefaultCellStyle.ForeColor = Tema.SoluK;
            rotaGrid.ColumnHeadersDefaultCellStyle.Font = Tema.Yazi(8f, FontStyle.Bold);
            rotaGrid.DefaultCellStyle.Font = Tema.Yazi(9f, FontStyle.Regular);
            rotaGrid.DefaultCellStyle.SelectionBackColor = Tema.Secim; rotaGrid.DefaultCellStyle.SelectionForeColor = Tema.Metin;
            rotaGrid.RowTemplate.Height = 22;
            rotaGrid.EditMode = DataGridViewEditMode.EditOnEnter;
            RotaSutun("op", "Op", 40, true);
            RotaSutun("islem", "İşlem", 165, true);
            RotaSutun("dk", "Süre dk", 66, false);
            RotaSutun("ayar", "Ayar dk", 58, true);
            RotaSutun("kwh", "kWh", 58, true);
            RotaSutun("tl", "Fason / sarf TL", 92, false);
            RotaSutun("tutar", "Tutar TL", 78, true);
            RotaSutun("not", "Not", 240, true);
            rotaGrid.Columns["op"].DefaultCellStyle.ForeColor = Tema.SoluK;
            rotaGrid.Columns["islem"].DefaultCellStyle.Font = Tema.Yazi(9f, FontStyle.Bold);
            foreach (string c in new string[] { "dk", "ayar", "kwh", "tl", "tutar" }) rotaGrid.Columns[c].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            rotaGrid.Columns["dk"].DefaultCellStyle.BackColor = Tema.ElleHucre;
            rotaGrid.Columns["tl"].DefaultCellStyle.BackColor = Tema.ElleHucre;
            rotaGrid.Columns["not"].DefaultCellStyle.ForeColor = Tema.SoluK;
            rotaGrid.CellEndEdit += RotaHucreDuzenlendi;
            new ToolTip().SetToolTip(rotaGrid, "Mavi hücreler düzenlenebilir: süreyi veya fason fiyatını yazıp Enter'a basın.");

            Panel kart = new Panel(); kart.Dock = DockStyle.Fill; kart.BackColor = Tema.Cizgi; kart.Padding = new Padding(1);
            kart.Controls.Add(rotaGrid);
            p.Controls.Add(kart); p.Controls.Add(arac); p.Controls.Add(lblRotaBaslik);
            return p;
        }

        static Button KucukButon(string yazi, bool ana)
        {
            Button b = new Button(); b.Text = yazi; b.AutoSize = true; b.Height = 26; b.MinimumSize = new Size(30, 26);
            b.FlatStyle = FlatStyle.Flat; b.Font = Tema.Yazi(8.5f, ana ? FontStyle.Bold : FontStyle.Regular); b.Margin = new Padding(0, 2, 6, 2);
            b.BackColor = ana ? Tema.Vurgu : Color.White; b.ForeColor = ana ? Color.White : Tema.Metin;
            b.FlatAppearance.BorderColor = ana ? Tema.Vurgu : Tema.Cizgi;
            b.Cursor = Cursors.Hand;
            return b;
        }

        void RotaSutun(string ad, string baslik, int w, bool salt)
        {
            DataGridViewTextBoxColumn c = new DataGridViewTextBoxColumn();
            c.Name = ad; c.HeaderText = baslik; c.Width = w; c.ReadOnly = salt; c.SortMode = DataGridViewColumnSortMode.NotSortable;
            rotaGrid.Columns.Add(c);
        }

        /// <summary>Seçili kalemin rotasını paneldeki tabloya yazar</summary>
        void RotaPaneliniDoldur()
        {
            if (rotaGrid == null || rotaGrid.IsDisposed || rotaGrid.Columns.Count == 0 || IsDisposed || Disposing) return;
            rotaYukleniyor = true;
            rotaGrid.Rows.Clear();
            Kalem k = SeciliKalem();
            if (k == null) { lblRotaBaslik.Text = "OPERASYON ROTASI"; rotaYukleniyor = false; return; }
            double eFiyat = ay.ElektrikTL_kWh * ay.S("Elektrik", "VergiCarpani", 1.0);
            double topDk = 0, topTL = 0;
            int n = 0;
            foreach (RotaAdimi a in k.S.Rota)
            {
                bool tezgah = Islemler.TezgahMi(a.Islem);
                double tutar = a.KWh * eFiyat + a.TL;
                int i = rotaGrid.Rows.Add((++n * 10).ToString(), Islemler.Ad(a.Islem, ay),
                    tezgah ? Sayi.Yaz(a.Dk, 2) : "", tezgah && a.AyarDk > 0 ? Sayi.Yaz(a.AyarDk, 1) : "",
                    a.KWh > 0 ? Sayi.Yaz(a.KWh, 3) : "", a.TL > 0 || !tezgah ? Sayi.Yaz(a.TL, 2) : "", Sayi.Yaz(tutar, 2),
                    (a.Elle ? "elle • " : (Math.Abs(a.Katsayi - 1) > 0.001 ? "kalibre x" + Sayi.Yaz(a.Katsayi, 2) + " (hesap " + Sayi.Yaz(a.HamDk, 2) + " dk) • " : "")) + a.Not);
                DataGridViewRow r = rotaGrid.Rows[i];
                r.Tag = a;
                if (!tezgah) { r.Cells["dk"].ReadOnly = true; r.Cells["dk"].Style.BackColor = Color.White; }
                if (a.Yontem == "kaba tahmin") { r.Cells["dk"].Style.ForeColor = Tema.TipRengi(Tipler.KAYNAK); r.Cells["dk"].ToolTipText = "Modelden hesaplanamadı, ağırlığa göre kaba tahmin. Kalibrasyonla düzelir veya süreyi yazın."; }
                if (a.SureGerekli) { r.Cells["dk"].Style.BackColor = Tema.EksikHucre; r.Cells["dk"].ToolTipText = "Bu adımın süresi otomatik hesaplanamadı, dakika yazın."; }
                Color c = Islemler.TezgahMi(a.Islem) ? Tema.Lacivert2 : Tema.TipRengi(Tipler.SAC);
                r.Cells["islem"].Style.ForeColor = c;
                topDk += a.Dk + a.AyarDk; topTL += tutar;
            }
            lblRotaBaslik.Text = string.Format("OPERASYON ROTASI  —  {0} adım  •  {1} dk (ayar dahil)  •  {2} TL  •  {3}",
                k.S.Rota.Count, Sayi.Yaz(topDk, 1), Sayi.Yaz(topTL, 2), k.S.RotaKaynagi);
            rotaYukleniyor = false;
        }

        void RotaHucreDuzenlendi(object sender, DataGridViewCellEventArgs e)
        {
            if (rotaYukleniyor || e.RowIndex < 0) return;
            Kalem k = SeciliKalem(); if (k == null) return;
            string col = rotaGrid.Columns[e.ColumnIndex].Name;
            if (col != "dk" && col != "tl") return;
            object v = rotaGrid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value;
            string sv = v == null ? "" : v.ToString().Trim();
            List<RotaTalimat> t = MevcutTalimat(k);
            if (e.RowIndex >= t.Count) return;
            double d = sv.Length == 0 ? double.NaN : Sayi.Oku(sv.Replace("dk", "").Replace("TL", ""), double.NaN);
            if (sv.Length > 0 && double.IsNaN(d)) { Durum("Sayı anlaşılamadı: " + sv); RotaPaneliniDoldur(); return; }
            if (col == "dk") t[e.RowIndex].ElleDk = d; else t[e.RowIndex].ElleTL = d;
            BeginInvoke(new Action(delegate { RotaUygulaKalem(k, t); }));
        }

        // ================================================================== tezgah yükü
        class Yuk { public string Islem; public int Kalem, Adet; public double Dk, Ayar, KWh, TL; }

        List<Yuk> TezgahYukleri(List<Kalem> liste)
        {
            Dictionary<string, Yuk> d = new Dictionary<string, Yuk>();
            foreach (Kalem k in liste)
                foreach (RotaAdimi a in k.S.Rota)
                {
                    Yuk y;
                    if (!d.TryGetValue(a.Islem, out y)) { y = new Yuk(); y.Islem = a.Islem; d[a.Islem] = y; }
                    y.Kalem++; y.Adet += k.P.Adet;
                    y.Dk += a.Dk * k.P.Adet; y.Ayar += a.AyarDk;   // ayar her kalem için bir kez (parti)
                    y.KWh += a.KWh * k.P.Adet; y.TL += a.TL * k.P.Adet;
                }
            List<Yuk> r = new List<Yuk>(d.Values);
            r.Sort(delegate(Yuk a, Yuk b) { return Islemler.Sira(a.Islem).CompareTo(Islemler.Sira(b.Islem)); });
            return r;
        }

        void TezgahYukuGoster()
        {
            if (kalemler.Count == 0) { MessageBox.Show(this, "Önce analiz yapın.", "KolayMaliyet"); return; }
            List<Kalem> liste = FiltreVar ? GorunenKalemler() : kalemler;
            Form f = KucukPencere("Tezgah yükü" + (FiltreVar ? " (filtrelenmiş satırlar)" : ""), 860, 460);
            Label bilgi = new Label(); bilgi.Dock = DockStyle.Top; bilgi.Height = 40; bilgi.ForeColor = Tema.SoluK;
            bilgi.Text = "Her işlemin/tezgahın montaj için toplam yükü. Süreler adetle çarpılır; ayar süresi her kalem için bir kez sayılır (parti üretimi).";
            DataGridView g = new DataGridView(); g.Dock = DockStyle.Fill; g.ReadOnly = true; g.AllowUserToAddRows = false; g.RowHeadersVisible = false;
            g.BackgroundColor = Color.White; g.BorderStyle = BorderStyle.None; g.EnableHeadersVisualStyles = false;
            g.ColumnHeadersDefaultCellStyle.BackColor = Tema.Lacivert2; g.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            g.ColumnHeadersDefaultCellStyle.Font = Tema.Yazi(8.5f, FontStyle.Bold); g.ColumnHeadersHeight = 32;
            g.DefaultCellStyle.Font = Tema.Yazi(9.5f, FontStyle.Regular); g.RowTemplate.Height = 26; g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            foreach (string[] c in new string[][] { new[] { "İşlem / tezgah", "l" }, new[] { "Kalem", "r" }, new[] { "Adet", "r" }, new[] { "İşleme (saat)", "r" },
                new[] { "Ayar (saat)", "r" }, new[] { "Toplam (saat)", "r" }, new[] { "kWh", "r" }, new[] { "Elektrik TL", "r" }, new[] { "Fason / sarf TL", "r" } })
            {
                int i = g.Columns.Add(c[0], c[0]);
                if (c[1] == "r") g.Columns[i].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
            double eF = ay.ElektrikTL_kWh * ay.S("Elektrik", "VergiCarpani", 1.0);
            double tS = 0, tK = 0, tT = 0;
            foreach (Yuk y in TezgahYukleri(liste))
            {
                bool tz = Islemler.TezgahMi(y.Islem);
                g.Rows.Add(Islemler.Ad(y.Islem, ay) + (tz ? "" : "  (fason)"), y.Kalem, y.Adet,
                    tz ? Sayi.Yaz(y.Dk / 60, 2) : "", tz ? Sayi.Yaz(y.Ayar / 60, 2) : "", tz ? Sayi.Yaz((y.Dk + y.Ayar) / 60, 2) : "",
                    y.KWh > 0 ? Sayi.Yaz(y.KWh, 1) : "", y.KWh > 0 ? Sayi.Yaz(y.KWh * eF, 2) : "", y.TL > 0 ? Sayi.Yaz(y.TL, 2) : "");
                if (tz) tS += (y.Dk + y.Ayar) / 60; tK += y.KWh; tT += y.TL;
            }
            int son = g.Rows.Add("TOPLAM", "", "", "", "", Sayi.Yaz(tS, 2), Sayi.Yaz(tK, 1), Sayi.Yaz(tK * eF, 2), Sayi.Yaz(tT, 2));
            g.Rows[son].DefaultCellStyle.Font = Tema.Yazi(9.5f, FontStyle.Bold);
            g.Rows[son].DefaultCellStyle.BackColor = Tema.SatirAlt;
            f.Controls.Add(g); f.Controls.Add(bilgi);
            f.ShowDialog(this);
        }

        /// <summary>HTML rapora tezgah yükü tablosu</summary>
        string TezgahYukuHtml(List<Kalem> liste)
        {
            StringBuilder h = new StringBuilder();
            h.Append("<h3>Tezgah / işlem yükü</h3><table><tr><th>İşlem</th><th>Kalem</th><th>Adet</th><th>İşleme saat</th><th>Ayar saat</th><th>Toplam saat</th><th>kWh</th><th>Fason/sarf TL</th></tr>");
            foreach (Yuk y in TezgahYukleri(liste))
            {
                bool tz = Islemler.TezgahMi(y.Islem);
                h.AppendFormat("<tr><td>{0}</td><td class=s>{1}</td><td class=s>{2}</td><td class=s>{3}</td><td class=s>{4}</td><td class=s><b>{5}</b></td><td class=s>{6}</td><td class=s>{7}</td></tr>",
                    System.Net.WebUtility.HtmlEncode(Islemler.Ad(y.Islem, ay) + (tz ? "" : " (fason)")), y.Kalem, y.Adet,
                    tz ? Sayi.Yaz(y.Dk / 60, 2) : "", tz ? Sayi.Yaz(y.Ayar / 60, 2) : "", tz ? Sayi.Yaz((y.Dk + y.Ayar) / 60, 2) : "",
                    y.KWh > 0 ? Sayi.Yaz(y.KWh, 1) : "", y.TL > 0 ? Sayi.Yaz(y.TL, 2) : "");
            }
            h.Append("</table>");
            return h.ToString();
        }
    }
}
