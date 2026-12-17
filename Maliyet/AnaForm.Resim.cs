// KolayMaliyet - Parça resimleri (tabloda küçük resim, detayda büyük resim) ve sıra numarası
// Kaynak: 1) SolidWorks dosyasının kayıtlı önizlemesi (GetPreviewBitmapFile, pencere açmaz)
//         2) Windows Gezgini küçük resmi (SolidWorks kabuk eklentisi)
// Resimler sadece ekranda görünen satırlar için, arka planda sırayla üretilir ve diskte saklanır.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;
using SolidWorks.Interop.sldworks;

namespace KolayMaliyet
{
    public partial class AnaForm
    {
        const string C_RESIM = "resim";
        const int KUCUK = 70;          // tablodaki resim (px)
        const int BUYUK = 220;         // diskte saklanan / detaydaki resim (px)
        const int SATIR_RESIMLI = 76, SATIR_RESIMSIZ = 28;
        ToolStripDropDown buyukGoster;
        PictureBox buyukResimKutu;
        Label buyukResimYazi;

        readonly Dictionary<string, Image> kucukResim = new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> resimYok = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly Queue<Kalem> resimKuyruk = new Queue<Kalem>();
        readonly HashSet<string> resimBekleyen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Timer resimZamanlayici;
        Image bekleResmi, yokResmi;
        PictureBox detayResim;
        bool resimlerAcik = true;

        static string ResimAnahtari(Kalem k) { return (k.P.DosyaYolu ?? "") + "|" + (k.P.Konfig ?? ""); }

        string ResimKlasoru { get { return Path.Combine(ay.Klasor, "onizleme"); } }

        string DiskYolu(Kalem k)
        {
            long t = 0;
            try { t = File.GetLastWriteTimeUtc(k.P.DosyaYolu).Ticks; } catch { }
            using (MD5 md5 = MD5.Create())
            {
                byte[] h = md5.ComputeHash(Encoding.UTF8.GetBytes(ResimAnahtari(k).ToLowerInvariant() + "|" + t));
                return Path.Combine(ResimKlasoru, BitConverter.ToString(h).Replace("-", "").Substring(0, 24) + ".png");
            }
        }

        // ================================================================== tablo sütunu
        void ResimSutunuKur()
        {
            resimlerAcik = ay.S("Gorunum", "Resimler", 1) > 0;
            bekleResmi = YerTutucu(false);
            yokResmi = YerTutucu(true);
            DataGridViewImageColumn c = new DataGridViewImageColumn();
            c.Name = C_RESIM; c.HeaderText = "Görünüm"; c.Width = KUCUK + 12;
            c.ImageLayout = DataGridViewImageCellLayout.Zoom;
            c.DefaultCellStyle.NullValue = null;
            c.DefaultCellStyle.Padding = new Padding(3);
            c.SortMode = DataGridViewColumnSortMode.NotSortable;
            c.Resizable = DataGridViewTriState.False;
            c.Visible = resimlerAcik;
            grid.Columns.Insert(grid.Columns[C_NO].Index + 1, c);
            grid.RowTemplate.Height = resimlerAcik ? SATIR_RESIMLI : SATIR_RESIMSIZ;
            grid.CellFormatting += ResimHucresi;
            grid.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && grid.Columns[e.ColumnIndex].Name == C_RESIM)
                {
                    Kalem k = grid.Rows[e.RowIndex].Tag as Kalem;
                    if (k != null) ParcayiAc(k);
                }
            };

