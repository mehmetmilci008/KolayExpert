using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using KolayExpert.Core;

namespace KolayExpert
{
    // ======================================================================
    //  İlerleme penceresi (modeless, DoEvents ile güncellenir)
    // ======================================================================
    public class ProgressForm : Form
    {
        private readonly Label _lbl;
        private readonly ProgressBar _bar;
        public bool Cancelled { get; private set; }

        public ProgressForm(string title, int max)
        {
            Text = Ui.Title + " - " + title;
            Font = Ui.UiFont;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            MinimizeBox = MaximizeBox = false;
            ClientSize = new Size(460, 110);
            TopMost = true;
            ShowInTaskbar = false;

            _lbl = new Label { Left = 12, Top = 12, Width = 436, Height = 20, AutoEllipsis = true, Text = "Hazırlanıyor..." };
            _bar = new ProgressBar { Left = 12, Top = 38, Width = 436, Height = 22, Minimum = 0, Maximum = Math.Max(1, max) };
            var btn = new Button { Text = "İptal", Left = 373, Top = 72, Width = 75 };
            btn.Click += (s, e) => { Cancelled = true; btn.Enabled = false; _lbl.Text = "İptal ediliyor..."; };
            Controls.AddRange(new Control[] { _lbl, _bar, btn });
        }

        public void Step(int value, string text)
        {
            if (IsDisposed) return;
            _bar.Value = Math.Min(Math.Max(0, value), _bar.Maximum);
            if (!Cancelled) _lbl.Text = text;
            Application.DoEvents();
        }
    }

