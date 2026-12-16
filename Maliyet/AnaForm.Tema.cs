// KolayMaliyet - Ana pencere: tema, ikonlar, özet kartları, tablo görünümü
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Reflection;
using System.Windows.Forms;

namespace KolayMaliyet
{
    static class Tema
    {
        public static readonly Color Lacivert = Color.FromArgb(24, 34, 56);
        public static readonly Color Lacivert2 = Color.FromArgb(38, 52, 82);
        public static readonly Color Vurgu = Color.FromArgb(37, 99, 235);
        public static readonly Color VurguKoyu = Color.FromArgb(29, 78, 216);
        public static readonly Color Zemin = Color.FromArgb(243, 245, 249);
        public static readonly Color Kart = Color.White;
        public static readonly Color Cizgi = Color.FromArgb(226, 230, 237);
        public static readonly Color Metin = Color.FromArgb(30, 41, 59);
        public static readonly Color SoluK = Color.FromArgb(100, 116, 139);
        public static readonly Color Basari = Color.FromArgb(22, 163, 74);
        public static readonly Color Uyari = Color.FromArgb(217, 119, 6);
        public static readonly Color Hata = Color.FromArgb(220, 38, 38);
        public static readonly Color SatirAlt = Color.FromArgb(248, 250, 252);
        public static readonly Color Secim = Color.FromArgb(219, 234, 254);
        public static readonly Color EksikFiyat = Color.FromArgb(255, 246, 214);
        public static readonly Color EksikHucre = Color.FromArgb(254, 226, 160);
        public static readonly Color InternetHucre = Color.FromArgb(214, 245, 222);
        public static readonly Color ElleHucre = Color.FromArgb(239, 246, 255);
        public static readonly Color Haric = Color.FromArgb(241, 243, 246);

        public static Font Yazi(float boy, FontStyle st) { return new Font("Segoe UI", boy, st); }

        public static Color TipRengi(string tip)
        {
            switch (tip)
            {
                case Tipler.TORNA: return Color.FromArgb(37, 99, 235);
                case Tipler.FREZE: return Color.FromArgb(124, 58, 237);
                case Tipler.SAC: return Color.FromArgb(234, 88, 12);
                case Tipler.KAYNAK: return Color.FromArgb(220, 38, 38);
                case Tipler.SATINALMA: return Color.FromArgb(22, 163, 74);
                case Tipler.DOKUM: return Color.FromArgb(146, 64, 14);
                default: return Color.FromArgb(148, 163, 184);
            }
        }

        public static string TipAdi(string tip)
        {
            switch (tip)
            {
                case Tipler.TORNA: return "Torna";
                case Tipler.FREZE: return "Freze";
                case Tipler.SAC: return "Sac";
                case Tipler.KAYNAK: return "Kaynak";
                case Tipler.SATINALMA: return "Satın alma";
                case Tipler.DOKUM: return "Döküm";
                case Tipler.HARIC: return "Hariç";
                default: return tip ?? "";
            }
        }

        // ------------------------------------------------------------------ ikonlar (Windows simge yazı tipi)
        static string ikonFont;
        static string IkonFontu()
        {
            if (ikonFont != null) return ikonFont;
            ikonFont = "";
            using (InstalledFontCollection fc = new InstalledFontCollection())
                foreach (FontFamily f in fc.Families)
                {
                    if (f.Name == "Segoe Fluent Icons") { ikonFont = f.Name; break; }
                    if (f.Name == "Segoe MDL2 Assets") ikonFont = f.Name;
                }
            return ikonFont;
        }

        public static Image Ikon(string glif, Color renk, int boy)
        {
            string f = IkonFontu();
            if (f.Length == 0 || string.IsNullOrEmpty(glif)) return null;
            Bitmap b = new Bitmap(boy, boy);
            using (Graphics g = Graphics.FromImage(b))
            using (Font fn = new Font(f, boy * 0.62f, FontStyle.Regular, GraphicsUnit.Pixel))
            using (SolidBrush br = new SolidBrush(renk))
            {
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                StringFormat sf = new StringFormat(); sf.Alignment = StringAlignment.Center; sf.LineAlignment = StringAlignment.Center;
                g.DrawString(glif, fn, br, new RectangleF(0, 0, boy, boy), sf);
            }
            return b;
        }

