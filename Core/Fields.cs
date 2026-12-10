using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using SolidWorks.Interop.sldworks;

namespace KolayExpert.Core
{
    /// <summary>Özel özellik etiketleri ({P:Ad}) ve özellik adı toplama yardımcıları.</summary>
    public static class Fields
    {
        public const string PropPrefix = "P:";
        private static readonly Regex PropToken = new Regex(@"\{P:([^}]+)\}", RegexOptions.Compiled);

        /// <summary>Metindeki {P:Özellik} etiketlerini modelin özellik değerleriyle değiştirir.</summary>
        public static string ExpandProps(string text, ModelDoc2 m, string config, ModelDoc2 fallback = null)
        {
            if (string.IsNullOrEmpty(text) || m == null) return text ?? "";
            return PropToken.Replace(text, mt =>
            {
                string name = mt.Groups[1].Value.Trim();
                string v = Sw.GetPropAny(m, config, new[] { name });
                if (string.IsNullOrEmpty(v) && fallback != null) v = Sw.GetPropAny(fallback, "", new[] { name });
                return v ?? "";
            });
        }

        public static bool IsProp(string key) { return key != null && key.StartsWith(PropPrefix); }
        public static string PropName(string key) { return key.Substring(PropPrefix.Length); }

        /// <summary>Bileşenlerdeki (dosya geneli + konfigürasyon) tüm özel özellik adlarını toplar.</summary>
        public static List<string> CollectPropertyNames(IEnumerable<CompInfo> comps, int maxDocs = 300)
        {
            var names = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int n = 0;
            foreach (CompInfo c in comps)
            {
                if (c.Model == null) continue;
                if (seen.Add(c.Path)) { foreach (string p in Sw.PropNames(c.Model, "")) names.Add(p); n++; }
                if (!string.IsNullOrEmpty(c.Config)) foreach (string p in Sw.PropNames(c.Model, c.Config)) names.Add(p);
                if (n >= maxDocs) break;
            }
            return names.OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
    }
}