    // ======================================================================
    //  Sonuç / günlük penceresi
    // ======================================================================
    public class ResultForm : Form
    {
        public ResultForm(string title, string text, string folder)
        {
            Text = Ui.Title + " - " + title;
            Font = Ui.UiFont;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(720, 460);
            MinimizeBox = false;

            var tb = new TextBox
            {
                Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false,
                Font = new Font("Consolas", 9.5f), Dock = DockStyle.Fill, Text = text, BackColor = Color.White
            };
            var panel = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6) };
            var close = new Button { Text = "Kapat", Width = 90, DialogResult = DialogResult.OK };
            var copy = new Button { Text = "Kopyala", Width = 90 };
            copy.Click += (s, e) => { try { Clipboard.SetText(text); } catch { } };
            panel.Controls.Add(close);
            panel.Controls.Add(copy);
            if (!string.IsNullOrEmpty(folder))
            {
                var open = new Button { Text = "Klasörü Aç", Width = 100 };
                open.Click += (s, e) => Ui.OpenFolder(folder);
                panel.Controls.Add(open);
            }
            Controls.Add(tb);
            Controls.Add(panel);
            AcceptButton = close;
        }
    }

    // ======================================================================
    //  Özel özellik editörü
    // ======================================================================
    public class PropertyEditorForm : Form
    {
        private readonly SolidWorks.Interop.sldworks.ModelDoc2 _model;
        private readonly DataGridView _grid;
        private readonly ComboBox _scope;
        private List<string> _loadedNames = new List<string>();

        public PropertyEditorForm(SolidWorks.Interop.sldworks.ModelDoc2 model)
        {
            _model = model;
            Text = Ui.Title + " - Özellik Editörü : " + model.GetTitle();
            Font = Ui.UiFont;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(760, 480);
            MinimizeBox = false;

            var top = new Panel { Dock = DockStyle.Top, Height = 38 };
            var lbl = new Label { Text = "Kapsam:", Left = 10, Top = 11, Width = 55 };
            _scope = new ComboBox { Left = 68, Top = 7, Width = 260, DropDownStyle = ComboBoxStyle.DropDownList };
            _scope.Items.Add("(Dosya geneli - Özel)");
            if (!Sw.IsDrawing(model))
            {
                object names = model.GetConfigurationNames();
                if (names != null)
                    foreach (object n in (object[])names) _scope.Items.Add(n.ToString());
            }
            _scope.SelectedIndex = 0;
            _scope.SelectedIndexChanged += (s, e) => LoadProps();
            var tpl = new Button { Text = "Standart Satırları Ekle", Left = 340, Top = 6, Width = 170 };
            tpl.Click += (s, e) => AddTemplateRows();
            var del = new Button { Text = "Seçili Satırı Sil", Left = 516, Top = 6, Width = 130 };
            del.Click += (s, e) =>
            {
                foreach (DataGridViewRow r in _grid.SelectedRows) if (!r.IsNewRow) _grid.Rows.Remove(r);
            };
            top.Controls.AddRange(new Control[] { lbl, _scope, tpl, del });

            _grid = new DataGridView
            {
                Dock = DockStyle.Fill, AllowUserToAddRows = true, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect, RowHeadersWidth = 24, BackgroundColor = Color.White
            };
            _grid.Columns.Add("Ad", "Özellik Adı");
            _grid.Columns.Add("Deger", "Değer / İfade");
            _grid.Columns.Add("Sonuc", "Hesaplanan Değer");
            _grid.Columns[0].FillWeight = 30;
            _grid.Columns[1].FillWeight = 40;
            _grid.Columns[2].FillWeight = 30;
            _grid.Columns[2].ReadOnly = true;
            _grid.Columns[2].DefaultCellStyle.BackColor = Color.FromArgb(242, 242, 242);

            var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 42, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6) };
            var cancel = new Button { Text = "İptal", Width = 90, DialogResult = DialogResult.Cancel };
            var save = new Button { Text = "Uygula", Width = 90 };
            save.Click += (s, e) => { Apply(); DialogResult = DialogResult.OK; };
            var applyOnly = new Button { Text = "Uygula ve Yenile", Width = 130 };
            applyOnly.Click += (s, e) => { Apply(); LoadProps(); };
            bottom.Controls.AddRange(new Control[] { cancel, save, applyOnly });

            Controls.Add(_grid);
            Controls.Add(top);
            Controls.Add(bottom);
            CancelButton = cancel;
            LoadProps();
        }

        private string Scope { get { return _scope.SelectedIndex <= 0 ? "" : _scope.SelectedItem.ToString(); } }

        private void LoadProps()
        {
            _grid.Rows.Clear();
            _loadedNames = Sw.PropNames(_model, Scope).ToList();
            foreach (string n in _loadedNames)
                _grid.Rows.Add(n, Sw.GetProp(_model, n, Scope, false), Sw.GetProp(_model, n, Scope, true));
        }

        private void AddTemplateRows()
        {
            var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (DataGridViewRow r in _grid.Rows)
                if (!r.IsNewRow && r.Cells[0].Value != null) existing.Add(r.Cells[0].Value.ToString());
            foreach (string n in Sw.Split(Settings.Current.StandardPropertyNames))
                if (!existing.Contains(n))
                    _grid.Rows.Add(n, Commands.PropertyCommands.DefaultValueFor(_model, n), "");
        }

        private void Apply()
        {
            var keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (DataGridViewRow r in _grid.Rows)
            {
                if (r.IsNewRow) continue;
                string name = Convert.ToString(r.Cells[0].Value).Trim();
                if (name.Length == 0) continue;
                string val = Convert.ToString(r.Cells[1].Value);
                Sw.SetProp(_model, name, val ?? "", Scope);
                keep.Add(name);
            }
            var cpm = Sw.PropMgr(_model, Scope);
            foreach (string n in _loadedNames)
                if (!keep.Contains(n)) cpm.Delete2(n);
            _model.SetSaveFlag();
        }
    }

    // ======================================================================
    //  Toplu özellik giriş formu
    // ======================================================================
    public class BatchPropertyForm : Form
    {
        public string PropName { get { return _name.Text.Trim(); } }
        public string PropValue { get { return _value.Text; } }
        public bool ConfigSpecific { get { return _cfg.Checked; } }
        public bool SaveAfter { get { return _save.Checked; } }
        public bool OnlyEmpty { get { return _onlyEmpty.Checked; } }
        public bool IncludeAssemblies { get { return _asm.Checked; } }

        private readonly ComboBox _name;
        private readonly TextBox _value;
        private readonly CheckBox _cfg, _save, _onlyEmpty, _asm;

        public BatchPropertyForm()
        {
            Text = Ui.Title + " - Toplu Özellik Yaz";
            Font = Ui.UiFont;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            MinimizeBox = MaximizeBox = false;
            ClientSize = new Size(470, 270);

            Controls.Add(new Label { Text = "Özellik adı:", Left = 12, Top = 16, Width = 90 });
            _name = new ComboBox { Left = 110, Top = 12, Width = 340 };
            _name.Items.AddRange(Sw.Split(Settings.Current.StandardPropertyNames).Cast<object>().ToArray());
            Controls.Add(_name);

            Controls.Add(new Label { Text = "Değer:", Left = 12, Top = 50, Width = 90 });
            _value = new TextBox { Left = 110, Top = 46, Width = 340 };
            Controls.Add(_value);
            Controls.Add(new Label
            {
                Left = 110, Top = 72, Width = 340, Height = 32, ForeColor = Color.DimGray,
                Text = "Etiketler: {DOSYA} dosya adı, {KONF} konfigürasyon. SolidWorks ifadeleri de yazılabilir (örn. \"SW-Mass@{DOSYAUZANTI}\")"
            });

            _cfg = new CheckBox { Text = "Konfigürasyona özel yaz (referans verilen konfigürasyon)", Left = 110, Top = 110, Width = 340 };
            _onlyEmpty = new CheckBox { Text = "Sadece boş / olmayan özelliklere yaz", Left = 110, Top = 134, Width = 340 };
            _asm = new CheckBox { Text = "Alt montaj dosyalarına da yaz", Left = 110, Top = 158, Width = 340, Checked = true };
            _save = new CheckBox { Text = "İşlem sonunda değişen dosyaları kaydet", Left = 110, Top = 182, Width = 340, Checked = true };
            Controls.AddRange(new Control[] { _cfg, _onlyEmpty, _asm, _save });

            var ok = new Button { Text = "Uygula", Left = 276, Top = 226, Width = 85, DialogResult = DialogResult.OK };
            var cancel = new Button { Text = "İptal", Left = 366, Top = 226, Width = 85, DialogResult = DialogResult.Cancel };
            Controls.AddRange(new Control[] { ok, cancel });
            AcceptButton = ok;
            CancelButton = cancel;
        }
    }

    // ======================================================================
    //  Toplu çizim dışa aktarım seçenekleri
    // ======================================================================
    public class DrawingExportForm : Form
    {
        public bool Pdf { get { return _pdf.Checked; } }
        public bool Dwg { get { return _dwg.Checked; } }
        public bool Dxf { get { return _dxf.Checked; } }
        public bool Recursive { get { return _sub.Checked; } }
        public string Folder { get { return _folder.Text; } }

        private readonly CheckBox _pdf, _dwg, _dxf, _sub;
        private readonly TextBox _folder;

        public DrawingExportForm(string initialFolder)
        {
            Text = Ui.Title + " - Toplu Çizim Dışa Aktar";
            Font = Ui.UiFont;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            MinimizeBox = MaximizeBox = false;
            ClientSize = new Size(500, 210);

            Controls.Add(new Label { Text = "Çizim klasörü:", Left = 12, Top = 16, Width = 95 });
            _folder = new TextBox { Left = 110, Top = 12, Width = 300, Text = initialFolder ?? "" };
            var browse = new Button { Text = "Gözat...", Left = 416, Top = 11, Width = 72 };
            browse.Click += (s, e) =>
            {
                string f = Ui.PickFolder("Çizimlerin bulunduğu klasörü seçin", _folder.Text);
                if (f != null) _folder.Text = f;
            };
            Controls.AddRange(new Control[] { _folder, browse });

            _sub = new CheckBox { Text = "Alt klasörleri de tara", Left = 110, Top = 44, Width = 300 };
            _pdf = new CheckBox { Text = "PDF (tüm sayfalar tek dosya)", Left = 110, Top = 74, Width = 300, Checked = true };
            _dwg = new CheckBox { Text = "DWG", Left = 110, Top = 98, Width = 300 };
            _dxf = new CheckBox { Text = "DXF", Left = 110, Top = 122, Width = 300 };
            Controls.AddRange(new Control[] { _sub, _pdf, _dwg, _dxf });

            var ok = new Button { Text = "Başlat", Left = 312, Top = 166, Width = 85, DialogResult = DialogResult.OK };
            var cancel = new Button { Text = "İptal", Left = 403, Top = 166, Width = 85, DialogResult = DialogResult.Cancel };
            Controls.AddRange(new Control[] { ok, cancel });
            AcceptButton = ok;
            CancelButton = cancel;
        }
    }

    // ======================================================================
    //  Ayarlar (PropertyGrid)
    // ======================================================================
    public class SettingsForm : Form
    {
        public Settings Result { get; private set; }

        public SettingsForm(Settings s)
        {
            Result = s.Clone();
            Text = Ui.Title + " - Ayarlar";
            Font = Ui.UiFont;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(560, 560);
            MinimizeBox = false;

            var grid = new PropertyGrid
            {
                Dock = DockStyle.Fill, SelectedObject = Result, ToolbarVisible = false,
                PropertySort = PropertySort.Categorized, HelpVisible = true
            };
            var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 42, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6) };
            var cancel = new Button { Text = "İptal", Width = 90, DialogResult = DialogResult.Cancel };
            var ok = new Button { Text = "Kaydet", Width = 90, DialogResult = DialogResult.OK };
            var reset = new Button { Text = "Varsayılanlar", Width = 110 };
            reset.Click += (sender, e) => { Result = new Settings(); grid.SelectedObject = Result; };
            bottom.Controls.AddRange(new Control[] { cancel, ok, reset });
            Controls.Add(grid);
            Controls.Add(bottom);
            AcceptButton = ok;
            CancelButton = cancel;
        }
    }
}

