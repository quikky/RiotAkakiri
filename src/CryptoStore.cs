using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace RiotKirikae
{
    public static class CryptoStore
    {
        private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("RiotKirikae::DPAPI::v1");
        private static readonly JavaScriptSerializer Serializer = new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 };
        private static readonly byte[] BundleMagic = new byte[] { (byte)'R', (byte)'K', (byte)'S', (byte)'1' };

        private static string AccountsPath
        {
            get { return Path.Combine(Logger.AppDataDir, "accounts.dat"); }
        }

        private static string SettingsPath
        {
            get { return Path.Combine(Logger.AppDataDir, "settings.json"); }
        }

        public static string SessionsDir
        {
            get
            {
                string dir = Path.Combine(Logger.AppDataDir, "sessions");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                return dir;
            }
        }

        public static string GetLegacySessionFilePath(string accountId)
        {
            return Path.Combine(SessionsDir, accountId + ".yaml.dat");
        }

        public static string GetSessionBundlePath(string accountId)
        {
            return Path.Combine(SessionsDir, accountId + ".session.dat");
        }

        public static bool HasSavedSession(string accountId)
        {
            if (string.IsNullOrEmpty(accountId)) return false;
            return File.Exists(GetSessionBundlePath(accountId)) || File.Exists(GetLegacySessionFilePath(accountId));
        }

        public static List<AccountEntry> LoadAccounts()
        {
            try
            {
                if (!File.Exists(AccountsPath)) return new List<AccountEntry>();
                byte[] encrypted = File.ReadAllBytes(AccountsPath);
                byte[] plain = ProtectedData.Unprotect(encrypted, Entropy, DataProtectionScope.CurrentUser);
                string json = Encoding.UTF8.GetString(plain);
                List<AccountEntry> list = Serializer.Deserialize<List<AccountEntry>>(json);
                if (list == null) return new List<AccountEntry>();
                foreach (AccountEntry acc in list)
                {
                    acc.HasSavedSession = HasSavedSession(acc.Id);
                }
                return list;
            }
            catch (Exception ex)
            {
                Logger.Error("Failed to load accounts.dat", ex);
                return new List<AccountEntry>();
            }
        }

        public static void SaveAccounts(List<AccountEntry> accounts)
        {
            try
            {
                string json = Serializer.Serialize(accounts);
                byte[] plain = Encoding.UTF8.GetBytes(json);
                byte[] encrypted = ProtectedData.Protect(plain, Entropy, DataProtectionScope.CurrentUser);
                WriteAllBytesAtomic(AccountsPath, encrypted);
            }
            catch (Exception ex)
            {
                Logger.Error("Failed to save accounts.dat", ex);
                throw;
            }
        }

        public static void SaveSessionBundle(string accountId, Dictionary<string, byte[]> files)
        {
            if (files == null || files.Count == 0) return;
            using (MemoryStream ms = new MemoryStream())
            using (BinaryWriter bw = new BinaryWriter(ms, Encoding.UTF8))
            {
                bw.Write(BundleMagic);
                bw.Write(files.Count);
                foreach (KeyValuePair<string, byte[]> kv in files)
                {
                    byte[] data = kv.Value ?? new byte[0];
                    bw.Write(kv.Key);
                    bw.Write(data.Length);
                    bw.Write(data);
                }
                bw.Flush();
                byte[] encrypted = ProtectedData.Protect(ms.ToArray(), Entropy, DataProtectionScope.CurrentUser);
                WriteAllBytesAtomic(GetSessionBundlePath(accountId), encrypted);
            }
        }

        public static Dictionary<string, byte[]> LoadSessionBundle(string accountId)
        {
            string bundlePath = GetSessionBundlePath(accountId);
            if (File.Exists(bundlePath))
            {
                byte[] encrypted = File.ReadAllBytes(bundlePath);
                byte[] plain = ProtectedData.Unprotect(encrypted, Entropy, DataProtectionScope.CurrentUser);
                using (MemoryStream ms = new MemoryStream(plain))
                using (BinaryReader br = new BinaryReader(ms, Encoding.UTF8))
                {
                    byte[] magic = br.ReadBytes(4);
                    if (magic.Length != 4 || magic[0] != BundleMagic[0] || magic[1] != BundleMagic[1] ||
                        magic[2] != BundleMagic[2] || magic[3] != BundleMagic[3])
                    {
                        throw new InvalidDataException("Invalid session bundle header.");
                    }
                    int count = br.ReadInt32();
                    Dictionary<string, byte[]> result = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < count; i++)
                    {
                        string key = br.ReadString();
                        int len = br.ReadInt32();
                        byte[] data = br.ReadBytes(len);
                        result[key] = data;
                    }
                    return result;
                }
            }

            // Backwards compatibility with legacy single-file .yaml.dat
            string legacyPath = GetLegacySessionFilePath(accountId);
            if (File.Exists(legacyPath))
            {
                byte[] encrypted = File.ReadAllBytes(legacyPath);
                byte[] plain = ProtectedData.Unprotect(encrypted, Entropy, DataProtectionScope.CurrentUser);
                Dictionary<string, byte[]> legacy = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
                legacy["private_settings"] = plain;
                return legacy;
            }

            return null;
        }

        public static void DeleteSession(string accountId)
        {
            try
            {
                string bundlePath = GetSessionBundlePath(accountId);
                if (File.Exists(bundlePath)) File.Delete(bundlePath);
                string legacyPath = GetLegacySessionFilePath(accountId);
                if (File.Exists(legacyPath)) File.Delete(legacyPath);
            }
            catch (Exception ex)
            {
                Logger.Error("Failed to delete session for " + accountId, ex);
            }
        }

        private static void WriteAllBytesAtomic(string destPath, byte[] bytes)
        {
            string tmpPath = destPath + ".tmp";
            File.WriteAllBytes(tmpPath, bytes);
            if (File.Exists(destPath))
            {
                File.Delete(destPath);
            }
            File.Move(tmpPath, destPath);
        }

        public static AppSettings LoadSettings()
        {
            try
            {
                if (!File.Exists(SettingsPath)) return new AppSettings();
                string json = File.ReadAllText(SettingsPath, Encoding.UTF8);
                AppSettings s = Serializer.Deserialize<AppSettings>(json);
                return s != null ? s : new AppSettings();
            }
            catch (Exception ex)
            {
                Logger.Error("Failed to load settings.json", ex);
                return new AppSettings();
            }
        }

        public static void SaveSettings(AppSettings settings)
        {
            try
            {
                string json = Serializer.Serialize(settings);
                File.WriteAllText(SettingsPath, json, Encoding.UTF8);
                ApplyAutoStart(settings.StartWithWindows);
            }
            catch (Exception ex)
            {
                Logger.Error("Failed to save settings.json", ex);
            }
        }

        public static void ApplyAutoStart(bool enable)
        {
            const string runKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
            const string appName = "RiotKirikae";
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(runKeyPath, true))
                {
                    if (key == null) return;
                    if (enable)
                    {
                        string exePath = System.Reflection.Assembly.GetExecutingAssembly().Location;
                        key.SetValue(appName, "\"" + exePath + "\" --tray");
                    }
                    else
                    {
                        if (key.GetValue(appName) != null)
                        {
                            key.DeleteValue(appName, false);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error("Failed to update startup registry", ex);
            }
        }
    }
}
