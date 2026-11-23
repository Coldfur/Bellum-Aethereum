using Eldoria.Units;
using UnityEngine;

namespace Eldoria.Rules
{
    public enum PenetrationResult
    {
        /// <summary>Penetration is 2 or more below Armor Level: 25% damage (at least 1), no bonus effects.</summary>
        Blocked,
        /// <summary>Penetration is 1 below Armor Level: 50% damage.</summary>
        Reduced,
        /// <summary>Penetration equals Armor Level: 100% damage.</summary>
        Normal,
        /// <summary>Penetration is above Armor Level by any amount: 150% damage.</summary>
        Overpenetrating,
        /// <summary>The attack has no penetration value: 100% damage whatever the armor.</summary>
        IgnoresArmor
    }

    public readonly struct PenetrationOutcome
    {
        public readonly PenetrationResult Result;
        /// <summary>Multiplier applied to the final damage calculation (0.25, 0.5, 1 or 1.5).</summary>
        public readonly float Multiplier;
        /// <summary>Damage after the multiplier, rounded down (a blocked attack still does at least 1).</summary>
        public readonly int Damage;
        /// <summary>False when the attack is blocked: the weapon's bonus effects (e.g. keywords) don't apply.</summary>
        public readonly bool BonusEffectsApply;

        public PenetrationOutcome(PenetrationResult result, float multiplier, int damage, bool bonusEffectsApply)
        {
            Result = result;
            Multiplier = multiplier;
            Damage = damage;
            BonusEffectsApply = bonusEffectsApply;
        }
    }

    /// <summary>
    /// When attacking, the weapon's Penetration is compared with the target's Armor Level:
    ///   Penetration > Armor          → 150% of the final damage
    ///   Penetration = Armor          → 100%
    ///   Penetration = Armor − 1      → 50%
    ///   Penetration ≤ Armor − 2      → 25% (at least 1 damage), and the attack's bonus effects don't apply
    ///   No penetration value         → 100%, whatever the armor
    /// The multiplier is applied to the final damage calculation (the last step); fractions are rounded down.
    /// </summary>
    public static class ArmorPenetration
    {
        public static PenetrationResult Compare(int penetration, int armorLevel)
        {
            int diff = penetration - armorLevel;
            if (diff > 0) return PenetrationResult.Overpenetrating;
            if (diff == 0) return PenetrationResult.Normal;
            if (diff == -1) return PenetrationResult.Reduced;
            return PenetrationResult.Blocked;
        }

        public static float Multiplier(PenetrationResult result)
        {
            switch (result)
            {
                case PenetrationResult.Overpenetrating: return 1.5f;
                case PenetrationResult.Normal:
                case PenetrationResult.IgnoresArmor: return 1f;
                case PenetrationResult.Reduced: return 0.5f;
                default: return 0.25f;
            }
        }

        /// <summary>
        /// Applies penetration vs armor to an attack's final damage. <paramref name="penetration"/> null means the attack
        /// has no penetration value: it always does 100% damage, regardless of armor.
        /// </summary>
        public static PenetrationOutcome Resolve(int finalDamage, int? penetration, int armorLevel)
        {
            var result = penetration.HasValue ? Compare(penetration.Value, armorLevel) : PenetrationResult.IgnoresArmor;
            float multiplier = Multiplier(result);
            int damage = Mathf.FloorToInt(Mathf.Max(0, finalDamage) * multiplier);
            // Even a blocked attack does something: 25% of the damage, but never less than 1.
            if (result == PenetrationResult.Blocked && finalDamage > 0) damage = Mathf.Max(1, damage);
            return new PenetrationOutcome(result, multiplier, damage, result != PenetrationResult.Blocked);
        }

        /// <summary>Applies a weapon's Penetration (or lack of one) against a soldier's Armor Level to an attack's final damage.</summary>
        public static PenetrationOutcome Resolve(int finalDamage, Weapon weapon, Soldier target)
        {
            return Resolve(finalDamage, weapon.PenetrationValue, target.ArmorLevel);
        }
    }
}
