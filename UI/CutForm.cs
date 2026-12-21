using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using KolayExpert.Core;

namespace KolayExpert
{
    /// <summary>Profil kesim optimizasyonu penceresi: parça listesi + parametreler + görsel kesim planı.</summary>
    public class CutForm : Form
    {
        private readonly DataGridView _grid = Ui.Grid(false);
        private readonly TextBox _stocks, _kerf, _trimS, _trimE, _remnant;
        private readonly Label _summary = new Label { Dock = DockStyle.Top, Height = 40, Padding = new Padding(6, 4, 6, 0) };
        private readonly PlanPanel _plan = new PlanPanel();
        private List<KeyValuePair<string, CutResult>> _results = new List<KeyValuePair<string, CutResult>>();
        private readonly Func<List<string[]>> _collect;

        /// <param name="collect">"Modelden Al" düğmesi için: profil, ad, boy (mm), adet satırları döndürür.</param>
        public CutForm(Func<List<string[]>> collect)
        {
            _collect = collect;
            Text = Ui.Title + " - Profil Kesim Optimizasyonu"; Font = Ui.UiFont;
            StartPosition = FormStartPosition.CenterScreen; Size = new Size(1150, 720); MinimumSize = new Size(800, 500);
            Settings s = Settings.Current;

            var prm = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40, Padding = new Padding(6, 6, 6, 0), WrapContents = false };
            _stocks = Ui.Field(prm, "Stok boyları (mm, ; ile):", s.CutStockLengths, 110);
            _kerf = Ui.Field(prm, "Testere payı:", Ui.Fmt(s.CutKerf), 45);
            _trimS = Ui.Field(prm, "Baş kesim:", Ui.Fmt(s.CutTrimStart), 45);
            _trimE = Ui.Field(prm, "Son kesim:", Ui.Fmt(s.CutTrimEnd), 45);
            _remnant = Ui.Field(prm, "Kullanılabilir artık ≥", Ui.Fmt(s.CutMinRemnant), 55);

            _grid.Columns.Add("Profil", "Profil / Malzeme");
            _grid.Columns.Add("Ad", "Parça");
            _grid.Columns.Add("Boy", "Boy (mm)");
            _grid.Columns.Add("Adet", "Adet");
            _grid.Columns[0].FillWeight = 160; _grid.Columns[1].FillWeight = 140;

            var left = new Panel { Dock = DockStyle.Fill };
            var gridBar = Ui.Bar(DockStyle.Bottom);
            gridBar.Controls.Add(Ui.Btn("Modelden Al", (o, e) => Collect(), 105));
            gridBar.Controls.Add(Ui.Btn("Temizle", (o, e) => _grid.Rows.Clear(), 80));
            gridBar.Controls.Add(Ui.Btn("Hesapla", (o, e) => Calculate(), 90));
            left.Controls.Add(_grid); left.Controls.Add(gridBar);

            var right = new Panel { Dock = DockStyle.Fill };
            var resBar = Ui.Bar(DockStyle.Bottom);
            resBar.Controls.Add(Ui.Btn("Excel'e Aktar", (o, e) => Export(), 110));
            right.Controls.Add(_plan); right.Controls.Add(_summary); right.Controls.Add(resBar);

            var split = new SplitContainer { Dock = DockStyle.Fill, SplitterDistance = 430 };
            split.Panel1.Controls.Add(left);
            split.Panel2.Controls.Add(right);
            Controls.Add(split); Controls.Add(prm);
            Shown += (o, e) => { split.SplitterDistance = 440; };
        }

        public void AddRows(IEnumerable<string[]> rows)
        {
            foreach (string[] r in rows) _grid.Rows.Add(r.Cast<object>().ToArray());
        }

        private void Collect()
        {
            if (_collect == null) return;
            Cursor = Cursors.WaitCursor;
            try
            {
                List<string[]> rows = _collect();
                if (rows == null) return;
                if (rows.Count == 0) return;
                _grid.Rows.Clear();
                AddRows(rows);
            }
            finally { Cursor = Cursors.Default; }
        }

