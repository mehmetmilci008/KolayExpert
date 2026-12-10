using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace KolayExpert.Core
{
    /// <summary>Montajda tekilleştirilmiş bileşen bilgisi.</summary>
    public class CompInfo
    {
        public string Path;
        public string Config;
        public int Qty;
        public ModelDoc2 Model;
        public bool IsAssembly;
        public string FileName { get { return System.IO.Path.GetFileNameWithoutExtension(Path); } }
    }

    /// <summary>SolidWorks API yardımcıları.</summary>
    public static class Sw
    {
        public static SldWorks App;

        public static ModelDoc2 Active
        {
            get { return App == null ? null : App.ActiveDoc as ModelDoc2; }
        }

        public static int DocType(ModelDoc2 m)
        {
            return m == null ? (int)swDocumentTypes_e.swDocNONE : m.GetType();
        }

        public static bool IsPart(ModelDoc2 m) { return DocType(m) == (int)swDocumentTypes_e.swDocPART; }
        public static bool IsAssembly(ModelDoc2 m) { return DocType(m) == (int)swDocumentTypes_e.swDocASSEMBLY; }
        public static bool IsDrawing(ModelDoc2 m) { return DocType(m) == (int)swDocumentTypes_e.swDocDRAWING; }

        public static int DocTypeFromPath(string path)
        {
            string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
            switch (ext)
            {
                case ".sldprt": return (int)swDocumentTypes_e.swDocPART;
                case ".sldasm": return (int)swDocumentTypes_e.swDocASSEMBLY;
                case ".slddrw": return (int)swDocumentTypes_e.swDocDRAWING;
                default: return (int)swDocumentTypes_e.swDocNONE;
            }
        }

        public static string ActiveConfigName(ModelDoc2 m)
        {
            try
            {
                Configuration c = m.ConfigurationManager.ActiveConfiguration;
                return c == null ? "" : c.Name;
            }
            catch { return ""; }
        }

        /// <summary>Dokümanın kayıtlı olmasını şart koşar.</summary>
        public static bool RequireSaved(ModelDoc2 m)
        {
            if (m != null && !string.IsNullOrEmpty(m.GetPathName())) return true;
            Ui.Warn("Lütfen önce dokümanı kaydedin.");
            return false;
        }

        /// <summary>Montajda seçili ilk bileşeni döndürür (yoksa null).</summary>
        public static Component2 SelectedComponent(ModelDoc2 m)
        {
            try
            {
                var sm = m.SelectionManager as SelectionMgr;
                if (sm == null) return null;
                return sm.GetSelectedObjectsComponent4(1, -1) as Component2;
            }
            catch { return null; }
        }

        // ------------------------------------------------------------------
        //  Doküman açma / kapama
        // ------------------------------------------------------------------
        public static ModelDoc2 OpenSilent(string path, out bool openedByUs)
        {
            openedByUs = false;
            var existing = App.GetOpenDocumentByName(path) as ModelDoc2;
            if (existing != null) return existing;

            int err = 0, warn = 0;
            ModelDoc2 m = App.OpenDoc6(path, DocTypeFromPath(path),
                (int)swOpenDocOptions_e.swOpenDocOptions_Silent, "", ref err, ref warn);
            openedByUs = m != null;
            return m;
        }

        public static void CloseIfOpened(ModelDoc2 m, bool openedByUs)
        {
            if (m == null || !openedByUs) return;
            try { App.CloseDoc(m.GetTitle()); } catch { }
        }

        public static void Activate(ModelDoc2 m)
        {
            if (m == null) return;
            int err = 0;
            object r = App.ActivateDoc3(m.GetPathName(), false, (int)swRebuildOnActivation_e.swDontRebuildActiveDoc, ref err);
            if (r == null) App.ActivateDoc3(m.GetTitle(), false, (int)swRebuildOnActivation_e.swDontRebuildActiveDoc, ref err);
        }

        /// <summary>Toplu işlemler sırasında yeni açılan pencereleri gizler.</summary>
        public static IDisposable HideNewDocuments()
        {
            return new DocVisibilityScope();
        }

        private class DocVisibilityScope : IDisposable
        {
            private static readonly int[] Types =
            {
                (int)swDocumentTypes_e.swDocPART, (int)swDocumentTypes_e.swDocASSEMBLY, (int)swDocumentTypes_e.swDocDRAWING
            };
            public DocVisibilityScope() { foreach (int t in Types) App.DocumentVisible(false, t); }
            public void Dispose() { foreach (int t in Types) App.DocumentVisible(true, t); }
        }

        /// <summary>Modeli geçici olarak istenen konfigürasyona alır, iş bitince eskiye döner.</summary>
        public static void WithConfig(ModelDoc2 m, string config, Action action)
        {
            string old = ActiveConfigName(m);
            bool switched = false;
            if (!string.IsNullOrEmpty(config) && !string.Equals(config, old, StringComparison.OrdinalIgnoreCase))
                switched = m.ShowConfiguration2(config);
            try { action(); }
            finally { if (switched && !string.IsNullOrEmpty(old)) m.ShowConfiguration2(old); }
        }

        // ------------------------------------------------------------------
        //  Montaj gezinme
        // ------------------------------------------------------------------
        /// <summary>
        /// Montajdaki tüm (alt seviyeler dahil) bileşenleri dosya+konfigürasyon bazında tekilleştirip adetler.
        /// </summary>
        public static List<CompInfo> CollectComponents(AssemblyDoc asm, bool includeAssemblies)
        {
            Settings s = Settings.Current;
            try { asm.ResolveAllLightWeightComponents(false); } catch { }

            var dict = new Dictionary<string, CompInfo>(StringComparer.OrdinalIgnoreCase);
            var order = new List<CompInfo>();
            object[] comps = asm.GetComponents(false) as object[];
            if (comps == null) return order;

            foreach (object o in comps)
            {
                var c = o as Component2;
                if (c == null) continue;
                try
                {
                    if (c.IsSuppressed()) continue;
                    if (c.IsEnvelope()) continue;
                    if (s.SkipExcludedFromBom && c.ExcludeFromBOM) continue;
                    if (ParentExcluded(c, s)) continue;
                }
                catch { }

                var m = c.GetModelDoc2() as ModelDoc2;
                if (m == null) continue;
                bool isAsm = IsAssembly(m);
                if (isAsm && !includeAssemblies) continue;

                string path = c.GetPathName();
                string cfg = c.ReferencedConfiguration ?? "";
                string key = path + "|" + cfg;

                CompInfo ci;
                if (!dict.TryGetValue(key, out ci))
                {
                    ci = new CompInfo { Path = path, Config = cfg, Qty = 0, Model = m, IsAssembly = isAsm };
                    dict[key] = ci;
                    order.Add(ci);
                }
                ci.Qty++;
            }
            return order.OrderBy(x => x.FileName, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        private static bool ParentExcluded(Component2 c, Settings s)
        {
            Component2 p = c.GetParent() as Component2;
            while (p != null)
            {
                if (p.IsSuppressed()) return true;
                if (s.SkipExcludedFromBom && p.ExcludeFromBOM) return true;
                p = p.GetParent() as Component2;
            }
            return false;
        }

        /// <summary>Aktif doküman parça ise onu, montaj ise montajın tüm parçalarını döndürür.</summary>
        public static List<CompInfo> PartsOfActive(ModelDoc2 m, bool includeAssemblies)
        {
            if (IsAssembly(m)) return CollectComponents((AssemblyDoc)m, includeAssemblies);
            return new List<CompInfo>
            {
                new CompInfo { Path = m.GetPathName(), Config = ActiveConfigName(m), Qty = 1, Model = m, IsAssembly = false }
            };
        }

        // ------------------------------------------------------------------
        //  Özel özellikler
        // ------------------------------------------------------------------
        public static CustomPropertyManager PropMgr(ModelDoc2 m, string config)
        {
            return m.Extension.get_CustomPropertyManager(config ?? "");
        }

        public static string GetProp(ModelDoc2 m, string name, string config, bool resolved)
        {
            try
            {
                CustomPropertyManager cpm = PropMgr(m, config);
                string val, res;
                bool wasRes;
                cpm.Get5(name, false, out val, out res, out wasRes);
                return resolved ? (res ?? "") : (val ?? "");
            }
            catch { return ""; }
        }

        /// <summary>Önce konfigürasyona özel, sonra dosya geneli özelliği okur.</summary>
        public static string GetPropAny(ModelDoc2 m, string config, IEnumerable<string> names)
        {
            foreach (string n in names)
            {
                string v = "";
                if (!string.IsNullOrEmpty(config)) v = GetProp(m, n, config, true);
                if (string.IsNullOrEmpty(v)) v = GetProp(m, n, "", true);
                if (!string.IsNullOrEmpty(v)) return v;
            }
            return "";
        }

        public static void SetProp(ModelDoc2 m, string name, string value, string config)
        {
            CustomPropertyManager cpm = PropMgr(m, config);
            cpm.Add3(name, (int)swCustomInfoType_e.swCustomInfoText, value,
                (int)swCustomPropertyAddOption_e.swCustomPropertyReplaceValue);
        }

        public static string[] PropNames(ModelDoc2 m, string config)
        {
            try
            {
                object o = PropMgr(m, config).GetNames();
                if (o == null) return new string[0];
                return ((object[])o).Select(x => x.ToString()).ToArray();
            }
            catch { return new string[0]; }
        }

        public static string Description(ModelDoc2 m, string config)
        {
            return GetPropAny(m, config, Split(Settings.Current.DescriptionPropertyNames));
        }

        public static string Material(ModelDoc2 m, string config)
        {
            try
            {
                var p = m as PartDoc;
                if (p == null) return "";
                string db;
                string mat = p.GetMaterialPropertyName2(config ?? "", out db);
                return mat ?? "";
            }
            catch { return ""; }
        }

        /// <summary>Aktif konfigürasyon için kütle (kg).</summary>
        public static double MassKg(ModelDoc2 m)
        {
            try
            {
                var mp = m.Extension.CreateMassProperty() as MassProperty;
                return mp == null ? 0 : mp.Mass;
            }
            catch { return 0; }
        }

        public static bool Save(ModelDoc2 m)
        {
            int e = 0, w = 0;
            return m.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref e, ref w);
        }

        public static bool SaveAs(ModelDoc2 m, string path, object exportData)
        {
            int e = 0, w = 0;
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            bool ok = m.Extension.SaveAs(path, (int)swSaveAsVersion_e.swSaveAsCurrentVersion,
                (int)swSaveAsOptions_e.swSaveAsOptions_Silent, exportData, ref e, ref w);
            return ok && e == 0;
        }

        // ------------------------------------------------------------------
        //  Özellik ağacı
        // ------------------------------------------------------------------
        public static IEnumerable<Feature> Features(ModelDoc2 m)
        {
            var f = m.FirstFeature() as Feature;
            while (f != null)
            {
                yield return f;
                f = f.GetNextFeature() as Feature;
            }
        }

        public static IEnumerable<Feature> SubFeatures(Feature f)
        {
            var s = f.GetFirstSubFeature() as Feature;
            while (s != null)
            {
                yield return s;
                s = s.GetNextSubFeature() as Feature;
            }
        }

        public static Feature FindFeatureByType(ModelDoc2 m, string typeName)
        {
            return Features(m).FirstOrDefault(f => f.GetTypeName2() == typeName);
        }

        // ------------------------------------------------------------------
        //  Birim ve metin yardımcıları
        // ------------------------------------------------------------------
        /// <summary>Doküman uzunluk biriminden mm'ye çarpan.</summary>
        public static double LengthUnitToMm(ModelDoc2 m)
        {
            try
            {
                int u = m.Extension.GetUserPreferenceInteger((int)swUserPreferenceIntegerValue_e.swUnitsLinear,
                    (int)swUserPreferenceOption_e.swDetailingNoOptionSpecified);
                switch (u)
                {
                    case (int)swLengthUnit_e.swMM: return 1.0;
                    case (int)swLengthUnit_e.swCM: return 10.0;
                    case (int)swLengthUnit_e.swMETER: return 1000.0;
                    case (int)swLengthUnit_e.swINCHES: return 25.4;
                    case (int)swLengthUnit_e.swFEET: return 304.8;
                    case (int)swLengthUnit_e.swFEETINCHES: return 304.8;
                    default: return 1.0;
                }
            }
            catch { return 1.0; }
        }

        private static readonly Regex NumRx = new Regex(@"-?\d+(?:[.,]\d+)?", RegexOptions.Compiled);

        public static double ParseNumber(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return double.NaN;
            Match mt = NumRx.Match(s);
            if (!mt.Success) return double.NaN;
            double d;
            return double.TryParse(mt.Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : double.NaN;
        }

        public static string Num(double v, int decimals = 2)
        {
            if (double.IsNaN(v)) return "";
            return Math.Round(v, decimals).ToString("0.##########", CultureInfo.CurrentCulture);
        }

        public static string SafeFileName(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder();
            char[] bad = System.IO.Path.GetInvalidFileNameChars();
            foreach (char ch in s) sb.Append(bad.Contains(ch) ? '-' : ch);
            return sb.ToString().Trim();
        }

        public static string[] Split(string list)
        {
            return (list ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim()).Where(x => x.Length > 0).ToArray();
        }

        // ------------------------------------------------------------------
        //  Çıktı klasörü
        // ------------------------------------------------------------------
        /// <summary>Ayarlara göre çıktı klasörünü belirler ve oluşturur.</summary>
        public static string OutputFolder(string sourcePath, string kind)
        {
            Settings s = Settings.Current;
            string baseDir = System.IO.Path.GetDirectoryName(sourcePath);
            string dir;
            switch (s.Output)
            {
                case OutputMode.DocumentFolder:
                    dir = baseDir; break;
                case OutputMode.FixedFolder:
                    dir = string.IsNullOrWhiteSpace(s.FixedFolder) ? System.IO.Path.Combine(baseDir, kind)
                                                                     : System.IO.Path.Combine(s.FixedFolder, kind);
                    break;
                default:
                    dir = System.IO.Path.Combine(baseDir, kind); break;
            }
            Directory.CreateDirectory(dir);
            return dir;
        }

        public static string DrawingPathFor(string modelPath)
        {
            if (string.IsNullOrEmpty(modelPath)) return null;
            string p = System.IO.Path.ChangeExtension(modelPath, ".SLDDRW");
            return File.Exists(p) ? p : null;
        }
    }
}
