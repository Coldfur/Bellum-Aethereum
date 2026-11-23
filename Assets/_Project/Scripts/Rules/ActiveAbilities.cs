using System.Collections.Generic;
using System.Linq;
using Eldoria.Units;
using UnityEngine;

namespace Eldoria.Rules
{
    /// <summary>What happened when an active ability was used.</summary>
    public class AbilityResult
    {
        public bool Used;
        public string Reason;
        public readonly List<string> Log = new List<string>();
        /// <summary>For area and unit attacks: everyone hit, and the damage each took (0 if armor or keywords stopped it).</summary>
        public readonly List<(Soldier soldier, int damage)> AreaHits = new List<(Soldier soldier, int damage)>();
        /// <summary>For area attacks: soldiers within the radius whom terrain shielded from the blast.</summary>
        public readonly List<Soldier> Shielded = new List<Soldier>();
        /// <summary>For area attacks: where it landed.</summary>
        public Vector3? Point;
        /// <summary>For aimed attacks (e.g. a rocket): the soldier shot at, and each shot's result.</summary>
        public Soldier Target;
        /// <summary>For unit attacks (e.g. Firestorm): the unit attacked.</summary>
        public Unit TargetUnit;
        public readonly List<AttackResult> Attacks = new List<AttackResult>();
    }

    /// <summary>
    /// Whether an explosion at a spot reaches a soldier. Under normal circumstances it can't go through object terrain or
    /// structure terrain (see <see cref="Terrain.ShotGeometry.BlastReaches"/>). Replaceable (tests, special rules).
    /// </summary>
    public static class BlastCheck
    {
        public static System.Func<Vector3, Soldier, bool> Reaches = Terrain.ShotGeometry.BlastReaches;
    }

    /// <summary>
    /// Using active abilities: the user picks a target soldier, unit, or spot on the ground within range (horizontal; for a
    /// unit, its closest soldier). A target soldier must be the right side (e.g. friendly) and have any required keyword
    /// (e.g. Biological). Each soldier can use each ability a limited number of times per turn (once by default); some
    /// abilities can also only be used a number of times per battle by each unit (e.g. Frag Grenade: once).
    /// When several soldiers of a unit have the same ability, the unit uses it once, through <see cref="UserFor"/>.
    /// </summary>
    public static class ActiveAbilities
    {
        private const float Epsilon = 0.01f;

        /// <summary>Raised after an ability has been used successfully (user, ability, result), for sound and effects.</summary>
        public static event System.Action<Soldier, Ability, AbilityResult> AbilityUsed;

        /// <summary>
        /// Which soldier uses an ability on the unit's behalf: the unit leader if they have it and can use it right now,
        /// otherwise the first living soldier who has it and can (e.g. one who isn't in close range, for a Frag Grenade);
        /// if nobody can, the leader or first soldier who has it (so the reason can be shown). Null if nobody has it.
        /// Ranges are measured from this soldier.
        /// </summary>
        public static Soldier UserFor(Unit unit, Ability ability)
        {
            if (unit == null || ability == null) return null;
            var leader = unit.Leader;
            var holders = unit.LivingSoldiers.Where(s => s.Abilities.Contains(ability)).ToList();
            if (leader != null && holders.Contains(leader)) holders.Insert(0, leader);
            var able = holders.FirstOrDefault(s => WhyCannotCast(s, ability) == null);
            return able ?? holders.FirstOrDefault();
        }

        /// <summary>
        /// Every active ability the unit's soldiers have, once each (duplicates condensed), with the soldier who would use it.
        /// </summary>
        public static List<(Soldier user, Ability ability)> UnitAbilities(Unit unit)
        {
            var list = new List<(Soldier, Ability)>();
            if (unit == null) return list;
            foreach (var s in unit.LivingSoldiers)
            foreach (var a in s.Abilities)
                if (a != null && a.IsActive && !list.Any(e => e.Item2 == a))
                    list.Add((UserFor(unit, a), a));
            return list;
        }

