using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace KolayExpert.Core
{
    /// <summary>Kesim listesi okuma ve Profil Kesim / Sac Yerleşim / Nerede Kullanılıyor için ortak yardımcılar (v2.5).</summary>
    public static class CutList
    {
        /// <summary>Parçanın kesim listesi klasörleri (gövde klasörü güncellenerek).</summary>
        public static IEnumerable<Feature> Folders(ModelDoc2 m)
        {
            foreach (Feature f in Sw.Features(m).ToList())
            {
                if (f.GetTypeName2() != "SolidBodyFolder") continue;
                try { var bf = f.GetSpecificFeature2() as BodyFolder; if (bf != null) bf.UpdateCutList(); } catch { }
                foreach (Feature sub in Sw.SubFeatures(f))
                    if (sub.GetTypeName2() == "CutListFolder") yield return sub;
            }
        }

        /// <summary>Kesim listesi klasörünün özellikleri: ad → çözülmüş değer.</summary>
        public static Dictionary<string, string> Props(Feature folder)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                CustomPropertyManager cpm = folder.CustomPropertyManager;
                var names = cpm == null ? null : cpm.GetNames() as object[];
                if (names == null) return d;
                foreach (object n in names)
                {
                    string val, res; bool wr;
                    cpm.Get5(n.ToString(), false, out val, out res, out wr);
                    d[n.ToString()] = res ?? "";
                }
            }
            catch { }
            return d;
        }

        /// <summary>
        /// Adı koşula uyan ilk dolu özelliğin değeri. Ad küçük harfe çevrilip Türkçe karakterlerden arındırılarak
        /// verilir ("Sınırlayıcı Kutu Uzunluğu" → "sinirlayici kutu uzunlugu"); İngilizce ve Türkçe adlar aynı koşulla yakalanır.
        /// </summary>
        public static string Find(Dictionary<string, string> props, Func<string, bool> nameMatch)
        {
            foreach (var kv in props)
                if (nameMatch(Fold(kv.Key)) && !string.IsNullOrWhiteSpace(kv.Value)) return kv.Value;
            return "";
        }

        public static string Fold(string s)
        {
            var sb = new StringBuilder(s.Length);
            foreach (char ch in s)
            {
                switch (ch)
                {
                    case 'ı': case 'I': case 'İ': case 'i': sb.Append('i'); break;
                    case 'ş': case 'Ş': sb.Append('s'); break;
                    case 'ğ': case 'Ğ': sb.Append('g'); break;
                    case 'ü': case 'Ü': sb.Append('u'); break;
                    case 'ö': case 'Ö': sb.Append('o'); break;
                    case 'ç': case 'Ç': sb.Append('c'); break;
                    case '\u0307': break;
                    default: sb.Append(char.ToLowerInvariant(ch)); break;
                }
            }
            return sb.ToString().Trim();
        }

        // SolidWorks Türkçe adları ek alır ve sürüme göre değişir ("Sınırlayıcı / Sınırlandırıcı Kutu Uzunluğu", "... Genişliği",
        // "Sac Levha Kalınlığı"): bu yüzden kelime kökü aranır (k → ğ yumuşaması). Ad, Fold edilmiş olmalıdır.
        public static bool IsBox(string n) { return n.Contains("bounding") || n.Contains("sinirla") || n.Contains("kutu"); }
        public static bool IsBoxLength(string n) { return IsBox(n) && (n.Contains("length") || n.Contains("uzunlu")); }
        public static bool IsBoxWidth(string n) { return IsBox(n) && (n.Contains("width") || n.Contains("genisli")); }
        public static bool IsThickness(string n) { return n.Contains("thickness") || n.Contains("kalinl"); }

        public static int ConfigCount(ModelDoc2 m)
        {
            try { return m.GetConfigurationCount(); } catch { return 1; }
        }

        /// <summary>Dosyayı (açık değilse) açar ve etkin pencere yapar.</summary>
        public static ModelDoc2 OpenVisible(string path)
        {
            var open = Sw.App.GetOpenDocumentByName(path) as ModelDoc2;
            int err = 0, warn = 0;
            if (open == null)
                open = Sw.App.OpenDoc6(path, Sw.DocTypeFromPath(path), (int)swOpenDocOptions_e.swOpenDocOptions_Silent, "", ref err, ref warn);
            if (open != null) Sw.App.ActivateDoc3(open.GetTitle(), false, (int)swRebuildOnActivation_e.swUserDecision, ref err);
            return open;
        }

        /// <summary>Dosyanın doğrudan referans verdiği dosyaların tam yolları, dosya açılmadan (okunamazsa null).</summary>
        public static string[] Dependencies(string file)
        {
            try
            {
                object o = Sw.App.GetDocumentDependencies2(file, false, true, false);
                var arr = o as object[];
                string[] items = arr != null ? arr.Select(x => x as string).ToArray() : o as string[];
                if (items == null) return null;
                var res = new List<string>();
                for (int i = 1; i < items.Length; i += 2)
                    if (!string.IsNullOrEmpty(items[i])) res.Add(items[i]);
                return res.ToArray();
            }
            catch (Exception ex) { Log.Write("Referanslar okunamadı " + file + ": " + ex.Message); return null; }
        }
    }
}
