using System;
using System.IO;
using System.Text;
using System.Windows.Threading;

namespace PBCord
{
    public static class CrashLog {
        static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PBCord", "errors.log");
        public static void Write(Exception ex, string where)
        {
            if (ex == null) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                // журнал не растёт бесконечно
                if (File.Exists(FilePath) && new FileInfo(FilePath).Length > 2_000_000) File.Delete(FilePath);
                File.AppendAllText(FilePath,
                    $"==== {DateTime.Now:yyyy-MM-dd HH:mm:ss} | {VersionInfo.Full} | {where}\r\n{ex}\r\n\r\n", Encoding.UTF8);
            }
            catch { }
        }

        /// <summary>Выполнить действие интерфейса, не пропуская исключение наружу (с записью в журнал).</summary>
        public static void Safe(Action a, string where)
        {
            try { a(); } catch (Exception ex) { Write(ex, where); }
        }
    }
}
