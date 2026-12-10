using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;
using KolayExpert.Core;

namespace KolayExpert
{
    /// <summary>
    /// Renk kataloğu: renk seçilir, "Boyama modu" açıkken SolidWorks'te tıklanan parça/yüz o renge boyanır.
    /// Pencere açık kalır (modeless); seçim her 250 ms'de kontrol edilir.
    /// </summary>
    public class ColorCatalogForm : Form
    {
        private static ColorCatalogForm _instance;

        // RAL renkleri ekran için yaklaşık RGB karşılıklarıdır
        public static readonly CatalogColor[] Standard =
        {
            new CatalogColor("RAL 1003 Sinyal Sarı", 249, 168, 0),
            new CatalogColor("RAL 1013 İnci Beyazı", 227, 217, 198),
            new CatalogColor("RAL 1021 Kolza Sarısı", 238, 183, 0),
            new CatalogColor("RAL 1023 Trafik Sarısı", 240, 182, 0),
            new CatalogColor("RAL 2004 Saf Turuncu", 226, 83, 3),
            new CatalogColor("RAL 3000 Ateş Kırmızısı", 171, 37, 36),
            new CatalogColor("RAL 3020 Trafik Kırmızısı", 187, 30, 16),
            new CatalogColor("RAL 5010 Gentiyan Mavisi", 14, 78, 136),
            new CatalogColor("RAL 5012 Açık Mavi", 0, 137, 182),
            new CatalogColor("RAL 5015 Gök Mavisi", 0, 124, 176),
            new CatalogColor("RAL 6005 Yosun Yeşili", 15, 67, 54),
            new CatalogColor("RAL 6018 Sarı Yeşil", 72, 164, 63),
            new CatalogColor("RAL 7016 Antrasit Gri", 56, 62, 66),
            new CatalogColor("RAL 7035 Açık Gri", 203, 208, 204),
            new CatalogColor("RAL 7040 Pencere Grisi", 157, 161, 170),
            new CatalogColor("RAL 8017 Çikolata Kahve", 69, 50, 46),
            new CatalogColor("RAL 9005 Derin Siyah", 14, 14, 16),
            new CatalogColor("RAL 9006 Beyaz Alüminyum", 165, 165, 163),
            new CatalogColor("RAL 9010 Saf Beyaz", 241, 237, 225),
            new CatalogColor("RAL 9016 Trafik Beyazı", 241, 240, 234),
            new CatalogColor("Galvaniz", 182, 188, 194),
            new CatalogColor("Paslanmaz", 200, 202, 206),
            new CatalogColor("Pirinç", 181, 151, 66),
            new CatalogColor("Bakır", 184, 115, 51),
        };

        private CatalogColor _current;
        private readonly Label _currentLbl;
        private readonly Panel _currentSwatch;
        private readonly CheckBox _paintMode, _writeProp;
        private readonly RadioButton _rbComp, _rbPart, _rbFace;
        private readonly FlowLayoutPanel _swatches;
        private readonly Timer _timer;
        private readonly Label _status;

        public static void ShowSingle()
        {
            if (_instance == null || _instance.IsDisposed) _instance = new ColorCatalogForm();
            if (!_instance.Visible) _instance.Show(Ui.Owner);
            _instance.Activate();
        }