namespace KolayExpert
{
    // ======================================================================
    //  Sac Özellik Yaz: kullanıcının düzenleyebildiği özellik listesi
    // ======================================================================
    public class SheetPropsForm : Form
    {
        private readonly DataGridView _grid;
        private readonly CheckBox _cfg, _save;

        public List<PropTemplateRow> Rows { get; private set; }
        public bool ConfigSpecific { get { return _cfg.Checked; } }
        public bool SaveAfter { get { return _save.Checked; } }

        public SheetPropsForm(Settings s, int partCount)
        {
            Text = Ui.Title + " - Sac Özellik Yaz (" + partCount + " sac parça)";
            Font = Ui.UiFont;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(720, 520);
            MinimizeBox = false;

            var help = new Label
            {
                Dock = DockStyle.Top, Height = 74, Padding = new Padding(8, 6, 8, 0), ForeColor = Color.FromArgb(60, 60, 60),
                Text = "İşaretli satırlar her sac parçaya yazılır. Kendi özelliklerinizi en alttaki boş satıra ekleyebilirsiniz.\r\n" +
                       "Değer sabit bir metin olabilir (örn. ÖZDEMİR MAKİNA) veya etiket içerebilir:\r\n" +
                       "{KALINLIK} {BOY} {EN} {BUKUM} {MALZEME} {AGIRLIK} {ALAN} {KESIM} {ADET} {DOSYA} {KONF} {TARIH}\r\n" +
                       "Örnek:  Açınım  →  {BOY} x {EN} mm      Sac Tanımı  →  {MALZEME} {KALINLIK}mm"
            };

            _grid = new DataGridView
            {
                Dock = DockStyle.Fill, AllowUserToAddRows = true, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect, RowHeadersWidth = 24, BackgroundColor = Color.White
            };
            var chk = new DataGridViewCheckBoxColumn { HeaderText = "Yaz", Name = "Yaz", FillWeight = 8 };
            _grid.Columns.Add(chk);
            _grid.Columns.Add("Ad", "Özellik Adı");
            _grid.Columns.Add("Deger", "Değer (metin veya etiket)");
            _grid.Columns[1].FillWeight = 35;
            _grid.Columns[2].FillWeight = 57;
            _grid.DefaultValuesNeeded += (o, e) => { e.Row.Cells[0].Value = true; };

            List<PropTemplateRow> rows = s.SheetPropRows != null && s.SheetPropRows.Count > 0 ? s.SheetPropRows : Settings.DefaultSheetPropRows();
            Fill(rows);

            var opts = new Panel { Dock = DockStyle.Bottom, Height = 56 };
            _cfg = new CheckBox { Text = "Konfigürasyona özel yaz (önerilir: her konfigürasyonun kendi ölçüsü olur)", Left = 10, Top = 6, Width = 600, Checked = s.SheetPropConfigSpecific };
            _save = new CheckBox { Text = "İşlem sonunda parçaları kaydet", Left = 10, Top = 30, Width = 600, Checked = s.SheetPropSave };
            opts.Controls.AddRange(new Control[] { _cfg, _save });

            var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 42, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6) };
            var cancel = new Button { Text = "İptal", Width = 90, DialogResult = DialogResult.Cancel };
            var ok = new Button { Text = "Yaz", Width = 90 };
            ok.Click += (o, e) =>
            {
                _grid.EndEdit();
                Rows = Collect();
                if (!Rows.Any(r => r.Enabled)) { Ui.Warn("En az bir satırı işaretleyin."); return; }
                DialogResult = DialogResult.OK;
            };
            var del = new Button { Text = "Seçili Satırı Sil", Width = 120 };
            del.Click += (o, e) => { foreach (DataGridViewRow r in _grid.SelectedRows) if (!r.IsNewRow) _grid.Rows.Remove(r); };
            var reset = new Button { Text = "Varsayılan Liste", Width = 120 };
            reset.Click += (o, e) => Fill(Settings.DefaultSheetPropRows());
            bottom.Controls.AddRange(new Control[] { cancel, ok, del, reset });

