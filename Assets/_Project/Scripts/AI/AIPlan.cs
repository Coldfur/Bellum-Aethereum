using System.Collections.Generic;
using System.Linq;
using Eldoria.Units;

namespace Eldoria.AI
{
    /// <summary>A kind of unit a plan's rules pick out (see <see cref="UnitProfile"/>).</summary>
    public enum UnitKind
    {
        Any,
        /// <summary>Vehicles, robots and other big targets (Mechanical or Large, or Armor 3+).</summary>
        Vehicle,
        /// <summary>Leader moves 20 m or more.</summary>
        Fast,
        /// <summary>Weapons reaching 30 m or more.</summary>
        LongRange,
        /// <summary>Weapons reaching less than 20 m.</summary>
        ShortRange,
        /// <summary>Firepower mostly for armor.</summary>
        AntiArmor,
        /// <summary>Not a vehicle.</summary>
        Infantry,
        /// <summary>Most of its soldiers carry a melee weapon.</summary>
        Melee
    }

    /// <summary>What a plan's rule tells the units it picks to do.</summary>
    public enum PlanRole
    {
        /// <summary>Hold a firing position (once it has something in range; until then, close in without sprinting).</summary>
        Hold,
        /// <summary>Push toward the nearest enemy.</summary>
        Advance,
        /// <summary>Lead the push (one unit: the toughest picked), without sprinting.</summary>
        PushLead,
        /// <summary>Follow close behind the push's lead.</summary>
        Escort,
        /// <summary>Swing around the enemy's weaker side, then attack.</summary>
        Flank,
        /// <summary>Go after an enemy unit it matches well (anti-armor: vehicles; others: infantry).</summary>
        Hunt
    }

    /// <summary>"Give up to <see cref="Share"/> of the units of this kind (that aren't taken yet) this role."</summary>
    public readonly struct RoleRule
    {
        public readonly UnitKind Kind;
        public readonly PlanRole Role;
        public readonly float Share;
        public RoleRule(UnitKind kind, PlanRole role, float share = 1f) { Kind = kind; Role = role; Share = share; }
    }

    /// <summary>
    /// A bespoke battle plan: one per faction and difficulty (<see cref="AIPlans"/>). Its rules give each unit a role from
    /// what kind of unit it is (first matching rule wins; units no rule picks get <see cref="DefaultRole"/>), and its
    /// settings set how well it plays: how hard it presses, how much it values cover and fears exposure, whether it
    /// concentrates fire, uses Target Designation, pulls hurt units back and changes posture when the battle turns, how
    /// often it blunders, and what kind of army it builds (Normal and Hard; Easy fields a random army).
    /// </summary>
    public class AIPlan
    {
        public string Id;
        public string Name;
        /// <summary>The faction's display name (null: any faction without plans of its own).</summary>
        public string Faction;
        public AIDifficulty Difficulty;
        /// <summary>What the player sees in the log when the battle starts (a hint, not the details).</summary>
        public string Announcement;
        public string Summary;

        public List<RoleRule> Rules = new List<RoleRule>();
        public PlanRole DefaultRole = PlanRole.Advance;

        /// <summary>How strongly units are drawn toward their goal or the enemy (1 = normal).</summary>
        public float Aggression = 1f;
        /// <summary>How much a spot in cover is worth (per level of cover).</summary>
        public float CoverWeight = 10f;
        /// <summary>How much each enemy unit that could shoot a spot counts against it (0: it doesn't look).</summary>
        public float ExposureWeight = 1.2f;
        /// <summary>
        /// How much each enemy unit that could move and fire on a spot next turn counts against ending a move there without
        /// a shot this turn (0: it doesn't think ahead). Whoever ends a move in reach without firing gives the other side the
        /// first volley.
        /// </summary>
        public float EnvelopeWeight;
        /// <summary>Random nudge to move scores (an Easy plan doesn't always find the best spot).</summary>
        public float MoveNoise;
        /// <summary>Chance a unit hesitates and doesn't move this turn.</summary>
        public double DitherRate;
        /// <summary>Chance a unit just shoots whatever it can instead of the best target.</summary>
        public double MistakeRate;
        /// <summary>Picks targets by expected damage and finishing units off (otherwise: the one most of its soldiers can target).</summary>
        public bool SmartTargets = true;
        /// <summary>Looks for firing angles: spots where the enemies it can see aren't in cover from it count for more.</summary>
        public bool SeeksAngles;
        /// <summary>Chooses one enemy unit a turn for the whole army: units that can hit it act first and prefer it.</summary>
        public bool FocusFire;
        public bool UseDesignation = true;
        /// <summary>Changes posture when the battle turns: losing badly → hold; winning big → push.</summary>
        public bool Adapt;
        /// <summary>Units below this share of their health fall back into cover (0: never).</summary>
        public float FallbackBelow;
        public bool AllowSprint = true;
        public float FlankDistance = 18f;
        public int MaxHuntersPerTarget = 2;

