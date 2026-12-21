using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using SolidWorks.Interop.sldworks;
using KolayExpert.Core;

namespace KolayExpert.Commands
{
    public static class ToolCommands
    {
        // ------------------------------------------------------------------
        //  Toplu yeniden kaydet (sürüm yükseltme)
        // ------------------------------------------------------------------
        public static void BatchResave()
        {
            ModelDoc2 a = Sw.Active;
            string folder = Ui.PickFolder("Yeniden kaydedilecek SolidWorks dosyalarının klasörünü seçin",
                a != null && !string.IsNullOrEmpty(a.GetPathName()) ? Path.GetDirectoryName(a.GetPathName()) : "");
            if (folder == null) return;

            bool? rec = Ui.AskCancel("Alt klasörler de taransın mı?");
            if (rec == null) return;

            var opt = rec == true ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
            // Önce parçalar, sonra montajlar, en son çizimler (referans sırası)
            string[] files = new[] { "*.sldprt", "*.sldasm", "*.slddrw" }
                .SelectMany(p => Directory.GetFiles(folder, p, opt).OrderBy(x => x))
                .Where(p => !Path.GetFileName(p).StartsWith("~$"))
                .ToArray();
            if (files.Length == 0) { Ui.Warn("SolidWorks dosyası bulunamadı."); return; }
            if (!Ui.Ask(files.Length + " dosya açılıp yeniden kaydedilecek. Bu işlem dosyaları güncel SolidWorks sürümüne yükseltir ve geri alınamaz.\r\n\r\nDevam edilsin mi?")) return;

            var log = new StringBuilder();
            int ok = 0, fail = 0;
            using (var pf = new ProgressForm("Toplu Kaydet", files.Length))
            {
                pf.Show(Ui.Owner);
                for (int i = 0; i < files.Length; i++)
                {
                    if (pf.Cancelled) { log.AppendLine("--- Kullanıcı iptal etti ---"); break; }
                    string p = files[i];
                    pf.Step(i, Path.GetFileName(p));
                    bool opened = false;
                    ModelDoc2 d = null;
                    try
                    {
                        d = Sw.OpenSilent(p, out opened);
                        if (d == null) { fail++; log.AppendLine("AÇILAMADI  " + p); continue; }
                        if (Sw.Save(d)) { ok++; log.AppendLine("OK    " + p); }
                        else { fail++; log.AppendLine("HATA  " + p); }
                    }
                    catch (Exception ex) { fail++; log.AppendLine("HATA  " + p + " : " + ex.Message); }
                    finally { Sw.CloseIfOpened(d, opened); }
                }
                pf.Step(files.Length, "Bitti");
            }
            Ui.ShowLog("Toplu Kaydet", "Başarılı: " + ok + "   Hatalı: " + fail + "\r\n\r\n" + log, folder);
        }

        // ------------------------------------------------------------------
        //  Klasörü aç
        // ------------------------------------------------------------------
        public static void OpenFolder()
        {
            ModelDoc2 m = Sw.Active;
            if (m == null || string.IsNullOrEmpty(m.GetPathName())) { Ui.Warn("Kayıtlı bir doküman açın."); return; }
            string path = m.GetPathName();
            Component2 c = Sw.IsAssembly(m) ? Sw.SelectedComponent(m) : null;
            if (c != null) path = c.GetPathName();
            Ui.SelectInExplorer(path);
        }

        // ------------------------------------------------------------------
        //  Ayarlar
        // ------------------------------------------------------------------
        public static void ShowSettings()
        {
            RibbonLabelMode before = Settings.Current.RibbonTextMode;
            using (var f = new SettingsForm(Settings.Current))
            {
                if (f.ShowDialog(Ui.Owner) == DialogResult.OK)
                {
                    f.Result.Save();
                    Ui.Info("Ayarlar kaydedildi.\r\n" + Settings.FilePath +
                            (f.Result.RibbonTextMode != before ? "\r\n\r\nRibbon görünümü SolidWorks yeniden başlatılınca değişecek." : ""));
                }
            }
        }

        // ------------------------------------------------------------------
        //  Hakkında
        // ------------------------------------------------------------------
        public static void About()
        {
            string ver = typeof(ToolCommands).Assembly.GetName().Version.ToString();
            Ui.Info("KolayExpert  v" + ver + "\r\n\r\n" +
                    "SolidWorks için toplu makro ve verimlilik eklentisi.\r\n\r\n" +
                    "• Sac Metal: Açınım DXF, Toplu DXF, Sac Raporu, Kalınlık Özeti, Sac Özellik Yaz, DXF Adı\r\n" +
                    "• Dışa Aktar: PDF, DWG, STEP, Toplu Çizim, Toplu STEP, Montajı Topla\r\n" +
                    "• Özellikler: Özellik Editörü, Toplu Özellik, Standart Özellikler, Stok Ölçüsü, Eksik Özellik\r\n" +
                    "• Montaj: Malzeme Listesi (resimli), Renklendir, Renkleri Sil, Tümünü Göster, Kütle Raporu, Çizimi Aç, Renk Kataloğu, Maliyet, Nerede Kullanılıyor\r\n" +
                    "• Kesim: Profil Kesim (stok boylarına en az fire), Sac Yerleşim (levha yerleşimi)\r\n" +
                    "• Teknik Resim: QR Ekle, Toplu QR\r\n" +
                    "• Araçlar: Toplu Kaydet, Klasörü Aç, Ayarlar\r\n\r\n" +
                    "SolidWorks sürümü: " + Sw.App.RevisionNumber() + "\r\n" +
                    "Ayar dosyası: " + Settings.FilePath);
        }
    }
}