        private ColorCatalogForm()
        {
            Text = Ui.Title + " - Renk Kataloğu";
            Font = Ui.UiFont;
            StartPosition = FormStartPosition.Manual;
            Location = new Point(Screen.PrimaryScreen.WorkingArea.Right - 420, 120);
            ClientSize = new Size(390, 610);
            FormBorderStyle = FormBorderStyle.SizableToolWindow;
            TopMost = true;
            ShowInTaskbar = false;

            var top = new Panel { Dock = DockStyle.Top, Height = 186 };
            _currentSwatch = new Panel { Left = 10, Top = 10, Width = 40, Height = 40, BorderStyle = BorderStyle.FixedSingle };
            _currentLbl = new Label { Left = 58, Top = 10, Width = 320, Height = 40, Text = "Bir renk seçin", Font = new Font("Segoe UI", 10f, FontStyle.Bold) };

            _paintMode = new CheckBox { Left = 10, Top = 58, Width = 370, Text = "Boyama modu: tıkladığım parçayı bu renge boya", Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            _paintMode.CheckedChanged += (s, e) => { _timer.Enabled = _paintMode.Checked; SetStatus(_paintMode.Checked ? "Boyama modu AÇIK – SolidWorks'te parçalara tıklayın." : "Boyama modu kapalı."); };

            _rbComp = new RadioButton { Left = 10, Top = 84, Width = 370, Text = "Montajda bileşene uygula (sadece bu montajda görünür)", Checked = true };
            _rbPart = new RadioButton { Left = 10, Top = 106, Width = 370, Text = "Parça dosyasına uygula (her yerde görünür, parça kaydedilir)" };
            _rbFace = new RadioButton { Left = 10, Top = 128, Width = 370, Text = "Sadece tıklanan yüze uygula" };
            _writeProp = new CheckBox { Left = 10, Top = 152, Width = 370, Text = "Renk adını parçanın '" + Settings.Current.ColorPropertyName + "' özelliğine yaz", Checked = true };
            top.Controls.AddRange(new Control[] { _currentSwatch, _currentLbl, _paintMode, _rbComp, _rbPart, _rbFace, _writeProp });

            _swatches = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(6) };

            var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 70, Padding = new Padding(6) };
            var apply = new Button { Text = "Seçililere Uygula", Width = 120 };
            apply.Click += (s, e) => ApplyToSelection(true);
            var remove = new Button { Text = "Rengi Kaldır", Width = 110 };
            remove.Click += (s, e) => RemoveFromSelection();
            var custom = new Button { Text = "Özel Renk Ekle...", Width = 120 };
            custom.Click += (s, e) => AddCustom();
            _status = new Label { Width = 370, Height = 20, ForeColor = Color.DarkGreen };
            bottom.Controls.AddRange(new Control[] { apply, remove, custom, _status });

            Controls.Add(_swatches);
            Controls.Add(top);
            Controls.Add(bottom);

            _timer = new Timer { Interval = 250 };
            _timer.Tick += (s, e) => { if (_paintMode.Checked) ApplyToSelection(false); };
            FormClosing += (s, e) => { _timer.Enabled = false; };

            BuildSwatches();
        }

        private void BuildSwatches()
        {
            _swatches.Controls.Clear();
            var all = new List<CatalogColor>(Standard);
            if (Settings.Current.CustomColors != null) all.AddRange(Settings.Current.CustomColors);
            var tip = new ToolTip();
            foreach (CatalogColor c in all)
            {
                CatalogColor cc = c;
                var b = new Button
                {
                    Width = 84, Height = 52, FlatStyle = FlatStyle.Flat,
                    BackColor = Color.FromArgb(c.R, c.G, c.B),
                    ForeColor = (c.R * 0.3 + c.G * 0.59 + c.B * 0.11) > 140 ? Color.Black : Color.White,
                    Text = ShortName(c.Name), Font = new Font("Segoe UI", 7.5f), Margin = new Padding(3)
                };
                tip.SetToolTip(b, c.Name + "  (R" + c.R + " G" + c.G + " B" + c.B + ")");
                b.Click += (s, e) => Select(cc);
                if (Settings.Current.CustomColors != null && Settings.Current.CustomColors.Contains(c))
                {
                    var menu = new ContextMenuStrip();
                    menu.Items.Add("Kataloğdan sil", null, (s, e) =>
                    {
                        Settings.Current.CustomColors.Remove(cc);
                        Settings.Current.Save();
                        BuildSwatches();
                    });
                    b.ContextMenuStrip = menu;
                }
                _swatches.Controls.Add(b);
            }
        }

        private static string ShortName(string n)
        {
            // "RAL 7035 Açık Gri" → "RAL 7035\nAçık Gri"
            if (n.StartsWith("RAL ") && n.Length > 9) return n.Substring(0, 8) + "\n" + n.Substring(9);
            return n;
        }

        private void Select(CatalogColor c)
        {
            _current = c;
            _currentSwatch.BackColor = Color.FromArgb(c.R, c.G, c.B);
            _currentLbl.Text = c.Name;
            SetStatus("Seçili renk: " + c.Name + (_paintMode.Checked ? "  – parçalara tıklayın" : "  – 'Boyama modu'nu açın veya 'Seçililere Uygula'"));
        }

        private void SetStatus(string t) { _status.Text = t; }

