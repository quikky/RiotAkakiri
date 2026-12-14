using System;
using System.IO;
using System.Text;

namespace RiotKirikae
{
    public static class Logger
    {
        private static readonly object SyncLock = new object();
        public static string AppDataDir
        {
            get
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "RiotKirikae");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                return dir;
            }
        }

        public static string LogDir
        {
            get
            {
                string dir = Path.Combine(AppDataDir, "logs");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                return dir;
            }
        }

        public static string LogFilePath
        {
            get { return Path.Combine(LogDir, "app.log"); }
        }

        public static void Info(string message)
        {
            Write("INFO", message);
        }

        public static void Warn(string message)
        {
            Write("WARN", message);
        }

        public static void Error(string message, Exception ex)
        {
            string detail = ex != null ? (message + " | " + ex.GetType().Name + ": " + ex.Message) : message;
            Write("ERROR", detail);
        }

        private static void Write(string level, string message)
        {
            try
            {
                lock (SyncLock)
                {
                    string line = string.Format("[{0:yyyy-MM-dd HH:mm:ss}] [{1}] {2}{3}",
                        DateTime.Now, level, message, Environment.NewLine);
                    File.AppendAllText(LogFilePath, line, Encoding.UTF8);
                }
            }
            catch
            {
                // Ignore logging failure
            }
        }
    }
}