            Controls.Add(_grid);
            Controls.Add(help);
            Controls.Add(opts);
            Controls.Add(bottom);
            CancelButton = cancel;
        }

        private void Fill(IEnumerable<PropTemplateRow> rows)
        {
            _grid.Rows.Clear();
            foreach (PropTemplateRow r in rows) _grid.Rows.Add(r.Enabled, r.Name, r.Value);
        }

        private List<PropTemplateRow> Collect()
        {
            var list = new List<PropTemplateRow>();
            foreach (DataGridViewRow r in _grid.Rows)
            {
                if (r.IsNewRow) continue;
                string name = Convert.ToString(r.Cells[1].Value).Trim();
                if (name.Length == 0) continue;
                bool en = r.Cells[0].Value is bool && (bool)r.Cells[0].Value;
                list.Add(new PropTemplateRow(en, name, Convert.ToString(r.Cells[2].Value) ?? ""));
            }
            return list;
        }
    }
}

namespace KolayExpert
{
    public class FieldItem
    {
        public string Key;
        public string Text;
        public FieldItem(string key, string text) { Key = key; Text = text; }
        public override string ToString() { return Text; }
    }

    // ======================================================================
    //  Genel alan seçici: işaretle + sırala + özel özellik ekle
    // ======================================================================
    public class FieldPickerForm : Form
    {
        private readonly CheckedListBox _list;
        private readonly Label _preview;
        private readonly Func<List<string>, string> _previewFunc;
        public Panel Options { get; private set; }
        public List<string> SelectedKeys { get; private set; }

