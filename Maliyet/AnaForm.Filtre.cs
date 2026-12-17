// KolayMaliyet - Ana pencere: sütun sıralama/filtreleme, toplu tip atama, internetten fiyat çekme
#pragma warning disable 414
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Windows.Forms;

namespace KolayMaliyet
{
    public partial class AnaForm
    {
        // sütun adı -> izin verilen değerler (yoksa filtre yok)
        readonly Dictionary<string, HashSet<string>> filtreler = new Dictionary<string, HashSet<string>>();
        string siraSutun;
        bool siraAzalan;
        ToolStripDropDown filtreAcilir;
        BackgroundWorker fiyatIsci;

        static readonly HashSet<string> SayisalSutunlar = new HashSet<string>(new string[] {
            C_NO, C_ADET, C_KG, C_MTL, C_DK, C_KWH, C_ETL, C_SARF, C_ISC, C_BIRIM, C_TOP });

        // ================================================================== araç çubuğu
        void FiltreAracCubugu(ToolStrip ts)
        {
            ToolStripDropDownButton toplu = new ToolStripDropDownButton("Tip Ata");
            Image im = Tema.Ikon(Tema.G_ETIKET, Tema.Lacivert2, 20);
            if (im != null) { toplu.Image = im; toplu.DisplayStyle = ToolStripItemDisplayStyle.ImageAndText; }
            toplu.ToolTipText = "Filtrede görünen tüm satırların imalat tipini tek seferde değiştirir";
            toplu.Padding = new Padding(4, 2, 4, 2);
            ToolStripLabel bilgi = new ToolStripLabel("Görünen tüm satırlara:"); bilgi.ForeColor = Tema.SoluK;
            toplu.DropDownItems.Add(bilgi);
            foreach (string t in Tipler.Hepsi)
            {
                string tip = t;
                ToolStripMenuItem mi = new ToolStripMenuItem(Tema.TipAdi(tip), RenkNoktasi(Tema.TipRengi(tip)));
                mi.Click += delegate { TopluTipAta(GorunenSatirlar(), tip, "görünen"); };
                toplu.DropDownItems.Add(mi);
            }
            ts.Items.Add(toplu);
            EkleIkon(ts, "Temizle", Tema.G_FILTRE_SIL, "Tüm sütun filtrelerini kaldırır", delegate { FiltreleriTemizle(); });
        }

        static Image RenkNoktasi(Color c)
        {
            Bitmap b = new Bitmap(14, 14);
            using (Graphics g = Graphics.FromImage(b))
            using (SolidBrush br = new SolidBrush(c))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.FillEllipse(br, 2, 2, 10, 10);
            }
            return b;
        }

        /// <summary>Satır sağ tık menüsüne "Seçili satırlara tip ata" alt menüsü</summary>
        void SatirMenusuTopluTip(ContextMenuStrip menu)
        {
            ToolStripMenuItem alt = new ToolStripMenuItem("Seçili satırlara tip ata");
            foreach (string t in Tipler.Hepsi)
            {
                string tip = t;
                alt.DropDownItems.Add(Tema.TipAdi(tip), RenkNoktasi(Tema.TipRengi(tip)), delegate { TopluTipAta(SeciliSatirlar(), tip, "seçili"); });
            }
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(alt);
        }

        List<DataGridViewRow> GorunenSatirlar()
        {
            List<DataGridViewRow> r = new List<DataGridViewRow>();
            foreach (DataGridViewRow row in grid.Rows) if (row.Visible && row.Tag is Kalem) r.Add(row);
            return r;
        }

        List<DataGridViewRow> SeciliSatirlar()
        {
            List<DataGridViewRow> r = new List<DataGridViewRow>();
            foreach (DataGridViewRow row in grid.Rows) if (row.Visible && row.Selected && row.Tag is Kalem) r.Add(row);
            return r;
        }

        /// <summary>Görünen satırlardaki kalemler, tablodaki sırayla (CSV/HTML rapor için)</summary>
        List<Kalem> GorunenKalemler()
        {
            List<Kalem> r = new List<Kalem>();
            foreach (DataGridViewRow row in GorunenSatirlar()) r.Add((Kalem)row.Tag);
            return r;
        }

        bool FiltreVar { get { return filtreler.Count > 0 || EkFiltreVar; } }