        /// <summary>
        /// Null if the soldier can use the ability at all right now (whatever the target); otherwise why not.
        /// Spells can't be cast by a soldier whose unit sprinted this turn.
        /// </summary>
        public static string WhyCannotCast(Soldier user, Ability ability)
        {
            if (user == null || !user.IsAlive) return "The user can't act";
            if (ability == null || !ability.IsActive) return "Not an active ability";
            if (!user.Abilities.Contains(ability)) return $"{user.name} doesn't have {ability.displayName}";
            if (user.TimesUsedThisTurn(ability) >= ability.usesPerTurn) return $"{ability.displayName} has already been used this turn";
            if (user.Unit != null && user.Unit.UsesLeftThisBattle(ability) <= 0)
                return $"{ability.displayName} has already been used this battle";
            if (ability.IsSpell && user.Unit != null && user.Unit.SprintedThisTurn)
                return $"{ability.displayName} is a Spell and can't be cast after sprinting";
            // Abilities that use a weapon (e.g. Frag Grenade) follow the close range rule; magic and others don't.
            if (ability.areaWeapon != null && WeaponUse.WhyCannotUse(user, ability.areaWeapon) is string why)
                return $"{user.name} can't use {ability.displayName}: {why}";
            // Weapon rules (close range, Deployed, Manual Load) apply to weapon abilities, not to spells (magic).
            if (ability.attackWeapon != null && !ability.IsSpell && WeaponUse.WhyCannotUse(user, user.AbilityWeapon(ability.attackWeapon)) is string why2)
                return $"{user.name} can't use {ability.displayName}: {why2}";
            return null;
        }

        /// <summary>Null if the ability can be used on this target; otherwise why not.</summary>
        /// <param name="targetPoint">For abilities aimed at the ground (e.g. Frag Grenade): the chosen spot.</param>
        public static string WhyCannotUse(Soldier user, Ability ability, Soldier targetSoldier = null, Unit targetUnit = null,
            Vector3? targetPoint = null)
        {
            string cannotCast = WhyCannotCast(user, ability);
            if (cannotCast != null) return cannotCast;
            if (ability.transport != TransportAction.None) return WhyCannotTransport(user, ability, targetUnit ?? targetSoldier?.Unit);
            if (ability.IsSelfDetonation) return null;   // no target: it goes off where the user stands

            if (ability.targets == AbilityTarget.Point)
            {
                // No line of sight needed: grenades are lobbed over walls.
                if (!targetPoint.HasValue) return "Choose a spot on the ground";
                if (!MovementRules.IsInsideBattlefield(targetPoint.Value, 0f)) return "Outside the battlefield";
                if (Measure.ToPoint(user, targetPoint.Value) > ability.range + Epsilon) return $"Out of range ({ability.range:0} m)";
                return null;
            }

            if (ability.targets == AbilityTarget.Soldier)
            {
                if (targetSoldier == null) return "Choose a soldier";
                if (!targetSoldier.IsAlive) return $"{targetSoldier.name} is down";
                if (!SideOk(ability, user, targetSoldier)) return $"{targetSoldier.name} isn't a valid target";
                if (ability.IsAimedAttack)
                {
                    // As for shooting: the weapon's range, line of sight, not in full cover, and keywords must allow it.
                    var weapon = user.AbilityWeapon(ability.attackWeapon);
                    if (!Attack.InRange(user, weapon, targetSoldier)) return $"Out of range ({weapon.Range:0} m)";
                    if (!Attack.CanTarget(user, weapon, targetSoldier)) return $"Can't target {targetSoldier.name}: out of sight or in full cover";
                    if (KeywordRules.Evaluate(user, weapon, targetSoldier).NoEffect) return $"{weapon.Name} would have no effect on {targetSoldier.name}";
                    return null;
                }
                if (!ability.unlimitedRange && Measure.Between(user, targetSoldier) > ability.range + Epsilon) return $"Out of range ({ability.range:0} m)";
                if (ability.targetMustHave != null && !targetSoldier.HasKeyword(ability.targetMustHave.displayName))
                    return $"Target must be {ability.targetMustHave.displayName}";
                // A purely healing ability (e.g. Divine Healing) would do nothing to a soldier at full health.
                if (IsHealOnly(ability) && targetSoldier.Health >= targetSoldier.MaxHealth)
                    return $"{targetSoldier.name} is already at full health";
                return null;
            }

            if (targetUnit == null || targetUnit.IsDestroyed) return "Choose a unit";
            var living = targetUnit.LivingSoldiers.ToList();
            if (!SideOk(ability, user, living[0])) return $"{targetUnit.DisplayName} isn't a valid target";
            if (targetUnit == user.Unit && !ability.includeSelf) return "Can't target its own unit";
            if (!ability.unlimitedRange && living.Min(s => Measure.Between(user, s)) > ability.range + Epsilon) return $"Out of range ({ability.range:0} m)";
            if (ability.needsLineOfSight && !living.Any(s => LineOfSight.CanSee(user, s)))
                return $"{user.name} can't see {targetUnit.DisplayName}";
            if (ability.IsUnitAttack && ability.targetMustHave != null && !living.Any(s => s.HasKeyword(ability.targetMustHave.displayName)))
                return $"{targetUnit.DisplayName} has no {ability.targetMustHave.displayName} soldiers";
            if (ability.IsWarp)
            {
                if (targetUnit.IsEmbarked) return $"{targetUnit.DisplayName} is aboard a transport";
                if (targetUnit.Passenger != null) return $"{targetUnit.DisplayName} is carrying a unit";
                if (!targetPoint.HasValue) return WarpChooseSpot;
                WarpPlacements(targetUnit, targetPoint.Value, out var whyNot);
                return whyNot;
            }
            return null;
        }