        private void AddCustom()
        {
            using (var dlg = new ColorDialog { FullOpen = true })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                string name = Ui.Prompt("Renk adı (örn. Firma Mavisi, RAL 5017):", "Özel Renk");
                if (string.IsNullOrWhiteSpace(name)) return;
                var c = new CatalogColor(name.Trim(), dlg.Color.R, dlg.Color.G, dlg.Color.B);
                if (Settings.Current.CustomColors == null) Settings.Current.CustomColors = new List<CatalogColor>();
                Settings.Current.CustomColors.Add(c);
                Settings.Current.Save();
                BuildSwatches();
                Select(c);
            }
        }

        private double[] Values()
        {
            // R, G, B, Ambient, Diffuse, Specular, Shininess, Transparency, Emission
            return new[] { _current.R / 255.0, _current.G / 255.0, _current.B / 255.0, 1.0, 1.0, 0.4, 0.3, 0.0, 0.0 };
        }

        private bool _busy;

        /// <summary>Seçili nesnelere rengi uygular. fromTimer: boyama modunda sessiz çalışır.</summary>
        private void ApplyToSelection(bool explicitClick)
        {
            if (_busy) return;
            if (_current == null) { if (explicitClick) Ui.Warn("Önce katalogdan bir renk seçin."); return; }
            ModelDoc2 m = Sw.Active;
            if (m == null || Sw.IsDrawing(m)) return;
            var sm = m.SelectionManager as SelectionMgr;
            if (sm == null) return;
            int count = sm.GetSelectedObjectCount2(-1);
            if (count == 0) { if (explicitClick) Ui.Warn("SolidWorks'te parça veya yüz seçin."); return; }

            _busy = true;
            try
            {
                double[] vals = Values();
                int done = 0;
                var models = new Dictionary<string, ModelDoc2>(StringComparer.OrdinalIgnoreCase);

                if (_rbFace.Checked)
                {
                    for (int i = 1; i <= count; i++)
                    {
                        if (sm.GetSelectedObjectType3(i, -1) != (int)swSelectType_e.swSelFACES) continue;
                        var face = sm.GetSelectedObject6(i, -1) as Face2;
                        if (face == null) continue;
                        face.MaterialPropertyValues = vals;
                        done++;
                        Component2 fc = sm.GetSelectedObjectsComponent4(i, -1) as Component2;
                        ModelDoc2 fm = fc != null ? fc.GetModelDoc2() as ModelDoc2 : (Sw.IsPart(m) ? m : null);
                        if (fm != null) models[fm.GetPathName() ?? fm.GetTitle()] = fm;
                    }
                }
                else if (Sw.IsAssembly(m))
                {
                    var comps = new Dictionary<string, Component2>();
                    for (int i = 1; i <= count; i++)
                    {
                        var c = sm.GetSelectedObjectsComponent4(i, -1) as Component2;
                        if (c != null) comps[c.Name2] = c;
                    }
                    foreach (Component2 c in comps.Values)
                    {
                        var cm = c.GetModelDoc2() as ModelDoc2;
                        if (_rbPart.Checked && cm is PartDoc)
                        {
                            ((PartDoc)cm).MaterialPropertyValues = vals;
                            c.RemoveMaterialProperty2((int)swInConfigurationOpts_e.swThisConfiguration, null);
                            cm.SetSaveFlag();
                        }
                        else c.SetMaterialPropertyValues2(vals, (int)swInConfigurationOpts_e.swThisConfiguration, null);
                        if (cm != null) models[c.GetPathName()] = cm;
                        done++;
                    }
                }
                else if (Sw.IsPart(m))
                {
                    ((PartDoc)m).MaterialPropertyValues = vals;
                    m.SetSaveFlag();
                    models[m.GetPathName() ?? m.GetTitle()] = m;
                    done++;
                }

                if (_writeProp.Checked)
                    foreach (ModelDoc2 d in models.Values)
                    {
                        try { Sw.SetProp(d, Settings.Current.ColorPropertyName, _current.Name, ""); } catch { }
                    }

                m.ClearSelection2(true);
                m.GraphicsRedraw2();
                if (done > 0) SetStatus(done + " nesne boyandı: " + _current.Name);
            }
            catch (Exception ex) { SetStatus("Hata: " + ex.Message); }
            finally { _busy = false; }
        }

        private void RemoveFromSelection()
        {
            ModelDoc2 m = Sw.Active;
            if (m == null) return;
            var sm = m.SelectionManager as SelectionMgr;
            int count = sm == null ? 0 : sm.GetSelectedObjectCount2(-1);
            if (count == 0) { Ui.Warn("Rengi kaldırılacak bileşenleri seçin."); return; }
            int done = 0;
            for (int i = 1; i <= count; i++)
            {
                var c = sm.GetSelectedObjectsComponent4(i, -1) as Component2;
                if (c != null && c.RemoveMaterialProperty2((int)swInConfigurationOpts_e.swThisConfiguration, null)) done++;
            }
            m.ClearSelection2(true);
            m.GraphicsRedraw2();
            SetStatus(done + " bileşenin rengi kaldırıldı.");
        }
    }
}