        private CutParams ReadParams()
        {
            double[] stocks = (_stocks.Text ?? "").Split(new[] { ';', ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(Ui.Num).ToArray();
            if (stocks.Length == 0 || stocks.Any(x => double.IsNaN(x) || x <= 0)) throw new ArgumentException("Stok boylarını 6000;12000 biçiminde girin.");
            Func<TextBox, string, double> val = (t, n) =>
            {
                double d = Ui.Num(t.Text);
                if (double.IsNaN(d) || d < 0) throw new ArgumentException(n + " için sıfır veya pozitif bir sayı girin.");
                return d;
            };
            var p = new CutParams
            {
                StockLengths = stocks, Kerf = val(_kerf, "Testere payı"), TrimStart = val(_trimS, "Baş kesim"),
                TrimEnd = val(_trimE, "Son kesim"), MinUsableRemnant = val(_remnant, "Kullanılabilir artık")
            };
            Settings s = Settings.Current;
            s.CutStockLengths = string.Join(";", stocks.Select(Ui.Fmt)); s.CutKerf = p.Kerf; s.CutTrimStart = p.TrimStart;
            s.CutTrimEnd = p.TrimEnd; s.CutMinRemnant = p.MinUsableRemnant; s.Save();
            return p;
        }

        private void Calculate()
        {
            CutParams p;
            try { p = ReadParams(); } catch (ArgumentException ex) { Ui.Warn(ex.Message); return; }

            var groups = new Dictionary<string, List<CutPiece>>(StringComparer.CurrentCultureIgnoreCase);
            var order = new List<string>();
            int line = 0;
            foreach (DataGridViewRow r in _grid.Rows)
            {
                if (r.IsNewRow) continue;
                line++;
                string prof = Convert.ToString(r.Cells[0].Value)?.Trim() ?? "";
                string name = Convert.ToString(r.Cells[1].Value)?.Trim() ?? "";
                double len = Ui.Num(Convert.ToString(r.Cells[2].Value));
                double qty = Ui.Num(Convert.ToString(r.Cells[3].Value));
                if (prof == "" && name == "" && double.IsNaN(len)) continue;
                if (double.IsNaN(len) || len <= 0) { Ui.Warn(line + ". satırda boy geçersiz."); return; }
                if (double.IsNaN(qty)) qty = 1;
                if (qty < 0 || qty != Math.Floor(qty)) { Ui.Warn(line + ". satırda adet tam sayı olmalı."); return; }
                if (prof == "") prof = "(profil belirtilmemiş)";
                List<CutPiece> list;
                if (!groups.TryGetValue(prof, out list)) { list = new List<CutPiece>(); groups[prof] = list; order.Add(prof); }
                list.Add(new CutPiece(name == "" ? Ui.Fmt(len) : name, len, (int)qty));
            }
            if (groups.Count == 0) { Ui.Warn("Önce parça listesini doldurun veya 'Modelden Al' ile alın."); return; }

            _results = order.Select(g => new KeyValuePair<string, CutResult>(g, CutOptimizer.Optimize(groups[g], p))).ToList();
            int bars = _results.Sum(x => x.Value.Bars.Count);
            double stock = _results.Sum(x => x.Value.TotalStock), waste = _results.Sum(x => x.Value.Waste), usable = _results.Sum(x => x.Value.UsableRemnant);
            int tooLong = _results.Sum(x => x.Value.TooLong.Count);
            _summary.Text = "Toplam " + bars + " çubuk, " + Ui.Fmt(stock / 1000) + " m stok.  Fire: " + Ui.Fmt(waste / 1000) + " m (%" +
                            Ui.Fmt(stock > 0 ? waste * 100 / stock : 0) + ").  Kullanılabilir artık: " + Ui.Fmt(usable / 1000) + " m." +
                            (tooLong > 0 ? "\r\nDİKKAT: " + tooLong + " parça en uzun stoktan uzun, plana alınmadı." : "");
            _summary.ForeColor = tooLong > 0 ? Color.DarkRed : SystemColors.ControlText;
            _plan.SetResults(_results);
        }

        private void Export()
        {
            if (_results.Count == 0) { Ui.Warn("Önce Hesapla'ya basın."); return; }
            string path = Ui.AskSavePath("Kesim Plani", owner: this);
            if (path == null) return;
            var w = new XlsxWriter { Title = "Profil Kesim Planı  (" + DateTime.Now.ToString("dd.MM.yyyy HH:mm") + ")", SheetName = "Kesim Planı" };
            w.SetHeaders(new[] { "Profil", "Çubuk", "Stok Boy", "Kesimler (mm)", "Parçalar", "Parça Toplam", "Kalan", "Kalan Durumu" });
            w.SetColumnWidth(3, 45); w.SetColumnWidth(4, 50);
            foreach (var g in _results)
            {
                CutResult r = g.Value;
                int i = 0;
                foreach (CutBar b in r.Bars)
                {
                    i++;
                    w.AddRow(new object[]
                    {
                        g.Key, i, b.StockLength, CutOptimizer.Describe(b),
                        string.Join(", ", b.Cuts.GroupBy(c => c.Name).Select(x => x.Key + (x.Count() > 1 ? " ×" + x.Count() : ""))),
                        b.PiecesLength, Math.Round(b.Remaining, 1), b.Remaining >= r.Params.MinUsableRemnant ? "Artık" : "Fire"
                    });
                }
                foreach (CutPiece c in r.TooLong)
                    w.AddRow(new object[] { g.Key, "-", "", Ui.Fmt(c.Length), c.Name, "", "", "STOKTAN UZUN" });
            }
            foreach (var g in _results)
            {
                CutResult r = g.Value;
                foreach (var st in r.Bars.GroupBy(b => b.StockLength).OrderBy(x => x.Key))
                    w.AddFooterLine(g.Key, "Sipariş: " + st.Count() + " × " + Ui.Fmt(st.Key) + " mm", "",
                        "Fire %" + Ui.Fmt(r.WastePercent));
            }
            Ui.OpenFile(Ui.SaveXlsx(w, path));
        }

        /// <summary>Çubukları yatay şeritler olarak çizer.</summary>
        private class PlanPanel : Panel
        {
            private List<KeyValuePair<string, CutResult>> _res = new List<KeyValuePair<string, CutResult>>();
            private const int RowH = 24, Gap = 6, HeadH = 22, X0 = 40;

            public PlanPanel() { Dock = DockStyle.Fill; AutoScroll = true; DoubleBuffered = true; BackColor = Color.White; }

            public void SetResults(List<KeyValuePair<string, CutResult>> r)
            {
                _res = r;
                int h = 10 + r.Sum(x => HeadH + x.Value.Bars.Count * (RowH + Gap) + 10);
                AutoScrollMinSize = new Size(0, h);
                Invalidate();
            }

            protected override void OnResize(EventArgs e) { base.OnResize(e); Invalidate(); }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                if (_res.Count == 0) return;
                Graphics g = e.Graphics;
                g.TranslateTransform(AutoScrollPosition.X, AutoScrollPosition.Y);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                double maxStock = _res.SelectMany(x => x.Value.Bars).Select(b => b.StockLength).DefaultIfEmpty(1).Max();
                float width = Math.Max(100, ClientSize.Width - X0 - 20);
                double k = width / maxStock;
                var font = new Font("Segoe UI", 8f);
                var bold = new Font("Segoe UI", 9f, FontStyle.Bold);
                var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.None, FormatFlags = StringFormatFlags.NoWrap };
                int y = 10;
                foreach (var grp in _res)
                {
                    CutResult r = grp.Value;
                    g.DrawString(grp.Key + "  —  " + r.Bars.Count + " çubuk, fire %" + Ui.Fmt(r.WastePercent), bold, Brushes.Black, 6, y);
                    y += HeadH;
                    int n = 0;
                    foreach (CutBar b in r.Bars)
                    {
                        n++;
                        g.DrawString(n.ToString(), font, Brushes.Gray, 8, y + 5);
                        float x = X0;
                        float bw = (float)(b.StockLength * k);
                        g.FillRectangle(Brushes.Gainsboro, x, y, bw, RowH);
                        x += (float)(r.Params.TrimStart * k);
                        for (int i = 0; i < b.Cuts.Count; i++)
                        {
                            if (i > 0) x += (float)(r.Params.Kerf * k);
                            CutPiece c = b.Cuts[i];
                            float w = (float)(c.Length * k);
                            var rect = new RectangleF(x, y, w, RowH);
                            using (var br = new SolidBrush(ColorFor(c.Length))) g.FillRectangle(br, rect);
                            g.DrawRectangle(Pens.White, rect.X, rect.Y, rect.Width, rect.Height);
                            string label = Ui.Fmt(c.Length);
                            if (g.MeasureString(label, font).Width < w - 2) g.DrawString(label, font, Brushes.White, rect, sf);
                            x += w;
                        }
                        float remX = (float)(X0 + (b.StockLength - r.Params.TrimEnd - b.Remaining) * k);
                        float remW = (float)(b.Remaining * k);
                        if (remW > 0.5f)
                        {
                            bool usable = b.Remaining >= r.Params.MinUsableRemnant;
                            var rr = new RectangleF(remX, y, remW, RowH);
                            using (var hb = new HatchBrush(HatchStyle.BackwardDiagonal, usable ? Color.SeaGreen : Color.IndianRed, Color.White))
                                g.FillRectangle(hb, rr);
                            string t = Ui.Fmt(b.Remaining);
                            if (g.MeasureString(t, font).Width < remW - 2) g.DrawString(t, font, Brushes.Black, rr, sf);
                        }
                        g.DrawRectangle(Pens.DimGray, X0, y, bw, RowH);
                        y += RowH + Gap;
                    }
                    y += 10;
                }
                font.Dispose(); bold.Dispose();
            }

            private static readonly Color[] Palette =
            {
                Color.FromArgb(47, 85, 151), Color.FromArgb(0, 128, 128), Color.FromArgb(128, 90, 160), Color.FromArgb(196, 110, 30),
                Color.FromArgb(70, 130, 60), Color.FromArgb(160, 60, 90), Color.FromArgb(90, 110, 130), Color.FromArgb(150, 120, 40)
            };

            private static Color ColorFor(double len)
            {
                int h = (int)Math.Round(len * 10) % 9973;
                return Palette[h % Palette.Length];
            }
        }
    }
}