        public FieldPickerForm(string title, string help, IList<FieldItem> builtins, IList<string> propertyNames,
                               IList<string> selected, Func<List<string>, string> preview)
        {
            _previewFunc = preview;
            Text = Ui.Title + " - " + title;
            Font = Ui.UiFont;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(640, 600);
            MinimizeBox = false;

            var helpLbl = new Label { Dock = DockStyle.Top, Height = 46, Padding = new Padding(8, 6, 8, 0), Text = help, ForeColor = Color.FromArgb(60, 60, 60) };

            // Tüm öğeler: önce seçililer (sırasıyla), sonra diğerleri
            var all = new List<FieldItem>(builtins);
            foreach (string p in propertyNames)
                if (!all.Any(f => f.Key == Fields.PropPrefix + p)) all.Add(new FieldItem(Fields.PropPrefix + p, "Özellik: " + p));
            foreach (string k in selected)
                if (Fields.IsProp(k) && !all.Any(f => f.Key == k)) all.Add(new FieldItem(k, "Özellik: " + Fields.PropName(k)));

            _list = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true, IntegralHeight = false };
            foreach (string k in selected)
            {
                FieldItem f = all.FirstOrDefault(x => x.Key == k);
                if (f != null) _list.Items.Add(f, true);
            }
            foreach (FieldItem f in all)
                if (!selected.Contains(f.Key)) _list.Items.Add(f, false);
            _list.ItemCheck += (s, e) => BeginInvoke((Action)UpdatePreview);

