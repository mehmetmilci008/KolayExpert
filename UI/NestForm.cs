using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Windows.Forms;
using KolayExpert.Core;

namespace KolayExpert
{
    /// <summary>Sac yerleşim penceresi: parçalar (açınım ölçüleri) + sac ölçüleri + sac sac görsel yerleşim.</summary>
    public class NestForm : Form
    {
        private class SheetView { public string Group; public int Index, Count; public NestSheet Sheet; }

        private readonly DataGridView _grid = Ui.Grid(false);
        private readonly TextBox _len, _wid, _gap, _margin;
        private readonly CheckBox _rot = new CheckBox { Text = "Döndürmeye izin ver", AutoSize = true, Margin = new Padding(0, 6, 10, 0) };
        private readonly ComboBox _sheets = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 330 };
        private readonly Label _summary = new Label { Dock = DockStyle.Top, Height = 40, Padding = new Padding(6, 4, 6, 0) };
        private readonly SheetPanel _view = new SheetPanel();
        private readonly List<SheetView> _all = new List<SheetView>();
        private readonly List<KeyValuePair<string, NestResult>> _results = new List<KeyValuePair<string, NestResult>>();
        private NestParams _params;
        private readonly Func<List<string[]>> _collect;

        /// <param name="collect">"Modelden Al" için: grup, ad, boy, en, adet satırları.</param>
        public NestForm(Func<List<string[]>> collect)
        {
            _collect = collect;
            Text = Ui.Title + " - Sac Yerleşim (Dikdörtgen)"; Font = Ui.UiFont;
            StartPosition = FormStartPosition.CenterScreen; Size = new Size(1200, 760); MinimumSize = new Size(850, 520);
            Settings s = Settings.Current;

            var prm = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40, Padding = new Padding(6, 6, 6, 0), WrapContents = false };
            _len = Ui.Field(prm, "Sac boyu (mm):", Ui.Fmt(s.NestSheetLength), 60);
            _wid = Ui.Field(prm, "Sac eni (mm):", Ui.Fmt(s.NestSheetWidth), 60);
            _gap = Ui.Field(prm, "Parça arası:", Ui.Fmt(s.NestGap), 45);
            _margin = Ui.Field(prm, "Kenar payı:", Ui.Fmt(s.NestMargin), 45);
            _rot.Checked = s.NestAllowRotation;
            prm.Controls.Add(_rot);

            _grid.Columns.Add("Grup", "Malzeme / Kalınlık");
            _grid.Columns.Add("Ad", "Parça");
            _grid.Columns.Add("Boy", "Boy (mm)");
            _grid.Columns.Add("En", "En (mm)");
            _grid.Columns.Add("Adet", "Adet");
            _grid.Columns[0].FillWeight = 140; _grid.Columns[1].FillWeight = 140;

            var left = new Panel { Dock = DockStyle.Fill };
            var gridBar = Ui.Bar(DockStyle.Bottom);
            gridBar.Controls.Add(Ui.Btn("Modelden Al", (o, e) => Collect(), 105));
            gridBar.Controls.Add(Ui.Btn("Temizle", (o, e) => _grid.Rows.Clear(), 80));
            gridBar.Controls.Add(Ui.Btn("Hesapla", (o, e) => Calculate(), 90));
            left.Controls.Add(_grid); left.Controls.Add(gridBar);

            var right = new Panel { Dock = DockStyle.Fill };
            var resBar = Ui.Bar(DockStyle.Bottom);
            resBar.Controls.Add(new Label { Text = "Sac:", AutoSize = true, Margin = new Padding(3, 9, 0, 0) });
            resBar.Controls.Add(_sheets);
            resBar.Controls.Add(Ui.Btn("Excel'e Aktar", (o, e) => Export(), 110));
            resBar.Controls.Add(Ui.Btn("Resmi Kaydet", (o, e) => SavePng(), 105));
            _sheets.SelectedIndexChanged += (o, e) => ShowSheet();
            right.Controls.Add(_view); right.Controls.Add(_summary); right.Controls.Add(resBar);

            var split = new SplitContainer { Dock = DockStyle.Fill };
            split.Panel1.Controls.Add(left);
            split.Panel2.Controls.Add(right);
            Controls.Add(split); Controls.Add(prm);
            Shown += (o, e) => { split.SplitterDistance = 470; };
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

