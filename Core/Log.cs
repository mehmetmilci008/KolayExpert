using System;
using System.IO;
using System.Text;

namespace KolayExpert.Core
{
    /// <summary>Basit günlük dosyası: %AppData%\KolayExpert\kolayexpert.log</summary>
    public static class Log
    {
        public static string FilePath
        {
            get
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "KolayExpert");
                Directory.CreateDirectory(dir);
                return Path.Combine(dir, "kolayexpert.log");
            }
        }

        public static void Reset()
        {
            try { File.WriteAllText(FilePath, "", new UTF8Encoding(true)); } catch { }
        }

        public static void Write(string line)
        {
            try { File.AppendAllText(FilePath, DateTime.Now.ToString("HH:mm:ss") + "  " + line + Environment.NewLine, Encoding.UTF8); } catch { }
        }
    }
}
