// KolayMaliyet - Büyük montajlar için yönetim: özel özellik sütunları, sütun seçici, satın alma kuralları,
// hızlı arama, analizi durdurma, kartlara tıklayarak filtre
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Windows.Forms;

namespace KolayMaliyet
{
    public partial class AnaForm
    {
        const string OZ = "oz:";                 // özellik sütunlarının ad öneki
        const string C_UST = "ust";
        readonly List<string> ozellikAdlari = new List<string>();
        TextBox txtAra;
        Timer araZamanlayici;
        string aramaMetni = "";
        bool sadeceEksik;
        bool iptalIstendi, analizSuruyor;
        Button bAnalizButon;
        static readonly CultureInfo TRK = new CultureInfo("tr-TR");

        // ================================================================== hesaplama (geometri gerekiyorsa okunur)
        Sonuc HesaplaKalem(Kalem k, string tip)
        {
            string t = tip;
            if (string.IsNullOrEmpty(t)) { string n; t = hes.TipBelirle(k.P, out n); }
            bool tezgahAdimi = k.ElleRota != null && k.ElleRota.Exists(delegate(RotaTalimat x) { return Islemler.TezgahMi(x.Islem); });
            if (!k.P.GeometriOkundu && ((t != Tipler.SATINALMA && t != Tipler.HARIC) || tezgahAdimi))
            {
                Cursor eski = Cursor; Cursor = Cursors.WaitCursor;
                lblDurum.Text = k.P.Ad + " geometrisi okunuyor...";
                Geometri.GeometriTamamla(k.P, ay);
                Cursor = eski;
            }
            return hes.Hesapla(k.P, tip, k.ElleRota);
        }

        // ================================================================== araç çubuğu: arama, sütunlar, kurallar
        void YonetimAracCubugu(ToolStrip ts)
        {
            EkleIkon(ts, "Sütunlar", "\uE8A9", "Gösterilecek sütunları ve özel özellikleri (Property Tab Builder alanları) seçin", delegate { SutunSecici(); });
            ResimDugmesi(ts);
            EkleIkon(ts, "Kurallar", "\uE8D7", "Satın alınan parçaların özellik değeri / stok koduyla otomatik tespit kuralları", delegate { KurallarPenceresi(); });

        }