        /// <summary>What <see cref="WhyCannotUse"/> says for a warp given a valid unit but no spot yet.</summary>
        public const string WarpChooseSpot = "Choose a spot to move it to";

        /// <summary>
        /// Where each living soldier of a unit would stand if warped to a spot: the whole unit shifted so its leader stands on
        /// the spot, keeping its formation, each soldier on the ground (or whatever it can stand on) there. Null, with a
        /// reason, if any soldier would have nowhere to stand, be outside the battlefield or overlap another soldier.
        /// </summary>
        public static Dictionary<Soldier, Vector3> WarpPlacements(Unit unit, Vector3 point, out string reason)
        {
            reason = null;
            var living = unit.LivingSoldiers.ToList();
            var anchor = unit.Leader != null && unit.Leader.IsAlive ? unit.Leader : living.FirstOrDefault();
            if (anchor == null) { reason = "Choose a unit"; return null; }
            var shift = point - anchor.Position;
            shift.y = 0f;
            var measurer = Terrain.BattlefieldNavigation.Measurer ?? StraightLineMeasurer.Instance;
            // Everyone else stays put; the warped soldiers are checked against them and each other.
            var positions = Object.FindObjectsByType<Soldier>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(s => s.IsAlive && s.Unit != unit && (s.Unit == null || !s.Unit.IsEmbarked))
                .ToDictionary(s => s, s => s.Position);
            var placed = new Dictionary<Soldier, Vector3>();
            foreach (var s in living.OrderBy(s => s == anchor ? 0 : 1))
            {
                var want = s.Position + shift;
                // Off the edge of the map first, so the player is told that rather than "nothing to stand on".
                if (!MovementRules.IsInsideBattlefield(want, s.Radius)) { reason = "Not a valid location: outside the battlefield"; return null; }
                if (!measurer.TryGetStandPoint(want, s.Radius, s.Height, out var stand, out var why))
                { reason = $"Not a valid location: {s.name} {why?.ToLowerInvariant() ?? "has nowhere to stand"}"; return null; }
                if (!MovementRules.IsInsideBattlefield(stand, s.Radius)) { reason = "Not a valid location: outside the battlefield"; return null; }
                if (!MovementRules.IsSpaceFree(s, stand, positions)) { reason = "Not a valid location: the space is occupied"; return null; }
                positions[s] = stand;
                placed[s] = stand;
            }
            return placed;
        }

        /// <summary>The keyword that makes a soldier a transport (it gives Embark and Disembark).</summary>
        public const string TransportKeyword = "Transport";

        /// <summary>Every soldier of a unit boarding a transport must have this keyword.</summary>
        public const string PassengerKeyword = "Biological";

        /// <summary>
        /// Embark: a friendly unit (not this one, not aboard another transport, not carrying one) whose soldiers are all
        /// Biological, however many there are, and whose closest soldier is within the ability's range of the transport's
        /// hull (edge to edge). A transport's capacity is one such unit. Disembark: there's a unit aboard.
        /// </summary>
        private static string WhyCannotTransport(Soldier user, Ability ability, Unit target)
        {
            var transport = user.Unit;
            if (transport == null) return "No transport";
            if (ability.transport == TransportAction.Disembark)
                return transport.Passenger == null || transport.Passenger.IsDestroyed ? $"Nobody is aboard {transport.DisplayName}" : null;

            if (transport.Passenger != null) return $"{transport.DisplayName} is already carrying {transport.Passenger.DisplayName}";
            if (target == null || target.IsDestroyed) return "Choose a unit";
            if (target == transport) return $"{transport.DisplayName} can't board itself";
            if (target.Side != transport.Side) return $"{target.DisplayName} isn't a friendly unit";
            if (target.IsEmbarked) return $"{target.DisplayName} is already aboard a transport";
            if (target.Passenger != null) return $"{target.DisplayName} is carrying a unit";
            var notBiological = target.LivingSoldiers.FirstOrDefault(s => !s.HasKeyword(PassengerKeyword));
            if (notBiological != null) return $"{notBiological.name} can't board a transport (only {PassengerKeyword} soldiers can)";
            float gap = target.LivingSoldiers.Min(s => Measure.Between(user, s) - user.Radius - s.Radius);
            if (gap > ability.range + Epsilon) return $"Out of range: {target.DisplayName} must be within {ability.range:0.#} m of {transport.DisplayName}";
            return null;
        }

