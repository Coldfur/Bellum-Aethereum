using System.Collections.Generic;
using System.Linq;
using Eldoria.Rules;
using Eldoria.Units;
using UnityEngine;

namespace Eldoria.AI
{
    /// <summary>
    /// What a unit is good at, worked out from its data (for the AI's army building and battle plans): how much damage it
    /// can do in a turn against light infantry (Armor 1) and against tanks (Armor 4), its weapons' reach, its speed and
    /// how much punishment it can take.
    /// </summary>
    public readonly struct UnitProfile
    {
        /// <summary>Expected damage of a volley against Armor 1 targets.</summary>
        public readonly float VsInfantry;
        /// <summary>Expected damage of a volley against Armor 4 targets.</summary>
        public readonly float VsArmor;
        /// <summary>The longest weapon range in the unit (m).</summary>
        public readonly float Range;
        /// <summary>The leader's move (m).</summary>
        public readonly float Speed;
        /// <summary>Health × (1 + Armor ÷ 4), added up over the soldiers (as for Supply Cost).</summary>
        public readonly float Durability;
        /// <summary>A vehicle, robot or other big target (Mechanical or Large, or Armor 3+).</summary>
        public readonly bool IsVehicle;
        /// <summary>A single officer or caster who supports rather than leads the fighting.</summary>
        public readonly bool IsSupport;
        /// <summary>Most of its soldiers carry a melee weapon (usable in close range, where rifles can't fire).</summary>
        public readonly bool IsMelee;

        public UnitProfile(float vsInfantry, float vsArmor, float range, float speed, float durability, bool vehicle, bool support, bool melee = false)
        {
            VsInfantry = vsInfantry; VsArmor = vsArmor; Range = range; Speed = speed; Durability = durability;
            IsVehicle = vehicle; IsSupport = support; IsMelee = melee;
        }

        /// <summary>Its firepower is mostly for armor (it hurts tanks nearly as much as infantry, and meaningfully).</summary>
        public bool IsAntiArmor => VsArmor >= 2f && VsArmor >= VsInfantry * 0.6f;
        public bool IsAntiInfantry => VsInfantry >= 4f && !IsAntiArmor;
        public bool IsFast => Speed >= 20f;
        public bool IsLongRange => Range >= 30f;

        public static UnitProfile Of(UnitTemplate unit, Faction faction = null)
        {
            if (unit == null) return default;
            var roster = unit.Roster().Where(s => s != null).ToList();
            float inf = 0f, arm = 0f, range = 0f, durability = 0f;
            bool vehicle = false;
            int melee = 0;
            foreach (var s in roster)
            {
                var gear = s.equipment != null ? s.equipment.Where(e => e != null).ToList() : new List<Equipment>();
                int armor = Mathf.Max(0, s.armorLevel + gear.Sum(e => e.armorLevel));
                durability += (s.health + gear.Sum(e => e.health)) * (1f + armor * 0.25f);
                if (armor >= 3 || s.keywords.Any(k => k != null && (k.displayName == "Mechanical" || k.displayName == "Large"))) vehicle = true;
                if (s.weapons.Any(w => w != null && w.keywords.Any(k => k != null && k.displayName == "Melee"))) melee++;
                float bestInf = 0f, bestArm = 0f;
                foreach (var w in s.weapons.Concat(gear.SelectMany(e => e.weapons)).Where(w => w != null))
                {
                    var stats = WeaponStats.For(w, faction);
                    int acc = Mathf.Clamp(s.accuracy + gear.Sum(e => e.accuracy) + stats.AccuracyBonus, 0, 100);
                    float perShot = stats.BaseDamage * Mathf.Max(1, stats.Shots) * acc / 100f;
                    bestInf = Mathf.Max(bestInf, perShot * ArmorPenetration.Resolve(10, stats.PenetrationValue, 1).Multiplier);
                    bestArm = Mathf.Max(bestArm, perShot * ArmorPenetration.Resolve(10, stats.PenetrationValue, 4).Multiplier);
                    range = Mathf.Max(range, stats.Range > 0f ? stats.Range : 100f);
                }
                // Ability attacks (e.g. a Rocket Launcher) count too, as one shot by the soldier.
                foreach (var a in s.AllAbilities())
                {
                    var aw = a != null ? (a.attackWeapon != null ? a.attackWeapon : a.areaWeapon) : null;
                    if (aw == null) continue;
                    var stats = WeaponStats.For(aw, faction);
                    float dmg = stats.BaseDamage * Mathf.Max(1, stats.Shots) * Mathf.Clamp(s.accuracy, 0, 100) / 100f;
                    bestInf = Mathf.Max(bestInf, dmg * ArmorPenetration.Resolve(10, stats.PenetrationValue, 1).Multiplier);
                    bestArm = Mathf.Max(bestArm, dmg * ArmorPenetration.Resolve(10, stats.PenetrationValue, 4).Multiplier);
                    range = Mathf.Max(range, a.range);
                }
                inf += bestInf;
                arm += bestArm;
            }
            var leader = unit.leader;
            bool support = roster.Count == 1 && leader != null && leader.keywords.Any(k => k != null && k.displayName == "Officer");
            float speed = leader != null ? leader.movementRange : 0f;
            return new UnitProfile(inf, arm, range, speed, durability, vehicle, support, roster.Count > 0 && melee * 2 > roster.Count);
        }

        /// <summary>A unit on the battlefield, by what it was made from (cached per template).</summary>
        public static UnitProfile Of(Unit unit)
        {
            if (unit == null || unit.Template == null) return default;
            if (!Cache.TryGetValue(unit.Template, out var p))
            {
                p = Of(unit.Template, unit.Faction);
                Cache[unit.Template] = p;
            }
            return p;
        }

        private static readonly Dictionary<UnitTemplate, UnitProfile> Cache = new Dictionary<UnitTemplate, UnitProfile>();

        public static void ClearCache() => Cache.Clear();
    }
}
