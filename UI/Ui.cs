using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using KolayExpert.Core;

namespace KolayExpert
{
    /// <summary>Basit arayüz yardımcıları (mesaj kutuları, klasör seçimi, CSV yazma).</summary>
    public static partial class Ui
    {
        private class Win32Window : IWin32Window
        {
            public IntPtr Handle { get; private set; }
            public Win32Window(IntPtr h) { Handle = h; }
        }

        /// <summary>SolidWorks ana penceresi (diyaloglar arkada kalmasın diye).</summary>
        public static IWin32Window Owner
        {
            get { return new Win32Window(Process.GetCurrentProcess().MainWindowHandle); }
        }

        public const string Title = "KolayExpert";

        public static void Info(string msg) { MessageBox.Show(Owner, msg, Title, MessageBoxButtons.OK, MessageBoxIcon.Information); }
        public static void Warn(string msg) { MessageBox.Show(Owner, msg, Title, MessageBoxButtons.OK, MessageBoxIcon.Warning); }

        public static bool Ask(string msg)
        {
            return MessageBox.Show(Owner, msg, Title, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
        }

        /// <summary>Evet / Hayır / İptal. İptal = null.</summary>
        public static bool? AskCancel(string msg)
        {
            DialogResult r = MessageBox.Show(Owner, msg, Title, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (r == DialogResult.Cancel) return null;
            return r == DialogResult.Yes;
        }

        public static string PickFolder(string description, string initial)
        {
            using (var dlg = new FolderBrowserDialog())
            {
                dlg.Description = description;
                dlg.ShowNewFolderButton = true;
                if (!string.IsNullOrEmpty(initial) && Directory.Exists(initial)) dlg.SelectedPath = initial;
                return dlg.ShowDialog(Owner) == DialogResult.OK ? dlg.SelectedPath : null;
            }
        }

        public static void OpenFolder(string folder)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;
            try { Process.Start("explorer.exe", "\"" + folder + "\""); } catch { }
        }

        public static void SelectInExplorer(string file)
        {
            try { Process.Start("explorer.exe", "/select,\"" + file + "\""); } catch { }
        }

        public static void OpenFile(string file)
        {
            try { Process.Start(new ProcessStartInfo(file) { UseShellExecute = true }); } catch { }
        }

        /// <summary>
        /// CSV yazar (UTF-8 BOM, Türkçe karakterler Excel'de doğru görünür).
        /// </summary>
        public static void WriteCsv(string path, IList<string> headers, IEnumerable<IList<string>> rows, IEnumerable<string> extraLines = null)
        {
            string sep = Settings.Current.CsvSeparator;
            if (string.IsNullOrEmpty(sep)) sep = ";";
            var sb = new StringBuilder();
            sb.AppendLine(string.Join(sep, headers.Select(h => Esc(h, sep))));
            foreach (var r in rows) sb.AppendLine(string.Join(sep, r.Select(c => Esc(c, sep))));
            if (extraLines != null)
            {
                sb.AppendLine();
                foreach (string l in extraLines) sb.AppendLine(l);
            }
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
        }

        private static string Esc(string s, string sep)
        {
            s = s ?? "";
            if (s.Contains(sep) || s.Contains("\"") || s.Contains("\n"))
                return "\"" + s.Replace("\"", "\"\"") + "\"";
            return s;
        }

        /// <summary>
        /// Raporu ayardaki formatta (Excel/CSV) yazar ve tam dosya yolunu döndürür.
        /// images: veri satırı indeksi → PNG; imageCol: resim sütunu (yoksa -1).
        /// </summary>
        public static string WriteReport(string pathNoExt, string title, IList<string> headers, List<IList<string>> rows,
                                         List<string[]> footer, Dictionary<int, byte[]> images = null, int imageCol = -1, int imageSize = 80)
        {
            if (Settings.Current.ReportFormat == ReportFormat.CSV)
            {
                string sep = Settings.Current.CsvSeparator;
                var extra = footer == null ? null : footer.Select(f => string.Join(sep, f)).ToList();
                string csv = pathNoExt + ".csv";
                WriteCsv(csv, headers, rows, extra);
                return csv;
            }

            var w = new XlsxWriter { Title = title };
            w.SetHeaders(headers);
            if (imageCol >= 0) w.SetColumnWidth(imageCol, imageSize / 7.0 + 2);
            for (int i = 0; i < rows.Count; i++)
            {
                int r = w.AddRow(rows[i].Cast<object>().ToArray());
                byte[] png;
                if (images != null && imageCol >= 0 && images.TryGetValue(i, out png) && png != null)
                    w.AddImage(r, imageCol, png, imageSize, imageSize);
            }
            if (footer != null) foreach (string[] f in footer) w.AddFooterLine(f);
            string xlsx = pathNoExt + ".xlsx";
            try { w.Save(xlsx); }
            catch (IOException)
            {
                // Dosya Excel'de açıksa yeni adla kaydet
                xlsx = pathNoExt + "_" + DateTime.Now.ToString("HHmmss") + ".xlsx";
                w.Save(xlsx);
            }
            return xlsx;
        }

        /// <summary>Raporu kaydettikten sonra ayara göre açar.</summary>
        public static void AfterReport(string csvPath)
        {
            if (Settings.Current.OpenReportAfter) OpenFile(csvPath);
            else SelectInExplorer(csvPath);
        }

        /// <summary>Sonuç/günlük penceresini gösterir.</summary>
        public static void ShowLog(string title, string text, string folder)
        {
            using (var f = new ResultForm(title, text, folder)) f.ShowDialog(Owner);
        }

        /// <summary>Tek satırlık metin girişi (iptal = null).</summary>
        public static string Prompt(string label, string initial)
        {
            using (var f = new Form())
            {
                f.Text = Title; f.Font = UiFont; f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.StartPosition = FormStartPosition.CenterScreen; f.MinimizeBox = f.MaximizeBox = false;
                f.ClientSize = new Size(380, 110); f.TopMost = true;
                var l = new Label { Left = 10, Top = 10, Width = 360, Text = label };
                var t = new TextBox { Left = 10, Top = 34, Width = 360, Text = initial ?? "" };
                var ok = new Button { Text = "Tamam", Left = 210, Top = 70, Width = 75, DialogResult = DialogResult.OK };
                var no = new Button { Text = "İptal", Left = 295, Top = 70, Width = 75, DialogResult = DialogResult.Cancel };
                f.Controls.AddRange(new Control[] { l, t, ok, no });
                f.AcceptButton = ok; f.CancelButton = no;
                return f.ShowDialog() == DialogResult.OK ? t.Text : null;
            }
        }

        public static Font UiFont { get { return new Font("Segoe UI", 9f); } }
    }
}