        /// <summary>The ability's only effect is restoring health.</summary>
        public static bool IsHealOnly(Ability ability) => ability != null && ability.heal > 0 && ability.grantsKeyword == null;

        private static bool SideOk(Ability ability, Soldier user, Soldier target)
        {
            if (target == user) return ability.includeSelf;
            bool sameSide = user.Unit != null && target.Unit != null && user.Unit.Side == target.Unit.Side;
            return ability.affects == AuraAffects.Everyone
                   || (ability.affects == AuraAffects.Allies && sameSide)
                   || (ability.affects == AuraAffects.Enemies && !sameSide);
        }

        /// <summary>Uses the ability on a target soldier, unit, or spot on the ground.</summary>
        public static AbilityResult Use(Soldier user, Ability ability, Soldier targetSoldier = null, Unit targetUnit = null,
            Vector3? targetPoint = null)
        {
            var result = new AbilityResult { Reason = WhyCannotUse(user, ability, targetSoldier, targetUnit, targetPoint) };
            if (result.Reason != null) return result;

            if (ability.transport == TransportAction.Embark)
            {
                var unit = targetUnit ?? targetSoldier.Unit;
                user.Unit.Embark(unit);
                result.TargetUnit = unit;
                result.Log.Add($"{unit.DisplayName} boards {user.Unit.DisplayName}.");
                Terrain.NearbyKeywords.RefreshAll();
            }
            else if (ability.transport == TransportAction.Disembark)
            {
                var unit = user.Unit.Disembark();
                result.TargetUnit = unit;
                result.Log.Add($"{unit.DisplayName} gets out of {user.Unit.DisplayName}.");
                Terrain.NearbyKeywords.RefreshAll();
            }
            else if (ability.IsSelfDetonation)
            {
                // The blast first (the user is the attacker), then the user dies; it won't explode again on death.
                var at = user.Position;
                result.Point = at;
                result.Log.Add($"{user.name} detonates the {ability.displayName}!");
                var blast = AreaAttacks.Resolve(user, ability.areaWeapon, at, ability.areaRadius, exclude: user);
                result.Log.AddRange(blast.Log);
                result.AreaHits.AddRange(blast.Hits);
                result.Shielded.AddRange(blast.Shielded);
                user.Detonate();
                result.Log.Add($"{user.name} is gone.");
                KeywordTriggers.RaiseExploded(user, blast);
            }
            else if (ability.targets == AbilityTarget.Point)
            {
                result.Point = targetPoint;
                if (ability.IsAreaAttack) AreaAttack(user, ability, targetPoint.Value, result);
            }
            else if (ability.IsAimedAttack)
            {
                AimedAttack(user, ability, targetSoldier, result);
                KeywordRules.SpendAfterAttack(user.Unit);   // e.g. Psionically Guided: spent on this attack
            }
            else if (ability.IsUnitAttack)
            {
                UnitAttack(user, ability, targetUnit, result);
                KeywordRules.SpendAfterAttack(user.Unit);
                // A unit attack can also leave a status on those it hit and who survived (e.g. Psionic Disruption).
                if (ability.grantsKeyword != null)
                    foreach (var s in targetUnit.LivingSoldiers)
                    {
                        if (ability.targetMustHave != null && !s.HasKeyword(ability.targetMustHave.displayName)) continue;
                        s.GainKeyword(ability.grantsKeyword, ability.grantUntilNextTurn ? Turns.NextTurnOf(user) : 0);
                        result.Log.Add($"{user.name}'s {ability.displayName}: {s.name} gains {ability.grantsKeyword.displayName}.");
                    }
            }
            else if (ability.IsWarp)
            {
                var placements = WarpPlacements(targetUnit, targetPoint.Value, out _);
                foreach (var kv in placements)
                {
                    kv.Key.WalkingTo = null;
                    kv.Key.transform.position = kv.Value;
                }
                result.TargetUnit = targetUnit;
                result.Point = targetPoint;
                result.Log.Add($"{user.name}'s {ability.displayName} moves {targetUnit.DisplayName} to the chosen spot.");
                Terrain.NearbyKeywords.RefreshAll();
            }
            else
            {
                var affected = ability.targets == AbilityTarget.Soldier
                    ? new List<Soldier> { targetSoldier }
                    : targetUnit.LivingSoldiers.ToList();
                foreach (var s in affected)
                {
                    if (ability.targetMustHave != null && !s.HasKeyword(ability.targetMustHave.displayName)) continue;
                    if (ability.heal > 0)
                    {
                        int restored = s.Heal(ability.heal);
                        result.Log.Add($"{user.name}'s {ability.displayName}: {s.name} restores {restored} health ({s.Health}/{s.MaxHealth}).");
                    }
                    if (ability.temporaryHealth > 0)
                    {
                        int temp = s.GainTemporaryHealth(ability.temporaryHealth, ability.temporaryHealthUntilNextTurn ? Turns.NextTurnOf(user) : 0);
                        result.Log.Add($"{user.name}'s {ability.displayName}: {s.name} has {temp} temporary health ({s.Health}/{s.MaxHealth} +{temp}).");
                    }
                    if (ability.grantsKeyword != null)
                    {
                        s.GainKeyword(ability.grantsKeyword, ability.grantUntilNextTurn ? Turns.NextTurnOf(user) : 0);   // the caster's next turn
                        result.Log.Add($"{user.name}'s {ability.displayName}: {s.name} gains {ability.grantsKeyword.displayName}.");
                    }
                }
            }

            user.RecordAbilityUse(ability);
            if (user.Unit != null) user.Unit.RecordBattleUse(ability);
            result.Used = true;
            AbilityUsed?.Invoke(user, ability, result);
            return result;
        }