        private void Calculate()
        {
            double L = Ui.Num(_len.Text), W = Ui.Num(_wid.Text), G = Ui.Num(_gap.Text), M = Ui.Num(_margin.Text);
            if (!(L > 0) || !(W > 0)) { Ui.Warn("Sac ölçülerini girin."); return; }
            if (!(G >= 0) || !(M >= 0)) { Ui.Warn("Parça arası ve kenar payı sıfır veya pozitif olmalı."); return; }
            _params = new NestParams { SheetLength = L, SheetWidth = W, Gap = G, Margin = M, AllowRotation = _rot.Checked };
            Settings s = Settings.Current;
            s.NestSheetLength = L; s.NestSheetWidth = W; s.NestGap = G; s.NestMargin = M; s.NestAllowRotation = _rot.Checked; s.Save();

            var groups = new Dictionary<string, List<NestPart>>(StringComparer.CurrentCultureIgnoreCase);
            var order = new List<string>();
            int line = 0;
            foreach (DataGridViewRow r in _grid.Rows)
            {
                if (r.IsNewRow) continue;
                line++;
                string grp = Convert.ToString(r.Cells[0].Value)?.Trim() ?? "";
                string name = Convert.ToString(r.Cells[1].Value)?.Trim() ?? "";
                double len = Ui.Num(Convert.ToString(r.Cells[2].Value)), wid = Ui.Num(Convert.ToString(r.Cells[3].Value));
                double qty = Ui.Num(Convert.ToString(r.Cells[4].Value));
                if (grp == "" && name == "" && double.IsNaN(len) && double.IsNaN(wid)) continue;
                if (!(len > 0) || !(wid > 0)) { Ui.Warn(line + ". satırda boy/en geçersiz."); return; }
                if (double.IsNaN(qty)) qty = 1;
                if (qty < 0 || qty != Math.Floor(qty)) { Ui.Warn(line + ". satırda adet tam sayı olmalı."); return; }
                if (grp == "") grp = "(grup yok)";
                List<NestPart> list;
                if (!groups.TryGetValue(grp, out list)) { list = new List<NestPart>(); groups[grp] = list; order.Add(grp); }
                list.Add(new NestPart(name == "" ? Ui.Fmt(len) + "×" + Ui.Fmt(wid) : name, len, wid, (int)qty));
            }
            if (groups.Count == 0) { Ui.Warn("Önce parça listesini doldurun veya 'Modelden Al' ile alın."); return; }

            _results.Clear(); _all.Clear(); _sheets.Items.Clear();
            foreach (string g in order)
            {
                NestResult r = RectNester.Nest(groups[g], _params);
                _results.Add(new KeyValuePair<string, NestResult>(g, r));
                for (int i = 0; i < r.Sheets.Count; i++)
                    _all.Add(new SheetView { Group = g, Index = i + 1, Count = r.Sheets.Count, Sheet = r.Sheets[i] });
            }
            foreach (SheetView v in _all)
                _sheets.Items.Add(v.Group + "  —  " + v.Index + "/" + v.Count + "  (%" + Ui.Fmt(v.Sheet.Utilization) + ")");

            int tooLarge = _results.Sum(x => x.Value.TooLarge.Count);
            _summary.Text = string.Join("   |   ", _results.Select(x => x.Key + ": " + x.Value.Sheets.Count + " sac, doluluk %" + Ui.Fmt(x.Value.Utilization))) +
                            (tooLarge > 0 ? "\r\nDİKKAT: " + tooLarge + " parça saca sığmıyor, yerleştirilmedi." : "");
            _summary.ForeColor = tooLarge > 0 ? Color.DarkRed : SystemColors.ControlText;
            if (_sheets.Items.Count > 0) _sheets.SelectedIndex = 0; else _view.Show(null, null);
        }

        private void ShowSheet()
        {
            int i = _sheets.SelectedIndex;
            _view.Show(i >= 0 && i < _all.Count ? _all[i].Sheet : null, _params);
        }

        private void Export()
        {
            if (_results.Count == 0) { Ui.Warn("Önce Hesapla'ya basın."); return; }
            string path = Ui.AskSavePath("Sac Yerlesim", owner: this);
            if (path == null) return;
            var w = new XlsxWriter { Title = "Sac Yerleşim  (" + Ui.Fmt(_params.SheetLength) + " × " + Ui.Fmt(_params.SheetWidth) + " mm, " +
                                             DateTime.Now.ToString("dd.MM.yyyy HH:mm") + ")", SheetName = "Yerleşim" };
            w.SetHeaders(new[] { "Malzeme / Kalınlık", "Sac", "Parça", "X", "Y", "Boy", "En", "Döndürüldü", "Sac Doluluk %" });
            foreach (SheetView v in _all)
                foreach (NestPlacement p in v.Sheet.Parts)
                    w.AddRow(new object[] { v.Group, v.Index + "/" + v.Count, p.Name, Math.Round(p.X, 1), Math.Round(p.Y, 1),
                                            Math.Round(p.W, 1), Math.Round(p.H, 1), p.Rotated ? "Evet" : "", Math.Round(v.Sheet.Utilization, 1) });
            foreach (var g in _results)
                foreach (NestPart p in g.Value.TooLarge)
                    w.AddRow(new object[] { g.Key, "-", p.Name, "", "", p.Length, p.Width, "SACA SIĞMIYOR", "" });
            foreach (var g in _results)
                w.AddFooterLine(g.Key, "Sipariş: " + g.Value.Sheets.Count + " sac", "Doluluk %" + Ui.Fmt(g.Value.Utilization));
            Ui.OpenFile(Ui.SaveXlsx(w, path));
        }

