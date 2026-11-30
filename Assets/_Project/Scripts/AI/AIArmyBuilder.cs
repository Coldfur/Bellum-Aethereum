using System;
using System.Collections.Generic;
using System.Linq;
using Eldoria.Rules;
using Eldoria.Units;

namespace Eldoria.AI
{
    /// <summary>
    /// How the AI picks its army before a battle, for its plan (<see cref="AIPlans"/>: one per faction and difficulty).
    ///  - Easy plans: a random valid army (<see cref="ArmyRules.RandomArmy"/>).
    ///  - Normal and Hard plans: an army built for the plan's army style, under
    ///    the same rules as the player's (one Commander, only units it unlocks, the 1000 Supply Cap): units that suit the
    ///    plan score higher, it makes sure it has something that can hurt tanks and something that cuts down infantry, and
    ///    it avoids taking too many of one unit. A little randomness keeps armies from being identical every time.
    /// </summary>
    public static class AIArmyBuilder
    {
        /// <summary>The army for a plan: random for an Easy plan, built for the plan's army style otherwise.</summary>
        public static List<UnitTemplate> Build(IEnumerable<UnitTemplate> available, Faction faction, AIPlan plan, Random rng) =>
            plan == null || !plan.BuildsArmy ? ArmyRules.RandomArmy(available, rng) : Build(available, faction, plan.ArmyStyle, plan.Difficulty, rng);

        /// <summary>The army: random on Easy, built for the playbook otherwise.</summary>
        public static List<UnitTemplate> Build(IEnumerable<UnitTemplate> available, Faction faction, AIPlaybook playbook, AIDifficulty difficulty, Random rng)
        {
            if (difficulty == AIDifficulty.Easy || playbook == AIPlaybook.None) return ArmyRules.RandomArmy(available, rng);
            var pool = available.Where(u => u != null).Distinct().ToList();
            var profiles = pool.ToDictionary(u => u, u => UnitProfile.Of(u, faction));
            var army = new List<UnitTemplate>();
            var commanders = pool.Where(u => u.role == UnitRole.Commander).ToList();
            if (commanders.Count == 0) return army;
            army.Add(commanders.OrderByDescending(c => Fit(profiles[c], playbook) + rng.NextDouble() * 2.0).First());

            while (army.Count < ArmyRules.MaxRandomUnits)
            {
                var options = pool.Where(u => u.role != UnitRole.Commander && u.supplyCost > 0 && ArmyRules.WhyCannotAdd(army, u, faction) == null).ToList();
                if (options.Count == 0) break;
                bool hasAntiArmor = army.Any(u => profiles[u].IsAntiArmor || profiles[u].VsArmor >= 4f);
                bool hasAntiInfantry = army.Any(u => profiles[u].IsAntiInfantry);
                var pick = options.OrderByDescending(u =>
                {
                    var p = profiles[u];
                    double score = Fit(p, playbook);
                    if (!hasAntiArmor && (p.IsAntiArmor || p.VsArmor >= 4f)) score += 6;
                    if (!hasAntiInfantry && p.IsAntiInfantry) score += 5;
                    if (playbook == AIPlaybook.HunterGroups && p.IsAntiArmor) score += 1.5;
                    score -= 3.0 * army.Count(x => x == u);          // variety
                    if (IsTransport(u)) score -= 8.0;                 // it doesn't ferry troops yet, so a transport is just a weak gun
                    if (p.IsSupport) score -= 2.0 * army.Count(x => profiles[x].IsSupport);
                    return score + rng.NextDouble() * 2.5;
                }).First();
                army.Add(pick);
            }
            return army;
        }

        private static bool IsTransport(UnitTemplate u) =>
            u.Roster().Any(s => s != null && s.keywords.Any(k => k != null && k.displayName == "Transport"));

        /// <summary>How well a unit suits a playbook (roughly 0 to 10).</summary>
        public static double Fit(UnitProfile p, AIPlaybook playbook)
        {
            double firepower = Math.Min(4.0, Math.Max(p.VsInfantry, p.VsArmor) / 5.0);
            double tough = Math.Min(3.0, p.Durability / 30.0);
            switch (playbook)
            {
                case AIPlaybook.GunLine:
                    return firepower * 1.2 + (p.IsLongRange ? 3.0 : p.Range >= 20f ? 1.0 : -1.0) + tough * 0.8;
                case AIPlaybook.CombinedPush:
                    return firepower + tough * 1.6 + (p.IsVehicle ? 2.0 : 0.0);
                case AIPlaybook.PinAndFlank:
                    return firepower + (p.IsFast ? 3.0 : 0.0) + tough * 0.6 + (p.Range >= 20f ? 0.5 : 0.0);
                case AIPlaybook.HunterGroups:
                    return firepower * 1.3 + tough * 0.8 + (p.IsAntiArmor || p.IsAntiInfantry ? 1.5 : 0.0) + (p.Speed >= 15f ? 1.0 : 0.0);
                default:
                    return firepower + tough;
            }
        }
    }
}
