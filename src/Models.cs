using System;
using System.Collections.Generic;

namespace RiotKirikae
{
    public class AccountEntry
    {
        public string Id { get; set; }
        public string DisplayName { get; set; }
        public string RiotId { get; set; }
        public string Username { get; set; }
        public string Password { get; set; }
        public string Note { get; set; }
        public bool HasSavedSession { get; set; }
        public string LastUsedUtc { get; set; }
        public string LolRank { get; set; }
        public string LolFlexRank { get; set; }
        public string TftRank { get; set; }
        public string ValorantRank { get; set; }
        public string RankUpdatedUtc { get; set; }

        public AccountEntry()
        {
            Id = Guid.NewGuid().ToString("N");
            DisplayName = "";
            RiotId = "";
            Username = "";
            Password = "";
            Note = "";
            HasSavedSession = false;
            LastUsedUtc = "";
            LolRank = "";
            LolFlexRank = "";
            TftRank = "";
            ValorantRank = "";
            RankUpdatedUtc = "";
        }

        public string GetRankSummary()
        {
            List<string> parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(LolRank))
            {
                parts.Add("LoL: " + LolRank);
            }
            if (!string.IsNullOrWhiteSpace(TftRank))
            {
                parts.Add("TFT: " + TftRank);
            }
            if (!string.IsNullOrWhiteSpace(ValorantRank))
            {
                parts.Add("VAL: " + ValorantRank);
            }
            return string.Join("  ·  ", parts.ToArray());
        }

        public string GetPrimaryTitle()
        {
            if (!string.IsNullOrWhiteSpace(DisplayName)) return DisplayName;
            if (!string.IsNullOrWhiteSpace(RiotId)) return RiotId;
            if (!string.IsNullOrWhiteSpace(Username)) return Username;
            return "未設定アカウント";
        }

        public string GetSubTitle()
        {
            List<string> parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(Note))
            {
                parts.Add(Note);
            }
            if (HasSavedSession)
            {
                parts.Add("セッション保存済");
            }
            else
            {
                parts.Add("未ログイン（初回ログインが必要）");
            }
            return string.Join(" · ", parts.ToArray());
        }
    }

    public class AppSettings
    {
        public string LaunchGameId { get; set; }
        public bool StartWithWindows { get; set; }
        public bool ConfirmInGame { get; set; }
        public string RiotClientPath { get; set; }
        public string LastActiveAccountId { get; set; }
        public bool ShowGameBar { get; set; }
        public List<string> HiddenGameIds { get; set; }
        public int WindowWidth { get; set; }
        public int WindowHeight { get; set; }
        public string RankRegion { get; set; }
        public string HenrikApiKey { get; set; }
        public bool ShowLolRank { get; set; }
        public bool ShowTftRank { get; set; }
        public bool ShowValorantRank { get; set; }
        public List<string> GameOrder { get; set; }
        public List<string> RankOrder { get; set; }
        public string ThemeMode { get; set; }
        public bool AutoCheckUpdates { get; set; }

        public AppSettings()
        {
            LaunchGameId = "none";
            StartWithWindows = false;
            ConfirmInGame = true;
            RiotClientPath = "";
            LastActiveAccountId = "";
            ShowGameBar = true;
            HiddenGameIds = new List<string>();
            WindowWidth = 0;
            WindowHeight = 0;
            RankRegion = "JP";
            HenrikApiKey = "";
            ShowLolRank = true;
            ShowTftRank = true;
            ShowValorantRank = true;
            GameOrder = new List<string>();
            RankOrder = new List<string> { "lol", "tft", "val" };
            ThemeMode = "black";
            AutoCheckUpdates = true;
        }

        public bool IsGameHidden(string gameId)
        {
            if (HiddenGameIds == null || string.IsNullOrEmpty(gameId)) return false;
            foreach (string id in HiddenGameIds)
            {
                if (string.Equals(id, gameId, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        public List<string> GetNormalizedRankOrder()
        {
            List<string> res = new List<string>();
            string[] defaults = new string[] { "lol", "tft", "val" };
            if (RankOrder != null)
            {
                foreach (string k in RankOrder)
                {
                    if (string.IsNullOrWhiteSpace(k)) continue;
                    string lk = k.Trim().ToLowerInvariant();
                    if ((lk == "lol" || lk == "tft" || lk == "val") && !res.Contains(lk)) res.Add(lk);
                }
            }
            foreach (string d in defaults)
            {
                if (!res.Contains(d)) res.Add(d);
            }
            return res;
        }

        public List<GameOption> SortGames(List<GameOption> games)
        {
            List<GameOption> res = new List<GameOption>();
            if (games == null) return res;
            if (GameOrder != null && GameOrder.Count > 0)
            {
                foreach (string id in GameOrder)
                {
                    foreach (GameOption g in games)
                    {
                        if (string.Equals(g.Id, id, StringComparison.OrdinalIgnoreCase) && !res.Contains(g))
                        {
                            res.Add(g);
                            break;
                        }
                    }
                }
            }
            foreach (GameOption g in games)
            {
                if (!res.Contains(g)) res.Add(g);
            }
            return res;
        }
    }

    public class GameOption
    {
        public string Id { get; set; }
        public string Label { get; set; }
        public string ShortLabel { get; set; }
        public string LaunchProduct { get; set; }
        public string LaunchPatchline { get; set; }

        public GameOption(string id, string label, string shortLabel, string product, string patchline)
        {
            Id = id;
            Label = label;
            ShortLabel = shortLabel;
            LaunchProduct = product;
            LaunchPatchline = patchline;
        }

        public override string ToString()
        {
            return Label;
        }

        public static List<GameOption> GetAll()
        {
            return new List<GameOption>
            {
                new GameOption("none", "起動しない（Riot Client のみ）", "Client", "", ""),
                new GameOption("lol", "League of Legends", "LoL", "league_of_legends", "live"),
                new GameOption("tft", "Teamfight Tactics", "TFT", "teamfighttactics", "live"),
                new GameOption("valorant", "VALORANT", "VAL", "valorant", "live"),
                new GameOption("lor", "Legends of Runeterra", "LoR", "bacon", "live"),
                new GameOption("2xko", "2XKO", "2XKO", "lion", "live")
            };
        }

        public static GameOption FindById(string id)
        {
            List<GameOption> all = GetAll();
            foreach (GameOption opt in all)
            {
                if (string.Equals(opt.Id, id, StringComparison.OrdinalIgnoreCase))
                {
                    return opt;
                }
            }
            return all[0];
        }
    }
}
