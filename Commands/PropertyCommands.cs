using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using SolidWorks.Interop.sldworks;
using KolayExpert.Core;

namespace KolayExpert.Commands
{
    public static class PropertyCommands
    {
        // ------------------------------------------------------------------
        //  Özellik editörü
        // ------------------------------------------------------------------
        public static void PropertyEditor()
        {
            ModelDoc2 m = Sw.Active;
            if (m == null) { Ui.Warn("Açık doküman yok."); return; }

            // Montajda bir bileşen seçiliyse onun özelliklerini düzenle
            if (Sw.IsAssembly(m))
            {
                Component2 c = Sw.SelectedComponent(m);
                var cm = c == null ? null : c.GetModelDoc2() as ModelDoc2;
                if (cm != null && Ui.Ask("Seçili bileşenin (" + Path.GetFileName(c.GetPathName()) + ") özellikleri düzenlensin mi?\r\nHayır derseniz montajın kendi özellikleri açılır."))
                    m = cm;
            }

            using (var f = new PropertyEditorForm(m)) f.ShowDialog(Ui.Owner);
        }

        // ------------------------------------------------------------------
        //  Toplu özellik
        // ------------------------------------------------------------------
        public static void BatchProperty()
        {
            ModelDoc2 m = Sw.Active;
            if (!Sw.IsAssembly(m)) { Ui.Warn("Bu komut montajda çalışır. Tek parça için 'Özellik Editörü'nü kullanın."); return; }

            string name, value; bool cfgSpecific, save, onlyEmpty, inclAsm;
            using (var f = new BatchPropertyForm())
            {
                if (f.ShowDialog(Ui.Owner) != DialogResult.OK) return;
                name = f.PropName; value = f.PropValue; cfgSpecific = f.ConfigSpecific;
                save = f.SaveAfter; onlyEmpty = f.OnlyEmpty; inclAsm = f.IncludeAssemblies;
            }
            if (string.IsNullOrEmpty(name)) { Ui.Warn("Özellik adı boş olamaz."); return; }

            List<CompInfo> comps = Sw.CollectComponents((AssemblyDoc)m, inclAsm);
            var changed = new Dictionary<string, ModelDoc2>(StringComparer.OrdinalIgnoreCase);
            var done = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int count = 0;

            foreach (CompInfo c in comps)
            {
                string cfg = cfgSpecific ? c.Config : "";
                string key = c.Path + "|" + cfg;
                if (!done.Add(key)) continue; // dosya geneli yazımda aynı dosyaya bir kez

                if (onlyEmpty && !string.IsNullOrEmpty(Sw.GetProp(c.Model, name, cfg, false))) continue;

                string v = ExpandTokens(value, c.Path, c.Config);
                Sw.SetProp(c.Model, name, v, cfg);
                changed[c.Path] = c.Model;
                count++;
            }

            if (save) foreach (ModelDoc2 d in changed.Values) Sw.Save(d);
            Ui.Info("'" + name + "' özelliği " + count + " yere yazıldı (" + changed.Count + " dosya)." + (save ? "\r\nDosyalar kaydedildi." : ""));
        }

        // ------------------------------------------------------------------
        //  Standart özellikler
        // ------------------------------------------------------------------
        public static void StandardProperties()
        {
            ModelDoc2 m = Sw.Active;
            if (m == null) { Ui.Warn("Açık doküman yok."); return; }
            if (!Sw.RequireSaved(m)) return;

            var targets = new List<ModelDoc2> { m };
            if (Sw.IsAssembly(m))
            {
                bool? all = Ui.AskCancel("Standart özellikler montajdaki TÜM parça ve alt montajlara eklensin mi?\r\n\r\nEvet: tüm bileşenler + montaj\r\nHayır: sadece bu montaj");
                if (all == null) return;
                if (all == true)
                    targets.AddRange(Sw.CollectComponents((AssemblyDoc)m, true)
                        .GroupBy(c => c.Path, StringComparer.OrdinalIgnoreCase).Select(g => g.First().Model));
            }

            bool save = Ui.Ask("Sadece eksik özellikler eklenecek (mevcut değerler değiştirilmez).\r\n\r\nİşlem sonunda dosyalar kaydedilsin mi?");
            string[] names = Sw.Split(Settings.Current.StandardPropertyNames);
            int added = 0;

            foreach (ModelDoc2 d in targets)
            {
                var existing = new HashSet<string>(Sw.PropNames(d, ""), StringComparer.OrdinalIgnoreCase);
                bool any = false;
                foreach (string n in names)
                {
                    if (existing.Contains(n)) continue;
                    Sw.SetProp(d, n, DefaultValueFor(d, n), "");
                    added++; any = true;
                }
                if (any && save) Sw.Save(d);
            }
            Ui.Info(targets.Count + " dosya tarandı, " + added + " özellik eklendi.");
        }

        /// <summary>Standart özellik için varsayılan değer/ifade.</summary>
        public static string DefaultValueFor(ModelDoc2 m, string propName)
        {
            string path = m.GetPathName();
            string file = Path.GetFileName(path);
            string n = propName.ToLowerInvariant();
            bool isPart = Sw.IsPart(m);

            if (n.StartsWith("malzeme") || n == "material")
                return isPart ? "\"SW-Material@" + file + "\"" : "";
            if (n.StartsWith("ağırlık") || n.StartsWith("agirlik") || n.StartsWith("kütle") || n == "weight" || n == "mass")
                return Sw.IsDrawing(m) ? "" : "\"SW-Mass@" + file + "\"";
            if (n.StartsWith("parça no") || n.StartsWith("parca no") || n.Contains("part no") || n == "partno")
                return Path.GetFileNameWithoutExtension(path);
            if (n.StartsWith("çizen") || n.StartsWith("cizen") || n == "drawnby")
                return System.Environment.UserName;
            if (n.StartsWith("revizyon") || n == "revision")
                return "00";
            return "";
        }

        public static string ExpandTokens(string value, string path, string config)
        {
            return (value ?? "")
                .Replace("{DOSYAUZANTI}", Path.GetFileName(path))
                .Replace("{DOSYA}", Path.GetFileNameWithoutExtension(path))
                .Replace("{KONF}", config ?? "");
        }
    }
}