        /// <summary>
        /// An aimed attack (e.g. the Rocket Launcher): the user shoots the target with the ability's weapon, once per point of
        /// its Shots, through the shooting steps - "when targeted" triggers, keywords, damage, penetration, accuracy and the
        /// hit roll (with the sprint penalty if the unit sprinted), crit, damage, "when damaged" triggers. Anyone killed is
        /// removed when it's over. The weapon then counts as fired this turn (Manual Load).
        /// </summary>
        private static void AimedAttack(Soldier user, Ability ability, Soldier target, AbilityResult result)
        {
            var weapon = user.AbilityWeapon(ability.attackWeapon);
            bool sprinted = user.Unit != null && user.Unit.SprintedThisTurn;
            result.Target = target;
            Casualties.BeginVolley();
            try
            {
                result.Log.AddRange(KeywordTriggers.Fire(TriggerEvent.Targeted, target, user));
                for (int shot = 0; shot < weapon.Shots && target.IsAlive; shot++)
                {
                    var a = Attack.Resolve(user, weapon, target, sprinted, Core.GameRandom.Shared);
                    result.Attacks.Add(a);
                    if (a.NotTargetable) { result.Log.Add($"{user.name}'s {weapon.Name}: can't target {target.name} ({a.NotTargetableReason})."); break; }
                    if (a.NoEffect) { result.Log.Add($"{user.name}'s {weapon.Name} → {target.name}: no effect."); break; }
                    string chance = a.Accuracy.CritChance > 0 ? $"{a.Accuracy.HitChance}% (+{a.Accuracy.CritChance}% crit)" : $"{a.Accuracy.HitChance}%";
                    result.Log.Add(a.Hit
                        ? $"{user.name}'s {weapon.Name} → {target.name}: {(a.Crit ? "CRIT" : "hit")} at {chance} for {a.DamageDealt}."
                        : $"{user.name}'s {weapon.Name} → {target.name}: miss at {chance}.");
                    if (a.DamageDealt > 0) result.Log.AddRange(KeywordTriggers.Fire(TriggerEvent.Damaged, target, user));
                    if (a.Hit && !target.IsAlive) result.Log.Add($"{target.name} is down.");
                }
            }
            finally
            {
                var removed = Casualties.EndVolley();
                if (removed.Count > 0)
                    result.Log.Add("Removed from the battlefield: " + string.Join(", ", removed.Where(r => r != null).Select(r => r.name)) + ".");
            }
            WeaponUse.MarkFired(weapon);
        }