        // Segoe MDL2 / Fluent simge kodları
        public const string G_OYNAT = "\uE768", G_YENILE = "\uE72C", G_SIMSEK = "\uE945", G_FATURA = "\uE8EF", G_DUNYA = "\uE774",
            G_KAYDET = "\uE74E", G_LISTE = "\uE8FD", G_FILTRE = "\uE71C", G_FILTRE_SIL = "\uE894", G_ETIKET = "\uE8EC",
            G_TABLO = "\uE80A", G_RAPOR = "\uE9F9", G_AYAR = "\uE713", G_KLASOR = "\uE8B7", G_AC = "\uE8E5";

        public static void CiftTampon(Control c)
        {
            try
            {
                typeof(Control).InvokeMember("DoubleBuffered", BindingFlags.SetProperty | BindingFlags.Instance | BindingFlags.NonPublic, null, c, new object[] { true });
            }
            catch { }
        }

        public static GraphicsPath Yuvarlak(Rectangle r, int yc)
        {
            GraphicsPath p = new GraphicsPath();
            int d = yc * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    /// <summary>Araç çubuğu: düz, beyaz, ince çizgili</summary>
    class TemaRenkleri : ProfessionalColorTable
    {
        public override Color ToolStripGradientBegin { get { return Color.White; } }
        public override Color ToolStripGradientMiddle { get { return Color.White; } }
        public override Color ToolStripGradientEnd { get { return Color.White; } }
        public override Color ToolStripBorder { get { return Tema.Cizgi; } }
        public override Color ButtonSelectedHighlight { get { return Tema.Secim; } }
        public override Color ButtonSelectedGradientBegin { get { return Tema.Secim; } }
        public override Color ButtonSelectedGradientMiddle { get { return Tema.Secim; } }
        public override Color ButtonSelectedGradientEnd { get { return Tema.Secim; } }
        public override Color ButtonSelectedBorder { get { return Color.FromArgb(147, 197, 253); } }
        public override Color ButtonPressedGradientBegin { get { return Color.FromArgb(191, 219, 254); } }
        public override Color ButtonPressedGradientMiddle { get { return Color.FromArgb(191, 219, 254); } }
        public override Color ButtonPressedGradientEnd { get { return Color.FromArgb(191, 219, 254); } }
        public override Color MenuItemSelected { get { return Tema.Secim; } }
        public override Color MenuItemBorder { get { return Color.FromArgb(147, 197, 253); } }
        public override Color MenuBorder { get { return Tema.Cizgi; } }
        public override Color SeparatorDark { get { return Tema.Cizgi; } }
        public override Color SeparatorLight { get { return Color.White; } }
        public override Color ImageMarginGradientBegin { get { return Color.White; } }
        public override Color ImageMarginGradientMiddle { get { return Color.White; } }
        public override Color ImageMarginGradientEnd { get { return Color.White; } }
        public override Color StatusStripGradientBegin { get { return Color.White; } }
        public override Color StatusStripGradientEnd { get { return Color.White; } }
    }

    class TemaCizici : ToolStripProfessionalRenderer
    {
        public TemaCizici() : base(new TemaRenkleri()) { RoundedEdges = false; }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using (Pen p = new Pen(Tema.Cizgi)) e.Graphics.DrawLine(p, 0, e.AffectedBounds.Bottom - 1, e.AffectedBounds.Right, e.AffectedBounds.Bottom - 1);
        }
    }

    /// <summary>Özet kartı: üstte küçük başlık, altta büyük değer, solda renkli şerit</summary>
    class OzetKarti : Panel
    {
        string baslik = "", deger = "-", alt = "";
        Color renk;
        bool vurgulu;
        public OzetKarti(string b, Color r, int gen, bool vurgu)
        {
            baslik = b; renk = r; vurgulu = vurgu;
            Size = new Size(gen, 66);
            Margin = new Padding(0, 0, 10, 0);
            BackColor = vurgu ? Tema.Lacivert : Tema.Kart;
            Tema.CiftTampon(this);
        }
        public void Ayarla(string d, string a, Color? r)
        {
            deger = d; alt = a ?? "";
            if (r.HasValue) renk = r.Value;
            Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            if (!vurgulu) using (Pen p = new Pen(Tema.Cizgi)) g.DrawRectangle(p, r);
            using (SolidBrush b = new SolidBrush(renk)) g.FillRectangle(b, 0, 0, 4, Height);
            Color yaz = vurgulu ? Color.White : Tema.Metin;
            Color sol = vurgulu ? Color.FromArgb(180, 196, 220) : Tema.SoluK;
            using (Font f1 = Tema.Yazi(8f, FontStyle.Bold))
            using (Font f2 = Tema.Yazi(vurgulu ? 15f : 13f, FontStyle.Bold))
            using (Font f3 = Tema.Yazi(8f, FontStyle.Regular))
            using (SolidBrush b1 = new SolidBrush(sol))
            using (SolidBrush b2 = new SolidBrush(yaz))
            {
                g.DrawString(baslik.ToUpper(new System.Globalization.CultureInfo("tr-TR")), f1, b1, 12, 7);
                g.DrawString(deger, f2, b2, 11, 22);
                if (alt.Length > 0) g.DrawString(alt, f3, b1, 12, Height - 18);
            }
        }
    }

