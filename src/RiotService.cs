using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Management;
using System.Net;
using System.Net.Security;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace RiotKirikae
{
    public class GameStateCheckResult
    {
        public bool IsBusy { get; set; }
        public string Reason { get; set; }
    }

    public class SwitchResult
    {
        public bool Success { get; set; }
        public bool Cancelled { get; set; }
        public string Message { get; set; }
        public string DetectedRiotId { get; set; }
        public bool SessionSaved { get; set; }
    }

    public static class RiotService
    {
        private static readonly JavaScriptSerializer Serializer = new JavaScriptSerializer();

        // Never kill vgc / vgtray (Riot Vanguard)
        private static readonly string[] RiotProcessNames = new[]
        {
            "League of Legends",
            "LeagueClientUxRender",
            "LeagueClientUx",
            "LeagueClient",
            "TFTClient",
            "VALORANT-Win64-Shipping",
            "VALORANT",
            "LoR",
            "Lion-Win64-Shipping",
            "RiotClientUxRender",
            "RiotClientUx",
            "RiotClientServices",
            "RiotClientCrashHandler"
        };

        private static readonly string[] RiotProcessExeNames = new[]
        {
            "League of Legends.exe",
            "LeagueClientUxRender.exe",
            "LeagueClientUx.exe",
            "LeagueClient.exe",
            "TFTClient.exe",
            "VALORANT-Win64-Shipping.exe",
            "VALORANT.exe",
            "LoR.exe",
            "Lion-Win64-Shipping.exe",
            "RiotClientUxRender.exe",
            "RiotClientUx.exe",
            "RiotClientServices.exe",
            "RiotClientCrashHandler.exe"
        };

        static RiotService()
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
        }

        internal static bool ValidateLoopbackCertificate(
            object sender,
            X509Certificate certificate,
            X509Chain chain,
            SslPolicyErrors sslPolicyErrors)
        {
            if (sslPolicyErrors == SslPolicyErrors.None) return true;
            HttpWebRequest req = sender as HttpWebRequest;
            if (req != null)
            {
                Uri targetUri = req.Address ?? req.RequestUri;
                if (targetUri != null && string.Equals(targetUri.Host, "127.0.0.1", StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }

        public static string RiotClientDataDir
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Riot Games", "Riot Client", "Data");
            }
        }

        public static string RiotClientConfigDir
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Riot Games", "Riot Client", "Config");
            }
        }

        public static string PrivateSettingsPath
        {
            get { return Path.Combine(RiotClientDataDir, "RiotGamesPrivateSettings.yaml"); }
        }

        public static string SessionsLiveDir
        {
            get { return Path.Combine(RiotClientDataDir, "Sessions"); }
        }

        public static string RiotClientSettingsPath
        {
            get { return Path.Combine(RiotClientConfigDir, "RiotClientSettings.yaml"); }
        }

        public static string RiotLockfilePath
        {
            get { return Path.Combine(RiotClientConfigDir, "lockfile"); }
        }

        private static List<string> GetReadyFixedDriveRoots()
        {
            List<string> roots = new List<string>();
            try
            {
                foreach (DriveInfo drive in DriveInfo.GetDrives())
                {
                    try
                    {
                        if (drive != null && drive.DriveType == DriveType.Fixed && drive.IsReady)
                        {
                            roots.Add(drive.RootDirectory.FullName);
                        }
                    }
                    catch { }
                }
            }
            catch { }
            return roots;
        }

        private static void ReadRiotClientInstalls(out List<string> riotClientCandidates, out List<string> associatedGameDirs)
        {
            riotClientCandidates = new List<string>();
            associatedGameDirs = new List<string>();
            HashSet<string> seenRc = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> seenGames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                string installsPath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                    "Riot Games", "RiotClientInstalls.json");
                if (!File.Exists(installsPath)) return;

                string json = ReadFileShared(installsPath);
                Dictionary<string, object> dict = Serializer.Deserialize<Dictionary<string, object>>(json);
                if (dict == null) return;

                string[] keys = new[] { "rc_live", "rc_default", "rc_beta" };
                foreach (string k in keys)
                {
                    if (dict.ContainsKey(k) && dict[k] is string)
                    {
                        string p = ((string)dict[k]).Replace('/', '\\').Trim();
                        if (!string.IsNullOrEmpty(p) && seenRc.Add(p))
                        {
                            riotClientCandidates.Add(p);
                        }
                    }
                }

                if (dict.ContainsKey("associated_client") && dict["associated_client"] is Dictionary<string, object>)
                {
                    Dictionary<string, object> assoc = (Dictionary<string, object>)dict["associated_client"];
                    foreach (KeyValuePair<string, object> kv in assoc)
                    {
                        if (!string.IsNullOrWhiteSpace(kv.Key))
                        {
                            string gameDir = kv.Key.Replace('/', '\\').Trim().TrimEnd('\\');
                            if (!string.IsNullOrEmpty(gameDir) && seenGames.Add(gameDir))
                            {
                                associatedGameDirs.Add(gameDir);
                            }
                        }
                        string rcVal = kv.Value as string;
                        if (!string.IsNullOrWhiteSpace(rcVal))
                        {
                            string p = rcVal.Replace('/', '\\').Trim();
                            if (!string.IsNullOrEmpty(p) && seenRc.Add(p))
                            {
                                riotClientCandidates.Add(p);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error("Failed to parse RiotClientInstalls.json", ex);
            }
        }

        internal static List<string> GetCandidateRiotGameRoots(AppSettings settings)
        {
            List<string> roots = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            string rcDir = ResolveRiotClientInstallDir(settings);
            if (!string.IsNullOrEmpty(rcDir))
            {
                try
                {
                    string parent = Path.GetDirectoryName(rcDir.TrimEnd('\\', '/'));
                    if (!string.IsNullOrEmpty(parent) && seen.Add(parent))
                    {
                        roots.Add(parent);
                    }
                }
                catch { }
            }

            foreach (string driveRoot in GetReadyFixedDriveRoots())
            {
                try
                {
                    string rg = Path.Combine(driveRoot, "Riot Games");
                    if (seen.Add(rg))
                    {
                        roots.Add(rg);
                    }
                }
                catch { }
            }

            return roots;
        }

        internal static string ResolveProductInstallDirFromMetadataContent(string yamlContent)
        {
            if (string.IsNullOrWhiteSpace(yamlContent)) return "";
            Match m = Regex.Match(
                yamlContent,
                @"(?m)^\s*product_install_full_path\s*:\s*(?:""([^""]+)""|'([^']+)'|([^\s#]+))");
            if (!m.Success) return "";
            string raw = !string.IsNullOrEmpty(m.Groups[1].Value) ? m.Groups[1].Value
                : (!string.IsNullOrEmpty(m.Groups[2].Value) ? m.Groups[2].Value : m.Groups[3].Value);
            if (string.IsNullOrWhiteSpace(raw)) return "";
            return raw.Trim().Replace('/', '\\').TrimEnd('\\');
        }

        private static string ResolveProductInstallDirFromMetadata(string productKey)
        {
            try
            {
                if (string.IsNullOrEmpty(productKey)) return "";
                string path = Path.Combine(RiotMetadataDir, productKey, productKey + ".product_settings.yaml");
                if (!File.Exists(path)) return "";
                string dir = ResolveProductInstallDirFromMetadataContent(ReadFileShared(path));
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir)) return dir;
            }
            catch { }
            return "";
        }

        public static string ResolveRiotClientPath(AppSettings settings)
        {
            if (settings != null && !string.IsNullOrWhiteSpace(settings.RiotClientPath) && File.Exists(settings.RiotClientPath))
            {
                return settings.RiotClientPath;
            }

            List<string> riotClientCandidates;
            List<string> associatedGameDirs;
            ReadRiotClientInstalls(out riotClientCandidates, out associatedGameDirs);
            foreach (string candidate in riotClientCandidates)
            {
                if (File.Exists(candidate)) return candidate;
            }

            // Running RiotClientServices process path
            try
            {
                Process[] procs = Process.GetProcessesByName("RiotClientServices");
                if (procs != null)
                {
                    try
                    {
                        foreach (Process p in procs)
                        {
                            try
                            {
                                if (p != null && !p.HasExited && p.MainModule != null)
                                {
                                    string exe = p.MainModule.FileName;
                                    if (!string.IsNullOrEmpty(exe) && File.Exists(exe)) return exe;
                                }
                            }
                            catch { }
                        }
                    }
                    finally
                    {
                        foreach (Process p in procs)
                        {
                            if (p != null) { try { p.Dispose(); } catch { } }
                        }
                    }
                }
            }
            catch { }

            // Dynamic scan across all ready fixed drives
            foreach (string driveRoot in GetReadyFixedDriveRoots())
            {
                string[] subPaths = new[]
                {
                    Path.Combine(driveRoot, "Riot Games", "Riot Client", "RiotClientServices.exe"),
                    Path.Combine(driveRoot, "Program Files", "Riot Games", "Riot Client", "RiotClientServices.exe"),
                    Path.Combine(driveRoot, "Program Files (x86)", "Riot Games", "Riot Client", "RiotClientServices.exe")
                };
                foreach (string fb in subPaths)
                {
                    if (File.Exists(fb)) return fb;
                }
            }
            return "";
        }

        public static string ResolveRiotClientInstallDir(AppSettings settings)
        {
            string exe = ResolveRiotClientPath(settings);
            if (string.IsNullOrEmpty(exe)) return "";
            try { return Path.GetDirectoryName(exe) ?? ""; }
            catch { return ""; }
        }

        private static bool IsTempOrBackupFile(string path)
        {
            string name = Path.GetFileName(path) ?? "";
            return name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)
                || name.EndsWith(".bak", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsMeaningfulYamlValue(string val)
        {
            if (string.IsNullOrWhiteSpace(val)) return false;
            string t = val.Trim();
            if (string.Equals(t, "null", StringComparison.OrdinalIgnoreCase)) return false;
            if (t == "~" || t == "[]" || t == "{}" || t == "\"\"" || t == "''") return false;
            return true;
        }

        private static string UnquoteYamlScalar(string raw)
        {
            if (raw == null) return "";
            string s = raw.Trim();
            if (s.Length == 0) return "";
            if (s[0] == '"')
            {
                StringBuilder sb = new StringBuilder();
                for (int i = 1; i < s.Length; i++)
                {
                    char c = s[i];
                    if (c == '\\' && i + 1 < s.Length)
                    {
                        sb.Append(s[i + 1]);
                        i++;
                        continue;
                    }
                    if (c == '"')
                    {
                        return sb.ToString();
                    }
                    sb.Append(c);
                }
                return sb.ToString();
            }
            if (s[0] == '\'')
            {
                int endIdx = s.IndexOf('\'', 1);
                if (endIdx >= 1)
                {
                    return s.Substring(1, endIdx - 1);
                }
                return s.Substring(1).Trim();
            }

            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '#' && (i == 0 || char.IsWhiteSpace(s[i - 1])))
                {
                    s = s.Substring(0, i);
                    break;
                }
            }
            return s.Trim();
        }

        private static void RecordAuthCookie(string name, string val, ref bool hasSsid, ref bool hasSub, ref bool hasClidOrCsid)
        {
            if (string.IsNullOrWhiteSpace(name) || !IsMeaningfulYamlValue(val)) return;
            string n = name.Trim().ToLowerInvariant();
            if (n == "ssid") hasSsid = true;
            else if (n == "sub") hasSub = true;
            else if (n == "clid" || n == "csid") hasClidOrCsid = true;
        }

        internal static bool HasValidPrivateSettingsSession(string content)
        {
            if (string.IsNullOrWhiteSpace(content)) return false;

            MatchCollection directTokens = Regex.Matches(
                content,
                @"(?m)^\s*(?:refresh_token|refresh_tokens_session_id|ssid)\s*:\s*(.*)$");
            foreach (Match directMatch in directTokens)
            {
                string directVal = UnquoteYamlScalar(directMatch.Groups[1].Value);
                if (IsMeaningfulYamlValue(directVal))
                {
                    return true;
                }
            }

            bool hasSsid = false;
            bool hasSub = false;
            bool hasClidOrCsid = false;

            bool inListItem = false;
            int itemIndent = -1;
            string curName = "";
            string curValue = "";

            string[] lines = content.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (string.IsNullOrWhiteSpace(line)) continue;

                int indent = 0;
                while (indent < line.Length && (line[indent] == ' ' || line[indent] == '\t')) indent++;
                if (indent >= line.Length) continue;

                string trimmed = line.Substring(indent);
                if (trimmed.StartsWith("#")) continue;

                bool startsListItem = trimmed == "-" || trimmed.StartsWith("- ") || trimmed.StartsWith("-\t");
                if (startsListItem)
                {
                    if (inListItem)
                    {
                        RecordAuthCookie(curName, curValue, ref hasSsid, ref hasSub, ref hasClidOrCsid);
                    }
                    inListItem = true;
                    itemIndent = indent;
                    curName = "";
                    curValue = "";

                    trimmed = trimmed.Substring(1).TrimStart(' ', '\t');
                    if (trimmed.Length == 0 || trimmed.StartsWith("#")) continue;
                }
                else if (inListItem && indent <= itemIndent)
                {
                    RecordAuthCookie(curName, curValue, ref hasSsid, ref hasSub, ref hasClidOrCsid);
                    inListItem = false;
                    itemIndent = -1;
                    curName = "";
                    curValue = "";
                }

                if (inListItem)
                {
                    Match kvMatch = Regex.Match(trimmed, @"^([A-Za-z0-9_-]+)\s*:\s*(.*)$");
                    if (kvMatch.Success)
                    {
                        string k = kvMatch.Groups[1].Value.Trim().ToLowerInvariant();
                        string v = UnquoteYamlScalar(kvMatch.Groups[2].Value);
                        if (k == "name") curName = v;
                        else if (k == "value") curValue = v;
                    }
                }
            }

            if (inListItem)
            {
                RecordAuthCookie(curName, curValue, ref hasSsid, ref hasSub, ref hasClidOrCsid);
            }

            return hasSsid || (hasSub && hasClidOrCsid);
        }

        public static bool HasValidLocalSessionFile()
        {
            try
            {
                if (File.Exists(PrivateSettingsPath))
                {
                    string content = ReadFileShared(PrivateSettingsPath);
                    if (HasValidPrivateSettingsSession(content))
                    {
                        return true;
                    }
                }
                if (Directory.Exists(SessionsLiveDir))
                {
                    string[] files = Directory.GetFiles(SessionsLiveDir, "*", SearchOption.AllDirectories);
                    foreach (string f in files)
                    {
                        if (IsTempOrBackupFile(f)) continue;
                        FileInfo fi = new FileInfo(f);
                        if (fi.Exists && fi.Length > 0) return true;
                    }
                }
                return false;
            }
            catch
            {
                return false;
            }
        }

        public static string GetCurrentLoggedInRiotId()
        {
            try
            {
                if (!File.Exists(RiotLockfilePath)) return "";
                string lockText = ReadFileShared(RiotLockfilePath);
                if (string.IsNullOrWhiteSpace(lockText)) return "";
                string[] parts = lockText.Trim().Split(':');
                if (parts.Length < 5) return "";
                string port = parts[2];
                string password = parts[3];
                string proto = parts[4];

                // 1. /player-account/aliases/v1/active
                string body = HttpGetLocal(proto, port, password, "/player-account/aliases/v1/active");
                string riotId = ExtractRiotIdFromJson(body);
                if (!string.IsNullOrEmpty(riotId)) return riotId;

                // 2. /chat/v1/session
                body = HttpGetLocal(proto, port, password, "/chat/v1/session");
                riotId = ExtractRiotIdFromJson(body);
                if (!string.IsNullOrEmpty(riotId)) return riotId;

                // 3. /rso-auth/v1/authorization/userinfo
                body = HttpGetLocal(proto, port, password, "/rso-auth/v1/authorization/userinfo");
                riotId = ExtractRiotIdFromJson(body);
                if (!string.IsNullOrEmpty(riotId)) return riotId;
            }
            catch (Exception ex)
            {
                Logger.Error("GetCurrentLoggedInRiotId failed", ex);
            }
            return "";
        }

        private static string ExtractRiotIdFromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return "";
            try
            {
                if (json.Contains("\\\"game_name\\\""))
                {
                    json = json.Replace("\\\"", "\"");
                }
                Match gn = Regex.Match(json, "\"game_name\"\\s*:\\s*\"([^\"]+)\"");
                Match tl = Regex.Match(json, "\"tag_line\"\\s*:\\s*\"([^\"]+)\"");
                if (!tl.Success)
                {
                    tl = Regex.Match(json, "\"game_tag\"\\s*:\\s*\"([^\"]+)\"");
                }
                if (gn.Success && tl.Success)
                {
                    return UnescapeUnicode(gn.Groups[1].Value) + "#" + UnescapeUnicode(tl.Groups[1].Value);
                }
            }
            catch
            {
            }
            return "";
        }

        private static string UnescapeUnicode(string s)
        {
            try { return Regex.Unescape(s); }
            catch { return s; }
        }

        public static GameStateCheckResult CheckActiveGameState()
        {
            return CheckActiveGameState(null);
        }

        public static GameStateCheckResult CheckActiveGameState(AppSettings settings)
        {
            GameStateCheckResult res = new GameStateCheckResult { IsBusy = false, Reason = "" };

            if (IsProcessRunning("League of Legends"))
            {
                res.IsBusy = true;
                res.Reason = "League of Legends / TFT の試合が進行中です。";
                return res;
            }
            if (IsProcessRunning("VALORANT-Win64-Shipping"))
            {
                res.IsBusy = true;
                res.Reason = "VALORANT が起動中です（試合中の可能性があります）。";
                return res;
            }
            if (IsProcessRunning("LoR"))
            {
                res.IsBusy = true;
                res.Reason = "Legends of Runeterra が起動中です。";
                return res;
            }
            if (IsProcessRunning("Lion-Win64-Shipping"))
            {
                res.IsBusy = true;
                res.Reason = "2XKO が起動中です。";
                return res;
            }

            try
            {
                string phase = GetLeagueGameflowPhase(settings);
                if (!string.IsNullOrEmpty(phase))
                {
                    string clean = phase.Trim().Trim('"');
                    switch (clean)
                    {
                        case "Matchmaking":
                            res.IsBusy = true;
                            res.Reason = "League of Legends / TFT でマッチング中（キュー待機中）です。";
                            return res;
                        case "ReadyCheck":
                            res.IsBusy = true;
                            res.Reason = "マッチが見つかり、承諾待機中です。";
                            return res;
                        case "ChampSelect":
                            res.IsBusy = true;
                            res.Reason = "チャンピオン選択中です（ここで切り替えるとドッジ扱いになります）。";
                            return res;
                        case "GameStart":
                        case "InProgress":
                            res.IsBusy = true;
                            res.Reason = "試合が進行中です。";
                            return res;
                        case "Reconnect":
                            res.IsBusy = true;
                            res.Reason = "試合への再接続待機中です。";
                            return res;
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error("LCU gameflow check failed", ex);
            }

            return res;
        }

        private static List<string> GetProcessInstallDirs(string processName)
        {
            List<string> dirs = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                Process[] procs = Process.GetProcessesByName(processName);
                if (procs == null) return dirs;
                try
                {
                    foreach (Process p in procs)
                    {
                        try
                        {
                            if (p != null && !p.HasExited && p.MainModule != null)
                            {
                                string dir = Path.GetDirectoryName(p.MainModule.FileName);
                                if (!string.IsNullOrEmpty(dir) && seen.Add(dir))
                                {
                                    dirs.Add(dir);
                                }
                            }
                        }
                        catch { }
                    }
                }
                finally
                {
                    foreach (Process p in procs)
                    {
                        if (p != null) { try { p.Dispose(); } catch { } }
                    }
                }
            }
            catch { }
            return dirs;
        }

        internal static List<string> ResolveLeagueLockfilePaths(
            AppSettings settings,
            string wmiExecutablePath,
            string wmiCommandLine,
            IEnumerable<string> processDirs,
            string metadataInstallDir,
            IEnumerable<string> associatedGameDirs,
            IEnumerable<string> riotRoots)
        {
            List<string> candidates = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            Action<string> addDir = delegate(string dir)
            {
                if (string.IsNullOrWhiteSpace(dir)) return;
                string normalized = dir.Trim().Trim('"').Replace('/', '\\').TrimEnd('\\');
                if (string.IsNullOrEmpty(normalized)) return;
                try
                {
                    string lockPath = Path.Combine(normalized, "lockfile");
                    if (seen.Add(lockPath))
                    {
                        candidates.Add(lockPath);
                    }
                }
                catch { }
            };

            // 1. WMI ExecutablePath parent directory
            if (!string.IsNullOrWhiteSpace(wmiExecutablePath))
            {
                try { addDir(Path.GetDirectoryName(wmiExecutablePath.Trim().Trim('"'))); } catch { }
            }

            // 2. --install-directory=... from WMI CommandLine
            if (!string.IsNullOrWhiteSpace(wmiCommandLine))
            {
                Match inst = Regex.Match(wmiCommandLine, @"--install-directory=(?:""([^""]+)""|([^\s""]+))");
                if (inst.Success)
                {
                    string instDir = !string.IsNullOrEmpty(inst.Groups[1].Value)
                        ? inst.Groups[1].Value
                        : inst.Groups[2].Value;
                    addDir(instDir);
                }
            }

            // 3. Running process directories
            if (processDirs != null)
            {
                foreach (string d in processDirs) addDir(d);
            }

            // 4. Product metadata install dir
            addDir(metadataInstallDir);

            // 5. Associated client dirs (prefer LoL-looking dirs first)
            if (associatedGameDirs != null)
            {
                List<string> otherAssociated = new List<string>();
                foreach (string d in associatedGameDirs)
                {
                    if (string.IsNullOrWhiteSpace(d)) continue;
                    string norm = d.Trim().Replace('/', '\\').TrimEnd('\\');
                    bool looksLikeLol = norm.IndexOf("League of Legends", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!looksLikeLol)
                    {
                        try { looksLikeLol = File.Exists(Path.Combine(norm, "LeagueClient.exe")); } catch { }
                    }
                    if (looksLikeLol) addDir(norm);
                    else otherAssociated.Add(norm);
                }
                foreach (string d in otherAssociated) addDir(d);
            }

            // 6. Dynamic Riot game roots (<Root>\League of Legends\lockfile)
            if (riotRoots != null)
            {
                foreach (string root in riotRoots)
                {
                    if (string.IsNullOrWhiteSpace(root)) continue;
                    try { addDir(Path.Combine(root.Trim().TrimEnd('\\'), "League of Legends")); } catch { }
                }
            }

            return candidates;
        }

        private static string GetLeagueGameflowPhase(AppSettings settings)
        {
            Process[] ux = Process.GetProcessesByName("LeagueClientUx");
            if (ux == null || ux.Length == 0)
            {
                if (ux != null)
                {
                    foreach (Process p in ux)
                    {
                        if (p != null) { try { p.Dispose(); } catch { } }
                    }
                }
                return "";
            }

            List<string> processDirs = new List<string>();
            HashSet<string> seenProcDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (Process p in ux)
                {
                    try
                    {
                        if (p != null && !p.HasExited && p.MainModule != null)
                        {
                            string dir = Path.GetDirectoryName(p.MainModule.FileName);
                            if (!string.IsNullOrEmpty(dir) && seenProcDirs.Add(dir))
                            {
                                processDirs.Add(dir);
                            }
                        }
                    }
                    catch { }
                }
            }
            finally
            {
                foreach (Process p in ux)
                {
                    if (p != null) { try { p.Dispose(); } catch { } }
                }
            }
            foreach (string d in GetProcessInstallDirs("LeagueClient"))
            {
                if (seenProcDirs.Add(d)) processDirs.Add(d);
            }

            string port = "";
            string token = "";
            string proto = "https";
            string wmiExePath = "";
            string wmiCmdLine = "";

            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    "SELECT CommandLine, ExecutablePath FROM Win32_Process WHERE Name = 'LeagueClientUx.exe'"))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        try
                        {
                            if (string.IsNullOrEmpty(wmiExePath) && obj["ExecutablePath"] != null)
                            {
                                wmiExePath = obj["ExecutablePath"].ToString();
                            }
                            object cmdObj = obj["CommandLine"];
                            if (cmdObj == null) continue;
                            string cmd = cmdObj.ToString();
                            if (string.IsNullOrEmpty(wmiCmdLine)) wmiCmdLine = cmd;

                            Match mp = Regex.Match(cmd, "--app-port=([0-9]+)");
                            Match mt = Regex.Match(cmd, "--remoting-auth-token=([^\"\\s]+)");
                            if (mp.Success && mt.Success)
                            {
                                port = mp.Groups[1].Value;
                                token = mt.Groups[1].Value;
                                break;
                            }
                        }
                        finally
                        {
                            obj.Dispose();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error("WMI LCU lookup failed", ex);
            }

            if (string.IsNullOrEmpty(port) || string.IsNullOrEmpty(token))
            {
                List<string> riotClientCandidates;
                List<string> associatedGameDirs;
                ReadRiotClientInstalls(out riotClientCandidates, out associatedGameDirs);
                string metadataInstallDir = ResolveProductInstallDirFromMetadata("league_of_legends.live");
                List<string> riotRoots = GetCandidateRiotGameRoots(settings);

                List<string> lockCandidates = ResolveLeagueLockfilePaths(
                    settings,
                    wmiExePath,
                    wmiCmdLine,
                    processDirs,
                    metadataInstallDir,
                    associatedGameDirs,
                    riotRoots);

                foreach (string lolLock in lockCandidates)
                {
                    if (File.Exists(lolLock))
                    {
                        try
                        {
                            string[] parts = ReadFileShared(lolLock).Trim().Split(':');
                            if (parts.Length >= 5 && !string.IsNullOrEmpty(parts[2]) && !string.IsNullOrEmpty(parts[3]))
                            {
                                port = parts[2];
                                token = parts[3];
                                if (!string.IsNullOrWhiteSpace(parts[4])) proto = parts[4].Trim();
                                break;
                            }
                        }
                        catch { }
                    }
                }
            }

            if (string.IsNullOrEmpty(port) || string.IsNullOrEmpty(token)) return "";
            return HttpGetLocal(proto, port, token, "/lol-gameflow/v1/gameflow-phase");
        }

        public static bool IsProcessRunning(string processName)
        {
            try
            {
                Process[] procs = Process.GetProcessesByName(processName);
                if (procs == null) return false;
                bool any = procs.Length > 0;
                foreach (Process p in procs)
                {
                    if (p != null) { try { p.Dispose(); } catch { } }
                }
                return any;
            }
            catch { return false; }
        }

        private static List<string> GetRunningRiotProcessNames()
        {
            List<string> running = new List<string>();
            foreach (string name in RiotProcessNames)
            {
                if (IsProcessRunning(name)) running.Add(name);
            }
            return running;
        }

        public static bool AreAnyRiotProcessesRunning()
        {
            foreach (string name in RiotProcessNames)
            {
                if (IsProcessRunning(name)) return true;
            }
            return false;
        }

        // Matches RiotSwitcher's kill_all + wait_until_all_dead strategy
        public static bool CloseRiotProcesses()
        {
            if (!AreAnyRiotProcessesRunning())
            {
                return true;
            }

            RunTaskkill();
            KillProcessesDirect();

            int elapsed = 0;
            int lastRekill = 0;
            const int timeoutMs = 8000;
            const int pollMs = 250;
            const int rekillIntervalMs = 2000;

            while (elapsed < timeoutMs)
            {
                if (!AreAnyRiotProcessesRunning())
                {
                    break;
                }
                Thread.Sleep(pollMs);
                elapsed += pollMs;
                if (elapsed < timeoutMs && elapsed - lastRekill >= rekillIntervalMs)
                {
                    RunTaskkill();
                    KillProcessesDirect();
                    lastRekill = elapsed;
                }
            }

            List<string> remaining = GetRunningRiotProcessNames();
            if (remaining.Count > 0)
            {
                Logger.Error("CloseRiotProcesses timed out; remaining processes: " + string.Join(", ", remaining.ToArray()), null);
                return false;
            }

            // Allow Windows / Vanguard OS file handles to fully flush and release
            Thread.Sleep(350);

            remaining = GetRunningRiotProcessNames();
            if (remaining.Count > 0)
            {
                Logger.Error("CloseRiotProcesses detected respawned processes after exit: " + string.Join(", ", remaining.ToArray()), null);
                return false;
            }

            // Sweep dead/ghost tray icons left behind by force-killed Riot Client processes
            RefreshNotificationArea();
            return true;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WinRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string lpszWindow);

        [DllImport("user32.dll")]
        private static extern bool GetClientRect(IntPtr hWnd, out WinRect lpRect);

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        private const uint WM_MOUSEMOVE = 0x0200;

        public static void RefreshNotificationArea()
        {
            try
            {
                IntPtr shellTray = FindWindow("Shell_TrayWnd", null);
                if (shellTray != IntPtr.Zero)
                {
                    IntPtr trayNotify = FindWindowEx(shellTray, IntPtr.Zero, "TrayNotifyWnd", null);
                    if (trayNotify != IntPtr.Zero)
                    {
                        IntPtr sysPager = FindWindowEx(trayNotify, IntPtr.Zero, "SysPager", null);
                        if (sysPager != IntPtr.Zero)
                        {
                            IntPtr toolbar = FindWindowEx(sysPager, IntPtr.Zero, "ToolbarWindow32", null);
                            SweepMouseMove(toolbar);
                        }
                        IntPtr directToolbar = FindWindowEx(trayNotify, IntPtr.Zero, "ToolbarWindow32", null);
                        SweepMouseMove(directToolbar);
                        SweepMouseMove(trayNotify);
                    }
                }

                IntPtr overflow = FindWindow("NotifyIconOverflowWindow", null);
                if (overflow != IntPtr.Zero)
                {
                    IntPtr overflowToolbar = FindWindowEx(overflow, IntPtr.Zero, "ToolbarWindow32", null);
                    SweepMouseMove(overflowToolbar);
                    SweepMouseMove(overflow);
                }

                IntPtr win11Overflow = FindWindow("TopLevelWindowForOverflowXamlIsland", null);
                if (win11Overflow != IntPtr.Zero)
                {
                    SweepMouseMove(win11Overflow);
                }
            }
            catch
            {
            }
        }

        private static void SweepMouseMove(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero) return;
            WinRect rect;
            if (!GetClientRect(hWnd, out rect)) return;
            int w = rect.Right - rect.Left;
            int h = rect.Bottom - rect.Top;
            if (w <= 0 || h <= 0 || w > 2000 || h > 2000) return;

            for (int y = 0; y < h; y += 8)
            {
                for (int x = 0; x < w; x += 8)
                {
                    IntPtr lParam = (IntPtr)((y << 16) | (x & 0xFFFF));
                    PostMessage(hWnd, WM_MOUSEMOVE, IntPtr.Zero, lParam);
                }
            }
        }

        private static void RunTaskkill()
        {
            try
            {
                StringBuilder sb = new StringBuilder("/F /T");
                foreach (string exe in RiotProcessExeNames)
                {
                    sb.Append(" /IM \"").Append(exe).Append("\"");
                }
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = "taskkill.exe",
                    Arguments = sb.ToString(),
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                using (Process p = Process.Start(psi))
                {
                    if (p != null) p.WaitForExit(3000);
                }
            }
            catch
            {
            }
        }

        private static void KillProcessesDirect()
        {
            foreach (string name in RiotProcessNames)
            {
                try
                {
                    Process[] procs = Process.GetProcessesByName(name);
                    foreach (Process p in procs)
                    {
                        try
                        {
                            if (!p.HasExited)
                            {
                                p.Kill();
                                p.WaitForExit(1500);
                            }
                        }
                        catch { }
                        finally { p.Dispose(); }
                    }
                }
                catch { }
            }
        }

        private static Dictionary<string, string> GetSingleFileTargets(AppSettings settings)
        {
            Dictionary<string, string> targets = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            targets["private_settings"] = PrivateSettingsPath;
            targets["riot_client_settings"] = RiotClientSettingsPath;

            string installDir = ResolveRiotClientInstallDir(settings);
            if (!string.IsNullOrEmpty(installDir))
            {
                targets["client_config"] = Path.Combine(installDir, "Config", "client.config.yaml");
                targets["client_settings"] = Path.Combine(installDir, "Config", "client.settings.yaml");
            }
            return targets;
        }

        // Captures all 5 RiotSwitcher session targets into an encrypted bundle
        public static bool SnapshotCurrentSession(string accountId, AppSettings settings)
        {
            try
            {
                Dictionary<string, byte[]> bundle = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
                bool hasAuthData = false;

                foreach (KeyValuePair<string, string> kv in GetSingleFileTargets(settings))
                {
                    if (File.Exists(kv.Value))
                    {
                        byte[] bytes = ReadAllBytesShared(kv.Value);
                        if (bytes != null && bytes.Length > 0)
                        {
                            bundle[kv.Key] = bytes;
                            if (string.Equals(kv.Key, "private_settings", StringComparison.OrdinalIgnoreCase))
                            {
                                string yaml = Encoding.UTF8.GetString(bytes);
                                if (HasValidPrivateSettingsSession(yaml))
                                {
                                    hasAuthData = true;
                                }
                            }
                        }
                    }
                }

                if (Directory.Exists(SessionsLiveDir))
                {
                    string[] sessionFiles = Directory.GetFiles(SessionsLiveDir, "*", SearchOption.AllDirectories);
                    foreach (string fullPath in sessionFiles)
                    {
                        if (IsTempOrBackupFile(fullPath)) continue;
                        try
                        {
                            string rel = MakeRelativePath(SessionsLiveDir, fullPath).Replace('\\', '/');
                            byte[] bytes = ReadAllBytesShared(fullPath);
                            if (bytes != null && bytes.Length > 0)
                            {
                                bundle["sessions_dir/" + rel] = bytes;
                                hasAuthData = true;
                            }
                        }
                        catch (Exception ex)
                        {
                            Logger.Warn("Skipped locked session file " + fullPath + ": " + ex.Message);
                        }
                    }
                }

                if (!hasAuthData || bundle.Count == 0)
                {
                    Logger.Warn("SnapshotCurrentSession: no Riot session files found to save.");
                    return false;
                }

                CryptoStore.SaveSessionBundle(accountId, bundle);
                Logger.Info("Saved session bundle (" + bundle.Count + " files) for account " + accountId);
                return true;
            }
            catch (Exception ex)
            {
                Logger.Error("SnapshotCurrentSession failed", ex);
                return false;
            }
        }

        // Restores all 5 RiotSwitcher session targets transactionally, rolling back on failure
        public static bool RestoreSession(string accountId, AppSettings settings)
        {
            try
            {
                Dictionary<string, byte[]> bundle = CryptoStore.LoadSessionBundle(accountId);
                if (bundle == null || bundle.Count == 0) return false;

                if (!RestoreSessionCore(bundle, GetSingleFileTargets(settings), SessionsLiveDir))
                {
                    return false;
                }

                EnsureRiotClientLocale(GetSystemRiotLocale());
                Logger.Info("Restored session bundle (" + bundle.Count + " files) for account " + accountId);
                return true;
            }
            catch (Exception ex)
            {
                Logger.Error("RestoreSession failed", ex);
                return false;
            }
        }

        internal static bool RestoreSessionCore(
            Dictionary<string, byte[]> bundle,
            Dictionary<string, string> singleTargets,
            string sessionsLiveDir)
        {
            if (bundle == null || bundle.Count == 0) return false;

            string sessionsTmpDir = null;
            try
            {
                Dictionary<string, byte[]> sessionEntries = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
                const string prefix = "sessions_dir/";
                foreach (KeyValuePair<string, byte[]> kv in bundle)
                {
                    if (kv.Key != null && kv.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    {
                        string rel = kv.Key.Substring(prefix.Length);
                        if (!string.IsNullOrEmpty(rel) && !rel.Contains("..") && !Path.IsPathRooted(rel))
                        {
                            sessionEntries[rel] = kv.Value ?? new byte[0];
                        }
                    }
                }

                // Phase 1: Snapshot pre-restore single files & stage Sessions/ directory
                Dictionary<string, byte[]> originalFiles = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
                if (singleTargets != null)
                {
                    foreach (KeyValuePair<string, string> kv in singleTargets)
                    {
                        string destPath = kv.Value;
                        if (string.IsNullOrEmpty(destPath) || originalFiles.ContainsKey(destPath)) continue;
                        originalFiles[destPath] = File.Exists(destPath) ? ReadAllBytesShared(destPath) : null;
                    }
                }

                string runId = Guid.NewGuid().ToString("N").Substring(0, 8);
                if (sessionEntries.Count > 0)
                {
                    string sessionsParent = Path.GetDirectoryName(sessionsLiveDir);
                    if (!string.IsNullOrEmpty(sessionsParent) && !Directory.Exists(sessionsParent))
                    {
                        Directory.CreateDirectory(sessionsParent);
                    }

                    sessionsTmpDir = sessionsLiveDir + ".tmp_" + runId;
                    if (Directory.Exists(sessionsTmpDir)) DeleteDirectoryWithRetry(sessionsTmpDir);
                    Directory.CreateDirectory(sessionsTmpDir);

                    string tmpRootFull = Path.GetFullPath(sessionsTmpDir).TrimEnd('\\') + "\\";
                    foreach (KeyValuePair<string, byte[]> kv in sessionEntries)
                    {
                        string full = Path.GetFullPath(Path.Combine(sessionsTmpDir, kv.Key.Replace('/', '\\')));
                        if (!full.StartsWith(tmpRootFull, StringComparison.OrdinalIgnoreCase))
                        {
                            throw new InvalidDataException("Invalid session entry path: " + kv.Key);
                        }
                        string subDir = Path.GetDirectoryName(full);
                        if (!string.IsNullOrEmpty(subDir) && !Directory.Exists(subDir))
                        {
                            Directory.CreateDirectory(subDir);
                        }
                        File.WriteAllBytes(full, kv.Value);
                    }
                }

                // Phase 2: Commit with rollback on failure
                List<string> touchedSingleFiles = new List<string>();
                string sessionsBackupDir = null;
                bool sessionsSwapped = false;

                try
                {
                    if (singleTargets != null)
                    {
                        foreach (KeyValuePair<string, string> kv in singleTargets)
                        {
                            string destPath = kv.Value;
                            if (string.IsNullOrEmpty(destPath)) continue;
                            if (bundle.ContainsKey(kv.Key))
                            {
                                touchedSingleFiles.Add(destPath);
                                WriteFileAtomicWithRetry(destPath, bundle[kv.Key]);
                            }
                            else if (File.Exists(destPath))
                            {
                                touchedSingleFiles.Add(destPath);
                                DeleteFileWithRetry(destPath);
                            }
                        }
                    }

                    if (Directory.Exists(sessionsLiveDir))
                    {
                        sessionsBackupDir = sessionsLiveDir + ".bak_" + runId;
                        MoveDirectoryWithRetry(sessionsLiveDir, sessionsBackupDir);
                        sessionsSwapped = true;
                    }
                    if (sessionEntries.Count > 0 && !string.IsNullOrEmpty(sessionsTmpDir))
                    {
                        MoveDirectoryWithRetry(sessionsTmpDir, sessionsLiveDir);
                        sessionsSwapped = true;
                    }

                    if (!string.IsNullOrEmpty(sessionsBackupDir) && Directory.Exists(sessionsBackupDir))
                    {
                        try
                        {
                            DeleteDirectoryWithRetry(sessionsBackupDir);
                        }
                        catch (Exception cleanEx)
                        {
                            Logger.Warn("Failed to clean up pre-restore Sessions backup " + sessionsBackupDir + ": " + cleanEx.Message);
                        }
                    }

                    return true;
                }
                catch (Exception ex)
                {
                    Logger.Error("RestoreSession failed; rolling back to pre-restore state.", ex);

                    if (sessionsSwapped)
                    {
                        try
                        {
                            if (Directory.Exists(sessionsLiveDir))
                            {
                                DeleteDirectoryWithRetry(sessionsLiveDir);
                            }
                            if (!string.IsNullOrEmpty(sessionsBackupDir) && Directory.Exists(sessionsBackupDir))
                            {
                                MoveDirectoryWithRetry(sessionsBackupDir, sessionsLiveDir);
                            }
                        }
                        catch (Exception rbEx)
                        {
                            Logger.Error("Failed to roll back Sessions directory.", rbEx);
                        }
                    }

                    for (int i = touchedSingleFiles.Count - 1; i >= 0; i--)
                    {
                        string destPath = touchedSingleFiles[i];
                        try
                        {
                            byte[] orig = originalFiles.ContainsKey(destPath) ? originalFiles[destPath] : null;
                            if (orig != null)
                            {
                                WriteFileAtomicWithRetry(destPath, orig);
                            }
                            else if (File.Exists(destPath))
                            {
                                DeleteFileWithRetry(destPath);
                            }
                        }
                        catch (Exception rbEx)
                        {
                            Logger.Error("Failed to roll back restored file: " + destPath, rbEx);
                        }
                    }

                    return false;
                }
            }
            catch (Exception ex)
            {
                Logger.Error("RestoreSession staging failed", ex);
                return false;
            }
            finally
            {
                if (!string.IsNullOrEmpty(sessionsTmpDir) && Directory.Exists(sessionsTmpDir))
                {
                    try { DeleteDirectoryWithRetry(sessionsTmpDir); } catch { }
                }
            }
        }

        public static void ClearCurrentSessionFiles(AppSettings settings)
        {
            try
            {
                foreach (KeyValuePair<string, string> kv in GetSingleFileTargets(settings))
                {
                    if (string.Equals(kv.Key, "riot_client_settings", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    if (File.Exists(kv.Value))
                    {
                        DeleteFileWithRetry(kv.Value);
                    }
                }
                if (Directory.Exists(SessionsLiveDir))
                {
                    DeleteDirectoryWithRetry(SessionsLiveDir);
                }
                if (File.Exists(RiotLockfilePath))
                {
                    DeleteFileWithRetry(RiotLockfilePath);
                }
                EnsureRiotClientLocale(GetSystemRiotLocale());
                Logger.Info("Cleared live Riot Client session files for clean login (locale=" + GetSystemRiotLocale() + ").");
            }
            catch (Exception ex)
            {
                Logger.Error("ClearCurrentSessionFiles failed", ex);
            }
        }

        public static string GetSystemRiotLocale()
        {
            try
            {
                CultureInfo ui = CultureInfo.CurrentUICulture;
                string name = (ui != null ? ui.Name : "").Replace('-', '_');
                string[] supported = new[]
                {
                    "ja_JP", "en_US", "en_GB", "ko_KR", "zh_TW", "zh_CN",
                    "de_DE", "es_ES", "es_MX", "fr_FR", "it_IT", "pl_PL",
                    "pt_BR", "ru_RU", "tr_TR", "vi_VN", "th_TH", "ar_AE", "id_ID"
                };
                foreach (string loc in supported)
                {
                    if (string.Equals(name, loc, StringComparison.OrdinalIgnoreCase))
                    {
                        return loc;
                    }
                }
                string two = (ui != null ? ui.TwoLetterISOLanguageName : "").ToLowerInvariant();
                switch (two)
                {
                    case "ja": return "ja_JP";
                    case "ko": return "ko_KR";
                    case "zh": return "zh_TW";
                    case "de": return "de_DE";
                    case "es": return "es_ES";
                    case "fr": return "fr_FR";
                    case "it": return "it_IT";
                    case "pl": return "pl_PL";
                    case "pt": return "pt_BR";
                    case "ru": return "ru_RU";
                    case "tr": return "tr_TR";
                    case "vi": return "vi_VN";
                    case "th": return "th_TH";
                    case "ar": return "ar_AE";
                    case "id": return "id_ID";
                    default: return "en_US";
                }
            }
            catch
            {
                return "ja_JP";
            }
        }

        public static void EnsureRiotClientLocale(string locale)
        {
            if (string.IsNullOrEmpty(locale)) return;
            try
            {
                if (!Directory.Exists(RiotClientConfigDir))
                {
                    Directory.CreateDirectory(RiotClientConfigDir);
                }

                if (File.Exists(RiotClientSettingsPath))
                {
                    string content = ReadFileShared(RiotClientSettingsPath);
                    string updated = Regex.Replace(
                        content,
                        @"(?m)^(\s*locale:\s*)""[^""]*""",
                        "$1\"" + locale + "\"");

                    if (Regex.IsMatch(updated, @"(?m)^\s*shortcut_created:\s*false\b"))
                    {
                        updated = Regex.Replace(updated, @"(?m)^(\s*shortcut_created:\s*)false\b", "${1}true");
                    }
                    else if (!updated.Contains("shortcut_created:"))
                    {
                        if (updated.Contains("install:"))
                        {
                            updated = updated.TrimEnd('\r', '\n') + "\n    multigame-client:\n        shortcut_created: true\n";
                        }
                    }

                    if (!string.Equals(content, updated, StringComparison.Ordinal))
                    {
                        WriteFileAtomicWithRetry(RiotClientSettingsPath, Encoding.UTF8.GetBytes(updated));
                        Logger.Info("Updated RiotClientSettings.yaml (locale=" + locale + ", shortcut_created=true)");
                    }
                }
                else
                {
                    string minimal =
                        "install:\n" +
                        "    globals:\n" +
                        "        locale: \"" + locale + "\"\n" +
                        "    localization:\n" +
                        "        locale: \"" + locale + "\"\n" +
                        "    multigame-client:\n" +
                        "        shortcut_created: true\n";
                    WriteFileAtomicWithRetry(RiotClientSettingsPath, Encoding.UTF8.GetBytes(minimal));
                    Logger.Info("Created RiotClientSettings.yaml (locale=" + locale + ", shortcut_created=true)");
                }
            }
            catch (Exception ex)
            {
                Logger.Error("EnsureRiotClientLocale failed", ex);
            }
        }

        public static string RiotMetadataDir
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                    "Riot Games", "Metadata");
            }
        }

        private static void GetGameExeSubPaths(string gameId, out string underProductDir, out string underRiotRoot)
        {
            switch ((gameId ?? "").ToLowerInvariant())
            {
                case "lol":
                    underProductDir = "LeagueClient.exe";
                    underRiotRoot = Path.Combine("League of Legends", "LeagueClient.exe");
                    break;
                case "tft":
                    underProductDir = Path.Combine("Live", "TFTClient.exe");
                    underRiotRoot = Path.Combine("Teamfight Tactics", Path.Combine("Live", "TFTClient.exe"));
                    break;
                case "valorant":
                    underProductDir = Path.Combine("live", "VALORANT.exe");
                    underRiotRoot = Path.Combine("VALORANT", Path.Combine("live", "VALORANT.exe"));
                    break;
                case "lor":
                    underProductDir = Path.Combine("live", "LoR.exe");
                    underRiotRoot = Path.Combine("LoR", Path.Combine("live", "LoR.exe"));
                    break;
                case "2xko":
                    underProductDir = Path.Combine("live", "Lion.exe");
                    underRiotRoot = Path.Combine("2XKO", Path.Combine("live", "Lion.exe"));
                    break;
                default:
                    underProductDir = "";
                    underRiotRoot = "";
                    break;
            }
        }

        public static bool IsGameInstalled(GameOption game, AppSettings settings)
        {
            if (game == null) return false;
            if (string.Equals(game.Id, "none", StringComparison.OrdinalIgnoreCase)) return true;

            try
            {
                string key = game.LaunchProduct + "." + game.LaunchPatchline;
                string metaFolder = Path.Combine(RiotMetadataDir, key);
                if (File.Exists(Path.Combine(metaFolder, key + ".ok")))
                {
                    return true;
                }
                if (File.Exists(Path.Combine(metaFolder, key + ".product_settings.yaml")) &&
                    File.Exists(Path.Combine(metaFolder, key + ".ico")))
                {
                    return true;
                }

                string underProductDir;
                string underRiotRoot;
                GetGameExeSubPaths(game.Id, out underProductDir, out underRiotRoot);

                if (!string.IsNullOrEmpty(underProductDir))
                {
                    string metaDir = ResolveProductInstallDirFromMetadata(key);
                    if (!string.IsNullOrEmpty(metaDir) && File.Exists(Path.Combine(metaDir, underProductDir)))
                    {
                        return true;
                    }

                    List<string> riotClientCandidates;
                    List<string> associatedGameDirs;
                    ReadRiotClientInstalls(out riotClientCandidates, out associatedGameDirs);
                    foreach (string dir in associatedGameDirs)
                    {
                        if (File.Exists(Path.Combine(dir, underProductDir)))
                        {
                            return true;
                        }
                    }
                }

                if (!string.IsNullOrEmpty(underRiotRoot))
                {
                    foreach (string root in GetCandidateRiotGameRoots(settings))
                    {
                        if (File.Exists(Path.Combine(root, underRiotRoot)))
                        {
                            return true;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error("IsGameInstalled failed for " + game.Id, ex);
            }
            return false;
        }

        public static List<GameOption> GetInstalledGames(AppSettings settings)
        {
            List<GameOption> result = new List<GameOption>();
            foreach (GameOption opt in GameOption.GetAll())
            {
                if (IsGameInstalled(opt, settings))
                {
                    result.Add(opt);
                }
            }
            return result;
        }

        public static Image LoadGameIcon(GameOption game, AppSettings settings, int size)
        {
            if (game == null) return null;
            try
            {
                if (string.Equals(game.Id, "none", StringComparison.OrdinalIgnoreCase))
                {
                    string rcDir = ResolveRiotClientInstallDir(settings);
                    if (!string.IsNullOrEmpty(rcDir))
                    {
                        string rcIco = Path.Combine(rcDir, "Resources", "icon.ico");
                        if (File.Exists(rcIco))
                        {
                            using (Icon ico = new Icon(rcIco, new Size(size, size)))
                            {
                                return ico.ToBitmap();
                            }
                        }
                        string rcExe = Path.Combine(rcDir, "RiotClientServices.exe");
                        if (File.Exists(rcExe))
                        {
                            using (Icon ico = Icon.ExtractAssociatedIcon(rcExe))
                            {
                                if (ico != null) return ico.ToBitmap();
                            }
                        }
                    }
                    return null;
                }

                string key = game.LaunchProduct + "." + game.LaunchPatchline;
                string icoPath = Path.Combine(RiotMetadataDir, key, key + ".ico");
                if (File.Exists(icoPath))
                {
                    using (Icon ico = new Icon(icoPath, new Size(size, size)))
                    {
                        return ico.ToBitmap();
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("LoadGameIcon failed for " + game.Id + ": " + ex.Message);
            }
            return null;
        }

        public static string ResolveVerifiedAutoSaveAccountId(
            List<AccountEntry> allAccounts,
            AppSettings settings,
            string excludeAccountId)
        {
            string detected = GetCurrentLoggedInRiotId();
            return ResolveVerifiedAutoSaveAccountId(allAccounts, settings, excludeAccountId, detected);
        }

        internal static string ResolveVerifiedAutoSaveAccountId(
            List<AccountEntry> allAccounts,
            AppSettings settings,
            string excludeAccountId,
            string detectedRiotId)
        {
            if (settings == null || string.IsNullOrEmpty(settings.LastActiveAccountId)) return "";
            if (!string.IsNullOrEmpty(excludeAccountId) &&
                string.Equals(settings.LastActiveAccountId, excludeAccountId, StringComparison.OrdinalIgnoreCase))
            {
                return "";
            }

            AccountEntry lastAccount = null;
            if (allAccounts != null)
            {
                foreach (AccountEntry acc in allAccounts)
                {
                    if (acc != null && string.Equals(acc.Id, settings.LastActiveAccountId, StringComparison.OrdinalIgnoreCase))
                    {
                        lastAccount = acc;
                        break;
                    }
                }
            }

            if (lastAccount == null)
            {
                Logger.Warn("Skipping auto-save: LastActiveAccountId (" + settings.LastActiveAccountId + ") not found in accounts list.");
                return "";
            }

            if (string.IsNullOrWhiteSpace(lastAccount.RiotId))
            {
                Logger.Info("Skipping auto-save: LastActiveAccount has no RiotId recorded.");
                return "";
            }

            if (string.IsNullOrWhiteSpace(detectedRiotId))
            {
                Logger.Info("Skipping auto-save: could not detect currently logged-in Riot ID via local API.");
                return "";
            }

            if (string.Equals(detectedRiotId.Trim(), lastAccount.RiotId.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return lastAccount.Id;
            }

            Logger.Warn("Logged-in Riot ID (" + detectedRiotId + ") does not match LastActiveAccount (" + lastAccount.RiotId + "); skipping auto-save.");
            return "";
        }

        public static bool IsAlreadyLoggedInAs(AccountEntry target)
        {
            return IsAlreadyLoggedInAs(target, GetCurrentLoggedInRiotId());
        }

        internal static bool IsAlreadyLoggedInAs(AccountEntry target, string detectedRiotId)
        {
            if (target == null || string.IsNullOrWhiteSpace(target.RiotId) || string.IsNullOrWhiteSpace(detectedRiotId))
            {
                return false;
            }
            return string.Equals(detectedRiotId.Trim(), target.RiotId.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        public static bool CanLaunchWithoutSwitching(AccountEntry target, string detectedRiotId)
        {
            if (!IsAlreadyLoggedInAs(target, detectedRiotId)) return false;
            return CanLaunchWithoutSwitching(target, detectedRiotId, CryptoStore.HasSavedSession(target.Id), HasValidLocalSessionFile());
        }

        internal static bool CanLaunchWithoutSwitching(
            AccountEntry target,
            string detectedRiotId,
            bool hasSavedSession,
            bool hasValidLocalSessionFile)
        {
            if (!IsAlreadyLoggedInAs(target, detectedRiotId)) return false;
            return hasSavedSession || hasValidLocalSessionFile;
        }

        public static SwitchResult LaunchGameForCurrentAccount(
            AccountEntry target,
            AppSettings settings,
            string verifiedRiotId,
            Action<string> statusCallback)
        {
            return LaunchGameForCurrentAccountCore(
                target,
                settings,
                verifiedRiotId,
                ResolveRiotClientPath(settings),
                GetCurrentLoggedInRiotId,
                delegate { return IsProcessRunning("RiotClientServices"); },
                HasValidLocalSessionFile,
                delegate(string id) { return SnapshotCurrentSession(id, settings); },
                StartRiotClient,
                statusCallback);
        }

        internal static SwitchResult LaunchGameForCurrentAccountCore(
            AccountEntry target,
            AppSettings settings,
            string verifiedRiotId,
            string riotExe,
            Func<string> getCurrentRiotId,
            Func<bool> isRiotClientRunning,
            Func<bool> hasValidLocalSession,
            Func<string, bool> snapshotSession,
            Action<string, string> startRiotClient,
            Action<string> statusCallback)
        {
            SwitchResult result = new SwitchResult();
            if (string.IsNullOrEmpty(riotExe))
            {
                result.Success = false;
                result.Message = "RiotClientServices.exe が見つかりません。設定画面からパスを指定してください。";
                return result;
            }

            try
            {
                string currentId = getCurrentRiotId != null ? getCurrentRiotId() : "";
                if (!string.IsNullOrWhiteSpace(currentId))
                {
                    currentId = currentId.Trim();
                    if (!IsAlreadyLoggedInAs(target, currentId))
                    {
                        result.Success = false;
                        result.Message = "現在 Riot Client にログイン中のアカウント (" + currentId + ") が変わったため起動を中止しました。もう一度お試しください。";
                        return result;
                    }
                }
                else
                {
                    if (!IsAlreadyLoggedInAs(target, verifiedRiotId))
                    {
                        result.Success = false;
                        result.Message = "Riot Client のログイン状態を確認できませんでした。もう一度お試しください。";
                        return result;
                    }
                    if (isRiotClientRunning != null && !isRiotClientRunning())
                    {
                        result.Success = false;
                        result.Message = "Riot Client が終了したため起動を中止しました。もう一度お試しください。";
                        return result;
                    }
                    currentId = verifiedRiotId.Trim();
                }

                if (hasValidLocalSession != null && hasValidLocalSession() && snapshotSession != null)
                {
                    if (snapshotSession(target.Id))
                    {
                        target.HasSavedSession = true;
                    }
                }

                GameOption game = GameOption.FindById(settings != null ? settings.LaunchGameId : "none");
                string args = BuildLaunchArgs(game);

                if (statusCallback != null)
                {
                    statusCallback((game != null && !string.IsNullOrEmpty(game.LaunchProduct))
                        ? (game.Label + " を起動中...")
                        : "Riot Client を起動中...");
                }

                Logger.Info("Already logged in as " + currentId + "; launching directly without closing Riot Client: " + riotExe + " " + args);
                if (startRiotClient != null)
                {
                    startRiotClient(riotExe, args);
                }

                target.RiotId = currentId;
                target.LastUsedUtc = DateTime.UtcNow.ToString("o");
                result.Success = true;
                result.DetectedRiotId = currentId;
                result.SessionSaved = target.HasSavedSession;
                result.Message = (game != null && !string.IsNullOrEmpty(game.LaunchProduct))
                    ? (currentId + " で " + game.Label + " を起動しました。")
                    : (currentId + " はすでにログイン中です。Riot Client を表示しました。");
                return result;
            }
            catch (Exception ex)
            {
                Logger.Error("LaunchGameForCurrentAccount failed", ex);
                result.Success = false;
                result.Message = "起動中にエラーが発生しました: " + ex.Message;
                return result;
            }
        }

        public static SwitchResult SwitchToAccount(
            AccountEntry target,
            List<AccountEntry> allAccounts,
            AppSettings settings,
            Action<string> statusCallback,
            Func<bool> isCancelled)
        {
            SwitchResult result = new SwitchResult();
            string riotExe = ResolveRiotClientPath(settings);
            if (string.IsNullOrEmpty(riotExe))
            {
                result.Success = false;
                result.Message = "RiotClientServices.exe が見つかりません。設定画面からパスを指定してください。";
                return result;
            }

            try
            {
                // Verify who is actually logged in BEFORE closing Riot Client (local API is unavailable once closed)
                string currentLoggedInRiotId = GetCurrentLoggedInRiotId();
                if (CanLaunchWithoutSwitching(target, currentLoggedInRiotId))
                {
                    return LaunchGameForCurrentAccount(target, settings, currentLoggedInRiotId, statusCallback);
                }

                string verifiedSaveAccountId = ResolveVerifiedAutoSaveAccountId(
                    allAccounts, settings, target != null ? target.Id : null, currentLoggedInRiotId);

                // 1. Stop Riot Client first so file locks are released (matching RiotSwitcher)
                if (statusCallback != null) statusCallback("Riot Client を終了中...");
                if (!CloseRiotProcesses())
                {
                    result.Success = false;
                    result.Message = "Riot Client またはゲームのプロセスを終了できませんでした（タイムアウト）。\nプロセスを手動で終了してから、もう一度切り替えをお試しください。";
                    return result;
                }

                // 2. Save currently active account's session before swapping (only if verified)
                if (!string.IsNullOrEmpty(verifiedSaveAccountId) && HasValidLocalSessionFile())
                {
                    if (statusCallback != null) statusCallback("現在のアカウントのセッションを保存中...");
                    SnapshotCurrentSession(verifiedSaveAccountId, settings);
                }

                // 3. Restore target session OR clear for fresh login
                bool restored = false;
                if (CryptoStore.HasSavedSession(target.Id))
                {
                    if (statusCallback != null) statusCallback("保存済みセッションを復元中...");
                    restored = RestoreSession(target.Id, settings);
                    if (!restored)
                    {
                        result.Success = false;
                        result.Message = "保存済みセッションの復元に失敗しました。元のセッション状態に戻しました。";
                        return result;
                    }
                }
                else
                {
                    if (statusCallback != null) statusCallback("新規ログイン用にセッションを初期化中...");
                    ClearCurrentSessionFiles(settings);
                }

                // 4. Launch Riot Client
                GameOption game = GameOption.FindById(settings.LaunchGameId);
                string args = restored ? BuildLaunchArgs(game) : "";

                if (statusCallback != null)
                {
                    statusCallback(restored ? "Riot Client を起動中..." : "Riot Client を起動中（初回ログイン）...");
                }
                Logger.Info("Launching Riot Client: " + riotExe + " " + args);
                StartRiotClient(riotExe, args);

                if (!restored)
                {
                    return WaitForManualLoginAndCapture(target, settings, statusCallback, isCancelled);
                }

                // 5. Wait briefly to verify session & refresh snapshot
                if (statusCallback != null) statusCallback("ログイン状態を確認中...");
                string detected = WaitForLoggedInRiotId(15, isCancelled);
                if (!string.IsNullOrEmpty(detected))
                {
                    target.RiotId = detected;
                    target.HasSavedSession = SnapshotCurrentSession(target.Id, settings);
                    target.LastUsedUtc = DateTime.UtcNow.ToString("o");
                    result.Success = true;
                    result.DetectedRiotId = detected;
                    result.SessionSaved = target.HasSavedSession;
                    result.Message = detected + " に切り替えました。";
                    return result;
                }

                // Riot Client may still be starting/updating; treat launch as started
                target.LastUsedUtc = DateTime.UtcNow.ToString("o");
                result.Success = true;
                result.Message = target.GetPrimaryTitle() + " のセッションを適用して Riot Client を起動しました。\n（ログイン画面が出た場合は「ログイン状態を維持する」にチェックを入れてログインし、メニューからセッションを上書き保存してください）";
                return result;
            }
            catch (Exception ex)
            {
                Logger.Error("SwitchToAccount failed", ex);
                result.Success = false;
                result.Message = "切り替え中にエラーが発生しました: " + ex.Message;
                return result;
            }
        }

        public static SwitchResult LoginAndCaptureNewAccount(
            AccountEntry newAccount,
            List<AccountEntry> allAccounts,
            AppSettings settings,
            Action<string> statusCallback,
            Func<bool> isCancelled)
        {
            SwitchResult result = new SwitchResult();
            string riotExe = ResolveRiotClientPath(settings);
            if (string.IsNullOrEmpty(riotExe))
            {
                result.Success = false;
                result.Message = "RiotClientServices.exe が見つかりません。設定画面からパスを指定してください。";
                return result;
            }

            try
            {
                // Verify who is actually logged in BEFORE closing Riot Client
                string verifiedSaveAccountId = ResolveVerifiedAutoSaveAccountId(allAccounts, settings, newAccount != null ? newAccount.Id : null);

                if (statusCallback != null) statusCallback("Riot Client を終了中...");
                if (!CloseRiotProcesses())
                {
                    result.Success = false;
                    result.Message = "Riot Client またはゲームのプロセスを終了できませんでした（タイムアウト）。\nプロセスを手動で終了してから、もう一度お試しください。";
                    return result;
                }

                if (!string.IsNullOrEmpty(verifiedSaveAccountId) && HasValidLocalSessionFile())
                {
                    if (statusCallback != null) statusCallback("現在のアカウントのセッションを保存中...");
                    SnapshotCurrentSession(verifiedSaveAccountId, settings);
                }

                if (statusCallback != null) statusCallback("新規ログイン用にセッションを初期化中...");
                ClearCurrentSessionFiles(settings);

                if (statusCallback != null) statusCallback("Riot Client を起動中...");
                Logger.Info("Launching Riot Client for new account login: " + riotExe);
                StartRiotClient(riotExe, "");

                return WaitForManualLoginAndCapture(newAccount, settings, statusCallback, isCancelled);
            }
            catch (Exception ex)
            {
                Logger.Error("LoginAndCaptureNewAccount failed", ex);
                result.Success = false;
                result.Message = "ログイン待機中にエラーが発生しました: " + ex.Message;
                return result;
            }
        }

        private static SwitchResult WaitForManualLoginAndCapture(
            AccountEntry account,
            AppSettings settings,
            Action<string> statusCallback,
            Func<bool> isCancelled)
        {
            SwitchResult res = new SwitchResult();
            if (statusCallback != null)
            {
                statusCallback("Riot Client で「ログイン状態を維持する」にチェックを入れてログインしてください...");
            }

            string riotId = WaitForLoggedInRiotId(300, isCancelled);

            if (isCancelled != null && isCancelled())
            {
                res.Success = false;
                res.Cancelled = true;
                res.Message = "ログイン待機をキャンセルしました。";
                return res;
            }

            if (!string.IsNullOrEmpty(riotId))
            {
                if (statusCallback != null) statusCallback("ログインを検知しました。セッションを保存中...");
                // Give Riot Client time to flush PrivateSettings.yaml and Sessions/
                Thread.Sleep(1000);
                for (int i = 0; i < 8; i++)
                {
                    if (isCancelled != null && isCancelled()) break;
                    if (HasValidLocalSessionFile()) break;
                    Thread.Sleep(500);
                }

                if (isCancelled != null && isCancelled())
                {
                    res.Success = false;
                    res.Cancelled = true;
                    res.Message = "ログイン待機をキャンセルしました。";
                    return res;
                }

                account.RiotId = riotId;
                account.HasSavedSession = SnapshotCurrentSession(account.Id, settings);
                account.LastUsedUtc = DateTime.UtcNow.ToString("o");

                if (!account.HasSavedSession)
                {
                    res.Success = false;
                    res.DetectedRiotId = riotId;
                    res.Message = riotId + " のログインは検知しましたが、セッションファイルが見つかりませんでした。\n「ログイン状態を維持する」にチェックを入れてログインし直してください。";
                    return res;
                }

                res.Success = true;
                res.DetectedRiotId = riotId;
                res.SessionSaved = true;
                res.Message = riotId + " でログインし、セッションを保存しました。";
                return res;
            }

            res.Success = false;
            res.Message = "5分以内にログイン完了を検知できませんでした。Riot Client でログイン完了後、「現在ログイン中のアカウントを取り込む」をお試しください。";
            return res;
        }

        private static string WaitForLoggedInRiotId(int timeoutSeconds, Func<bool> isCancelled)
        {
            DateTime end = DateTime.UtcNow.AddSeconds(timeoutSeconds);
            while (DateTime.UtcNow < end)
            {
                if (isCancelled != null && isCancelled()) return "";
                string id = GetCurrentLoggedInRiotId();
                if (!string.IsNullOrEmpty(id))
                {
                    return id;
                }
                Thread.Sleep(1000);
            }
            return "";
        }

        private static string BuildLaunchArgs(GameOption game)
        {
            if (game == null || string.IsNullOrEmpty(game.LaunchProduct))
            {
                return "";
            }
            return string.Format("--launch-product={0} --launch-patchline={1} --allow-direct-launch",
                game.LaunchProduct, game.LaunchPatchline);
        }

        private static void StartRiotClient(string exePath, string args)
        {
            string localeArg = "--locale=" + GetSystemRiotLocale();
            string finalArgs = string.IsNullOrWhiteSpace(args)
                ? localeArg
                : (args + " " + localeArg);

            ProcessStartInfo psi = new ProcessStartInfo
            {
                FileName = exePath,
                Arguments = finalArgs,
                WorkingDirectory = Path.GetDirectoryName(exePath),
                UseShellExecute = true
            };
            Process.Start(psi);
        }

        private static void WriteFileAtomicWithRetry(string destPath, byte[] bytes)
        {
            string dir = Path.GetDirectoryName(destPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string tmpPath = destPath + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp";
            try
            {
                using (FileStream fs = new FileStream(tmpPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    if (bytes != null && bytes.Length > 0)
                    {
                        fs.Write(bytes, 0, bytes.Length);
                    }
                    fs.Flush(true);
                }

                for (int attempt = 0; attempt < 4; attempt++)
                {
                    try
                    {
                        if (File.Exists(destPath))
                        {
                            File.Replace(tmpPath, destPath, null, true);
                        }
                        else
                        {
                            File.Move(tmpPath, destPath);
                        }
                        return;
                    }
                    catch (FileNotFoundException)
                    {
                        if (File.Exists(tmpPath) && !File.Exists(destPath))
                        {
                            File.Move(tmpPath, destPath);
                            return;
                        }
                        if (attempt == 3) throw;
                        Thread.Sleep(150);
                    }
                    catch
                    {
                        if (attempt == 3) throw;
                        Thread.Sleep(150);
                    }
                }
            }
            finally
            {
                try
                {
                    if (File.Exists(tmpPath)) File.Delete(tmpPath);
                }
                catch { }
            }
        }

        private static void MoveDirectoryWithRetry(string sourceDir, string destDir)
        {
            for (int attempt = 0; attempt < 4; attempt++)
            {
                try
                {
                    Directory.Move(sourceDir, destDir);
                    return;
                }
                catch
                {
                    if (attempt == 3) throw;
                    Thread.Sleep(150);
                }
            }
        }

        private static void DeleteFileWithRetry(string path)
        {
            for (int attempt = 0; attempt < 4; attempt++)
            {
                try
                {
                    if (File.Exists(path)) File.Delete(path);
                    return;
                }
                catch
                {
                    if (attempt == 3) throw;
                    Thread.Sleep(150);
                }
            }
        }

        private static void DeleteDirectoryWithRetry(string dirPath)
        {
            for (int attempt = 0; attempt < 4; attempt++)
            {
                try
                {
                    if (Directory.Exists(dirPath)) Directory.Delete(dirPath, true);
                    return;
                }
                catch
                {
                    if (attempt == 3) throw;
                    Thread.Sleep(150);
                }
            }
        }

        private static string MakeRelativePath(string baseDir, string fullPath)
        {
            string normBase = baseDir.TrimEnd('\\', '/') + "\\";
            if (fullPath.StartsWith(normBase, StringComparison.OrdinalIgnoreCase))
            {
                return fullPath.Substring(normBase.Length);
            }
            return Path.GetFileName(fullPath);
        }

        private static byte[] ReadAllBytesShared(string path)
        {
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (MemoryStream ms = new MemoryStream())
            {
                fs.CopyTo(ms);
                return ms.ToArray();
            }
        }

        private static string HttpGetLocal(string proto, string port, string password, string endpoint)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(proto) || string.IsNullOrWhiteSpace(port)) return "";
                string normalizedProto = proto.Trim().ToLowerInvariant();
                if (normalizedProto != "https" && normalizedProto != "http") return "";
                int portNum;
                if (!int.TryParse(port.Trim(), out portNum) || portNum <= 0 || portNum > 65535) return "";

                string url = string.Format("{0}://127.0.0.1:{1}{2}", normalizedProto, portNum, endpoint);
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "GET";
                req.Timeout = 2500;
                req.ReadWriteTimeout = 2500;
                req.AllowAutoRedirect = false;
                req.ServerCertificateValidationCallback = ValidateLoopbackCertificate;
                string auth = Convert.ToBase64String(Encoding.ASCII.GetBytes("riot:" + password));
                req.Headers["Authorization"] = "Basic " + auth;

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream stream = resp.GetResponseStream())
                using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                {
                    return reader.ReadToEnd();
                }
            }
            catch
            {
                return "";
            }
        }

        private static string ReadFileShared(string path)
        {
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (StreamReader sr = new StreamReader(fs, Encoding.UTF8))
            {
                return sr.ReadToEnd();
            }
        }
    }
}
