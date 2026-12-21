using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using KolayExpert.Core;

namespace KolayExpert
{
    /// <summary>Profil Kesim, Sac Yerleşim ve liste pencereleri için ortak parçalar (v2.5).</summary>
    public static partial class Ui
    {
        /// <summary>Virgül veya nokta ondalıklı sayı okur; okunamazsa NaN.</summary>
        public static double Num(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return double.NaN;
            double d;
            s = s.Trim().Replace(" ", "");
            if (double.TryParse(s, NumberStyles.Float, CultureInfo.CurrentCulture, out d)) return d;
            if (double.TryParse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return d;
            return double.NaN;
        }

        public static string Fmt(double d) { return Math.Round(d, 2).ToString("0.##", CultureInfo.CurrentCulture); }

        public static string AskSavePath(string defaultName, string filter = "Excel dosyası (*.xlsx)|*.xlsx", IWin32Window owner = null)
        {
            using (var dlg = new SaveFileDialog { Filter = filter, FileName = Sw.SafeFileName(defaultName), OverwritePrompt = true })
                return dlg.ShowDialog(owner ?? Owner) == DialogResult.OK ? dlg.FileName : null;
        }

        /// <summary>Excel'e yazar; dosya Excel'de açıksa farklı adla kaydeder. Kaydedilen yolu döndürür.</summary>
        public static string SaveXlsx(XlsxWriter w, string path)
        {
            try { w.Save(path); }
            catch (IOException)
            {
                path = Path.Combine(Path.GetDirectoryName(path), Path.GetFileNameWithoutExtension(path) + "_" + DateTime.Now.ToString("HHmmss") + ".xlsx");
                w.Save(path);
            }
            return path;
        }

        public static DataGridView Grid(bool readOnly)
        {
            var g = new DataGridView
            {
                Dock = DockStyle.Fill,
                AllowUserToAddRows = !readOnly,
                AllowUserToDeleteRows = !readOnly,
                ReadOnly = readOnly,
                RowHeadersWidth = 28,
                SelectionMode = readOnly ? DataGridViewSelectionMode.FullRowSelect : DataGridViewSelectionMode.CellSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                BackgroundColor = SystemColors.Window,
                BorderStyle = BorderStyle.FixedSingle,
            };
            g.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
            g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            g.DataError += (s, e) => { e.ThrowException = false; };
            return g;
        }

        public static Button Btn(string text, EventHandler click, int width = 100)
        {
            var b = new Button { Text = text, Width = width, Height = 28, Margin = new Padding(3) };
            b.Click += click;
            return b;
        }

        public static FlowLayoutPanel Bar(DockStyle dock)
        {
            return new FlowLayoutPanel { Dock = dock, Height = 38, Padding = new Padding(4), WrapContents = false };
        }

        /// <summary>Etiket + metin kutusu (parametre satırları için).</summary>
        public static TextBox Field(Control parent, string label, string value, int width = 70)
        {
            var p = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 10, 0) };
            p.Controls.Add(new Label { Text = label, AutoSize = true, Margin = new Padding(0, 7, 2, 0) });
            var t = new TextBox { Text = value, Width = width };
            p.Controls.Add(t);
            parent.Controls.Add(p);
            return t;
        }

        /// <summary>Etiket/değer listesi düzenleme penceresi. İptal edilirse null.</summary>
        public static string[] EditValues(string title, string intro, string[] labels, string[] values)
        {
            using (var f = new Form())
            {
                f.Text = Title + " - " + title; f.Font = UiFont; f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.StartPosition = FormStartPosition.CenterScreen; f.MinimizeBox = f.MaximizeBox = false;
                int y = 10;
                if (!string.IsNullOrEmpty(intro)) { f.Controls.Add(new Label { Left = 12, Top = y, Width = 400, Height = 48, Text = intro }); y += 52; }
                var boxes = new TextBox[labels.Length];
                for (int i = 0; i < labels.Length; i++)
                {
                    f.Controls.Add(new Label { Left = 12, Top = y + 4, Width = 170, Text = labels[i] });
                    boxes[i] = new TextBox { Left = 185, Top = y, Width = 225, Text = values[i] };
                    f.Controls.Add(boxes[i]);
                    y += 30;
                }
                var ok = new Button { Text = "Tamam", Left = 250, Top = y + 8, Width = 75, DialogResult = DialogResult.OK };
                var no = new Button { Text = "İptal", Left = 335, Top = y + 8, Width = 75, DialogResult = DialogResult.Cancel };
                f.Controls.Add(ok); f.Controls.Add(no);
                f.AcceptButton = ok; f.CancelButton = no;
                f.ClientSize = new Size(424, y + 46);
                return f.ShowDialog(Owner) == DialogResult.OK ? boxes.Select(b => b.Text).ToArray() : null;
            }
        }
    }

    /// <summary>Sonuç tablosu penceresi: Excel'e aktar, satıra çift tıklayınca dosyayı SolidWorks'te aç.</summary>
    public class ListeForm : Form
    {
        private readonly DataGridView _grid = Ui.Grid(true);
        private readonly string _sheetTitle;
        public Action<string> OpenAction;

        public ListeForm(string title, string info, string[] headers)
        {
            Text = Ui.Title + " - " + title; Font = Ui.UiFont; StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(900, 560); _sheetTitle = title;
            foreach (string h in headers) _grid.Columns.Add(h, h);
            var top = new Label { Dock = DockStyle.Top, Height = 34, Padding = new Padding(6, 8, 6, 0), Text = info };
            var bar = Ui.Bar(DockStyle.Bottom);
            bar.FlowDirection = FlowDirection.RightToLeft;
            bar.Controls.Add(Ui.Btn("Kapat", (s, e) => Close()));
            bar.Controls.Add(Ui.Btn("Excel'e Aktar", (s, e) => Export(), 110));
            bar.Controls.Add(Ui.Btn("Aç", (s, e) => OpenSelected()));
            _grid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) OpenSelected(); };
            Controls.Add(_grid); Controls.Add(top); Controls.Add(bar);
        }

        public void AddRow(string openPath, params object[] cells)
        {
            int r = _grid.Rows.Add(cells);
            _grid.Rows[r].Tag = openPath;
        }

        public void Highlight(int row, Color c) { _grid.Rows[row].DefaultCellStyle.BackColor = c; }
        public int RowCount { get { return _grid.Rows.Count; } }

        private void OpenSelected()
        {
            if (_grid.CurrentRow == null || OpenAction == null) return;
            string p = _grid.CurrentRow.Tag as string;
            if (!string.IsNullOrEmpty(p)) OpenAction(p);
        }

        private void Export()
        {
            string path = Ui.AskSavePath(_sheetTitle, owner: this);
            if (path == null) return;
            var w = new XlsxWriter { Title = _sheetTitle + "  (" + DateTime.Now.ToString("dd.MM.yyyy HH:mm") + ")", SheetName = _sheetTitle };
            w.SetHeaders(_grid.Columns.Cast<DataGridViewColumn>().Select(c => c.HeaderText));
            foreach (DataGridViewRow r in _grid.Rows)
                w.AddRow(r.Cells.Cast<DataGridViewCell>().Select(c => c.Value).ToArray());
            Ui.OpenFile(Ui.SaveXlsx(w, path));
        }
    }
}