    public partial class AnaForm
    {
        OzetKarti kToplam, kMalzeme, kSatin, kElektrik, kSarf, kIscilik, kTezgah, kKalem, kEksik;
        Label lblBaslikAlt;
        ToolStripStatusLabel lblFiltre;

        ToolStripButton EkleIkon(ToolStrip ts, string ad, string glif, string ipucu, EventHandler h)
        {
            ToolStripButton b = new ToolStripButton(ad);
            Image im = Tema.Ikon(glif, Tema.Lacivert2, 20);
            if (im != null) { b.Image = im; b.DisplayStyle = ToolStripItemDisplayStyle.ImageAndText; }
            b.TextImageRelation = TextImageRelation.ImageBeforeText;
            b.ToolTipText = ipucu;
            b.Padding = new Padding(4, 2, 4, 2);
            b.Click += delegate(object s, EventArgs e) { try { if (grid != null && grid.IsCurrentCellInEditMode) grid.EndEdit(); } catch { } h(s, e); };
            ts.Items.Add(b);
            return b;
        }

        static ToolStripLabel GrupEtiketi(string s)
        {
            ToolStripLabel l = new ToolStripLabel(s.ToUpper(new System.Globalization.CultureInfo("tr-TR")));
            l.ForeColor = Tema.SoluK;
            l.Font = Tema.Yazi(7.5f, FontStyle.Bold);
            l.Margin = new Padding(8, 1, 2, 2);
            return l;
        }

        static Label Baslikli(string s)
        {
            Label l = new Label(); l.Text = s; l.AutoSize = true; l.ForeColor = Tema.SoluK;
            l.Font = Tema.Yazi(8.5f, FontStyle.Regular); l.Margin = new Padding(14, 9, 4, 0);
            return l;
        }

        static TextBox SayiKutusu(string s, int w)
        {
            TextBox t = new TextBox(); t.Text = s; t.Width = w; t.TextAlign = HorizontalAlignment.Right;
            t.BorderStyle = BorderStyle.FixedSingle; t.Font = Tema.Yazi(9.5f, FontStyle.Bold); t.Margin = new Padding(0, 6, 2, 0);
            t.ForeColor = Tema.Metin;
            return t;
        }

        void GridTemasi()
        {
            Tema.CiftTampon(grid);
            grid.BorderStyle = BorderStyle.None;
            grid.BackgroundColor = Color.White;
            grid.GridColor = Tema.Cizgi;
            grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            grid.EnableHeadersVisualStyles = false;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            grid.ColumnHeadersHeight = 38;
            grid.ColumnHeadersDefaultCellStyle.BackColor = Tema.Lacivert2;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Tema.Lacivert2;
            grid.ColumnHeadersDefaultCellStyle.Font = Tema.Yazi(8.5f, FontStyle.Bold);
            grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
            grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
            grid.DefaultCellStyle.Font = Tema.Yazi(9f, FontStyle.Regular);
            grid.DefaultCellStyle.ForeColor = Tema.Metin;
            grid.DefaultCellStyle.SelectionBackColor = Tema.Secim;
            grid.DefaultCellStyle.SelectionForeColor = Tema.Metin;
            grid.DefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
            grid.AlternatingRowsDefaultCellStyle.BackColor = Tema.SatirAlt;
            grid.RowTemplate.Height = 28;
            grid.CellPainting += TipHucresiCiz;
            grid.Paint += BosTabloCiz;
        }

