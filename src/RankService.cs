using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace RiotKirikae
{
    public static class RankService
    {
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 4 * 1024 * 1024 };

        static RankService()
        {
            try
            {
                ServicePointManager.SecurityProtocol =
                    SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
            }
            catch { }
        }

        public static bool FetchAccountRanks(AccountEntry acc, AppSettings settings)
        {
            if (acc == null || string.IsNullOrWhiteSpace(acc.RiotId)) return false;

            int hashIdx = acc.RiotId.IndexOf('#');
            if (hashIdx <= 0 || hashIdx >= acc.RiotId.Length - 1) return false;

            string gameName = acc.RiotId.Substring(0, hashIdx).Trim();
            string tagLine = acc.RiotId.Substring(hashIdx + 1).Trim();
            string region = (settings != null && !string.IsNullOrWhiteSpace(settings.RankRegion))
                ? settings.RankRegion.Trim().ToUpperInvariant()
                : "JP";

            bool anyFetched = false;

            // 1. League of Legends (keyless via OP.GG MCP public endpoint)
            try
            {
                string flexRank;
                string lolRank = FetchLolRank(gameName, tagLine, region, out flexRank);
                if (!string.IsNullOrEmpty(lolRank))
                {
                    acc.LolRank = lolRank;
                    acc.LolFlexRank = flexRank ?? "";
                    anyFetched = true;
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("LoL rank fetch failed for " + acc.RiotId + ": " + ex.Message);
            }

            // 2. Teamfight Tactics (keyless via MetaTFT public endpoint)
            try
            {
                string tftRank = FetchTftRank(gameName, tagLine, region);
                if (!string.IsNullOrEmpty(tftRank))
                {
                    acc.TftRank = tftRank;
                    anyFetched = true;
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("TFT rank fetch failed for " + acc.RiotId + ": " + ex.Message);
            }

            // 3. VALORANT (optional via HenrikDev API key if configured in Settings)
            if (settings != null && settings.ShowValorantRank && !string.IsNullOrWhiteSpace(settings.HenrikApiKey))
            {
                try
                {
                    string valRank = FetchValorantRank(gameName, tagLine, region, settings.HenrikApiKey.Trim());
                    if (!string.IsNullOrEmpty(valRank))
                    {
                        acc.ValorantRank = valRank;
                        anyFetched = true;
                    }
                }
                catch (Exception ex)
                {
                    Logger.Warn("VALORANT rank fetch failed for " + acc.RiotId + ": " + ex.Message);
                }
            }

            if (anyFetched)
            {
                acc.RankUpdatedUtc = DateTime.UtcNow.ToString("o");
            }
            return anyFetched;
        }

        private static string FetchLolRank(string gameName, string tagLine, string region, out string flexRank)
        {
            flexRank = "";
            var payload = new Dictionary<string, object>
            {
                { "jsonrpc", "2.0" },
                { "id", 1 },
                { "method", "tools/call" },
                {
                    "params", new Dictionary<string, object>
                    {
                        { "name", "lol_get_summoner_profile" },
                        {
                            "arguments", new Dictionary<string, object>
                            {
                                { "game_name", gameName },
                                { "tag_line", tagLine },
                                { "region", region },
                                { "client_app", "RiotAkakiri/1.0" },
                                {
                                    "desired_output_fields", new[]
                                    {
                                        "data.summoner.league_stats[].game_type",
                                        "data.summoner.league_stats[].tier_info.tier",
                                        "data.summoner.league_stats[].tier_info.division",
                                        "data.summoner.league_stats[].tier_info.lp",
                                        "data.summoner.league_stats[].win",
                                        "data.summoner.league_stats[].lose"
                                    }
                                }
                            }
                        }
                    }
                }
            };

            string jsonBody = Json.Serialize(payload);
            string resp = HttpPostJson("https://mcp-api.op.gg/mcp", jsonBody, 12000);
            if (string.IsNullOrEmpty(resp)) return "";

            Dictionary<string, object> root = Json.DeserializeObject(resp) as Dictionary<string, object>;
            if (root == null || !root.ContainsKey("result")) return "";
            Dictionary<string, object> result = root["result"] as Dictionary<string, object>;
            if (result == null || !result.ContainsKey("content")) return "";
            object[] contentArr = result["content"] as object[];
            if (contentArr == null || contentArr.Length == 0) return "";
            Dictionary<string, object> first = contentArr[0] as Dictionary<string, object>;
            if (first == null || !first.ContainsKey("text")) return "";
            string text = first["text"] as string ?? "";
            if (string.IsNullOrEmpty(text)) return "";

            // Parse LeagueStat("SOLORANKED",TierInfo("DIAMOND",4,15),59,45)
            string solo = ParseOpggLeagueStat(text, "SOLORANKED");
            flexRank = ParseOpggLeagueStat(text, "FLEXRANKED");

            if (!string.IsNullOrEmpty(solo)) return solo;
            if (!string.IsNullOrEmpty(flexRank)) return flexRank + " (Flex)";
            return "Unranked";
        }

        private static string ParseOpggLeagueStat(string text, string queueType)
        {
            string pattern = @"LeagueStat\(\s*""" + Regex.Escape(queueType) + @"""\s*,\s*TierInfo\(\s*(""[^""]+""|null)\s*,\s*(\d+|null)\s*,\s*(\d+|null)\s*\)";
            Match m = Regex.Match(text, pattern, RegexOptions.IgnoreCase);
            if (!m.Success) return "";

            string tierRaw = m.Groups[1].Value;
            if (string.Equals(tierRaw, "null", StringComparison.OrdinalIgnoreCase)) return "";
            string tier = FormatTierName(tierRaw.Trim('"'));
            if (string.IsNullOrEmpty(tier)) return "";

            string divRaw = m.Groups[2].Value;
            string lpRaw = m.Groups[3].Value;

            bool isApex = string.Equals(tier, "Master", StringComparison.OrdinalIgnoreCase)
                || string.Equals(tier, "Grandmaster", StringComparison.OrdinalIgnoreCase)
                || string.Equals(tier, "Challenger", StringComparison.OrdinalIgnoreCase);

            StringBuilder sb = new StringBuilder(tier);
            if (!isApex && !string.Equals(divRaw, "null", StringComparison.OrdinalIgnoreCase))
            {
                string roman = IntToRoman(divRaw);
                if (!string.IsNullOrEmpty(roman)) sb.Append(" ").Append(roman);
            }
            if (!string.Equals(lpRaw, "null", StringComparison.OrdinalIgnoreCase))
            {
                sb.Append(" ").Append(lpRaw).Append("LP");
            }
            return sb.ToString();
        }

        private static string FetchTftRank(string gameName, string tagLine, string region)
        {
            string platform = MapToPlatformId(region);
            string url = string.Format(
                "https://api.metatft.com/public/profile/lookup_by_riotid/{0}/{1}/{2}",
                Uri.EscapeDataString(platform),
                Uri.EscapeDataString(gameName),
                Uri.EscapeDataString(tagLine));

            string resp = HttpGet(url, null, 12000);
            if (string.IsNullOrEmpty(resp)) return "";

            Dictionary<string, object> root = Json.DeserializeObject(resp) as Dictionary<string, object>;
            if (root == null) return "";

            // Check ranked_season_stats first, then rating_history (latest set number)
            if (root.ContainsKey("rating_history") && root["rating_history"] is Dictionary<string, object>)
            {
                Dictionary<string, object> history = (Dictionary<string, object>)root["rating_history"];
                string bestSetKey = null;
                int bestSetNum = -1;
                foreach (string key in history.Keys)
                {
                    Match sm = Regex.Match(key, @"(\d+)");
                    int num = sm.Success ? int.Parse(sm.Groups[1].Value) : 0;
                    if (num > bestSetNum)
                    {
                        bestSetNum = num;
                        bestSetKey = key;
                    }
                }

                if (bestSetKey != null && history[bestSetKey] is Dictionary<string, object>)
                {
                    Dictionary<string, object> queues = (Dictionary<string, object>)history[bestSetKey];
                    // Prefer 1100 (Ranked TFT), then 1160 (Double Up), then any queue
                    string[] prefOrder = new[] { "1100", "1160" };
                    foreach (string q in prefOrder)
                    {
                        string parsed = ExtractMetaTftRatingText(queues, q);
                        if (!string.IsNullOrEmpty(parsed))
                        {
                            return (q == "1160") ? (parsed + " (2v2)") : parsed;
                        }
                    }
                    foreach (string q in queues.Keys)
                    {
                        string parsed = ExtractMetaTftRatingText(queues, q);
                        if (!string.IsNullOrEmpty(parsed)) return parsed;
                    }
                }
            }

            return "Unranked";
        }

        private static string ExtractMetaTftRatingText(Dictionary<string, object> queues, string queueId)
        {
            if (!queues.ContainsKey(queueId)) return "";
            Dictionary<string, object> qObj = queues[queueId] as Dictionary<string, object>;
            if (qObj == null || !qObj.ContainsKey("rating_text")) return "";
            string raw = qObj["rating_text"] as string ?? "";
            return NormalizeTftRankText(raw);
        }

        private static string NormalizeTftRankText(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            // Example: "BRONZE II 67 LP" -> "Bronze II 67LP"
            string trimmed = raw.Trim();
            Match m = Regex.Match(trimmed, @"^([A-Za-z]+)\s+([IVX]+)?\s*(\d+)\s*LP$", RegexOptions.IgnoreCase);
            if (m.Success)
            {
                string tier = FormatTierName(m.Groups[1].Value);
                string div = m.Groups[2].Value.ToUpperInvariant();
                string lp = m.Groups[3].Value;
                return string.IsNullOrEmpty(div)
                    ? (tier + " " + lp + "LP")
                    : (tier + " " + div + " " + lp + "LP");
            }
            return trimmed;
        }

        private static string FetchValorantRank(string gameName, string tagLine, string region, string apiKey)
        {
            string valRegion = MapToValorantRegion(region);
            string url = string.Format(
                "https://api.henrikdev.xyz/valorant/v2/mmr/{0}/{1}/{2}",
                Uri.EscapeDataString(valRegion),
                Uri.EscapeDataString(gameName),
                Uri.EscapeDataString(tagLine));

            var headers = new Dictionary<string, string> { { "Authorization", apiKey } };
            string resp = HttpGet(url, headers, 12000);
            if (string.IsNullOrEmpty(resp)) return "";

            Dictionary<string, object> root = Json.DeserializeObject(resp) as Dictionary<string, object>;
            if (root == null || !root.ContainsKey("data")) return "";
            Dictionary<string, object> data = root["data"] as Dictionary<string, object>;
            if (data == null || !data.ContainsKey("current_data")) return "";
            Dictionary<string, object> cur = data["current_data"] as Dictionary<string, object>;
            if (cur == null) return "";

            string tier = cur.ContainsKey("currenttierpatched") ? (cur["currenttierpatched"] as string ?? "") : "";
            if (string.IsNullOrWhiteSpace(tier) || string.Equals(tier, "Unrated", StringComparison.OrdinalIgnoreCase))
            {
                return "Unranked";
            }
            string rr = (cur.ContainsKey("ranking_in_tier") && cur["ranking_in_tier"] != null)
                ? cur["ranking_in_tier"].ToString()
                : "";
            return string.IsNullOrEmpty(rr) ? tier : (tier + " " + rr + "RR");
        }

        private static string MapToPlatformId(string region)
        {
            switch ((region ?? "JP").ToUpperInvariant())
            {
                case "JP": return "JP1";
                case "KR": return "KR";
                case "NA": return "NA1";
                case "EUW": return "EUW1";
                case "EUNE": return "EUN1";
                case "OCE": return "OC1";
                case "BR": return "BR1";
                case "LAN": return "LA1";
                case "LAS": return "LA2";
                case "RU": return "RU";
                case "TR": return "TR1";
                case "TW": return "TW2";
                case "SG": return "SG2";
                case "VN": return "VN2";
                default: return "JP1";
            }
        }

        private static string MapToValorantRegion(string region)
        {
            switch ((region ?? "JP").ToUpperInvariant())
            {
                case "KR": return "kr";
                case "NA":
                case "LAN":
                case "LAS": return "na";
                case "BR": return "br";
                case "EUW":
                case "EUNE":
                case "TR":
                case "RU": return "eu";
                default: return "ap";
            }
        }

        private static string FormatTierName(string tier)
        {
            if (string.IsNullOrWhiteSpace(tier)) return "";
            string lower = tier.Trim().ToLowerInvariant();
            return char.ToUpperInvariant(lower[0]) + lower.Substring(1);
        }

        private static string IntToRoman(string num)
        {
            switch (num)
            {
                case "1": return "I";
                case "2": return "II";
                case "3": return "III";
                case "4": return "IV";
                default: return num;
            }
        }

        private static string HttpPostJson(string url, string jsonBody, int timeoutMs)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "POST";
            req.ContentType = "application/json; charset=utf-8";
            req.Accept = "application/json, text/event-stream";
            req.UserAgent = "RiotAkakiri/1.0";
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;

            byte[] data = Encoding.UTF8.GetBytes(jsonBody);
            req.ContentLength = data.Length;
            using (Stream s = req.GetRequestStream())
            {
                s.Write(data, 0, data.Length);
            }

            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
            {
                return sr.ReadToEnd();
            }
        }

        private static string HttpGet(string url, Dictionary<string, string> headers, int timeoutMs)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) RiotAkakiri/1.0";
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            if (headers != null)
            {
                foreach (KeyValuePair<string, string> kv in headers)
                {
                    req.Headers[kv.Key] = kv.Value;
                }
            }

            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
            {
                return sr.ReadToEnd();
            }
        }
    }
}
