using UnityEngine;

namespace Eldoria.Gameplay
{
    public enum MatchResult { None, Win, Loss, Draw }

    /// <summary>
    /// This player's multiplayer record (wins, losses and draws), kept on this computer only (PlayerPrefs) and shown only to
    /// them, on the Multiplayer menu. Each multiplayer battle counts once:
    ///  - Won, lost or drawn as the rules decide (conceding is a loss).
    ///  - Leaving a battle before it's decided is a loss, and so is closing the game during one (counted the next time the
    ///    game starts). The other player leaving is a win.
    ///  - A connection that drops (neither player chose to leave) isn't counted.
    /// Not kept in batch mode (the automated tests), so test games never touch a player's record.
    /// </summary>
    public static class MultiplayerRecord
    {
        private const string WinsKey = "Eldoria.MP.Wins";
        private const string LossesKey = "Eldoria.MP.Losses";
        private const string DrawsKey = "Eldoria.MP.Draws";
        /// <summary>Set while a battle is undecided, so one cut short by closing the game still counts.</summary>
        private const string PendingKey = "Eldoria.MP.BattleInProgress";

        /// <summary>False in batch mode (tests); tests can switch it on.</summary>
        public static bool Enabled { get; set; } = !Application.isBatchMode;

        public static int Wins => PlayerPrefs.GetInt(WinsKey, 0);
        public static int Losses => PlayerPrefs.GetInt(LossesKey, 0);
        public static int Draws => PlayerPrefs.GetInt(DrawsKey, 0);
        public static int Played => Wins + Losses + Draws;

        /// <summary>A multiplayer battle is under way and not yet counted.</summary>
        public static bool InBattle => PlayerPrefs.GetInt(PendingKey, 0) == 1;

        /// <summary>Wins as a share of decided battles (wins and losses; draws left out), 0–1; null before any.</summary>
        public static float? WinRatio => Wins + Losses == 0 ? (float?)null : Wins / (float)(Wins + Losses);

        /// <summary>"5 wins, 3 losses, 1 draw (62% won)", or that there's no record yet.</summary>
        public static string Summary()
        {
            if (Played == 0) return "No multiplayer battles played yet.";
            string s = $"{Wins} {(Wins == 1 ? "win" : "wins")}, {Losses} {(Losses == 1 ? "loss" : "losses")}";
            if (Draws > 0) s += $", {Draws} {(Draws == 1 ? "draw" : "draws")}";
            var ratio = WinRatio;
            if (ratio.HasValue) s += $" ({Mathf.RoundToInt(ratio.Value * 100f)}% won)";
            return s;
        }

        /// <summary>A multiplayer battle starts (it counts as a loss if the game closes before it's decided).</summary>
        public static void BattleStarted()
        {
            if (!Enabled) return;
            PlayerPrefs.SetInt(PendingKey, 1);
            PlayerPrefs.Save();
        }

        /// <summary>The battle under way ends with <paramref name="result"/> (None: not counted). Only the first result counts.</summary>
        public static void Finish(MatchResult result)
        {
            if (!Enabled || !InBattle) return;
            PlayerPrefs.SetInt(PendingKey, 0);
            string key = result == MatchResult.Win ? WinsKey : result == MatchResult.Loss ? LossesKey : result == MatchResult.Draw ? DrawsKey : null;
            if (key != null) PlayerPrefs.SetInt(key, PlayerPrefs.GetInt(key, 0) + 1);
            PlayerPrefs.Save();
        }

        /// <summary>Clears the record (tests).</summary>
        public static void ResetAll()
        {
            PlayerPrefs.DeleteKey(WinsKey);
            PlayerPrefs.DeleteKey(LossesKey);
            PlayerPrefs.DeleteKey(DrawsKey);
            PlayerPrefs.DeleteKey(PendingKey);
            PlayerPrefs.Save();
        }

        /// <summary>The game was closed during a multiplayer battle last time: that battle is a loss.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void CountBattleCutShort()
        {
            if (InBattle) Finish(MatchResult.Loss);
        }
    }
}