        /// <summary>İmalat tipi hücresini renkli etiket olarak çiz</summary>
        void TipHucresiCiz(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || grid.Columns[e.ColumnIndex].Name != C_TIP) return;
            e.PaintBackground(e.CellBounds, true);
            string tip = e.Value == null ? "" : e.Value.ToString();
            if (tip.Length > 0)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Color c = Tema.TipRengi(tip);
                string ad = Tema.TipAdi(tip);
                using (Font f = Tema.Yazi(8f, FontStyle.Bold))
                {
                    SizeF sz = g.MeasureString(ad, f);
                    Rectangle r = new Rectangle(e.CellBounds.X + 6, e.CellBounds.Y + (e.CellBounds.Height - 18) / 2, (int)sz.Width + 14, 18);
                    using (GraphicsPath p = Tema.Yuvarlak(r, 9))
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(30, c)))
                    using (Pen pn = new Pen(Color.FromArgb(120, c)))
                    {
                        g.FillPath(b, p); g.DrawPath(pn, p);
                    }
                    using (SolidBrush tb = new SolidBrush(c))
                        g.DrawString(ad, f, tb, r.X + 7, r.Y + (18 - sz.Height) / 2 + 0.5f);
                }
                // açılır ok
                using (SolidBrush ob = new SolidBrush(Tema.SoluK))
                {
                    int x = e.CellBounds.Right - 14, y = e.CellBounds.Y + e.CellBounds.Height / 2 - 2;
                    e.Graphics.FillPolygon(ob, new Point[] { new Point(x, y), new Point(x + 7, y), new Point(x + 3, y + 4) });
                }
            }
            e.Handled = true;
        }

        void BosTabloCiz(object sender, PaintEventArgs e)
        {
            if (grid.Rows.Count > 0) return;
            Rectangle r = grid.ClientRectangle;
            r.Y += grid.ColumnHeadersHeight; r.Height -= grid.ColumnHeadersHeight;
            using (Font f1 = Tema.Yazi(13f, FontStyle.Bold))
            using (Font f2 = Tema.Yazi(9.5f, FontStyle.Regular))
            using (SolidBrush b1 = new SolidBrush(Tema.Metin))
            using (SolidBrush b2 = new SolidBrush(Tema.SoluK))
            {
                StringFormat sf = new StringFormat(); sf.Alignment = StringAlignment.Center;
                int y = r.Y + r.Height / 2 - 40;
                e.Graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                e.Graphics.DrawString("Henüz analiz yapılmadı", f1, b1, new RectangleF(r.X, y, r.Width, 30), sf);
                e.Graphics.DrawString("SolidWorks'te montajı açın ve sağ üstteki  ▶ Montajı Analiz Et  butonuna basın.\r\n" +
                    "Satır başlıklarına tıklayarak sıralayıp filtreleyebilir, satıra sağ tıklayarak parçayı SolidWorks'te açabilirsiniz.",
                    f2, b2, new RectangleF(r.X, y + 34, r.Width, 60), sf);
            }
        }

        FlowLayoutPanel KartlariKur()
        {
            FlowLayoutPanel f = new FlowLayoutPanel();
            f.Dock = DockStyle.Top; f.Height = 84; f.Padding = new Padding(12, 9, 12, 9);
            f.BackColor = Tema.Zemin; f.WrapContents = false; f.AutoScroll = false;
            kToplam = new OzetKarti("Genel toplam", Tema.Vurgu, 200, true);
            kMalzeme = new OzetKarti("Malzeme", Tema.TipRengi(Tipler.TORNA), 140, false);
            kSatin = new OzetKarti("Satın alma", Tema.TipRengi(Tipler.SATINALMA), 140, false);
            kElektrik = new OzetKarti("Elektrik", Color.FromArgb(234, 179, 8), 130, false);
            kSarf = new OzetKarti("Sarf / fason", Tema.TipRengi(Tipler.SAC), 130, false);
            kIscilik = new OzetKarti("İşçilik (elle)", Color.FromArgb(100, 116, 139), 130, false);
            kTezgah = new OzetKarti("Tezgah süresi", Tema.TipRengi(Tipler.FREZE), 120, false);
            kKalem = new OzetKarti("Kalem / adet", Tema.Lacivert2, 110, false);
            kEksik = new OzetKarti("Eksik fiyat", Tema.Basari, 110, false);
            OzetKarti[] hepsi = new OzetKarti[] { kToplam, kMalzeme, kSatin, kElektrik, kSarf, kIscilik, kTezgah, kKalem, kEksik };
            foreach (OzetKarti k in hepsi) f.Controls.Add(k);
            // kartları pencere genişliğine yay (genel toplam 1,6 kat)
            f.Resize += delegate
            {
                int bosluk = 10, adet = hepsi.Length;
                int kullanilabilir = f.ClientSize.Width - f.Padding.Horizontal - bosluk * (adet - 1) - 2;
                double birim = kullanilabilir / (adet - 1 + 1.6);
                if (birim < 90) birim = 90;
                for (int i = 0; i < adet; i++)
                {
                    hepsi[i].Width = (int)(i == 0 ? birim * 1.6 : birim);
                    hepsi[i].Margin = new Padding(0, 0, i == adet - 1 ? 0 : bosluk, 0);
                }
            };
            return f;
        }
    }
}