            var side = new FlowLayoutPanel { Dock = DockStyle.Right, Width = 170, FlowDirection = FlowDirection.TopDown, Padding = new Padding(6) };
            var up = new Button { Text = "▲ Yukarı", Width = 150 };
            var down = new Button { Text = "▼ Aşağı", Width = 150 };
            up.Click += (s, e) => MoveItem(-1);
            down.Click += (s, e) => MoveItem(1);
            var none = new Button { Text = "Hiçbirini seçme", Width = 150 };
            none.Click += (s, e) => { for (int i = 0; i < _list.Items.Count; i++) _list.SetItemChecked(i, false); };
            side.Controls.Add(up);
            side.Controls.Add(down);
            side.Controls.Add(none);
            side.Controls.Add(new Label { Text = "Listede olmayan özellik:", Width = 150, Height = 34, Padding = new Padding(0, 12, 0, 0) });
            var propBox = new TextBox { Width = 150 };
            var addProp = new Button { Text = "Özellik Ekle", Width = 150 };
            addProp.Click += (s, e) =>
            {
                string n = propBox.Text.Trim();
                if (n.Length == 0) return;
                var f = new FieldItem(Fields.PropPrefix + n, "Özellik: " + n);
                _list.Items.Insert(CheckedCount(), f);
                _list.SetItemChecked(CheckedCount(), true);
                propBox.Clear();
                UpdatePreview();
            };
            side.Controls.Add(propBox);
            side.Controls.Add(addProp);

            Options = new Panel { Dock = DockStyle.Bottom, Height = 0 };
            _preview = new Label { Dock = DockStyle.Bottom, Height = 44, Padding = new Padding(8, 4, 8, 4), ForeColor = Color.DarkBlue, AutoEllipsis = true };

            var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 42, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6) };
            var cancel = new Button { Text = "İptal", Width = 90, DialogResult = DialogResult.Cancel };
            var ok = new Button { Text = "Tamam", Width = 90 };
            ok.Click += (s, e) =>
            {
                SelectedKeys = Checked();
                if (SelectedKeys.Count == 0) { Ui.Warn("En az bir alan seçin."); return; }
                DialogResult = DialogResult.OK;
            };
            bottom.Controls.AddRange(new Control[] { cancel, ok });

            Controls.Add(_list);
            Controls.Add(side);
            Controls.Add(helpLbl);
            Controls.Add(Options);
            Controls.Add(_preview);
            Controls.Add(bottom);
            CancelButton = cancel;
            Shown += (s, e) => UpdatePreview();
        }

        /// <summary>Seçenek paneline kontrol ekler (çağıran form için).</summary>
        public void AddOption(Control c)
        {
            c.Left = 10;
            c.Top = Options.Height + 4;
            if (c.Width < 100) c.Width = 580;
            Options.Controls.Add(c);
            Options.Height += c.Height + 6;
        }

        public void UpdatePreview()
        {
            if (_previewFunc == null) return;
            try { _preview.Text = "Önizleme:  " + _previewFunc(Checked()); } catch (Exception ex) { _preview.Text = ex.Message; }
        }

        private int CheckedCount() { return _list.CheckedIndices.Count; }

        private List<string> Checked()
        {
            var r = new List<string>();
            for (int i = 0; i < _list.Items.Count; i++)
                if (_list.GetItemChecked(i)) r.Add(((FieldItem)_list.Items[i]).Key);
            return r;
        }

        private void MoveItem(int dir)
        {
            int i = _list.SelectedIndex;
            int j = i + dir;
            if (i < 0 || j < 0 || j >= _list.Items.Count) return;
            object item = _list.Items[i];
            bool chk = _list.GetItemChecked(i);
            _list.Items.RemoveAt(i);
            _list.Items.Insert(j, item);
            _list.SetItemChecked(j, chk);
            _list.SelectedIndex = j;
            UpdatePreview();
        }
    }
}

namespace KolayExpert
{
    // ======================================================================
    //  Konfigürasyon seçimi
    // ======================================================================
    public class ConfigPickForm : Form
    {
        private readonly CheckedListBox _list;
        public List<string> Selected { get; private set; }