        /// <summary>The kind of army it builds (Normal and Hard).</summary>
        public AIPlaybook ArmyStyle = AIPlaybook.CombinedPush;
        public bool BuildsArmy => Difficulty != AIDifficulty.Easy;

        public override string ToString() => $"{Name} ({Difficulty})";

        /// <summary>A copy to adjust (e.g. for testing a variation), with its own list of rules.</summary>
        public AIPlan Clone()
        {
            var copy = (AIPlan)MemberwiseClone();
            copy.Rules = new List<RoleRule>(Rules);
            return copy;
        }
    }

    /// <summary>
    /// The twelve plans: each faction at each difficulty has its own, built from the same parts (gun line, push, flank,
    /// hunters) to suit that faction's army. Easy plans are simple and flawed, Normal plans sound, Hard plans the sharpest.
    /// A faction without plans of its own uses the general ones.
    /// </summary>
    public static class AIPlans
    {
        public const string Isf = "International Space Force of Humanity";
        public const string Draconis = "Imperial Army of The Draconis Imperialis";
        public const string Rask = "Most Holy Army of The Rask Divine Collective";
        public const string Sphinxian = "Sphinxian Republic";

        private static AIPlan Easy(string id, string name, string faction, string announcement, string summary, params RoleRule[] rules) => new AIPlan
        {
            Id = id, Name = name, Faction = faction, Difficulty = AIDifficulty.Easy, Announcement = announcement, Summary = summary,
            Rules = rules.ToList(), Aggression = 1f, CoverWeight = 6f, ExposureWeight = 0f, MoveNoise = 8f, MistakeRate = 0.5, DitherRate = 0.2,
            SmartTargets = false, FocusFire = false, UseDesignation = false, Adapt = false, FallbackBelow = 0f,
        };

        private static AIPlan Normal(string id, string name, string faction, string announcement, string summary, params RoleRule[] rules) => new AIPlan
        {
            Id = id, Name = name, Faction = faction, Difficulty = AIDifficulty.Normal, Announcement = announcement, Summary = summary,
            // Competent but imperfect: rough positioning, an occasional poor target, and no thought for who gets the first volley.
            Rules = rules.ToList(), CoverWeight = 10f, ExposureWeight = 0.4f, EnvelopeWeight = 0f, MoveNoise = 3f, MistakeRate = 0.15,
            SmartTargets = true, UseDesignation = true,
        };

        private static AIPlan Hard(string id, string name, string faction, string announcement, string summary, params RoleRule[] rules) => new AIPlan
        {
            Id = id, Name = name, Faction = faction, Difficulty = AIDifficulty.Hard, Announcement = announcement, Summary = summary,
            Rules = rules.ToList(), CoverWeight = 10f, ExposureWeight = 0.6f, EnvelopeWeight = 2f, SmartTargets = true, FocusFire = true, UseDesignation = true,
            Adapt = true, FallbackBelow = 0f, SeeksAngles = true,
        };

        public static readonly List<AIPlan> All = Build();