        /// <summary>
        /// A unit attack (e.g. Firestorm): every living soldier of the target unit (with the required keyword, if any) is hit
        /// by the ability's weapon, one at a time - it always hits: no hit roll, no line of sight needed for each soldier
        /// (the ability's range was checked to the unit). For each: "when targeted" triggers, keywords (e.g. no effect),
        /// damage (Base Damage − penalties + bonuses), penetration vs armor (a weapon with no penetration value always does
        /// 100%), "when damaged" triggers; once per point of the weapon's Shots. Anyone killed is removed when it's over.
        /// </summary>
        private static void UnitAttack(Soldier user, Ability ability, Unit target, AbilityResult result)
        {
            var weapon = user.AbilityWeapon(ability.attackWeapon);
            result.TargetUnit = target;
            var soldiers = target.LivingSoldiers
                .Where(s => ability.targetMustHave == null || s.HasKeyword(ability.targetMustHave.displayName)).ToList();
            result.Log.Add($"{user.name}'s {ability.displayName} engulfs {target.DisplayName}: {soldiers.Count} soldier(s) caught.");
            Casualties.BeginVolley();
            try
            {
                foreach (var s in soldiers)
                {
                    if (!s.IsAlive) continue;
                    result.Log.AddRange(KeywordTriggers.Fire(TriggerEvent.Targeted, s, user));
                    for (int shot = 0; shot < weapon.Shots && s.IsAlive; shot++)
                    {
                        var keywords = KeywordRules.Evaluate(user, weapon, s);
                        if (keywords.NoEffect)
                        {
                            result.AreaHits.Add((s, 0));
                            result.Log.Add($"  {s.name}: no effect ({string.Join("; ", keywords.Applied)}).");
                            break;
                        }
                        int finalDamage = Attack.FinalDamage(weapon.BaseDamage, keywords);
                        int armor = Attack.ArmorAgainst(s, keywords);
                        int damage = DamageResult.Reduce(
                            ArmorPenetration.Resolve(finalDamage, Attack.PenetrationFor(weapon.PenetrationValue, keywords), armor).Damage,
                            keywords.DamageReduction);   // after armor, any damage reduction
                        result.AreaHits.Add((s, damage));
                        if (damage <= 0) { result.Log.Add($"  {s.name}: armor stops it."); continue; }
                        result.Log.Add($"  {s.name} takes {damage}.");
                        s.TakeDamage(damage);   // a death here can set off that soldier's own death triggers
                        result.Log.AddRange(KeywordTriggers.Fire(TriggerEvent.Damaged, s, user));
                        if (!s.IsAlive) result.Log.Add($"  {s.name} is down.");
                    }
                }
            }
            finally
            {
                var removed = Casualties.EndVolley();
                if (removed.Count > 0)
                    result.Log.Add("Removed from the battlefield: " + string.Join(", ", removed.Where(r => r != null).Select(r => r.name)) + ".");
            }
            WeaponUse.MarkFired(weapon);
        }

        /// <summary>
        /// An area attack (e.g. Frag Grenade): every soldier within the radius of the spot - friend or foe - is hit by the
        /// ability's weapon, unless object or structure terrain lies between them and the blast (see <see cref="BlastCheck"/>;
        /// cover keywords themselves don't matter). There is no hit roll. For each soldier hit, as for shooting:
        /// keywords (e.g. "no effect"), damage (Base Damage − penalties + bonuses), then penetration vs armor (armor
        /// keywords such as Divine Sanctuary count). Soldiers who take damage fire their "when damaged" triggers.
        /// Anyone killed is removed when the blast is over.
        /// </summary>
        private static void AreaAttack(Soldier user, Ability ability, Vector3 point, AbilityResult result)
        {
            var blast = AreaAttacks.Resolve(user, ability.areaWeapon, point, ability.areaRadius);
            int caught = blast.Hits.Count;
            result.Log.Add($"{user.name}'s {ability.displayName} lands {Measure.ToPoint(user, point):0.0} m away: " +
                           (caught == 0 ? "no one is caught in the blast." : $"{caught} caught in the blast."));
            result.Log.AddRange(blast.Log);
            result.AreaHits.AddRange(blast.Hits);
            result.Shielded.AddRange(blast.Shielded);
        }
    }
}