        public ConfigPickForm(string part, List<string> configs, string current)
        {
            Text = Ui.Title + " - Konfigürasyon Seç : " + part;
            Font = Ui.UiFont;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(420, 380);
            MinimizeBox = MaximizeBox = false;

            var lbl = new Label { Dock = DockStyle.Top, Height = 28, Padding = new Padding(8, 8, 8, 0), Text = "Açınımı alınacak konfigürasyonları işaretleyin:" };
            _list = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true, IntegralHeight = false };
            foreach (string c in configs) _list.Items.Add(c, string.Equals(c, current, StringComparison.OrdinalIgnoreCase));

            var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 42, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6) };
            var cancel = new Button { Text = "İptal", Width = 80, DialogResult = DialogResult.Cancel };
            var ok = new Button { Text = "Tamam", Width = 80 };
            ok.Click += (s, e) =>
            {
                Selected = _list.CheckedItems.Cast<object>().Select(o => o.ToString()).ToList();
                if (Selected.Count == 0) { Ui.Warn("En az bir konfigürasyon seçin."); return; }
                DialogResult = DialogResult.OK;
            };
            var all = new Button { Text = "Tümü", Width = 80 };
            all.Click += (s, e) => { for (int i = 0; i < _list.Items.Count; i++) _list.SetItemChecked(i, true); };
            bottom.Controls.AddRange(new Control[] { cancel, ok, all });
            Controls.Add(_list);
            Controls.Add(lbl);
            Controls.Add(bottom);
            CancelButton = cancel;
        }
    }
}

namespace KolayExpert
{
    // ======================================================================
    //  QR kod ayarları + önizleme
    // ======================================================================
    public class QrForm : Form
    {
        private readonly SolidWorks.Interop.sldworks.ModelDoc2 _drw;
        private readonly TextBox _tpl;
        private readonly ComboBox _corner;
        private readonly NumericUpDown _size, _mx, _my;
        private readonly CheckBox _all;
        private readonly PictureBox _pic;
        private readonly Label _resolved;