        void TopluTipAta(List<DataGridViewRow> satirlar, string tip, string ne)
        {
            if (satirlar.Count == 0) { MessageBox.Show(this, "Değiştirilecek satır yok.", "KolayMaliyet"); return; }
            if (MessageBox.Show(this, string.Format("{0} {1} satırın imalat tipi '{2}' yapılsın mı?", satirlar.Count, ne, tip),
                "Toplu tip ata", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            Cursor = Cursors.WaitCursor;
            foreach (DataGridViewRow row in satirlar)
            {
                Kalem k = (Kalem)row.Tag;
                k.ElleTip = tip;
                k.S = HesaplaKalem(k, tip);
                SatirYaz(row);
            }
            Cursor = Cursors.Default;
            OzetGuncelle();
            DetayGoster();
            Durum(string.Format("{0} satır {1} yapıldı.", satirlar.Count, tip));
            if (tip == Tipler.SATINALMA) InternetFiyatSor(false);
        }

        // ================================================================== sıralama + filtre
        static string HucreMetni(DataGridViewRow row, string sutun)
        {
            object v = row.Cells[sutun].Value;
            return v == null ? "" : v.ToString();
        }

        static double HucreSayisi(DataGridViewRow row, string sutun)
        {
            string s = HucreMetni(row, sutun);
            if (s.Length == 0) return 0;
            return Sayi.Oku(s, -1);
        }

        class SatirKarsilastir : System.Collections.IComparer
        {
            readonly string sutun; readonly bool azalan, sayisal;
            static readonly CompareInfo TRK = new CultureInfo("tr-TR").CompareInfo;
            public SatirKarsilastir(string s, bool a) { sutun = s; azalan = a; sayisal = SayisalSutunlar.Contains(s); }
            public int Compare(object x, object y)
            {
                DataGridViewRow a = (DataGridViewRow)x, b = (DataGridViewRow)y;
                int c = sayisal ? HucreSayisi(a, sutun).CompareTo(HucreSayisi(b, sutun))
                                : TRK.Compare(HucreMetni(a, sutun), HucreMetni(b, sutun), CompareOptions.IgnoreCase);
                if (sutun == C_NO) c = 0;
                if (c == 0) c = KalemNo(a).CompareTo(KalemNo(b));
                return azalan ? -c : c;
            }
        }

        static int KalemNo(DataGridViewRow r) { Kalem k = r.Tag as Kalem; return k == null ? 0 : k.No; }

        void Sirala(string sutun, bool azalan)
        {
            if (grid.IsCurrentCellInEditMode) grid.EndEdit();
            siraSutun = sutun; siraAzalan = azalan;
            grid.Sort(new SatirKarsilastir(sutun, azalan));
            foreach (DataGridViewColumn c in grid.Columns)
                c.HeaderCell.SortGlyphDirection = c.Name == sutun ? (azalan ? SortOrder.Descending : SortOrder.Ascending) : SortOrder.None;
            Numarala();
            Durum(string.Format("'{0}' sütununa göre {1} sıralandı.", grid.Columns[sutun].HeaderText.TrimEnd(' ', '⧩'), azalan ? "büyükten küçüğe" : "küçükten büyüğe"));
        }

        void FiltreUygula()
        {
            if (grid.IsCurrentCellInEditMode) grid.EndEdit();
            DataGridViewRow onceki = grid.CurrentRow;
            grid.CurrentCell = null;
            int gorunen = 0;
            foreach (DataGridViewRow row in grid.Rows)
            {
                bool ok = true;
                foreach (KeyValuePair<string, HashSet<string>> f in filtreler)
                    if (!f.Value.Contains(HucreMetni(row, f.Key))) { ok = false; break; }
                if (ok) ok = EkKosullarUygun(row);
                row.Visible = ok;
                if (ok) gorunen++;
            }
            foreach (DataGridViewColumn c in grid.Columns)
            {
                string h = c.HeaderText.TrimEnd(' ', '⧩');
                c.HeaderText = filtreler.ContainsKey(c.Name) ? h + " ⧩" : h;
                c.HeaderCell.Style.BackColor = filtreler.ContainsKey(c.Name) ? Tema.Uyari : Color.Empty;
            }
            Numarala();
            // seçili satır hâlâ görünüyorsa seçimi koru, yoksa ilk görünen satırı seç
            DataGridViewRow sec = onceki != null && onceki.Visible ? onceki : null;
            if (sec == null) foreach (DataGridViewRow r in grid.Rows) if (r.Visible) { sec = r; break; }
            if (sec != null) { try { grid.CurrentCell = sec.Cells[C_AD]; } catch { } }
            OzetGuncelle();
            Durum(FiltreVar ? string.Format("Filtre: {0} / {1} satır görünüyor{2}{3}.", gorunen, grid.Rows.Count,
                sadeceEksik ? "  •  yalnız eksik fiyatlar" : "", aramaMetni.Length > 0 ? "  •  arama: \"" + aramaMetni + "\"" : "") : "Filtre yok.");
        }

        void FiltreleriTemizle()
        {
            filtreler.Clear();
            sadeceEksik = false;
            if (txtAra != null && txtAra.Text.Length > 0) { txtAra.Text = ""; araZamanlayici.Stop(); }
            aramaMetni = "";
            FiltreUygula();
        }

        void BaslikTiklandi(object sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.ColumnIndex < 0 || grid.Rows.Count == 0) return;
            string sutun = grid.Columns[e.ColumnIndex].Name;
            if (sutun == C_RESIM) return;
            BaslikMenusuGoster(sutun, Cursor.Position);
        }

        /// <summary>Excel benzeri başlık menüsü: sıralama + değer listesiyle filtre</summary>
        void BaslikMenusuGoster(string sutun, Point konum)
        {
            if (filtreAcilir != null) { try { filtreAcilir.Close(); } catch { } }
            bool sayisal = SayisalSutunlar.Contains(sutun);

            // Diğer filtrelere uyan satırlardaki farklı değerler
            SortedDictionary<string, int> degerler = new SortedDictionary<string, int>(new DegerKarsilastir(sayisal));
            foreach (DataGridViewRow row in grid.Rows)
            {
                bool ok = true;
                foreach (KeyValuePair<string, HashSet<string>> f in filtreler)
                    if (f.Key != sutun && !f.Value.Contains(HucreMetni(row, f.Key))) { ok = false; break; }
                if (!ok) continue;
                string v = HucreMetni(row, sutun);
                int n; degerler.TryGetValue(v, out n); degerler[v] = n + 1;
            }
            HashSet<string> mevcut;
            filtreler.TryGetValue(sutun, out mevcut);

            Panel p = new Panel(); p.Size = new Size(300, 400); p.Padding = new Padding(6);
            Button bArtan = new Button(); bArtan.Text = sayisal ? "▲  Küçükten büyüğe" : "▲  A → Z"; bArtan.Dock = DockStyle.Top; bArtan.Height = 28;
            Button bAzalan = new Button(); bAzalan.Text = sayisal ? "▼  Büyükten küçüğe" : "▼  Z → A"; bAzalan.Dock = DockStyle.Top; bAzalan.Height = 28;
            Label ayrac = new Label(); ayrac.Text = "Filtre:"; ayrac.Dock = DockStyle.Top; ayrac.Height = 20; ayrac.TextAlign = ContentAlignment.BottomLeft;
            TextBox ara = new TextBox(); ara.Dock = DockStyle.Top;
            CheckBox tumu = new CheckBox(); tumu.Text = "(Tümünü seç)"; tumu.Dock = DockStyle.Top; tumu.Height = 22; tumu.Checked = mevcut == null;
            CheckedListBox liste = new CheckedListBox(); liste.Dock = DockStyle.Fill; liste.CheckOnClick = true; liste.IntegralHeight = false;
            FlowLayoutPanel alt = new FlowLayoutPanel(); alt.Dock = DockStyle.Bottom; alt.Height = 34; alt.FlowDirection = FlowDirection.RightToLeft;
            Button bTamam = new Button(); bTamam.Text = "Tamam"; bTamam.Width = 80;
            Button bTemizle = new Button(); bTemizle.Text = "Filtreyi kaldır"; bTemizle.Width = 100;
            alt.Controls.Add(bTamam); alt.Controls.Add(bTemizle);

            List<string> tumDegerler = new List<string>(degerler.Keys);
            Dictionary<string, bool> isaret = new Dictionary<string, bool>();
            foreach (string v in tumDegerler) isaret[v] = mevcut == null || mevcut.Contains(v);
            bool doldurulur = false;
            Action doldur = delegate
            {
                doldurulur = true;
                liste.BeginUpdate();
                liste.Items.Clear();
                string a = ara.Text.Trim().ToLower(new CultureInfo("tr-TR"));
                foreach (string v in tumDegerler)
                {
                    string g = v.Length == 0 ? "(Boş)" : v;
                    if (a.Length > 0 && !g.ToLower(new CultureInfo("tr-TR")).Contains(a)) continue;
                    int i = liste.Items.Add(new DegerOgesi(v, g + "   (" + degerler[v] + ")"));
                    liste.SetItemChecked(i, isaret[v]);
                }
                liste.EndUpdate();
                doldurulur = false;
            };
            doldur();
            liste.ItemCheck += delegate(object s, ItemCheckEventArgs e)
            {
                if (doldurulur) return;
                DegerOgesi o = (DegerOgesi)liste.Items[e.Index];
                isaret[o.Deger] = e.NewValue == CheckState.Checked;
            };
            ara.TextChanged += delegate
            {
                // aramada yalnız eşleşenler işaretli kalsın (Excel gibi)
                string a = ara.Text.Trim().ToLower(new CultureInfo("tr-TR"));
                if (a.Length > 0)
                    foreach (string v in tumDegerler) isaret[v] = (v.Length == 0 ? "(boş)" : v.ToLower(new CultureInfo("tr-TR"))).Contains(a);
                doldur();
            };
            tumu.CheckedChanged += delegate
            {
                foreach (string v in tumDegerler) isaret[v] = tumu.Checked;
                doldur();
            };

            // sıraya göre ekle (Dock=Top ters sırada yerleşir)
            p.Controls.Add(liste);
            p.Controls.Add(tumu);
            p.Controls.Add(ara);
            p.Controls.Add(ayrac);
            p.Controls.Add(bAzalan);
            p.Controls.Add(bArtan);
            p.Controls.Add(alt);

            ToolStripControlHost host = new ToolStripControlHost(p);
            host.AutoSize = false; host.Size = p.Size; host.Margin = Padding.Empty; host.Padding = Padding.Empty;
            ToolStripDropDown dd = new ToolStripDropDown();
            dd.Padding = Padding.Empty;
            dd.Items.Add(host);
            filtreAcilir = dd;

            bArtan.Click += delegate { dd.Close(); Sirala(sutun, false); };
            bAzalan.Click += delegate { dd.Close(); Sirala(sutun, true); };
            bTemizle.Click += delegate { dd.Close(); filtreler.Remove(sutun); FiltreUygula(); };
            bTamam.Click += delegate
            {
                dd.Close();
                HashSet<string> izin = new HashSet<string>();
                foreach (string v in tumDegerler) if (isaret[v]) izin.Add(v);
                if (izin.Count == tumDegerler.Count) filtreler.Remove(sutun); else filtreler[sutun] = izin;
                FiltreUygula();
            };
            ara.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; bTamam.PerformClick(); } };
            dd.Show(konum);
            ara.Focus();
        }

        class DegerOgesi
        {
            public string Deger, Gosterim;
            public DegerOgesi(string d, string g) { Deger = d; Gosterim = g; }
            public override string ToString() { return Gosterim; }
        }

        class DegerKarsilastir : IComparer<string>
        {
            readonly bool sayisal;
            static readonly CompareInfo TRK = new CultureInfo("tr-TR").CompareInfo;
            public DegerKarsilastir(bool s) { sayisal = s; }
            public int Compare(string a, string b)
            {
                if (sayisal)
                {
                    double x = a.Length == 0 ? 0 : Sayi.Oku(a, -1), y = b.Length == 0 ? 0 : Sayi.Oku(b, -1);
                    int c = x.CompareTo(y);
                    if (c != 0) return c;
                }
                return TRK.Compare(a, b, CompareOptions.IgnoreCase);
            }
        }

        // ================================================================== internetten fiyat
        /// <summary>Fiyatı eksik SATINALMA kalemleri varsa onay ister; onaylanırsa arka planda internetten çeker.</summary>
        void InternetFiyatSor(bool elle)
        {
            if (fiyatIsci != null && fiyatIsci.IsBusy) { Durum("Fiyat arama zaten sürüyor..."); return; }
            Dictionary<string, FiyatSorgusu> sorgular = new Dictionary<string, FiyatSorgusu>();
            int taninmayan = 0;
            foreach (Kalem k in kalemler)
            {
                if (k.S == null || k.S.Tip != Tipler.SATINALMA || !k.S.FiyatEksik) continue;
                FiyatSorgusu q = InternetFiyat.SorguOlustur(k.P);
                if (q == null) { taninmayan++; continue; }
                if (!sorgular.ContainsKey(q.Anahtar)) sorgular[q.Anahtar] = q;
            }
            if (sorgular.Count == 0)
            {
                if (elle) MessageBox.Show(this, taninmayan > 0 ? "Fiyatı eksik kalemlerin adından arama yapılamadı; elle girin." : "Fiyatı eksik satın alma kalemi yok.", "KolayMaliyet");
                return;
            }
            string mesaj = string.Format(
                "{0} satın alma kaleminin fiyatı yok (cıvata, somun, pul, rulman vb.).\r\n\r\n" +
                "Fiyatlar internetten otomatik çekilsin mi?\r\n\r\n" +
                "• Pazaryeri/karşılaştırma sitelerindeki perakende ilanlardan tahmini adet fiyatı alınır (paket fiyatı adete bölünür{1}).\r\n" +
                "• Çekilen fiyatlar yeşil görünür; tabloda istediğiniz gibi düzeltebilirsiniz.\r\n" +
                "• Hayır derseniz fiyat hücreleri boş kalır, elle girersiniz.",
                sorgular.Count, ay.S("InternetFiyat", "KDVDus", 1) > 0 ? ", KDV düşülür" : "");
            if (MessageBox.Show(this, mesaj, "İnternetten fiyat", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            {
                Durum("İnternet fiyatı çekilmedi; fiyatları elle girebilirsiniz.");
                return;
            }

            List<FiyatSorgusu> liste = new List<FiyatSorgusu>(sorgular.Values);
            Dictionary<string, FiyatSonucu> sonuclar = new Dictionary<string, FiyatSonucu>();
            StringBuilder log = new StringBuilder();
            fiyatIsci = new BackgroundWorker();
            fiyatIsci.WorkerReportsProgress = true;
            fiyatIsci.DoWork += delegate
            {
                for (int i = 0; i < liste.Count; i++)
                {
                    FiyatSorgusu q = liste[i];
                    fiyatIsci.ReportProgress((int)(100.0 * i / liste.Count), q.Sorgu);
                    log.AppendLine(q.Anahtar + "  →  \"" + q.Sorgu + "\"");
                    FiyatSonucu r = InternetFiyat.Ara(q, ay, log);
                    lock (sonuclar) sonuclar[q.Anahtar] = r;
                }
            };
            fiyatIsci.ProgressChanged += delegate(object s, ProgressChangedEventArgs e)
            {
                pb.Visible = true; pb.Maximum = 100; pb.Value = Math.Max(0, Math.Min(100, e.ProgressPercentage));
                lblDurum.Text = "İnternette aranıyor: " + e.UserState;
            };
            fiyatIsci.RunWorkerCompleted += delegate
            {
                pb.Visible = false;
                int bulunan = 0;
                string tarih = DateTime.Now.ToString("dd.MM.yyyy");
                foreach (KeyValuePair<string, FiyatSonucu> kv in sonuclar)
                {
                    if (double.IsNaN(kv.Value.Fiyat)) continue;
                    // kullanıcı bu arada elle fiyat girdiyse dokunma
                    if (ay.SatinAlma.ContainsKey(kv.Key)) continue;
                    SatinAlmaKalemi sk = new SatinAlmaKalemi();
                    sk.Anahtar = kv.Key; sk.Fiyat = kv.Value.Fiyat; sk.ParaBirimi = "TL";
                    sk.Aciklama = string.Format("internet {0}: {1} ({2} ilan medyanı)", tarih, kv.Value.Kaynak, kv.Value.Adet);
                    ay.SatinAlma[kv.Key] = sk;
                    bulunan++;
                }
                try { ay.SatinAlmaKaydet(); } catch { }
                foreach (DataGridViewRow row in grid.Rows)
                {
                    Kalem k = row.Tag as Kalem;
                    if (k == null || k.S.Tip != Tipler.SATINALMA) continue;
                    k.S = hes.Hesapla(k.P, k.ElleTip);
                    SatirYaz(row);
                }
                OzetGuncelle();
                txtDetay.Text = "İNTERNET FİYAT ARAMASI\r\n" + log.ToString().Replace("\n", "\r\n").Replace("\r\r", "\r");
                Durum(string.Format("İnternet: {0} / {1} kalemin fiyatı bulundu (yeşil). Bulunamayanları elle girin.", bulunan, liste.Count));
            };
            fiyatIsci.RunWorkerAsync();
        }
    }
}