        private void SavePng()
        {
            if (_all.Count == 0) { Ui.Warn("Önce Hesapla'ya basın."); return; }
            string path = Ui.AskSavePath("Sac Yerlesim", "PNG resmi (*.png)|*.png", this);
            if (path == null) return;
            string dir = System.IO.Path.GetDirectoryName(path), stem = System.IO.Path.GetFileNameWithoutExtension(path);
            int n = 0;
            foreach (SheetView v in _all)
            {
                n++;
                using (var bmp = new Bitmap(1600, (int)Math.Max(300, 1600 * _params.SheetWidth / _params.SheetLength) + 60))
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.White);
                    g.DrawString(v.Group + " — sac " + v.Index + "/" + v.Count + " — doluluk %" + Ui.Fmt(v.Sheet.Utilization),
                        new Font("Segoe UI", 14f, FontStyle.Bold), Brushes.Black, 10, 10);
                    SheetPanel.Draw(g, new Rectangle(10, 50, bmp.Width - 20, bmp.Height - 60), v.Sheet, _params);
                    bmp.Save(System.IO.Path.Combine(dir, stem + "_" + n.ToString("00") + ".png"), ImageFormat.Png);
                }
            }
            Ui.Info(n + " resim kaydedildi:\r\n" + dir);
        }

        private class SheetPanel : Panel
        {
            private NestSheet _sheet; private NestParams _p;
            public SheetPanel() { Dock = DockStyle.Fill; DoubleBuffered = true; BackColor = Color.White; }
            public void Show(NestSheet s, NestParams p) { _sheet = s; _p = p; Invalidate(); }
            protected override void OnResize(EventArgs e) { base.OnResize(e); Invalidate(); }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                if (_sheet != null) Draw(e.Graphics, new Rectangle(10, 10, ClientSize.Width - 20, ClientSize.Height - 20), _sheet, _p);
            }

            public static void Draw(Graphics g, Rectangle area, NestSheet s, NestParams p)
            {
                if (area.Width < 20 || area.Height < 20) return;
                double k = Math.Min(area.Width / s.Length, area.Height / s.Width);
                float sw = (float)(s.Length * k), sh = (float)(s.Width * k);
                float ox = area.X, oy = area.Y + sh; // sacın sol alt köşesi (Y yukarı)
                g.FillRectangle(Brushes.WhiteSmoke, ox, area.Y, sw, sh);
                g.DrawRectangle(Pens.Black, ox, area.Y, sw, sh);
                using (var pen = new Pen(Color.Silver) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
                    g.DrawRectangle(pen, ox + (float)(p.Margin * k), area.Y + (float)(p.Margin * k),
                        (float)((s.Length - 2 * p.Margin) * k), (float)((s.Width - 2 * p.Margin) * k));
                var font = new Font("Segoe UI", 8f);
                var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                foreach (NestPlacement pl in s.Parts)
                {
                    var r = new RectangleF(ox + (float)(pl.X * k), oy - (float)((pl.Y + pl.H) * k), (float)(pl.W * k), (float)(pl.H * k));
                    using (var br = new SolidBrush(pl.Rotated ? Color.FromArgb(200, 225, 245) : Color.FromArgb(210, 235, 210))) g.FillRectangle(br, r);
                    g.DrawRectangle(Pens.DimGray, r.X, r.Y, r.Width, r.Height);
                    string t = pl.Name + "\n" + Ui.Fmt(pl.W) + "×" + Ui.Fmt(pl.H) + (pl.Rotated ? " ↻" : "");
                    SizeF ts = g.MeasureString(t, font);
                    if (ts.Width < r.Width && ts.Height < r.Height) g.DrawString(t, font, Brushes.Black, r, sf);
                }
                font.Dispose();
            }
        }
    }
}