        public QrForm(SolidWorks.Interop.sldworks.ModelDoc2 drawingForPreview)
        {
            _drw = drawingForPreview;
            Settings s = Settings.Current;
            Text = Ui.Title + " - QR Kod";
            Font = Ui.UiFont;
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = MaximizeBox = false;
            ClientSize = new Size(640, 470);

            Controls.Add(new Label { Left = 10, Top = 10, Width = 400, Text = "QR içeriği (her satır ayrı satır olur):" });
            _tpl = new TextBox { Left = 10, Top = 30, Width = 400, Height = 130, Multiline = true, ScrollBars = ScrollBars.Vertical,
                                 Text = (s.QrTemplate ?? "").Replace("\\n", "\r\n") };
            Controls.Add(_tpl);

            var tokens = new FlowLayoutPanel { Left = 10, Top = 164, Width = 400, Height = 62 };
            foreach (string t in new[] { "{DOSYA}", "{YOL}", "{KONF}", "{TARIH}", "{SAYFA}" })
            {
                string tt = t;
                var b = new Button { Text = t, AutoSize = true, Height = 24 };
                b.Click += (o, e) => { _tpl.SelectedText = tt; _tpl.Focus(); };
                tokens.Controls.Add(b);
            }
            var prop = new Button { Text = "+ Özel Özellik...", AutoSize = true, Height = 24 };
            prop.Click += (o, e) =>
            {
                string n = Ui.Prompt("Özel özellik adı (örn. Tanım, Revizyon, Proje):", "");
                if (!string.IsNullOrWhiteSpace(n)) { _tpl.SelectedText = "{P:" + n.Trim() + "}"; _tpl.Focus(); }
            };
            tokens.Controls.Add(prop);
            Controls.Add(tokens);

            int y = 236;
            Controls.Add(new Label { Left = 10, Top = y + 3, Width = 120, Text = "Konum:" });
            _corner = new ComboBox { Left = 140, Top = y, Width = 150, DropDownStyle = ComboBoxStyle.DropDownList };
            _corner.Items.AddRange(new object[] { "Sağ üst", "Sağ alt", "Sol üst", "Sol alt" });
            _corner.SelectedIndex = (int)s.QrPosition;
            Controls.Add(_corner);
            y += 32;
            Controls.Add(new Label { Left = 10, Top = y + 3, Width = 120, Text = "Boyut (mm):" });
            _size = new NumericUpDown { Left = 140, Top = y, Width = 80, Minimum = 8, Maximum = 200, DecimalPlaces = 0, Value = (decimal)Math.Max(8, Math.Min(200, s.QrSizeMm)) };
            Controls.Add(_size);
            y += 32;
            Controls.Add(new Label { Left = 10, Top = y + 3, Width = 120, Text = "Kenar boşluğu X/Y:" });
            _mx = new NumericUpDown { Left = 140, Top = y, Width = 70, Maximum = 500, Value = (decimal)Math.Max(0, Math.Min(500, s.QrMarginXmm)) };
            _my = new NumericUpDown { Left = 220, Top = y, Width = 70, Maximum = 500, Value = (decimal)Math.Max(0, Math.Min(500, s.QrMarginYmm)) };
            Controls.Add(_mx); Controls.Add(_my);
            y += 32;
            _all = new CheckBox { Left = 10, Top = y, Width = 300, Text = "Tüm sayfalara ekle", Checked = s.QrAllSheets };
            Controls.Add(_all);

            _pic = new PictureBox { Left = 430, Top = 30, Width = 190, Height = 190, BorderStyle = BorderStyle.FixedSingle, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.White };
            Controls.Add(new Label { Left = 430, Top = 10, Width = 190, Text = "Önizleme:" });
            Controls.Add(_pic);
            _resolved = new Label { Left = 430, Top = 226, Width = 195, Height = 150, ForeColor = Color.DarkBlue };
            Controls.Add(_resolved);

            Controls.Add(new Label { Left = 10, Top = 380, Width = 610, Height = 34, ForeColor = Color.DimGray,
                Text = "Not: Değeri boş kalan 'Etiket:' satırları QR'a yazılmaz. QR kod çizime resim olarak eklenir; silmek için çizimde resmi seçip Delete'e basın." });

            var ok = new Button { Text = "Ekle", Left = 440, Top = 424, Width = 85 };
            var cancel = new Button { Text = "İptal", Left = 535, Top = 424, Width = 85, DialogResult = DialogResult.Cancel };
            ok.Click += (o, e) => { SaveSettings(); DialogResult = DialogResult.OK; };
            Controls.Add(ok); Controls.Add(cancel);
            AcceptButton = null;
            CancelButton = cancel;

            _tpl.TextChanged += (o, e) => UpdatePreview();
            Shown += (o, e) => UpdatePreview();
        }

        private void SaveSettings()
        {
            Settings s = Settings.Current;
            s.QrTemplate = _tpl.Text.Replace("\r\n", "\\n").Replace("\n", "\\n");
            s.QrPosition = (QrCorner)_corner.SelectedIndex;
            s.QrSizeMm = (double)_size.Value;
            s.QrMarginXmm = (double)_mx.Value;
            s.QrMarginYmm = (double)_my.Value;
            s.QrAllSheets = _all.Checked;
            try { s.Save(); } catch { }
        }

        private void UpdatePreview()
        {
            try
            {
                string old = Settings.Current.QrTemplate;
                Settings.Current.QrTemplate = _tpl.Text.Replace("\r\n", "\\n").Replace("\n", "\\n");
                string text;
                try { text = _drw != null ? Commands.DrawingCommands.ResolveText(_drw, "Sayfa1") : Settings.Current.QrTemplate.Replace("\\n", "\n"); }
                finally { Settings.Current.QrTemplate = old; }
                if (string.IsNullOrWhiteSpace(text)) text = "-";
                _resolved.Text = text.Replace("\n", "\r\n");
                QrEncoder qr = QrEncoder.Encode(text);
                string tmp = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "kolay_qr_onizleme.png");
                qr.SavePng(tmp, 6, 2);
                using (var fs = System.IO.File.OpenRead(tmp))
                {
                    var img = Image.FromStream(fs);
                    var old2 = _pic.Image;
                    _pic.Image = new Bitmap(img);
                    img.Dispose();
                    if (old2 != null) old2.Dispose();
                }
            }
            catch (Exception ex) { _resolved.Text = ex.Message; }
        }
    }
}