            // resmin üzerine gelince büyük önizleme
            buyukResimKutu = new PictureBox(); buyukResimKutu.Size = new Size(BUYUK + 20, BUYUK + 20); buyukResimKutu.SizeMode = PictureBoxSizeMode.Zoom;
            buyukResimKutu.BackColor = Color.White; buyukResimKutu.Padding = new Padding(10);
            buyukResimYazi = new Label(); buyukResimYazi.Dock = DockStyle.Bottom; buyukResimYazi.Height = 22; buyukResimYazi.TextAlign = ContentAlignment.MiddleCenter;
            buyukResimYazi.Font = Tema.Yazi(8.5f, FontStyle.Bold); buyukResimYazi.ForeColor = Tema.Metin; buyukResimYazi.BackColor = Color.White;
            Panel bp = new Panel(); bp.Size = new Size(BUYUK + 20, BUYUK + 42); bp.BackColor = Color.White;
            buyukResimKutu.Dock = DockStyle.Fill;
            bp.Controls.Add(buyukResimKutu); bp.Controls.Add(buyukResimYazi);
            ToolStripControlHost host = new ToolStripControlHost(bp); host.AutoSize = false; host.Size = bp.Size; host.Margin = Padding.Empty; host.Padding = Padding.Empty;
            buyukGoster = new ToolStripDropDown(); buyukGoster.Padding = new Padding(1); buyukGoster.AutoClose = false; buyukGoster.Items.Add(host);
            buyukGoster.BackColor = Tema.Cizgi;
            grid.CellMouseEnter += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex < 0 || e.ColumnIndex < 0 || grid.Columns[e.ColumnIndex].Name != C_RESIM) return;
                Kalem k = grid.Rows[e.RowIndex].Tag as Kalem;
                if (k == null) return;
                Image b = DiskResmi(k);
                if (b == null) return;
                Image eski = buyukResimKutu.Image; buyukResimKutu.Image = b; if (eski != null) eski.Dispose();
                buyukResimYazi.Text = k.P.Ad;
                Rectangle r = grid.GetCellDisplayRectangle(e.ColumnIndex, e.RowIndex, false);
                Point p = grid.PointToScreen(new Point(r.Right + 4, r.Top - 40));
                Rectangle ekran = Screen.FromControl(grid).WorkingArea;
                if (p.Y + bp.Height > ekran.Bottom) p.Y = ekran.Bottom - bp.Height - 4;
                if (p.Y < ekran.Top) p.Y = ekran.Top;
                buyukGoster.Show(p);
            };
            grid.CellMouseLeave += delegate { if (buyukGoster.Visible) buyukGoster.Close(); };
            grid.Scroll += delegate { if (buyukGoster.Visible) buyukGoster.Close(); };

            resimZamanlayici = new Timer(); resimZamanlayici.Interval = 40;
            resimZamanlayici.Tick += ResimUret;
        }

        void ResimDugmesi(ToolStrip ts)
        {
            ToolStripButton b = EkleIkon(ts, "Resimler", "\uEB9F", "Parça resimlerini göster / gizle (5000+ parçada gizlemek tabloyu sıkılaştırır)", delegate { });
            b.CheckOnClick = true; b.Checked = ay.S("Gorunum", "Resimler", 1) > 0;
            b.CheckedChanged += delegate { ResimleriAcKapa(b.Checked); };
        }

        void ResimleriAcKapa(bool acik)
        {
            resimlerAcik = acik;
            try { ay.Ini.Yaz("Gorunum", "Resimler", acik ? "1" : "0"); } catch { }
            grid.SuspendLayout();
            grid.Columns[C_RESIM].Visible = acik;
            int h = acik ? SATIR_RESIMLI : SATIR_RESIMSIZ;
            grid.RowTemplate.Height = h;
            foreach (DataGridViewRow r in grid.Rows) r.Height = h;
            grid.ResumeLayout();
        }

        /// <summary>Resim hücresi çizilirken: hazırsa göster, değilse kuyruğa ekle</summary>
        void ResimHucresi(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || grid.Columns[e.ColumnIndex].Name != C_RESIM) return;
            Kalem k = grid.Rows[e.RowIndex].Tag as Kalem;
            if (k == null) return;
            string a = ResimAnahtari(k);
            Image im;
            if (kucukResim.TryGetValue(a, out im)) e.Value = im;
            else if (resimYok.Contains(a)) e.Value = yokResmi;
            else { e.Value = bekleResmi; ResimIste(k, false); }
            e.FormattingApplied = true;
        }

        void ResimIste(Kalem k, bool oncelikli)
        {
            string a = ResimAnahtari(k);
            if (kucukResim.ContainsKey(a) || resimYok.Contains(a)) return;
            if (resimBekleyen.Add(a) || oncelikli)
            {
                if (oncelikli)
                {
                    // seçili satır: kuyruğun başına
                    List<Kalem> eski = new List<Kalem>(resimKuyruk);
                    resimKuyruk.Clear(); resimKuyruk.Enqueue(k);
                    foreach (Kalem x in eski) if (x != k) resimKuyruk.Enqueue(x);
                }
                else resimKuyruk.Enqueue(k);
            }
            if (resimZamanlayici != null && !resimZamanlayici.Enabled) resimZamanlayici.Start();
        }

        /// <summary>Zamanlayıcı: her adımda ~50 ms bütçeyle birkaç resim üretir (arayüz donmaz)</summary>
        void ResimUret(object sender, EventArgs e)
        {
            if (analizSuruyor) return;
            System.Diagnostics.Stopwatch t = System.Diagnostics.Stopwatch.StartNew();
            bool degisti = false;
            while (resimKuyruk.Count > 0 && t.ElapsedMilliseconds < 50)
            {
                Kalem k = resimKuyruk.Dequeue();
                string a = ResimAnahtari(k);
                resimBekleyen.Remove(a);
                if (kucukResim.ContainsKey(a) || resimYok.Contains(a)) continue;
                Image buyuk = BuyukResim(k);
                if (buyuk == null) resimYok.Add(a);
                else
                {
                    if (kucukResim.Count > 3000) BellekTemizle();
                    kucukResim[a] = Olcekle(buyuk, KUCUK);
                    buyuk.Dispose();
                }
                degisti = true;
            }
            if (degisti && grid.Columns.Contains(C_RESIM)) grid.InvalidateColumn(grid.Columns[C_RESIM].Index);
            if (degisti) DetayResmiGuncelle();
            if (resimKuyruk.Count == 0) resimZamanlayici.Stop();
        }

        void BellekTemizle()
        {
            // ekranda olmayanların küçük resimlerini bırak (diskte duruyor)
            HashSet<string> gorunen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int ilk = Math.Max(0, grid.FirstDisplayedScrollingRowIndex);
            for (int i = ilk; i < Math.Min(grid.Rows.Count, ilk + 200); i++)
            {
                Kalem k = grid.Rows[i].Tag as Kalem;
                if (k != null) gorunen.Add(ResimAnahtari(k));
            }
            foreach (string a in new List<string>(kucukResim.Keys))
                if (!gorunen.Contains(a)) { kucukResim[a].Dispose(); kucukResim.Remove(a); }
        }

        /// <summary>Diskteki önbellekten ya da SolidWorks/Windows'tan BUYUK boyutlu resim</summary>
        Image BuyukResim(Kalem k)
        {
            string disk = DiskYolu(k);
            try
            {
                if (File.Exists(disk))
                    using (FileStream fs = new FileStream(disk, FileMode.Open, FileAccess.Read)) return new Bitmap(Image.FromStream(fs));
            }
            catch { }
            Image ham = null;
            string yol = k.P.DosyaYolu;
            if (string.IsNullOrEmpty(yol) || !File.Exists(yol)) return null;
            // 1) SolidWorks kayıtlı önizlemesi
            try
            {
                if (sw != null)
                {
                    string tmp = Path.Combine(Path.GetTempPath(), "km_onizleme_" + Guid.NewGuid().ToString("N") + ".bmp");
                    bool ok = sw.GetPreviewBitmapFile(yol, k.P.Konfig ?? "", tmp);
                    if ((!ok || !File.Exists(tmp)) && !string.IsNullOrEmpty(k.P.Konfig)) ok = sw.GetPreviewBitmapFile(yol, "", tmp);
                    if (File.Exists(tmp))
                    {
                        using (FileStream fs = new FileStream(tmp, FileMode.Open, FileAccess.Read)) ham = new Bitmap(Image.FromStream(fs));
                        try { File.Delete(tmp); } catch { }
                    }
                }
            }
            catch { ham = null; }
            // 2) Windows Gezgini küçük resmi
            if (ham == null || BosMu(ham)) { if (ham != null) ham.Dispose(); ham = KabukResmi(yol, 256); }
            if (ham == null) return null;
            Image kirp = Kirp(ham);
            ham.Dispose();
            Image sonuc = Olcekle(kirp, BUYUK);
            kirp.Dispose();
            try { Directory.CreateDirectory(ResimKlasoru); sonuc.Save(disk, ImageFormat.Png); } catch { }
            return sonuc;
        }

        // ================================================================== detay panelindeki büyük resim
        Control DetayResimPaneli()
        {
            detayResim = new PictureBox();
            detayResim.Dock = DockStyle.Left; detayResim.Width = BUYUK + 16; detayResim.SizeMode = PictureBoxSizeMode.Zoom;
            detayResim.BackColor = Color.White; detayResim.Padding = new Padding(8);
            detayResim.Cursor = Cursors.Hand;
            new ToolTip().SetToolTip(detayResim, "Çift tıklayınca parça SolidWorks'te açılır");
            detayResim.DoubleClick += delegate { Kalem k = SeciliKalem(); if (k != null) ParcayiAc(k); };
            detayResim.Visible = resimlerAcik;
            return detayResim;
        }

        Image DiskResmi(Kalem k)
        {
            try { string d = DiskYolu(k); if (File.Exists(d)) using (FileStream fs = new FileStream(d, FileMode.Open, FileAccess.Read)) return new Bitmap(Image.FromStream(fs)); } catch { }
            return null;
        }

        Kalem SeciliKalem() { return grid.CurrentRow == null ? null : grid.CurrentRow.Tag as Kalem; }

        void DetayResmiGuncelle()
        {
            if (detayResim == null) return;
            detayResim.Visible = resimlerAcik;
            Kalem k = SeciliKalem();
            Image eski = detayResim.Image;
            if (k == null || !resimlerAcik) { detayResim.Image = null; }
            else
            {
                string a = ResimAnahtari(k);
                if (resimYok.Contains(a)) detayResim.Image = null;
                else if (!kucukResim.ContainsKey(a)) { detayResim.Image = null; ResimIste(k, true); }
                else
                {
                    detayResim.Image = DiskResmi(k);
                }
            }
            if (eski != null && eski != detayResim.Image) eski.Dispose();
        }

        // ================================================================== sıra numarası
        /// <summary>Görünen satırlara ekrandaki sırayla 1..n numara verir (sıralama/filtreden sonra)</summary>
        void Numarala()
        {
            bool eski = yukleniyor; yukleniyor = true;
            int n = 0;
            foreach (DataGridViewRow r in grid.Rows)
                r.Cells[C_NO].Value = r.Visible ? (object)(++n) : null;
            yukleniyor = eski;
        }

        /// <summary>Rapor için: kalemin küçük resmi base64 PNG (yoksa üretir)</summary>
        string ResimBase64(Kalem k)
        {
            try
            {
                Image b = BuyukResim(k);
                if (b == null) return null;
                using (Image kk = Olcekle(b, 96))
                using (MemoryStream ms = new MemoryStream())
                {
                    b.Dispose();
                    kk.Save(ms, ImageFormat.Png);
                    return Convert.ToBase64String(ms.ToArray());
                }
            }
            catch { return null; }
        }

        // ================================================================== görüntü yardımcıları
        static Image Olcekle(Image src, int boy)
        {
            double o = Math.Min((double)boy / src.Width, (double)boy / src.Height);
            if (o > 3) o = 3;   // çok küçük kaynakları aşırı büyütme
            int w = Math.Max(1, (int)(src.Width * o)), h = Math.Max(1, (int)(src.Height * o));
            Bitmap b = new Bitmap(boy, boy);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.Clear(Color.White);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(src, (boy - w) / 2, (boy - h) / 2, w, h);
            }
            return b;
        }

        /// <summary>Önizlemenin kenarındaki düz arka planı kırpar (parça resmi büyük görünsün)</summary>
        static Image Kirp(Image src)
        {
            Bitmap bmp = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp)) { g.Clear(Color.White); g.DrawImage(src, 0, 0, src.Width, src.Height); }
            BitmapData d = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            int[] px = new int[bmp.Width * bmp.Height];
            Marshal.Copy(d.Scan0, px, 0, px.Length);
            bmp.UnlockBits(d);
            int W = bmp.Width, H = bmp.Height;
            Color zemin = Color.FromArgb(px[0]);
            int x0 = W, y0 = H, x1 = -1, y1 = -1;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    Color c = Color.FromArgb(px[y * W + x]);
                    // arka plandan belirgin farklı piksel (degrade arka planlar için eşik 40)
                    Color zz = Color.FromArgb(px[y * W + (x < W / 2 ? 0 : W - 1)]);
                    if (Math.Abs(c.R - zz.R) + Math.Abs(c.G - zz.G) + Math.Abs(c.B - zz.B) > 40)
                    { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
                }
            GC.KeepAlive(zemin);
            if (x1 < 0) return bmp;   // tamamen boş
            int pay = Math.Max(2, Math.Max(x1 - x0, y1 - y0) / 20);
            Rectangle r = Rectangle.FromLTRB(Math.Max(0, x0 - pay), Math.Max(0, y0 - pay), Math.Min(W, x1 + pay + 1), Math.Min(H, y1 + pay + 1));
            Bitmap kirpik = bmp.Clone(r, bmp.PixelFormat);
            bmp.Dispose();
            return kirpik;
        }

        static bool BosMu(Image im)
        {
            try
            {
                Bitmap b = im as Bitmap;
                if (b == null || b.Width < 8) return true;
                Color c0 = b.GetPixel(0, 0);
                int farkli = 0;
                for (int i = 1; i < 16; i++)
                {
                    Color c = b.GetPixel(b.Width * i / 16, b.Height * i / 16);
                    if (Math.Abs(c.R - c0.R) + Math.Abs(c.G - c0.G) + Math.Abs(c.B - c0.B) > 30) farkli++;
                }
                return farkli == 0;
            }
            catch { return true; }
        }

        Image YerTutucu(bool yok)
        {
            Bitmap b = new Bitmap(KUCUK, KUCUK);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.Clear(Color.White);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Image ik = Tema.Ikon(yok ? "\uE7B8" : "\uE916", Color.FromArgb(203, 213, 225), 30);
                if (ik != null) g.DrawImage(ik, (KUCUK - 30) / 2, (KUCUK - 30) / 2);
                else using (Pen p = new Pen(Color.FromArgb(203, 213, 225), 2)) g.DrawRectangle(p, 16, 16, KUCUK - 32, KUCUK - 32);
            }
            return b;
        }

        // ------------------------------------------------------------------ Windows Gezgini küçük resmi
        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItemImageFactory { [PreserveSig] int GetImage(BOYUT size, int flags, out IntPtr phbm); }

        [StructLayout(LayoutKind.Sequential)]
        struct BOYUT { public int cx, cy; }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        static extern void SHCreateItemFromParsingName(string pszPath, IntPtr pbc, [MarshalAs(UnmanagedType.LPStruct)] Guid riid,
            [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory ppv);

        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr hObject);

        static Image KabukResmi(string yol, int boy)
        {
            try
            {
                IShellItemImageFactory f;
                SHCreateItemFromParsingName(yol, IntPtr.Zero, typeof(IShellItemImageFactory).GUID, out f);
                BOYUT s; s.cx = boy; s.cy = boy;
                IntPtr hb;
                // 0x8 = SIIGBF_THUMBNAILONLY (dosya türü simgesi değil, gerçek küçük resim)
                int hr = f.GetImage(s, 0x8, out hb);
                Marshal.ReleaseComObject(f);
                if (hr != 0 || hb == IntPtr.Zero) return null;
                Image im = Image.FromHbitmap(hb);
                DeleteObject(hb);
                return im;
            }
            catch { return null; }
        }
    }
}
