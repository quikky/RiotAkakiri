using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace RiotKirikae
{
    public class UpdateInfo
    {
        public string CurrentVersion { get; set; }
        public string LatestVersion { get; set; }
        public string TagName { get; set; }
        public string DownloadUrl { get; set; }
        public string ChecksumUrl { get; set; }
        public string ReleasePageUrl { get; set; }
        public string ReleaseNotes { get; set; }
        public long ExpectedSize { get; set; }
        public bool IsUpdateAvailable { get; set; }

        public UpdateInfo()
        {
            CurrentVersion = "";
            LatestVersion = "";
            TagName = "";
            DownloadUrl = "";
            ChecksumUrl = "";
            ReleasePageUrl = "";
            ReleaseNotes = "";
            ExpectedSize = 0;
            IsUpdateAvailable = false;
        }
    }

    public class UpdateCheckResult
    {
        public bool Success { get; set; }
        public string ErrorMessage { get; set; }
        public UpdateInfo Update { get; set; }

        public UpdateCheckResult()
        {
            Success = false;
            ErrorMessage = "";
            Update = null;
        }
    }

    public static class UpdateService
    {
        public const string RepoOwner = "quikky";
        public const string RepoName = "RiotAkakiri";
        private const string LatestReleaseApiUrl = "https://api.github.com/repos/quikky/RiotAkakiri/releases/latest";
        public const string ReleasesPageUrl = "https://github.com/quikky/RiotAkakiri/releases/latest";

        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 4 * 1024 * 1024 };

        static UpdateService()
        {
            try
            {
                ServicePointManager.SecurityProtocol =
                    SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
            }
            catch { }
        }

        public static string UpdatesDir
        {
            get
            {
                string dir = Path.Combine(Logger.AppDataDir, "updates");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                return dir;
            }
        }

        public static string GetCurrentVersionString()
        {
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                AssemblyInformationalVersionAttribute infoAttr = Attribute.GetCustomAttribute(
                    asm, typeof(AssemblyInformationalVersionAttribute)) as AssemblyInformationalVersionAttribute;
                if (infoAttr != null && !string.IsNullOrWhiteSpace(infoAttr.InformationalVersion))
                {
                    string v = infoAttr.InformationalVersion.Trim();
                    int plusIdx = v.IndexOf('+');
                    if (plusIdx >= 0) v = v.Substring(0, plusIdx);
                    v = v.Trim().TrimStart('v', 'V');
                    if (!string.IsNullOrEmpty(v)) return v;
                }

                AssemblyFileVersionAttribute fileAttr = Attribute.GetCustomAttribute(
                    asm, typeof(AssemblyFileVersionAttribute)) as AssemblyFileVersionAttribute;
                if (fileAttr != null && !string.IsNullOrWhiteSpace(fileAttr.Version))
                {
                    return fileAttr.Version.Trim().TrimStart('v', 'V');
                }

                Version asmVer = asm.GetName().Version;
                if (asmVer != null)
                {
                    return asmVer.ToString();
                }
            }
            catch { }
            return "1.0.0";
        }

        internal static bool TryParseSemVer(string raw, out Version normalized, out bool isPrerelease)
        {
            normalized = null;
            isPrerelease = false;
            if (string.IsNullOrWhiteSpace(raw)) return false;

            string s = raw.Trim().TrimStart('v', 'V');
            int plusIdx = s.IndexOf('+');
            if (plusIdx >= 0) s = s.Substring(0, plusIdx);

            int dashIdx = s.IndexOf('-');
            if (dashIdx >= 0)
            {
                isPrerelease = true;
                s = s.Substring(0, dashIdx);
            }

            if (string.IsNullOrWhiteSpace(s)) return false;
            string[] parts = s.Split('.');
            if (parts.Length < 2 || parts.Length > 4) return false;

            int[] nums = new int[4];
            for (int i = 0; i < parts.Length; i++)
            {
                string p = parts[i];
                if (string.IsNullOrEmpty(p)) return false;
                for (int c = 0; c < p.Length; c++)
                {
                    if (p[c] < '0' || p[c] > '9') return false;
                }
                int val;
                if (!int.TryParse(p, NumberStyles.None, CultureInfo.InvariantCulture, out val) || val < 0)
                {
                    return false;
                }
                nums[i] = val;
            }

            normalized = new Version(nums[0], nums[1], nums[2], nums[3]);
            return true;
        }

        public static bool IsNewerVersion(string currentRaw, string latestRaw)
        {
            Version currentVer;
            bool currentPre;
            if (!TryParseSemVer(currentRaw, out currentVer, out currentPre)) return false;

            Version latestVer;
            bool latestPre;
            if (!TryParseSemVer(latestRaw, out latestVer, out latestPre)) return false;

            int cmp = latestVer.CompareTo(currentVer);
            if (cmp > 0) return true;
            if (cmp < 0) return false;
            return currentPre && !latestPre;
        }

        internal static bool IsTrustedGitHubUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            Uri uri;
            if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out uri)) return false;
            if (!string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase)) return false;

            string host = (uri.Host ?? "").ToLowerInvariant();
            if (host == "github.com" ||
                host == "api.github.com" ||
                host == "objects.githubusercontent.com" ||
                host == "release-assets.githubusercontent.com")
            {
                return true;
            }
            if (host.EndsWith(".githubusercontent.com", StringComparison.Ordinal) ||
                host.EndsWith(".github.com", StringComparison.Ordinal))
            {
                return true;
            }
            return false;
        }

        internal static string ParseSha256ForAsset(string sumsContent, string assetName)
        {
            if (string.IsNullOrWhiteSpace(sumsContent) || string.IsNullOrWhiteSpace(assetName)) return "";
            string[] lines = sumsContent.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string line in lines)
            {
                Match m = Regex.Match(line, @"^\s*([0-9a-fA-F]{64})\s+\*?(.+?)\s*$");
                if (!m.Success) continue;

                string hash = m.Groups[1].Value.ToLowerInvariant();
                string rawName = m.Groups[2].Value.Trim().Replace('/', '\\');
                string fileName = Path.GetFileName(rawName);
                if (string.Equals(fileName, assetName, StringComparison.OrdinalIgnoreCase))
                {
                    return hash;
                }
            }
            return "";
        }

        internal static UpdateInfo ParseLatestReleaseJson(string json, string currentVersion)
        {
            UpdateInfo info = new UpdateInfo
            {
                CurrentVersion = currentVersion ?? "",
                ReleasePageUrl = ReleasesPageUrl,
                IsUpdateAvailable = false
            };

            if (string.IsNullOrWhiteSpace(json)) return info;
            Dictionary<string, object> root = Json.DeserializeObject(json) as Dictionary<string, object>;
            if (root == null) return info;

            if (root.ContainsKey("draft") && root["draft"] is bool && (bool)root["draft"]) return info;
            if (root.ContainsKey("prerelease") && root["prerelease"] is bool && (bool)root["prerelease"]) return info;

            string tagName = root.ContainsKey("tag_name") ? (root["tag_name"] as string ?? "") : "";
            string htmlUrl = root.ContainsKey("html_url") ? (root["html_url"] as string ?? "") : "";
            string body = root.ContainsKey("body") ? (root["body"] as string ?? "") : "";

            info.TagName = tagName.Trim();
            info.LatestVersion = info.TagName.TrimStart('v', 'V');
            if (IsTrustedGitHubUrl(htmlUrl))
            {
                info.ReleasePageUrl = htmlUrl.Trim();
            }
            info.ReleaseNotes = body;

            if (root.ContainsKey("assets") && root["assets"] is object[])
            {
                object[] assets = (object[])root["assets"];
                foreach (object item in assets)
                {
                    Dictionary<string, object> asset = item as Dictionary<string, object>;
                    if (asset == null) continue;

                    string name = asset.ContainsKey("name") ? (asset["name"] as string ?? "") : "";
                    string dlUrl = asset.ContainsKey("browser_download_url") ? (asset["browser_download_url"] as string ?? "") : "";
                    long size = 0;
                    if (asset.ContainsKey("size") && asset["size"] != null)
                    {
                        try { size = Convert.ToInt64(asset["size"], CultureInfo.InvariantCulture); } catch { }
                    }

                    if (string.Equals(name, "RiotAkakiri.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        if (IsTrustedGitHubUrl(dlUrl))
                        {
                            info.DownloadUrl = dlUrl.Trim();
                            info.ExpectedSize = size;
                        }
                    }
                    else if (string.Equals(name, "SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase))
                    {
                        if (IsTrustedGitHubUrl(dlUrl))
                        {
                            info.ChecksumUrl = dlUrl.Trim();
                        }
                    }
                }
            }

            info.IsUpdateAvailable = !string.IsNullOrEmpty(info.DownloadUrl) &&
                                     IsNewerVersion(info.CurrentVersion, info.LatestVersion);
            return info;
        }

        public static UpdateCheckResult CheckForUpdate()
        {
            UpdateCheckResult res = new UpdateCheckResult();
            string currentVer = GetCurrentVersionString();

            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(LatestReleaseApiUrl);
                req.Method = "GET";
                req.Accept = "application/vnd.github+json";
                req.UserAgent = "RiotAkakiri/" + currentVer;
                req.Timeout = 10000;
                req.ReadWriteTimeout = 10000;

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream stream = resp.GetResponseStream())
                using (StreamReader sr = new StreamReader(stream, Encoding.UTF8))
                {
                    string json = sr.ReadToEnd();
                    res.Update = ParseLatestReleaseJson(json, currentVer);
                    res.Success = true;
                    return res;
                }
            }
            catch (WebException ex)
            {
                Logger.Warn("Update check failed: " + ex.Message);
                HttpWebResponse errResp = ex.Response as HttpWebResponse;
                if (errResp != null && errResp.StatusCode == HttpStatusCode.Forbidden)
                {
                    res.ErrorMessage = "GitHub API のレート制限に達しました。しばらく待ってから再度お試しください。";
                }
                else
                {
                    res.ErrorMessage = ex.Message;
                }
                res.Success = false;
                return res;
            }
            catch (Exception ex)
            {
                Logger.Warn("Update check failed: " + ex.Message);
                res.Success = false;
                res.ErrorMessage = ex.Message;
                return res;
            }
        }

        internal static void VerifyDownloadedFile(string filePath, long expectedSize, string expectedSha256)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            {
                throw new FileNotFoundException("ダウンロードファイルが見つかりません。", filePath);
            }

            FileInfo fi = new FileInfo(filePath);
            if (fi.Length < 2048)
            {
                throw new InvalidDataException("ダウンロードファイルのサイズが不正です。");
            }
            if (expectedSize > 0 && fi.Length != expectedSize)
            {
                throw new InvalidDataException("ダウンロードファイルのサイズが一致しません。");
            }

            using (FileStream fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                byte[] header = new byte[2];
                int n = fs.Read(header, 0, 2);
                if (n < 2 || header[0] != 0x4D || header[1] != 0x5A)
                {
                    throw new InvalidDataException("ダウンロードされたファイルは有効な実行ファイルではありません。");
                }

                if (!string.IsNullOrWhiteSpace(expectedSha256))
                {
                    fs.Position = 0;
                    using (SHA256 sha = SHA256.Create())
                    {
                        byte[] hashBytes = sha.ComputeHash(fs);
                        StringBuilder sb = new StringBuilder(64);
                        for (int i = 0; i < hashBytes.Length; i++)
                        {
                            sb.Append(hashBytes[i].ToString("x2", CultureInfo.InvariantCulture));
                        }
                        string actualHex = sb.ToString();
                        if (!string.Equals(actualHex, expectedSha256.Trim(), StringComparison.OrdinalIgnoreCase))
                        {
                            throw new InvalidDataException("SHA256 チェックサムが一致しません。");
                        }
                    }
                }
            }
        }

        public static string DownloadAndVerifyUpdate(UpdateInfo info, Action<int, long, long> progressCallback)
        {
            if (info == null || !IsTrustedGitHubUrl(info.DownloadUrl))
            {
                throw new InvalidOperationException("信頼できるダウンロード URL が見つかりません。");
            }

            string safeVer = Regex.Replace(info.LatestVersion ?? "latest", @"[^0-9A-Za-z._-]", "_");
            string partPath = Path.Combine(UpdatesDir, "RiotAkakiri_" + safeVer + ".exe.part");
            string finalPath = Path.Combine(UpdatesDir, "RiotAkakiri_" + safeVer + ".exe");
            string userAgent = "RiotAkakiri/" + GetCurrentVersionString();

            try
            {
                if (File.Exists(partPath)) File.Delete(partPath);

                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(info.DownloadUrl);
                req.Method = "GET";
                req.UserAgent = userAgent;
                req.AllowAutoRedirect = true;
                req.Timeout = 15000;
                req.ReadWriteTimeout = 30000;

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                {
                    if (resp.ResponseUri == null || !IsTrustedGitHubUrl(resp.ResponseUri.AbsoluteUri))
                    {
                        throw new InvalidOperationException("リダイレクト先が信頼できる GitHub ホストではありません。");
                    }

                    long totalBytes = resp.ContentLength > 0 ? resp.ContentLength : info.ExpectedSize;
                    long readTotal = 0;
                    int lastPercent = -1;

                    using (Stream netStream = resp.GetResponseStream())
                    using (FileStream fs = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        byte[] buf = new byte[32768];
                        int read;
                        while ((read = netStream.Read(buf, 0, buf.Length)) > 0)
                        {
                            fs.Write(buf, 0, read);
                            readTotal += read;
                            if (progressCallback != null)
                            {
                                int pct = (totalBytes > 0) ? (int)Math.Min(100, (readTotal * 100L) / totalBytes) : -1;
                                if (pct != lastPercent || pct < 0)
                                {
                                    lastPercent = pct;
                                    progressCallback(pct, readTotal, totalBytes);
                                }
                            }
                        }
                        fs.Flush(true);
                    }
                }

                string expectedSha256 = "";
                if (!string.IsNullOrEmpty(info.ChecksumUrl))
                {
                    if (!IsTrustedGitHubUrl(info.ChecksumUrl))
                    {
                        throw new InvalidOperationException("チェックサムファイルの URL が信頼できません。");
                    }
                    HttpWebRequest sumReq = (HttpWebRequest)WebRequest.Create(info.ChecksumUrl);
                    sumReq.Method = "GET";
                    sumReq.UserAgent = userAgent;
                    sumReq.AllowAutoRedirect = true;
                    sumReq.Timeout = 10000;
                    sumReq.ReadWriteTimeout = 10000;

                    using (HttpWebResponse sumResp = (HttpWebResponse)sumReq.GetResponse())
                    {
                        if (sumResp.ResponseUri == null || !IsTrustedGitHubUrl(sumResp.ResponseUri.AbsoluteUri))
                        {
                            throw new InvalidOperationException("チェックサムのリダイレクト先が信頼できません。");
                        }
                        using (Stream sumStream = sumResp.GetResponseStream())
                        using (StreamReader sr = new StreamReader(sumStream, Encoding.UTF8))
                        {
                            string sumsText = sr.ReadToEnd();
                            expectedSha256 = ParseSha256ForAsset(sumsText, "RiotAkakiri.exe");
                            if (string.IsNullOrEmpty(expectedSha256))
                            {
                                throw new InvalidDataException("SHA256SUMS.txt に RiotAkakiri.exe のハッシュが見つかりません。");
                            }
                        }
                    }
                }

                VerifyDownloadedFile(partPath, info.ExpectedSize, expectedSha256);

                if (File.Exists(finalPath)) File.Delete(finalPath);
                File.Move(partPath, finalPath);
                Logger.Info("Downloaded and verified update v" + info.LatestVersion + " to " + finalPath);
                return finalPath;
            }
            catch
            {
                try { if (File.Exists(partPath)) File.Delete(partPath); } catch { }
                throw;
            }
        }

        public static bool CanWriteToExecutableDirectory(string exePath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(exePath)) return false;
                string dir = Path.GetDirectoryName(exePath);
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return false;

                string probe = Path.Combine(dir, ".update_write_test_" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp");
                File.WriteAllBytes(probe, new byte[] { 1 });
                File.Delete(probe);
                return true;
            }
            catch
            {
                return false;
            }
        }

        internal static string BuildUpdaterPowerShellScript(int oldPid, string currentExePath, string newExePath, bool relaunch)
        {
            string targetB64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(currentExePath ?? ""));
            string newB64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(newExePath ?? ""));

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("$ErrorActionPreference = 'Stop'");
            sb.AppendLine("$oldPid = " + oldPid.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("$targetExe = [System.Text.Encoding]::UTF8.GetString([System.Convert]::FromBase64String('" + targetB64 + "'))");
            sb.AppendLine("$newExe = [System.Text.Encoding]::UTF8.GetString([System.Convert]::FromBase64String('" + newB64 + "'))");
            sb.AppendLine("$backupExe = $targetExe + '.old'");
            sb.AppendLine("$exitCode = 0");
            sb.AppendLine();
            sb.AppendLine("if ($oldPid -gt 0) {");
            sb.AppendLine("    for ($i = 0; $i -lt 75; $i++) {");
            sb.AppendLine("        $proc = Get-Process -Id $oldPid -ErrorAction SilentlyContinue");
            sb.AppendLine("        if ($null -eq $proc) { break }");
            sb.AppendLine("        Start-Sleep -Milliseconds 200");
            sb.AppendLine("    }");
            sb.AppendLine("}");
            sb.AppendLine();
            sb.AppendLine("$replaced = $false");
            sb.AppendLine("for ($attempt = 0; $attempt -lt 20; $attempt++) {");
            sb.AppendLine("    try {");
            sb.AppendLine("        if (Test-Path -LiteralPath $backupExe) {");
            sb.AppendLine("            Remove-Item -LiteralPath $backupExe -Force -ErrorAction Stop");
            sb.AppendLine("        }");
            sb.AppendLine("        if (Test-Path -LiteralPath $targetExe) {");
            sb.AppendLine("            Move-Item -LiteralPath $targetExe -Destination $backupExe -Force -ErrorAction Stop");
            sb.AppendLine("        }");
            sb.AppendLine("        Copy-Item -LiteralPath $newExe -Destination $targetExe -Force -ErrorAction Stop");
            sb.AppendLine("        if (Test-Path -LiteralPath $targetExe) {");
            sb.AppendLine("            $replaced = $true");
            sb.AppendLine("            break");
            sb.AppendLine("        }");
            sb.AppendLine("    } catch {");
            sb.AppendLine("        if ((-not (Test-Path -LiteralPath $targetExe)) -and (Test-Path -LiteralPath $backupExe)) {");
            sb.AppendLine("            try { Move-Item -LiteralPath $backupExe -Destination $targetExe -Force -ErrorAction SilentlyContinue } catch {}");
            sb.AppendLine("        }");
            sb.AppendLine("        Start-Sleep -Milliseconds 250");
            sb.AppendLine("    }");
            sb.AppendLine("}");
            sb.AppendLine();
            sb.AppendLine("if ($replaced) {");
            sb.AppendLine("    if (Test-Path -LiteralPath $backupExe) { Remove-Item -LiteralPath $backupExe -Force -ErrorAction SilentlyContinue }");
            sb.AppendLine("    if (Test-Path -LiteralPath $newExe) { Remove-Item -LiteralPath $newExe -Force -ErrorAction SilentlyContinue }");
            if (relaunch)
            {
                sb.AppendLine("    $wd = [System.IO.Path]::GetDirectoryName($targetExe)");
                sb.AppendLine("    Start-Process -FilePath $targetExe -WorkingDirectory $wd");
            }
            sb.AppendLine("} else {");
            sb.AppendLine("    if ((-not (Test-Path -LiteralPath $targetExe)) -and (Test-Path -LiteralPath $backupExe)) {");
            sb.AppendLine("        try { Move-Item -LiteralPath $backupExe -Destination $targetExe -Force -ErrorAction SilentlyContinue } catch {}");
            sb.AppendLine("    }");
            sb.AppendLine("    $exitCode = 1");
            sb.AppendLine("}");
            sb.AppendLine();
            sb.AppendLine("if ($PSCommandPath -and (Test-Path -LiteralPath $PSCommandPath)) {");
            sb.AppendLine("    Remove-Item -LiteralPath $PSCommandPath -Force -ErrorAction SilentlyContinue");
            sb.AppendLine("}");
            sb.AppendLine("exit $exitCode");
            return sb.ToString();
        }

        public static void LaunchUpdateHelper(string verifiedNewExePath)
        {
            string currentExe = Assembly.GetExecutingAssembly().Location;
            int pid = Process.GetCurrentProcess().Id;
            string scriptContent = BuildUpdaterPowerShellScript(pid, currentExe, verifiedNewExePath, true);
            string scriptPath = Path.Combine(
                UpdatesDir,
                "apply_update_" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".ps1");

            File.WriteAllText(scriptPath, scriptContent, new UTF8Encoding(true));

            ProcessStartInfo psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + scriptPath + "\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            Process.Start(psi);
        }

        public static void CleanupOldUpdateFiles()
        {
            try
            {
                string currentExe = Assembly.GetExecutingAssembly().Location;
                if (!string.IsNullOrEmpty(currentExe))
                {
                    string oldExe = currentExe + ".old";
                    if (File.Exists(oldExe))
                    {
                        try { File.Delete(oldExe); } catch { }
                    }
                }

                string dir = Path.Combine(Logger.AppDataDir, "updates");
                if (!Directory.Exists(dir)) return;

                DateTime cutoff = DateTime.UtcNow.AddMinutes(-10);
                foreach (string file in Directory.GetFiles(dir))
                {
                    try
                    {
                        FileInfo fi = new FileInfo(file);
                        if (fi.LastWriteTimeUtc < cutoff ||
                            file.EndsWith(".part", StringComparison.OrdinalIgnoreCase) ||
                            file.EndsWith(".ps1", StringComparison.OrdinalIgnoreCase))
                        {
                            fi.Delete();
                        }
                    }
                    catch { }
                }
            }
            catch { }
        }
    }
}
