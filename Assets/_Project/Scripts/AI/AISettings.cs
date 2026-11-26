using UnityEngine;

namespace Eldoria.AI
{
    /// <summary>
    /// How well the AI opponent plays. All three use the same rules, dice and Supply Cap as the player; only the quality of
    /// the decisions changes:
    ///  - <see cref="Easy"/>: no battle plan, a random army, and deliberate mistakes (loose positioning, sometimes shooting
    ///    a poor target, no target designation).
    ///  - <see cref="Normal"/>: a battle plan (a playbook) it builds its army for and follows, sound positioning (in range
    ///    of what it can hurt, in cover, not needlessly exposed) and sensible targets (the most damage, finishing units off).
    ///  - <see cref="Hard"/>: Normal, plus focus fire across the army (units that can hit the chosen target act first),
    ///    badly hurt units falling back to cover, more care about exposure, and switching playbook when the battle turns.
    /// </summary>
    public enum AIDifficulty
    {
        Easy,
        Normal,
        Hard
    }

    /// <summary>The AI difficulty chosen on the main menu, remembered between sessions. Normal by default.</summary>
    public static class AISettings
    {
        public const AIDifficulty DefaultDifficulty = AIDifficulty.Normal;
        private const string DifficultyKey = "Eldoria.AI.Difficulty";

        public static AIDifficulty Difficulty
        {
            get
            {
                int v = PlayerPrefs.GetInt(DifficultyKey, (int)DefaultDifficulty);
                return v >= (int)AIDifficulty.Easy && v <= (int)AIDifficulty.Hard ? (AIDifficulty)v : DefaultDifficulty;
            }
            set { PlayerPrefs.SetInt(DifficultyKey, (int)value); PlayerPrefs.Save(); }
        }

        /// <summary>The next difficulty (Easy → Normal → Hard → Easy), for the menu button.</summary>
        public static AIDifficulty Next(AIDifficulty d) => d == AIDifficulty.Hard ? AIDifficulty.Easy : d + 1;

        public static void ResetToDefaults()
        {
            PlayerPrefs.DeleteKey(DifficultyKey);
            PlayerPrefs.Save();
        }
    }

    /// <summary>
    /// The four building blocks of the AI's plans (<see cref="AIPlan"/>), also the army styles plans build for:
    ///  - <see cref="GunLine"/>: take firing positions in cover and make the enemy come; only advance to get targets in range.
    ///  - <see cref="CombinedPush"/>: advance as one mass behind its toughest unit; nobody runs ahead alone.
    ///  - <see cref="PinAndFlank"/>: most of the army holds the enemy's attention from the front while the fastest units
    ///    swing around a side.
    ///  - <see cref="HunterGroups"/>: small teams each go after a chosen enemy unit: anti-armor after vehicles,
    ///    anti-infantry after squads.
    /// <see cref="None"/>: no plan (Easy): every fighting unit simply pushes toward the nearest enemy.
    /// </summary>
    public enum AIPlaybook
    {
        None,
        GunLine,
        CombinedPush,
        PinAndFlank,
        HunterGroups
    }

    public static class AIPlaybooks
    {
        public static readonly AIPlaybook[] All = { AIPlaybook.GunLine, AIPlaybook.CombinedPush, AIPlaybook.PinAndFlank, AIPlaybook.HunterGroups };

        public static string Name(AIPlaybook p) => p switch
        {
            AIPlaybook.GunLine => "Gun Line",
            AIPlaybook.CombinedPush => "Combined Push",
            AIPlaybook.PinAndFlank => "Pin and Flank",
            AIPlaybook.HunterGroups => "Hunter Groups",
            _ => "no plan",
        };

        /// <summary>What the player sees in the log when the AI adopts a plan (a hint, not the details).</summary>
        public static string Announcement(AIPlaybook p) => p switch
        {
            AIPlaybook.GunLine => "The enemy digs in and forms a firing line.",
            AIPlaybook.CombinedPush => "The enemy masses for an advance.",
            AIPlaybook.PinAndFlank => "The enemy spreads out: watch your flanks.",
            AIPlaybook.HunterGroups => "The enemy splits into hunting parties.",
            _ => "",
        };
    }
}