        /// <summary>Parametre şeridinin sağına hızlı arama kutusu</summary>
        Panel AramaPaneli()
        {
            Panel p = new Panel(); p.Dock = DockStyle.Right; p.Width = 330; p.BackColor = Color.White; p.Padding = new Padding(0, 6, 12, 6);
            txtAra = new TextBox();
            txtAra.Dock = DockStyle.Fill; txtAra.BorderStyle = BorderStyle.FixedSingle;
            txtAra.Font = Tema.Yazi(10f, FontStyle.Regular);
            PictureBox ikon = new PictureBox(); ikon.Dock = DockStyle.Left; ikon.Width = 28; ikon.SizeMode = PictureBoxSizeMode.CenterImage;
            ikon.Image = Tema.Ikon("\uE721", Tema.SoluK, 18);
            Label ipucu = new Label(); ipucu.Dock = DockStyle.Left; ipucu.AutoSize = false; ipucu.Width = ikon.Image == null ? 36 : 0;
            ipucu.Text = "Ara:"; ipucu.ForeColor = Tema.SoluK; ipucu.TextAlign = ContentAlignment.MiddleLeft;
            new ToolTip().SetToolTip(txtAra, "Hızlı ara (Ctrl+F): parça adı, malzeme, özellik değeri... tüm görünen sütunlarda. Esc temizler.");
            araZamanlayici = new Timer(); araZamanlayici.Interval = 300;
            araZamanlayici.Tick += delegate { araZamanlayici.Stop(); aramaMetni = txtAra.Text.Trim(); FiltreUygula(); };
            txtAra.TextChanged += delegate { araZamanlayici.Stop(); araZamanlayici.Start(); };
            txtAra.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) { txtAra.Text = ""; e.SuppressKeyPress = true; } };
            p.Controls.Add(txtAra); p.Controls.Add(ipucu); p.Controls.Add(ikon);
            return p;
        }

        /// <summary>Satır arama/özel filtre koşulları (FiltreUygula içinden çağrılır)</summary>
        bool EkKosullarUygun(DataGridViewRow row)
        {
            Kalem k = row.Tag as Kalem;
            if (sadeceEksik && (k == null || !k.S.FiyatEksik)) return false;
            if (aramaMetni.Length == 0) return true;
            string a = aramaMetni.ToLower(TRK);
            foreach (DataGridViewColumn c in grid.Columns)
            {
                if (!c.Visible || c is DataGridViewImageColumn) continue;
                object v = row.Cells[c.Index].Value;
                if (v != null && v.ToString().ToLower(TRK).Contains(a)) return true;
            }
            return false;
        }

        bool EkFiltreVar { get { return sadeceEksik || aramaMetni.Length > 0; } }

        // ================================================================== özel özellik sütunları
        /// <summary>Analizden sonra: bulunan tüm özellik adları için sütun oluşturur (görünürlük ayardan)</summary>
        void OzellikSutunlariKur()
        {
            // eski özellik sütunlarını kaldır
            for (int i = grid.Columns.Count - 1; i >= 0; i--)
                if (grid.Columns[i].Name.StartsWith(OZ)) grid.Columns.RemoveAt(i);
            ozellikAdlari.Clear();

            Dictionary<string, int> sayac = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, string> yazim = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (Kalem k in kalemler)
                foreach (KeyValuePair<string, string> oz in k.P.Ozellikler)
                {
                    int n; sayac.TryGetValue(oz.Key, out n); sayac[oz.Key] = n + 1;
                    if (!yazim.ContainsKey(oz.Key)) yazim[oz.Key] = oz.Key;
                }
            List<string> adlar = new List<string>(sayac.Keys);
            adlar.Sort(delegate(string a, string b) { int c = sayac[b].CompareTo(sayac[a]); return c != 0 ? c : string.Compare(a, b, StringComparison.CurrentCultureIgnoreCase); });

            HashSet<string> gorunen = GorunenOzellikler(adlar);
            int konum = grid.Columns[C_STOK].Index + 1;
            foreach (string ad in adlar)
            {
                ozellikAdlari.Add(yazim[ad]);
                DataGridViewTextBoxColumn c = new DataGridViewTextBoxColumn();
                c.Name = OZ + yazim[ad]; c.HeaderText = yazim[ad]; c.ReadOnly = true;
                c.SortMode = DataGridViewColumnSortMode.Programmatic; c.Width = 120;
                c.DefaultCellStyle.ForeColor = Color.FromArgb(51, 65, 85);
                c.HeaderCell.Style.BackColor = Color.FromArgb(51, 65, 100);
                c.HeaderCell.ToolTipText = "Özel özellik: " + yazim[ad] + "  (" + sayac[ad] + " kalemde dolu)";
                c.Visible = gorunen.Contains(ad);
                grid.Columns.Insert(Math.Min(konum, grid.Columns.Count), c);
                konum++;
            }
        }

        /// <summary>Ayarda kayıtlı görünür özellikler; yoksa sık kullanılan adlardan ilk birkaçı</summary>
        HashSet<string> GorunenOzellikler(List<string> adlar)
        {
            HashSet<string> r = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string kayit = ay.Y("Gorunum", "Ozellikler", null);
            if (kayit != null)
            {
                foreach (string a in kayit.Split('|')) if (a.Trim().Length > 0) r.Add(a.Trim());
                return r;
            }
            System.Text.RegularExpressions.Regex sik = new System.Text.RegularExpressions.Regex(
                @"(tanım|tanim|açıklama|aciklama|description|stok|parça no|parca no|part ?no|part number|tedarik|temin|marka|üretici|uretici|manufacturer|vendor|make|buy)",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            foreach (string a in adlar) if (r.Count < 5 && sik.IsMatch(a)) r.Add(a);
            return r;
        }

        void OzellikHucreleriniYaz(DataGridViewRow row, Kalem k)
        {
            foreach (string ad in ozellikAdlari)
            {
                string v;
                k.P.Ozellikler.TryGetValue(ad, out v);
                row.Cells[OZ + ad].Value = v ?? "";
            }
            row.Cells[C_UST].Value = k.P.UstMontaj ?? "";
        }

        void GorunumuKaydet()
        {
            List<string> oz = new List<string>(), gizli = new List<string>();
            foreach (DataGridViewColumn c in grid.Columns)
            {
                if (c.Name.StartsWith(OZ)) { if (c.Visible) oz.Add(c.Name.Substring(OZ.Length)); }
                else if (!c.Visible && !Zorunlu(c.Name)) gizli.Add(c.Name);
            }
            try
            {
                ay.Ini.Yaz("Gorunum", "Ozellikler", string.Join("|", oz.ToArray()));
                ay.Ini.Yaz("Gorunum", "GizliSutunlar", string.Join("|", gizli.ToArray()));
            }
            catch { }
        }

        /// <summary>Gizlenemeyen sütunlar: Sıra ve Parça (Görünüm 'Resimler' düğmesiyle yönetilir)</summary>
        static bool Zorunlu(string ad) { return ad == C_NO || ad == C_AD || ad == C_RESIM; }

        void GizliSutunlariUygula()
        {
            string g = ay.Y("Gorunum", "GizliSutunlar", "");
            foreach (string a in g.Split('|'))
                if (a.Trim().Length > 0 && grid.Columns.Contains(a.Trim()) && !Zorunlu(a.Trim())) grid.Columns[a.Trim()].Visible = false;
        }

        // ================================================================== sütun seçici
        void SutunSecici()
        {
            Form f = KucukPencere("Sütunlar", 460, 620);
            Label bilgi = new Label(); bilgi.Dock = DockStyle.Top; bilgi.Height = 46; bilgi.Padding = new Padding(4, 6, 4, 0);
            bilgi.Text = "Tabloda görünecek sütunları işaretleyin. Özel özellikler (Property Tab Builder alanları) ⚑ ile gösterilir; parantezdeki sayı kaç kalemde dolu olduğudur.";
            bilgi.ForeColor = Tema.SoluK;
            TextBox ara = new TextBox(); ara.Dock = DockStyle.Top;
            CheckedListBox liste = new CheckedListBox(); liste.Dock = DockStyle.Fill; liste.CheckOnClick = true; liste.IntegralHeight = false;
            liste.Font = Tema.Yazi(9.5f, FontStyle.Regular);
            Dictionary<string, int> dolu = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (Kalem k in kalemler) foreach (KeyValuePair<string, string> oz in k.P.Ozellikler)
                    if (!string.IsNullOrEmpty(oz.Value)) { int n; dolu.TryGetValue(oz.Key, out n); dolu[oz.Key] = n + 1; }

            List<DataGridViewColumn> sutunlar = new List<DataGridViewColumn>();
            foreach (DataGridViewColumn c in grid.Columns) if (!Zorunlu(c.Name)) sutunlar.Add(c);
            Dictionary<string, bool> isaret = new Dictionary<string, bool>();
            foreach (DataGridViewColumn c in sutunlar) isaret[c.Name] = c.Visible;
            Action doldur = delegate
            {
                liste.BeginUpdate(); liste.Items.Clear();
                string a = ara.Text.Trim().ToLower(TRK);
                foreach (DataGridViewColumn c in sutunlar)
                {
                    bool oz = c.Name.StartsWith(OZ);
                    string ad = c.HeaderText.TrimEnd(' ', '⧩');
                    string g = oz ? "⚑  " + ad + "   (" + (dolu.ContainsKey(ad) ? dolu[ad] : 0) + ")" : ad;
                    if (a.Length > 0 && !g.ToLower(TRK).Contains(a)) continue;
                    int i = liste.Items.Add(new SutunOgesi(c.Name, g));
                    liste.SetItemChecked(i, isaret[c.Name]);
                }
                liste.EndUpdate();
            };
            bool dolduruluyor = false;
            liste.ItemCheck += delegate(object s, ItemCheckEventArgs e) { if (!dolduruluyor) isaret[((SutunOgesi)liste.Items[e.Index]).Ad] = e.NewValue == CheckState.Checked; };
            ara.TextChanged += delegate { dolduruluyor = true; doldur(); dolduruluyor = false; };
            dolduruluyor = true; doldur(); dolduruluyor = false;

            FlowLayoutPanel alt = new FlowLayoutPanel(); alt.Dock = DockStyle.Bottom; alt.Height = 40; alt.FlowDirection = FlowDirection.RightToLeft; alt.Padding = new Padding(0, 6, 0, 0);
            Button tamam = TemaButon("Uygula", true); Button iptal = TemaButon("İptal", false);
            Button ozHepsi = TemaButon("Tüm özellikler", false); Button ozHic = TemaButon("Özellikleri gizle", false);
            alt.Controls.Add(tamam); alt.Controls.Add(iptal); alt.Controls.Add(ozHic); alt.Controls.Add(ozHepsi);
            ozHepsi.Click += delegate { foreach (DataGridViewColumn c in sutunlar) if (c.Name.StartsWith(OZ)) isaret[c.Name] = true; dolduruluyor = true; doldur(); dolduruluyor = false; };
            ozHic.Click += delegate { foreach (DataGridViewColumn c in sutunlar) if (c.Name.StartsWith(OZ)) isaret[c.Name] = false; dolduruluyor = true; doldur(); dolduruluyor = false; };
            iptal.Click += delegate { f.Close(); };
            tamam.Click += delegate
            {
                foreach (DataGridViewColumn c in sutunlar) c.Visible = isaret[c.Name];
                GorunumuKaydet();
                f.Close();
            };
            f.Controls.Add(liste); f.Controls.Add(ara); f.Controls.Add(bilgi); f.Controls.Add(alt);
            f.ShowDialog(this);
        }

        class SutunOgesi
        {
            public string Ad, Gosterim;
            public SutunOgesi(string a, string g) { Ad = a; Gosterim = g; }
            public override string ToString() { return Gosterim; }
        }

        // ================================================================== satın alma kuralları
        void KurallarPenceresi()
        {
            const string B = "SatinAlmaTespit";
            Form f = KucukPencere("Satın alma tespit kuralları", 640, 600);
            TableLayoutPanel t = new TableLayoutPanel(); t.Dock = DockStyle.Fill; t.ColumnCount = 1; t.Padding = new Padding(4); t.AutoScroll = true;

            Label l0 = Aciklama("Bir parça aşağıdaki kurallardan biri tutarsa otomatik SATINALMA sayılır ve geometrisi okunmaz (büyük montajlarda analiz çok hızlanır). " +
                "Parçada IMALAT özelliği varsa (ör. TORNA) her zaman o geçerlidir. Toolbox, satın alma klasörleri ve FIYAT özelliği de satın alma sayılır.");
            CheckBox cOz = new CheckBox(); cOz.Text = "Özellik değerine göre tespit et (Property Tab Builder alanları)"; cOz.AutoSize = true; cOz.Font = Tema.Yazi(9.5f, FontStyle.Bold);
            cOz.Checked = ay.S(B, "OzellikKurali", 1) > 0;
            Label l1 = Aciklama("Bakılacak özellik adları ( | ile ayırın, * = tüm özellikler):");
            TextBox tAd = CokSatir(ay.Y(B, "OzellikAdlari", Hesaplayici.VarsayilanOzellikAdlari), 54);
            Label l2 = Aciklama("Bu değerlerden biri geçiyorsa satın alma ( | ile ayırın, büyük/küçük harf ve Türkçe karakter fark etmez):");
            TextBox tDeger = CokSatir(ay.Y(B, "Degerler", Hesaplayici.VarsayilanDegerler), 54);

            // bu montajdaki olası özellik adları
            Label l3 = Aciklama("Bu montajda bulunan özellikler (tıklayınca listeye eklenir):");
            FlowLayoutPanel cipler = new FlowLayoutPanel(); cipler.AutoSize = true; cipler.MaximumSize = new Size(600, 120); cipler.AutoScroll = true; cipler.Width = 600;
            foreach (string ad in ozellikAdlari)
            {
                LinkLabel ll = new LinkLabel(); ll.Text = ad; ll.AutoSize = true; ll.Margin = new Padding(0, 0, 10, 2);
                ll.LinkColor = Tema.Vurgu;
                string a = ad;
                ll.LinkClicked += delegate { if (!("|" + tAd.Text + "|").ToLower(TRK).Contains("|" + a.ToLower(TRK) + "|")) tAd.Text = tAd.Text.TrimEnd('|') + "|" + a; };
                cipler.Controls.Add(ll);
            }

            CheckBox cKod = new CheckBox(); cKod.Text = "Stok kodu desenine göre tespit et (dosya adının başı)"; cKod.AutoSize = true; cKod.Font = Tema.Yazi(9.5f, FontStyle.Bold);
            cKod.Checked = ay.S(B, "StokKoduKurali", 1) > 0;
            Label l4 = Aciklama("Desen (regex). Varsayılan: S + 3 harf + 4 rakam → SCVT0008, SRUL0011, SPUL0006 ...");
            TextBox tKod = new TextBox(); tKod.Text = ay.Y(B, "StokKoduDeseni", Hesaplayici.VarsayilanStokKodu); tKod.Width = 600; tKod.Font = new Font("Consolas", 10f);
            CheckBox cGeo = new CheckBox(); cGeo.Text = "Satın alma parçalarının geometrisini okuma (hızlı)"; cGeo.AutoSize = true;
            cGeo.Checked = ay.S(B, "GeometriAtla", 1) > 0;
            Label onizleme = Aciklama(""); onizleme.ForeColor = Tema.Basari; onizleme.Font = Tema.Yazi(9f, FontStyle.Bold);

            Action dene = delegate
            {
                // geçici ayarla say
                string[] eski = { ay.Y(B, "OzellikKurali", "1"), ay.Y(B, "OzellikAdlari", Hesaplayici.VarsayilanOzellikAdlari), ay.Y(B, "Degerler", Hesaplayici.VarsayilanDegerler),
                                  ay.Y(B, "StokKoduKurali", "1"), ay.Y(B, "StokKoduDeseni", Hesaplayici.VarsayilanStokKodu) };
                KurallariYaz(cOz.Checked, tAd.Text, tDeger.Text, cKod.Checked, tKod.Text, cGeo.Checked);
                int n = 0, toplam = 0;
                foreach (Kalem k in kalemler) { string ne; toplam++; if (Hesaplayici.SatinAlmaMi(k.P, ay, out ne)) n++; }
                KurallariYaz(eski[0] != "0", eski[1], eski[2], eski[3] != "0", eski[4], cGeo.Checked);
                onizleme.Text = kalemler.Count == 0 ? "Önizleme için önce analiz yapın." : string.Format("Bu kurallarla {0} / {1} kalem satın alma sayılır.", n, toplam);
            };
            Button bDene = TemaButon("Önizle", false); bDene.Click += delegate { dene(); };

            foreach (Control c in new Control[] { l0, cOz, l1, tAd, l2, tDeger, l3, cipler, cKod, l4, tKod, cGeo, bDene, onizleme }) t.Controls.Add(c);

            FlowLayoutPanel alt = new FlowLayoutPanel(); alt.Dock = DockStyle.Bottom; alt.Height = 42; alt.FlowDirection = FlowDirection.RightToLeft; alt.Padding = new Padding(0, 6, 0, 0);
            Button tamam = TemaButon("Kaydet ve uygula", true); Button iptal = TemaButon("İptal", false); Button varsayilan = TemaButon("Varsayılanlar", false);
            alt.Controls.Add(tamam); alt.Controls.Add(iptal); alt.Controls.Add(varsayilan);
            varsayilan.Click += delegate { tAd.Text = Hesaplayici.VarsayilanOzellikAdlari; tDeger.Text = Hesaplayici.VarsayilanDegerler; tKod.Text = Hesaplayici.VarsayilanStokKodu; cOz.Checked = cKod.Checked = cGeo.Checked = true; };
            iptal.Click += delegate { f.Close(); };
            tamam.Click += delegate
            {
                try { new System.Text.RegularExpressions.Regex(tKod.Text); }
                catch (Exception ex) { MessageBox.Show(f, "Stok kodu deseni geçersiz: " + ex.Message, "KolayMaliyet"); return; }
                KurallariYaz(cOz.Checked, tAd.Text, tDeger.Text, cKod.Checked, tKod.Text, cGeo.Checked);
                f.Close();
                KurallariUygula();
            };
            f.Controls.Add(t); f.Controls.Add(alt);
            f.Shown += delegate { dene(); };
            f.ShowDialog(this);
        }

        void KurallariYaz(bool oz, string adlar, string degerler, bool kod, string desen, bool geo)
        {
            const string B = "SatinAlmaTespit";
            ay.Ini.Yaz(B, "OzellikKurali", oz ? "1" : "0");
            ay.Ini.Yaz(B, "OzellikAdlari", Tek(adlar));
            ay.Ini.Yaz(B, "Degerler", Tek(degerler));
            ay.Ini.Yaz(B, "StokKoduKurali", kod ? "1" : "0");
            ay.Ini.Yaz(B, "StokKoduDeseni", desen.Trim());
            ay.Ini.Yaz(B, "GeometriAtla", geo ? "1" : "0");
        }

        static string Tek(string s) { return s.Replace("\r", "").Replace("\n", "|").Replace("||", "|").Trim('|', ' '); }

        /// <summary>Elle tip seçilmemiş tüm satırların tipini kurallara göre yeniden belirler</summary>
        void KurallariUygula()
        {
            if (kalemler.Count == 0) return;
            Cursor = Cursors.WaitCursor;
            int degisen = 0;
            foreach (DataGridViewRow row in grid.Rows)
            {
                Kalem k = row.Tag as Kalem;
                if (k == null || !string.IsNullOrEmpty(k.ElleTip)) continue;
                string eski = k.S.Tip;
                k.S = HesaplaKalem(k, null);
                if (k.S.Tip != eski) degisen++;
                SatirYaz(row);
            }
            Cursor = Cursors.Default;
            OzetGuncelle();
            Durum(string.Format("Kurallar uygulandı: {0} kalemin tipi değişti (elle seçilen tiplere dokunulmadı).", degisen));
            InternetFiyatSor(false);
        }

        // ================================================================== kart tıklama filtreleri
        void KartFiltreleri()
        {
            KartTiklama(kEksik, "Sadece fiyatı eksik kalemleri göster / tekrar tıklayınca hepsini göster", delegate
            {
                sadeceEksik = !sadeceEksik;
                FiltreUygula();
            });
            KartTiklama(kSatin, "Sadece satın alma kalemlerini göster", delegate { TipFiltresi(Tipler.SATINALMA); });
            KartTiklama(kMalzeme, "Satın alma dışındaki (imal edilen) kalemleri göster", delegate
            {
                HashSet<string> h = new HashSet<string>(new string[] { Tipler.TORNA, Tipler.FREZE, Tipler.SAC, Tipler.KAYNAK, Tipler.DOKUM });
                filtreler[C_TIP] = h; FiltreUygula();
            });
            KartTiklama(kSarf, "Sac ve kaynak kalemlerini göster", delegate
            {
                filtreler[C_TIP] = new HashSet<string>(new string[] { Tipler.SAC, Tipler.KAYNAK }); FiltreUygula();
            });
            KartTiklama(kTezgah, "Torna ve freze kalemlerini göster (en uzun süre üstte)", delegate
            {
                filtreler[C_TIP] = new HashSet<string>(new string[] { Tipler.TORNA, Tipler.FREZE }); FiltreUygula(); Sirala(C_DK, true);
            });
            KartTiklama(kToplam, "Tüm filtreleri kaldır, en pahalı kalem üstte", delegate
            {
                FiltreleriTemizle(); Sirala(C_TOP, true);
            });
        }

        void TipFiltresi(string tip)
        {
            filtreler[C_TIP] = new HashSet<string>(new string[] { tip });
            FiltreUygula();
        }

        void KartTiklama(OzetKarti k, string ipucu, Action a)
        {
            k.Cursor = Cursors.Hand;
            ToolTip tt = new ToolTip(); tt.SetToolTip(k, ipucu);
            k.Click += delegate { if (grid.Rows.Count > 0) a(); };
        }

        // ================================================================== analiz iptali
        void AnalizButonuDurumu(bool suruyor)
        {
            analizSuruyor = suruyor;
            if (bAnalizButon == null) return;
            bAnalizButon.Text = suruyor ? "  Durdur (Esc)" : "  Montajı Analiz Et";
            bAnalizButon.BackColor = suruyor ? Tema.Hata : Tema.Vurgu;
            bAnalizButon.FlatAppearance.MouseOverBackColor = suruyor ? Color.FromArgb(185, 28, 28) : Tema.VurguKoyu;
            bAnalizButon.Image = Tema.Ikon(suruyor ? "\uE71A" : Tema.G_OYNAT, Color.White, 20);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape && analizSuruyor) { iptalIstendi = true; lblDurum.Text = "Durduruluyor..."; return true; }
            if (keyData == (Keys.Control | Keys.F) && txtAra != null) { txtAra.Focus(); txtAra.SelectAll(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        // ================================================================== küçük yardımcılar
        Form KucukPencere(string baslik, int w, int h)
        {
            Form f = new Form();
            f.Text = baslik; f.Size = new Size(w, h); f.StartPosition = FormStartPosition.CenterParent;
            f.Font = Tema.Yazi(9f, FontStyle.Regular); f.BackColor = Color.White; f.Padding = new Padding(12);
            f.MinimizeBox = false; f.ShowInTaskbar = false;
            return f;
        }

        static Button TemaButon(string yazi, bool ana)
        {
            Button b = new Button(); b.Text = yazi; b.AutoSize = true; b.MinimumSize = new Size(90, 30); b.Padding = new Padding(8, 0, 8, 0);
            b.FlatStyle = FlatStyle.Flat; b.Font = Tema.Yazi(9f, ana ? FontStyle.Bold : FontStyle.Regular); b.Margin = new Padding(6, 0, 0, 0);
            b.BackColor = ana ? Tema.Vurgu : Color.White; b.ForeColor = ana ? Color.White : Tema.Metin;
            b.FlatAppearance.BorderColor = ana ? Tema.Vurgu : Tema.Cizgi;
            return b;
        }

        static Label Aciklama(string s)
        {
            Label l = new Label(); l.Text = s; l.AutoSize = true; l.MaximumSize = new Size(600, 0); l.ForeColor = Tema.SoluK; l.Margin = new Padding(0, 8, 0, 2);
            return l;
        }

        static TextBox CokSatir(string s, int h)
        {
            TextBox t = new TextBox(); t.Multiline = true; t.Text = s; t.Width = 600; t.Height = h; t.ScrollBars = ScrollBars.Vertical; t.Font = Tema.Yazi(9f, FontStyle.Regular);
            return t;
        }
    }
}