        private static List<AIPlan> Build()
        {
            var plans = new List<AIPlan>();

            // ---- ISF: a modern combined-arms force with long-range fire support.
            var p = Easy("isf-easy", "Hold the Perimeter", Isf, "The enemy stays behind its lines.",
                "Every unit holds where it deployed and waits for targets to come into range.",
                new RoleRule(UnitKind.Any, PlanRole.Hold));
            p.Aggression = 0.6f; p.ArmyStyle = AIPlaybook.GunLine;
            plans.Add(p);
            p = Normal("isf-normal", "Fire and Maneuver", Isf, "The enemy sets up covering fire and moves up behind its armor.",
                "Long-range weapons hold firing positions; its toughest vehicle leads the infantry forward under their cover.",
                new RoleRule(UnitKind.LongRange, PlanRole.Hold), new RoleRule(UnitKind.Vehicle, PlanRole.PushLead),
                new RoleRule(UnitKind.Infantry, PlanRole.Escort));
            p.ArmyStyle = AIPlaybook.GunLine;
            plans.Add(p);
            p = Hard("isf-hard", "Overwatch and Strike", Isf, "The enemy establishes overwatch and prepares a strike.",
                "Half its long-range weapons keep overwatch; armor leads a strike group, anti-armor teams hunt vehicles, " +
                "and every unit concentrates on the target its spotters mark.",
                new RoleRule(UnitKind.LongRange, PlanRole.Hold, 0.5f), new RoleRule(UnitKind.Vehicle, PlanRole.PushLead),
                new RoleRule(UnitKind.AntiArmor, PlanRole.Hunt), new RoleRule(UnitKind.Any, PlanRole.Escort));
            p.ArmyStyle = AIPlaybook.GunLine;
            plans.Add(p);

            // ---- Draconis Imperialis: swarms of kobolds, elite Dragonborn and dragons.
            p = Easy("draconis-easy", "Kobold Tide", Draconis, "The enemy surges forward.",
                "Everything charges the nearest enemy, sprinting when it can.",
                new RoleRule(UnitKind.Any, PlanRole.Advance));
            p.CoverWeight = 4f; p.ArmyStyle = AIPlaybook.CombinedPush;
            plans.Add(p);
            p = Normal("draconis-normal", "Imperial Hunt", Draconis, "The enemy splits into hunting parties.",
                "Its fast units and anti-armor teams each hunt a chosen enemy; its armor leads the rest forward.",
                new RoleRule(UnitKind.Fast, PlanRole.Hunt), new RoleRule(UnitKind.AntiArmor, PlanRole.Hunt),
                new RoleRule(UnitKind.Melee, PlanRole.Advance),
                new RoleRule(UnitKind.Vehicle, PlanRole.PushLead), new RoleRule(UnitKind.Any, PlanRole.Escort));
            p.ArmyStyle = AIPlaybook.HunterGroups;
            plans.Add(p);
            p = Hard("draconis-hard", "Wings of the Empire", Draconis, "The enemy pins your front: watch your flanks.",
                "Half its fast units swing around your weaker side and the rest hunt chosen prey; the blades of its Dragonborn " +
                "charge, its armor leads the remainder, and the whole army focuses its fire.",
                new RoleRule(UnitKind.Fast, PlanRole.Flank, 0.5f), new RoleRule(UnitKind.Fast, PlanRole.Hunt),
                new RoleRule(UnitKind.Melee, PlanRole.Advance), new RoleRule(UnitKind.AntiArmor, PlanRole.Hunt),
                new RoleRule(UnitKind.Vehicle, PlanRole.PushLead), new RoleRule(UnitKind.Any, PlanRole.Escort));
            p.ArmyStyle = AIPlaybook.PinAndFlank;
            plans.Add(p);

            // ---- Rask Divine Collective: weak swarm infantry, powerful robots.
            p = Easy("rask-easy", "Robot Rampage", Rask, "The enemy's machines lumber forward.",
                "The robots advance on their own; the infantry hangs back.",
                new RoleRule(UnitKind.Vehicle, PlanRole.Advance), new RoleRule(UnitKind.Any, PlanRole.Hold));
            p.ArmyStyle = AIPlaybook.CombinedPush;
            plans.Add(p);
            p = Normal("rask-normal", "Iron Wall", Rask, "The enemy advances behind a wall of iron.",
                "Its toughest robot leads and every other unit advances close behind it.",
                new RoleRule(UnitKind.Vehicle, PlanRole.PushLead), new RoleRule(UnitKind.Any, PlanRole.Escort));
            p.ArmyStyle = AIPlaybook.CombinedPush;
            plans.Add(p);
            p = Hard("rask-hard", "Hammer and Anvil", Rask, "The enemy forms an anvil, and readies the hammer.",
                "The robots push as a hammer with the riders swinging round a flank, driving you onto infantry " +
                "holding a firing line; it concentrates its fire.",
                new RoleRule(UnitKind.Vehicle, PlanRole.PushLead), new RoleRule(UnitKind.Vehicle, PlanRole.Escort),
                new RoleRule(UnitKind.Fast, PlanRole.Flank), new RoleRule(UnitKind.Any, PlanRole.Hold));
            p.ArmyStyle = AIPlaybook.CombinedPush;
            plans.Add(p);

            // ---- Sphinxian Republic: psionics at close quarters, gauss rifles at range.
            p = Easy("sphinxian-easy", "Scattered Cohorts", Sphinxian, "The enemy's cohorts spread out.",
                "Every cohort goes after a different enemy on its own.",
                new RoleRule(UnitKind.Any, PlanRole.Hunt));
            p.MaxHuntersPerTarget = 1; p.ArmyStyle = AIPlaybook.HunterGroups;
            plans.Add(p);
            p = Normal("sphinxian-normal", "Measured Advance", Sphinxian, "The enemy advances in measured ranks.",
                "Its toughest cohort leads and the others advance close behind; short-ranged psionics stay with the lead.",
                new RoleRule(UnitKind.Any, PlanRole.PushLead), new RoleRule(UnitKind.Any, PlanRole.Escort));
            p.ArmyStyle = AIPlaybook.CombinedPush;
            plans.Add(p);
            p = Hard("sphinxian-hard", "Psionic Vanguard", Sphinxian, "The enemy's cohorts advance as one, psionics at their heart.",
                "Its toughest cohort leads a tight advance with the short-ranged psionics in the middle of it, so they arrive in reach " +
                "together; it concentrates its fire and presses when ahead.",
                new RoleRule(UnitKind.LongRange, PlanRole.PushLead), new RoleRule(UnitKind.Any, PlanRole.PushLead),
                new RoleRule(UnitKind.ShortRange, PlanRole.Escort), new RoleRule(UnitKind.Any, PlanRole.Escort));
            p.ArmyStyle = AIPlaybook.HunterGroups;
            plans.Add(p);

            // ---- Any other faction.
            p = Easy("general-easy", "Charge", null, "The enemy charges.", "Everything advances on the nearest enemy.",
                new RoleRule(UnitKind.Any, PlanRole.Advance));
            plans.Add(p);
            p = Normal("general-normal", "Combined Push", null, "The enemy masses for an advance.",
                "Its toughest unit leads and the rest follow close behind.",
                new RoleRule(UnitKind.Any, PlanRole.PushLead), new RoleRule(UnitKind.Any, PlanRole.Escort));
            plans.Add(p);
            p = Hard("general-hard", "Spearhead", null, "The enemy forms a spearhead.",
                "Long-range units hold; its toughest unit leads the rest, anti-armor hunts vehicles, and it focuses fire.",
                new RoleRule(UnitKind.LongRange, PlanRole.Hold, 0.5f), new RoleRule(UnitKind.Any, PlanRole.PushLead),
                new RoleRule(UnitKind.AntiArmor, PlanRole.Hunt), new RoleRule(UnitKind.Any, PlanRole.Escort));
            plans.Add(p);
            return plans;
        }

        /// <summary>The plan for a faction at a difficulty (the general one if the faction has none).</summary>
        public static AIPlan For(Faction faction, AIDifficulty difficulty) => For(faction != null ? faction.displayName : null, difficulty);

        public static AIPlan For(string faction, AIDifficulty difficulty) =>
            All.FirstOrDefault(p => p.Faction != null && p.Faction == faction && p.Difficulty == difficulty)
            ?? All.First(p => p.Faction == null && p.Difficulty == difficulty);

        public static AIPlan ById(string id) => All.FirstOrDefault(p => p.Id == id);
    }
}
