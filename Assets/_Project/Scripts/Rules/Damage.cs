using Eldoria.Units;

namespace Eldoria.Rules
{
    /// <summary>Damage dealt by a hit, with each step for display.</summary>
    public readonly struct DamageResult
    {
        /// <summary>The final damage calculation (before armor and crits).</summary>
        public readonly int FinalDamage;
        public readonly PenetrationOutcome Penetration;
        public readonly bool Crit;
        /// <summary>Damage taken off after penetration (keywords, e.g. a damage-reducing ability): how much the hit was reduced by.</summary>
        public readonly int Reduction;
        /// <summary>The damage after penetration and the reduction (not below 0).</summary>
        public readonly int AfterReduction;
        /// <summary>Extra damage from a crit: 100% of the damage after penetration and any reduction.</summary>
        public readonly int CritBonus;
        /// <summary>Damage the target actually takes.</summary>
        public readonly int Total;

        public DamageResult(int finalDamage, PenetrationOutcome penetration, bool crit, int critBonus, int reduction = 0)
        {
            FinalDamage = finalDamage;
            Penetration = penetration;
            Crit = crit;
            Reduction = System.Math.Max(0, reduction);
            AfterReduction = System.Math.Max(0, penetration.Damage - Reduction);
            CritBonus = critBonus;
            Total = AfterReduction + critBonus;
        }

        /// <summary>The damage left after a reduction (not below 0).</summary>
        public static int Reduce(int damage, int reduction) => System.Math.Max(0, damage - System.Math.Max(0, reduction));

        /// <summary>False when armor blocked the attack: the weapon's bonus effects don't apply.</summary>
        public bool BonusEffectsApply => Penetration.BonusEffectsApply;
    }

    /// <summary>
    /// Damage from a hit, in this order:
    ///   1. The final damage calculation.
    ///   2. Penetration vs armor (×1.5 / ×1 / ×0.5 / ×0, rounded down) — see <see cref="ArmorPenetration"/>.
    ///   3. Damage reduction (keywords) takes its amount off (not below 0).
    ///   4. A crit adds a bonus equal to 100% of the damage from step 3.
    /// </summary>
    public static class Damage
    {
        public static DamageResult Resolve(int finalDamage, int? penetration, int armorLevel, bool crit, int reduction = 0)
        {
            var pen = ArmorPenetration.Resolve(finalDamage, penetration, armorLevel);
            // A crit is a bonus effect: an attack the armor blocks (25% damage) doesn't get it.
            int critBonus = crit && pen.BonusEffectsApply ? DamageResult.Reduce(pen.Damage, reduction) : 0;
            return new DamageResult(finalDamage, pen, crit, critBonus, reduction);
        }

        public static DamageResult Resolve(int finalDamage, Weapon weapon, Soldier target, bool crit)
        {
            return Resolve(finalDamage, weapon.PenetrationValue, target.ArmorLevel, crit);
        }
    }
}
