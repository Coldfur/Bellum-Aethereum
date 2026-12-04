using System.Collections.Generic;
using System.Linq;
using Eldoria.Gameplay;
using Eldoria.Rules;
using Eldoria.Terrain;
using Eldoria.Units;
using UnityEngine;

namespace Eldoria.AI
{
    public enum AIActionKind
    {
        None,
        Shoot,
        Ability
    }

    /// <summary>What an AI unit has decided to do with its action (after moving).</summary>
    public class AIAction
    {
        public AIActionKind Kind;
        public Unit ShootAt;
        /// <summary>For units with Sniper Precision soldiers: the enemy soldier they shoot.</summary>
        public Soldier ShootAtSoldier;
        public Ability Ability;
        public Soldier User;
        public Soldier TargetSoldier;
        public Unit TargetUnit;
        public Vector3? TargetPoint;
        /// <summary>Why, for the log.</summary>
        public string Reason = "";

        public static readonly AIAction Nothing = new AIAction { Kind = AIActionKind.None, Reason = "nothing useful to do" };
    }

    /// <summary>
    /// The AI opponent's decisions. Uses only the rules (no visuals or input), so it can be tested on its own. The side's
    /// <see cref="AIBrain"/> (difficulty and playbook) gives each unit a role for the turn, which shapes where it moves and
    /// what it shoots. Each unit, in turn:
    ///  1. Moves (or holds). Fighting units (infantry squads) push toward the enemy, preferring spots in cover from which
    ///     enemies are in sight and within weapon range, avoiding close range and avoiding sprinting (it costs accuracy). Support units
    ///     (Field Commander, Battle Priest) stay a few meters behind their own squads, in cover where they can; the
    ///     priest never sprints, so it can still cast.
    ///  2. Acts: heals a wounded friendly soldier (2+ health missing) if it can; otherwise blesses a friendly unit that
    ///     enemies can see with a unit buff (Divine Sanctuary: it lasts until the AI's next turn, so through the player's);
    ///     otherwise shoots the enemy unit the most of its soldiers can target (a sniper picks a soldier: Solo soldiers and
    ///     sergeants first, otherwise the closest); otherwise throws a grenade (once per
    ///     battle) at a spot hitting enemies but no friends.
    /// </summary>
    public static class AIPlanner
    {
        private const float CloseRangePenalty = 20f;   // −50% aim with most weapons there
        private const float SprintPenalty = 6f;
        /// <summary>A move must score this much better than holding position to be worth making.</summary>
        private const float MoveThreshold = 1f;
        private static readonly float[] Radii = { 3f, 6f, 9f, 12f, 16f, 20f };
        private const int Directions = 12;

        /// <summary>The order the side's units act in: the Field Commander first (so its aura is in place), then
        /// fighting units, then the other support units (healers act on what the fighting has left).</summary>
        public static List<Unit> ActivationOrder(Side side)
        {
            var units = Object.FindObjectsByType<Unit>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(u => u.Side == side && !u.IsDestroyed)
                .OrderBy(u => u.transform.GetSiblingIndex()).ToList();
            int Rank(Unit u) => HasAura(u) ? 0 : IsSupport(u) ? 2 : 1;
            return AIBrain.For(side).ActivationOrder(units.OrderBy(Rank).ToList());
        }

        private static bool HasAura(Unit u) => u.LivingSoldiers.Any(s => s.Abilities.Any(a => a != null && a.IsAura));

        public static bool HasAuraUnit(Unit u) => HasAura(u);

        /// <summary>Can the unit mark an enemy for the rest of the army (e.g. Target Designation)?</summary>
        public static bool CanDesignate(Unit u) => ActiveAbilities.UnitAbilities(u).Any(x => x.user != null && x.ability.targets == AbilityTarget.Unit
            && x.ability.grantsKeyword != null && x.ability.attackWeapon == null && x.ability.affects == AuraAffects.Enemies);

        /// <summary>
        /// The weapon the unit should pick to shoot at <paramref name="defenders"/>: of the weapons it carries, the one whose
        /// volley (only its carriers fire) is expected to do the most damage. Null if none would do any. Leaves the unit's
        /// pick as it was.
        /// </summary>
        public static WeaponTemplate BestWeapon(Unit attackers, Unit defenders, out float expected)
        {
            expected = 0f;
            if (attackers == null || defenders == null || attackers.IsDestroyed || defenders.IsDestroyed) return null;
            var before = attackers.PickedWeapon;
            WeaponTemplate best = null;
            try
            {
                foreach (var w in attackers.CarriedWeapons)
                {
                    attackers.PickedWeapon = w;
                    float dmg = ExpectedVolley(attackers, defenders);
                    if (dmg > expected + 0.001f) { expected = dmg; best = w; }
                }
            }
            finally { attackers.PickedWeapon = before; }
            return best;
        }

        /// <summary>
        /// Roughly how much damage the unit's volley would do to the enemy unit from where everyone stands now: for each of
        /// its soldiers (up to 6, scaled up for the rest), the best of up to 3 of the enemy's soldiers it could shoot (the
        /// closest): hit chance × damage after armor (no more than the target's health) × shots. 0 if it can't shoot them.
        /// </summary>
        public static float ExpectedVolley(Unit attackers, Unit defenders)
        {
            if (attackers == null || defenders == null || attackers.IsDestroyed || defenders.IsDestroyed) return 0f;
            // Only soldiers who would fire (with a pick, its carriers) count.
            var shooters = attackers.LivingSoldiers.Where(x => x.WeaponFor(null) != null).ToList();
            if (shooters.Count == 0) return 0f;
            var sample = shooters.Take(6).ToList();
            var anchor = attackers.Leader != null ? attackers.Leader.Position : sample[0].Position;
            var targets = defenders.LivingSoldiers.OrderBy(t => Measure.Horizontal(t.Position, anchor)).Take(3).ToList();
            float total = 0f;
            foreach (var s in sample)
            {
                var w = s.WeaponFor(null);
                if (w == null || WeaponUse.WhyCannotUse(s, w) != null) continue;
                float best = 0f;
                foreach (var t in targets)
                {
                    if (!UnitShooting.IsValidTarget(s, w, t)) continue;
                    var keywords = KeywordRules.Evaluate(s, w, t);
                    int hit = Accuracy.ForAttack(s, w, false, Attack.AccuracyModifiers(s, w, keywords)).HitChance;
                    float dmg = Mathf.Min(Attack.MaxDamage(s, w, t), t.Health) * Mathf.Max(1, w.Shots) * hit / 100f;
                    best = Mathf.Max(best, dmg);
                }
                total += best;
            }
            return sample.Count > 0 ? total * shooters.Count / sample.Count : 0f;
        }

        /// <summary>A unit of one officer (Field Commander, Battle Priest) that supports the squads rather than leading the attack.</summary>
        public static bool IsSupport(Unit u) => u.LivingSoldiers.Count() == 1 && u.LivingSoldiers.First().HasKeyword("Officer");

        private static bool HasSpells(Unit u) => u.LivingSoldiers.Any(s => s.Abilities.Any(a => a != null && a.IsSpell));

        public static List<Soldier> Enemies(Unit unit) =>
            Object.FindObjectsByType<Soldier>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(s => s.IsAlive && s.Unit != null && s.Unit.Side != unit.Side).ToList();

        // ------------------------------------------------------------------ 1. Moving

        /// <summary>
        /// Where the unit leader should move this activation, or null to hold position.
        /// <paramref name="activation"/> is the unit's fresh move (nothing moved yet); candidates are checked with it.
        /// </summary>
        public static Vector3? ChooseLeaderMove(Unit unit, UnitMoveActivation activation)
        {
            var leader = activation.Leader;
            var enemies = Enemies(unit);
            if (leader == null || enemies.Count == 0) return null;

            var brain = AIBrain.For(unit.Side);
            var intent = brain.IntentFor(unit);
            if (brain.Dithers()) return null;   // an Easy plan's unit sometimes just stays put
            bool support = IsSupport(unit);
            bool noSprint = (support && HasSpells(unit)) || intent.NoSprint;
            Vector3? anchor = support ? FriendlyAnchor(unit) : null;
            var context = new MoveContext(unit, leader, enemies, brain, intent);

            float holdScore = Score(context, leader.Position, MoveKind.Hold, anchor);
            float bestScore = holdScore + MoveThreshold;
            Vector3? best = null;

            foreach (var radius in Radii)
            {
                if (radius > leader.Sprint + 0.01f) continue;
                for (int i = 0; i < Directions; i++)
                {
                    float a = (i + (radius % 2f)) * Mathf.PI * 2f / Directions;   // stagger rings
                    var point = leader.Position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
                    var check = activation.CheckLeaderMove(point);
                    if (!check.Ok) continue;
                    if (noSprint && check.Kind == MoveKind.Sprint) continue;
                    float s = Score(context, check.Destination, check.Kind, anchor) + brain.MoveNoise();
                    if (s > bestScore)
                    {
                        bestScore = s;
                        best = check.Destination;
                    }
                }
            }
            return best;
        }

        /// <summary>What a unit's move is scored against: its enemies, what it can hurt, who threatens it, and its role.</summary>
        public sealed class MoveContext
        {
            public readonly Unit Unit;
            public readonly Soldier Leader;
            public readonly List<Soldier> Enemies;
            /// <summary>The enemies its weapon could hurt at all (armor, keywords).</summary>
            public readonly List<Soldier> Hurtable;
            /// <summary>One soldier per enemy unit that could hurt this unit's leader, with its weapon's reach and its move.</summary>
            public readonly List<(Soldier soldier, float range, float move)> Threats;
            public readonly AIBrain Brain;
            public readonly AIMoveIntent Intent;
            public readonly float Range;

            public MoveContext(Unit unit, Soldier leader, List<Soldier> enemies, AIBrain brain, AIMoveIntent intent)
            {
                Unit = unit; Leader = leader; Enemies = enemies;
                Brain = brain ?? AIBrain.For(unit.Side);
                Intent = intent ?? AIMoveIntent.Default;
                var weapon = leader.PrimaryWeapon;
                Range = weapon != null && weapon.HasRangeLimit ? weapon.Range : float.MaxValue;
                Hurtable = weapon == null ? new List<Soldier>() : enemies.Where(e => Attack.MaxDamage(leader, weapon, e) > 0).ToList();
                Threats = new List<(Soldier, float, float)>();
                if (Brain.Settings.ExposureWeight <= 0f && Brain.Settings.EnvelopeWeight <= 0f) return;
                foreach (var g in enemies.Where(e => e.Unit != null).GroupBy(e => e.Unit))
                {
                    var s = g.Key.Leader != null && g.Key.Leader.IsAlive ? g.Key.Leader : g.First();
                    var w = s.PrimaryWeapon;
                    if (w == null || Attack.MaxDamage(s, w, leader) <= 0) continue;
                    Threats.Add((s, w.HasRangeLimit ? w.Range : 200f, s.Move));
                }
            }
        }

        /// <summary>How good a spot is for the unit leader (higher is better), with no role (as on Easy).</summary>
        public static float Score(Unit unit, Soldier leader, Vector3 at, MoveKind kind, List<Soldier> enemies, Vector3? supportAnchor) =>
            Score(new MoveContext(unit, leader, enemies, AIBrain.For(unit.Side), AIMoveIntent.Default), at, kind, supportAnchor);

        /// <summary>
        /// How good a spot is for the unit leader (higher is better). Every role likes having enemies it can hurt in sight
        /// and range, and cover from the nearest enemy; Normal and Hard also dislike spots many enemy units could shoot at.
        /// Then the role decides where it wants to be: Advance toward the nearest enemy, Hold near its spot (creeping forward
        /// only if nothing is in reach), Escort close behind the push's lead, Flank/Objective toward its goal, Hunt toward
        /// its target (and in range of it), Fallback away from the enemy into cover.
        /// </summary>
        public static float Score(MoveContext c, Vector3 at, MoveKind kind, Vector3? supportAnchor)
        {
            var unit = c.Unit; var leader = c.Leader; var enemies = c.Enemies;
            float nearest = enemies.Min(e => Measure.Horizontal(e.Position, at));
            var nearestEnemy = enemies.OrderBy(e => Measure.Horizontal(e.Position, at)).First();
            // Enemies the leader could shoot (and hurt) from here: in sight and within the weapon's range.
            float range = c.Range;
            var inSight = c.Hurtable.Where(e => Measure.Horizontal(e.Position, at) <= range && ShotGeometry.CanSeeFrom(at, leader.Height, e)).ToList();
            int visible = inSight.Count;
            // Firing angles (Hard): enemies with no cover from this spot are worth more; ones fully covered can't be shot at all.
            float angles = 0f;
            if (c.Brain.Settings.SeeksAngles)
                foreach (var e in inSight.Take(12))
                {
                    int theirCover = CoverBetween(at, e.Position);
                    if (theirCover == 2) visible--;
                    else angles += theirCover == 0 ? 1.5f : 0.5f;
                }
            int cover = CoverAt(at, nearestEnemy);
            bool closeRange = leader.HasKeyword("Biological") &&
                              enemies.Any(e => e.HasKeyword("Biological") && Measure.Horizontal(e.Position, at) < CloseRange.Distance);

            float score;
            if (supportAnchor.HasValue)
            {
                // Stay about 5 m from the squads, and no closer to the enemy than they are.
                float fromSquads = Measure.Horizontal(at, supportAnchor.Value);
                float anchorToEnemy = enemies.Min(e => Measure.Horizontal(e.Position, supportAnchor.Value));
                score = -Mathf.Abs(fromSquads - 5f) + cover * 6f - Mathf.Max(0f, anchorToEnemy - nearest) * 1.5f;
            }
            else
            {
                // Having enemies in sight and in range (to shoot) and being in cover from them are worth a lot.
                var brain = c.Brain;
                var plan = brain.Settings;
                float agg = plan.Aggression;
                float coverWeight = c.Intent.Role == AIRole.Fallback ? 18f : plan.CoverWeight;
                score = (visible > 0 ? 12f + Mathf.Min(visible, 10) : 0f) + Mathf.Min(angles, 12f) + cover * coverWeight;
                // Normal and Hard: don't stand where many enemy units can shoot at you (Hard cares more).
                if (plan.ExposureWeight > 0f && c.Threats.Count > 0)
                {
                    var chest = at + Vector3.up * leader.Height * 0.6f;
                    int exposed = c.Threats.Count(t => Measure.Horizontal(t.soldier.Position, at) <= t.range
                        && ShotGeometry.ClearLine(t.soldier.Position + Vector3.up * t.soldier.Height * 0.9f, chest));
                    // Being seen matters much less from a spot where it can shoot back.
                    float weight = plan.ExposureWeight * (c.Intent.Role == AIRole.Fallback ? 2f : visible > 0 ? 0.35f : 1f);
                    score -= exposed * weight;
                }
                // Thinking a turn ahead: ending in reach of enemies that could move up and fire first, without a shot of
                // its own, hands them the first volley. (Eased off when the battle has stalled, so someone engages.)
                if (plan.EnvelopeWeight > 0f && visible == 0 && c.Threats.Count > 0 && c.Intent.Role != AIRole.Objective)
                {
                    int reach = c.Threats.Count(t => Measure.Horizontal(t.soldier.Position, at) <= t.range + t.move);
                    score -= reach * plan.EnvelopeWeight * (brain.Stalled ? 0.2f : 1f);
                }
                var goal = c.Intent.Goal;
                switch (c.Intent.Role)
                {
                    case AIRole.Hold:
                        if (goal.HasValue) score -= 0.8f * Mathf.Max(0f, Measure.Horizontal(at, goal.Value) - c.Intent.HoldRadius);
                        if (visible == 0) score -= (range < 20f ? 0.6f : 0.35f) * agg * nearest;   // nothing in reach: close in (short guns faster)
                        break;
                    case AIRole.Escort:
                        score -= agg * (goal.HasValue ? 0.8f * Measure.Horizontal(at, goal.Value) : 0.6f * nearest);
                        break;
                    case AIRole.Flank:
                    case AIRole.Objective:
                        score -= agg * (goal.HasValue ? 0.6f * Measure.Horizontal(at, goal.Value) : 0.6f * nearest);
                        if (c.Intent.Role == AIRole.Objective && goal.HasValue && Measure.Horizontal(at, goal.Value) <= 2f) score += 40f;
                        break;
                    case AIRole.Hunt:
                        var target = c.Intent.Target;
                        var prey = target != null && !target.IsDestroyed ? target.LivingSoldiers.OrderBy(s => Measure.Horizontal(s.Position, at)).First() : null;
                        if (prey == null) { score -= 0.6f * agg * nearest; break; }
                        float toPrey = Measure.Horizontal(prey.Position, at);
                        score -= 0.6f * agg * toPrey;
                        if (toPrey <= range && ShotGeometry.CanSeeFrom(at, leader.Height, prey)) score += 15f;
                        break;
                    case AIRole.Fallback:
                        score += 0.4f * Mathf.Min(nearest, 30f);
                        break;
                    default:
                        score -= 0.6f * agg * nearest;   // push toward the enemy
                        break;
                }
            }
            if (closeRange)
            {
                // In close range only pistols and melee weapons shoot straight (others: −50% aim). A unit that has them (and
                // isn't Easy) wants to be there against enemies that don't: their return fire is halved. Everyone else keeps out.
                bool mine = !c.Brain.IsEasy && leader.Weapons.Any(w => CloseRange.UsableInCloseRange(w.HasKeyword));
                if (mine)
                {
                    var foes = enemies.Where(e => e.HasKeyword("Biological") && Measure.Horizontal(e.Position, at) < CloseRange.Distance).ToList();
                    bool theyCan = foes.Any(e => e.Weapons.Any(w => CloseRange.UsableInCloseRange(w.HasKeyword)));
                    score += theyCan ? -6f : 8f;
                }
                else score -= CloseRangePenalty;
            }
            // Focus fire: a spot from which the army's focus target can be shot is worth more.
            var focus = c.Brain.Focus;
            if (c.Brain.Settings.FocusFire && focus != null && !focus.IsDestroyed
                && focus.LivingSoldiers.Any(e => Measure.Horizontal(e.Position, at) <= c.Range && ShotGeometry.CanSeeFrom(at, leader.Height, e)))
                score += 6f;
            if (kind == MoveKind.Sprint) score -= SprintPenalty;
            return score;
        }

        /// <summary>Cover a soldier standing at <paramref name="target"/> has against shots from <paramref name="from"/> (0 none, 1 half, 2 full).</summary>
        public static int CoverBetween(Vector3 from, Vector3 target)
        {
            int best = 0;
            foreach (var obj in Object.FindObjectsByType<TerrainObject>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                foreach (var k in obj.Keywords)
                {
                    if (k == null || k.grantsNearby == null) continue;
                    if (!k.grantsWhenBetween && obj.HorizontalDistanceTo(target) > k.grantRadius) continue;
                    if (!ShotGeometry.Crosses(from, target, obj)) continue;
                    best = Mathf.Max(best, k.grantsNearby.Is("In full cover") ? 2 : 1);
                }
            }
            return best;
        }

        /// <summary>Cover at a spot against an enemy: 0 none, 1 half-cover, 2 full cover (the covering object must be between).</summary>
        public static int CoverAt(Vector3 at, Soldier enemy)
        {
            int best = 0;
            foreach (var obj in Object.FindObjectsByType<TerrainObject>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                foreach (var k in obj.Keywords)
                {
                    if (k == null || k.grantsNearby == null) continue;
                    if (!k.grantsWhenBetween && obj.HorizontalDistanceTo(at) > k.grantRadius) continue;
                    if (!ShotGeometry.Crosses(enemy.Position, at, obj)) continue;
                    best = Mathf.Max(best, k.grantsNearby.Is("In full cover") ? 2 : 1);
                }
            }
            return best;
        }

        /// <summary>Where a support unit should stay near: the middle of the side's other (fighting) units.</summary>
        private static Vector3? FriendlyAnchor(Unit unit)
        {
            var friends = Object.FindObjectsByType<Unit>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(u => u != unit && u.Side == unit.Side && !u.IsDestroyed && !IsSupport(u))
                .SelectMany(u => u.LivingSoldiers).ToList();
            if (friends.Count == 0) return null;
            var sum = Vector3.zero;
            foreach (var s in friends) sum += s.Position;
            return sum / friends.Count;
        }

        // ------------------------------------------------------------------ 2. Acting

        /// <summary>What the unit should do with its action, from where its soldiers stand now.</summary>
        public static AIAction ChooseAction(Unit unit)
        {
            if (unit == null || unit.IsDestroyed) return AIAction.Nothing;

            var heal = ChooseHeal(unit);
            if (heal != null) return heal;

            var buff = ChooseUnitBuff(unit);
            if (buff != null) return buff;

            var brain = AIBrain.For(unit.Side);
            var designation = brain.Settings.UseDesignation ? ChooseDesignation(unit) : null;
            if (designation != null) return designation;

            // A unit that only has Sniper Precision soldiers (e.g. the Sniper) shoots a soldier, not a unit: pick the
            // soldier from every enemy unit, then shoot at their unit.
            if (unit.LivingSoldiers.All(s => s.HasKeyword(UnitShooting.SniperPrecisionKeyword)))
            {
                var pick = ChooseSniperTarget(unit, null);
                return pick == null
                    ? new AIAction { Kind = AIActionKind.None, Reason = "no valid target for its sniper" }
                    : new AIAction
                    {
                        Kind = AIActionKind.Shoot, ShootAt = pick.Unit, ShootAtSoldier = pick,
                        Reason = $"sniper picks {pick.name}{(IsValuableTarget(pick) ? " (a valuable target)" : "")}"
                    };
            }

            var unitAttack = ChooseUnitAttack(unit);
            if (unitAttack != null) return unitAttack;

            var aimed = ChooseAimedAttack(unit);
            if (aimed != null) return aimed;

            var shoot = ChooseShootTarget(unit, out int shooters);
            if (shoot != null && brain.Settings.SmartTargets)
            {
                var better = ChooseBestTarget(unit, brain, out float expected);
                if (better != null) return new AIAction
                {
                    Kind = AIActionKind.Shoot, ShootAt = better, ShootAtSoldier = ChooseSniperTarget(unit, better),
                    Reason = $"about {expected:0.#} damage to {better.DisplayName}{(better == brain.Focus && brain.Settings.FocusFire ? " (focus fire)" : "")}"
                };
            }
            if (shoot != null && brain.Blunder())
            {
                // Easy: sometimes it just shoots whatever it can.
                var options = Object.FindObjectsByType<Unit>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                    .Where(e => e.Side != unit.Side && !e.IsDestroyed && UnitShooting.SoldiersAbleToShoot(unit, e) > 0).ToList();
                if (options.Count > 0) shoot = options[brain.Pick(options.Count)];
            }
            if (shoot != null)
                return new AIAction
                {
                    Kind = AIActionKind.Shoot, ShootAt = shoot, ShootAtSoldier = ChooseSniperTarget(unit, shoot),
                    Reason = $"{shooters} soldier(s) can target {shoot.DisplayName}"
                };

            var grenade = ChooseAreaAttack(unit);
            if (grenade != null) return grenade;

            return AIAction.Nothing;
        }

        /// <summary>
        /// A unit-attack ability (e.g. Firestorm) on the enemy unit in reach with the most soldiers it would affect, if that's
        /// at least 2. Null otherwise.
        /// </summary>
        private static AIAction ChooseUnitAttack(Unit unit)
        {
            foreach (var (user, ability) in ActiveAbilities.UnitAbilities(unit))
            {
                if (user == null || !ability.IsUnitAttack || ActiveAbilities.WhyCannotCast(user, ability) != null) continue;
                Unit best = null;
                int bestCount = 1;
                foreach (var enemy in Object.FindObjectsByType<Unit>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (enemy.Side == unit.Side || enemy.IsDestroyed) continue;
                    if (ActiveAbilities.WhyCannotUse(user, ability, targetUnit: enemy) != null) continue;
                    int count = enemy.LivingSoldiers.Count(s => ability.targetMustHave == null || s.HasKeyword(ability.targetMustHave.displayName));
                    if (count > bestCount) { best = enemy; bestCount = count; }
                }
                if (best != null)
                    return new AIAction
                    {
                        Kind = AIActionKind.Ability, Ability = ability, User = user, TargetUnit = best,
                        Reason = $"{ability.displayName} on {best.DisplayName} ({bestCount} soldiers)"
                    };
            }
            return null;
        }

        /// <summary>
        /// An aimed-attack ability. With a weapon that armor stops (e.g. the Rocket Launcher) it's saved for heavily armored
        /// targets (Armor Level 2 or more, where rifles do little or nothing): tanks first, then the most heavily armored,
        /// then the closest. With one that ignores armor (no penetration value, e.g. Fireball) it's used on anyone: valuable
        /// targets (Solo, sergeants) first, then the closest. Otherwise the unit shoots as usual. Null if there's no target.
        /// </summary>
        private static AIAction ChooseAimedAttack(Unit unit)
        {
            foreach (var (user, ability) in ActiveAbilities.UnitAbilities(unit))
            {
                if (user == null || !ability.IsAimedAttack || ActiveAbilities.WhyCannotCast(user, ability) != null) continue;
                bool ignoresArmor = !ability.attackWeapon.PenetrationValue.HasValue;
                var weapon = user.AbilityWeapon(ability.attackWeapon);
                var valid = Enemies(unit).Where(s => ActiveAbilities.WhyCannotUse(user, ability, s) == null
                    && ArmorPenetration.Resolve(weapon.BaseDamage, weapon.PenetrationValue, s.ArmorLevel).Damage > 0);   // it would hurt them
                var target = ignoresArmor
                    ? valid.OrderByDescending(IsValuableTarget).ThenBy(s => Measure.Between(user, s)).FirstOrDefault()
                    : valid.Where(s => s.ArmorLevel >= 2)
                        .OrderByDescending(s => s.HasKeyword("Tank"))
                        .ThenByDescending(s => s.ArmorLevel)
                        .ThenBy(s => Measure.Between(user, s))
                        .FirstOrDefault();
                if (target != null)
                    return new AIAction
                    {
                        Kind = AIActionKind.Ability, Ability = ability, User = user, TargetSoldier = target,
                        Reason = $"{ability.displayName} at {target.name} (Armor {target.ArmorLevel})"
                    };
            }
            return null;
        }

        /// <summary>Heal the friendly soldier missing the most health (2 or more), if a heal ability can reach one.</summary>
        private static AIAction ChooseHeal(Unit unit)
        {
            foreach (var (user, ability) in ActiveAbilities.UnitAbilities(unit))
            {
                if (user == null || !ActiveAbilities.IsHealOnly(ability) || ability.targets != AbilityTarget.Soldier) continue;
                var target = Object.FindObjectsByType<Soldier>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                    .Where(s => s.IsAlive && s.MaxHealth - s.Health >= 2 && ActiveAbilities.WhyCannotUse(user, ability, s) == null)
                    .OrderByDescending(s => s.MaxHealth - s.Health).FirstOrDefault();
                if (target != null)
                    return new AIAction
                    {
                        Kind = AIActionKind.Ability, Ability = ability, User = user, TargetSoldier = target,
                        Reason = $"{target.name} is missing {target.MaxHealth - target.Health} health"
                    };
            }
            return null;
        }

        /// <summary>
        /// A keyword-granting ability aimed at a friendly unit (e.g. Divine Sanctuary): on the unit in range that the most
        /// enemy soldiers can see (ties: the bigger unit), unless it already has the keyword. Null if no unit is exposed.
        /// </summary>
        private static AIAction ChooseUnitBuff(Unit unit)
        {
            foreach (var (user, ability) in ActiveAbilities.UnitAbilities(unit))
            {
                if (user == null || ability.targets != AbilityTarget.Unit || ability.grantsKeyword == null) continue;
                var enemies = Enemies(unit);
                Unit best = null;
                int bestSeen = 0, bestSize = 0;
                foreach (var friend in Object.FindObjectsByType<Unit>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (friend.Side != unit.Side || friend.IsDestroyed) continue;
                    if (ActiveAbilities.WhyCannotUse(user, ability, targetUnit: friend) != null) continue;
                    var soldiers = friend.LivingSoldiers.ToList();
                    if (soldiers.All(s => s.HasKeyword(ability.grantsKeyword.displayName))) continue;   // already blessed
                    int seen = enemies.Count(e => soldiers.Any(s => ShotGeometry.CanSee(e, s)));
                    if (seen > bestSeen || (seen == bestSeen && seen > 0 && soldiers.Count > bestSize))
                    {
                        best = friend;
                        bestSeen = seen;
                        bestSize = soldiers.Count;
                    }
                }
                if (best != null)
                    return new AIAction
                    {
                        Kind = AIActionKind.Ability, Ability = ability, User = user, TargetUnit = best,
                        Reason = $"{best.DisplayName} is in sight of {bestSeen} enemy soldier(s)"
                    };
            }
            return null;
        }

        /// <summary>
        /// A status put on an enemy unit to help the rest of the army (e.g. Target Designation): the enemy unit, in sight,
        /// that the most other friendly units could shoot. Only worth it if at least two could; null otherwise.
        /// </summary>
        private static AIAction ChooseDesignation(Unit unit)
        {
            foreach (var (user, ability) in ActiveAbilities.UnitAbilities(unit))
            {
                if (user == null || ability.targets != AbilityTarget.Unit || ability.grantsKeyword == null
                    || ability.attackWeapon != null || ability.affects != AuraAffects.Enemies) continue;
                var friends = Object.FindObjectsByType<Unit>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                    .Where(u => u.Side == unit.Side && u != unit && !u.IsDestroyed && !u.IsEmbarked).ToList();
                Unit best = null;
                int bestShooters = 1;
                foreach (var enemy in Object.FindObjectsByType<Unit>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (enemy.Side == unit.Side || enemy.IsDestroyed) continue;
                    if (ActiveAbilities.WhyCannotUse(user, ability, targetUnit: enemy) != null) continue;
                    var targets = enemy.LivingSoldiers.ToList();
                    if (targets.All(s => s.HasKeyword(ability.grantsKeyword.displayName))) continue;   // already marked
                    int shooters = friends.Count(f => f.LivingSoldiers.Any(s =>
                        s.WeaponFor(null) is Weapon w && targets.Any(t => UnitShooting.IsValidTarget(s, w, t))));
                    if (shooters > bestShooters) { best = enemy; bestShooters = shooters; }
                }
                if (best != null)
                    return new AIAction
                    {
                        Kind = AIActionKind.Ability, Ability = ability, User = user, TargetUnit = best,
                        Reason = $"{bestShooters} friendly units can fire at {best.DisplayName}"
                    };
            }
            return null;
        }

        /// <summary>
        /// The enemy soldier the unit's Sniper Precision soldiers shoot (null if it has none, or nothing to shoot).
        /// Valuable targets first - soldiers with the Solo keyword, or sergeants - the closest of them; otherwise the
        /// closest soldier the sniper can target. <paramref name="enemy"/>: only soldiers of that unit (a mixed unit shooting
        /// at it); null: any enemy soldier (a unit of snipers).
        /// </summary>
        public static Soldier ChooseSniperTarget(Unit unit, Unit enemy)
        {
            var sniper = unit.LivingSoldiers.FirstOrDefault(s => s.HasKeyword(UnitShooting.SniperPrecisionKeyword) && s.WeaponFor(null) != null);
            if (sniper == null) return null;
            var weapon = sniper.WeaponFor(null);
            var pool = enemy != null
                ? enemy.LivingSoldiers
                : Object.FindObjectsByType<Soldier>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                    .Where(t => t.IsAlive && t.Unit != null && t.Unit.Side != unit.Side);
            return pool.Where(t => UnitShooting.IsValidTarget(sniper, weapon, t))
                .OrderBy(t => IsValuableTarget(t) ? 0 : 1)
                .ThenBy(t => Measure.Between(sniper, t))
                .FirstOrDefault();
        }

        /// <summary>
        /// A target the AI's snipers prefer: a soldier with the Solo keyword, or a sergeant (a sergeant soldier type, e.g.
        /// "Sergeant" or "Sergeant in Powered Armor"; a trooper who has taken over command doesn't count).
        /// </summary>
        public static bool IsValuableTarget(Soldier s) =>
            s.HasKeyword("Solo") || (s.Template != null && s.Template.displayName.Contains("Sergeant"));

        /// <summary>
        /// Normal and Hard: the enemy unit worth shooting most: the expected damage of the volley, plus a bonus for the share
        /// of what the unit has left that it would take (finishing units off), a little for valuable units, and on Hard for
        /// the army's focus target. Null if it can't hurt anyone.
        /// </summary>
        public static Unit ChooseBestTarget(Unit unit, AIBrain brain, out float expected)
        {
            expected = 0f;
            Unit best = null;
            float bestScore = 0f, bestDist = float.MaxValue;
            var from = unit.Leader != null ? unit.Leader.Position : Vector3.zero;
            foreach (var enemy in Object.FindObjectsByType<Unit>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (enemy.Side == unit.Side || enemy.IsDestroyed) continue;
                BestWeapon(unit, enemy, out float dmg);
                if (dmg <= 0f) continue;
                float left = Mathf.Max(1f, enemy.LivingSoldiers.Sum(s => s.Health));
                float score = dmg + 6f * Mathf.Min(1f, dmg / left) + (enemy.Template != null ? enemy.Template.supplyCost / 100f : 0f);
                if (brain.Settings.FocusFire && enemy == brain.Focus) score *= 1.35f;
                float dist = enemy.LivingSoldiers.Min(t => Measure.Horizontal(t.Position, from));
                bool tie = Mathf.Abs(score - bestScore) < 0.01f;
                if ((score > bestScore && !tie) || (tie && dist < bestDist)) { bestScore = score; best = enemy; expected = dmg; bestDist = dist; }
            }
            return best;
        }

        /// <summary>The enemy unit the most of this unit's soldiers can target (ties: the nearest). Null if none.</summary>
        public static Unit ChooseShootTarget(Unit unit, out int shooters)
        {
            shooters = 0;
            Unit best = null;
            float bestDist = float.MaxValue;
            var enemyUnits = Object.FindObjectsByType<Unit>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(u => u.Side != unit.Side && !u.IsDestroyed);
            foreach (var enemy in enemyUnits)
            {
                int count = 0;
                foreach (var s in unit.LivingSoldiers)
                {
                    var weapon = s.WeaponFor(null);
                    if (weapon == null) continue;
                    if (enemy.LivingSoldiers.Any(t => UnitShooting.IsValidTarget(s, weapon, t))) count++;
                }
                if (count == 0) continue;
                float dist = enemy.LivingSoldiers.Min(t => Measure.Horizontal(t.Position, unit.Leader != null ? unit.Leader.Position : t.Position));
                if (count > shooters || (count == shooters && dist < bestDist))
                {
                    best = enemy;
                    shooters = count;
                    bestDist = dist;
                }
            }
            return best;
        }

        /// <summary>
        /// An area attack (e.g. Frag Grenade) at the spot that hits the most enemies and no friendly soldiers. Null if no
        /// spot hits an enemy without a friend.
        /// </summary>
        private static AIAction ChooseAreaAttack(Unit unit)
        {
            foreach (var (user, ability) in ActiveAbilities.UnitAbilities(unit))
            {
                // Blowing itself up (e.g. Absolution): only if enemies are caught and none of our own (but the user).
                if (user != null && ability.IsSelfDetonation && ActiveAbilities.WhyCannotUse(user, ability) == null)
                {
                    var near = Object.FindObjectsByType<Soldier>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                        .Where(s => s.IsAlive && s != user && Measure.ToPoint(s, user.Position) <= ability.areaRadius && BlastCheck.Reaches(user.Position, s)).ToList();
                    int foes = near.Count(s => s.Unit != null && s.Unit.Side != unit.Side);
                    if (foes > 0 && near.All(s => s.Unit == null || s.Unit.Side != unit.Side))
                        return new AIAction { Kind = AIActionKind.Ability, Ability = ability, User = user, Reason = $"{foes} enemy soldier(s) in the blast" };
                    continue;
                }
                if (user == null || !ability.IsAreaAttack || ActiveAbilities.WhyCannotCast(user, ability) != null) continue;
                var all = Object.FindObjectsByType<Soldier>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(s => s.IsAlive).ToList();
                var enemies = all.Where(s => s.Unit != null && s.Unit.Side != unit.Side).ToList();

                // Candidate spots: on each enemy in range, and between pairs of nearby enemies.
                var spots = new List<Vector3>();
                foreach (var e in enemies)
                {
                    spots.Add(e.Position);
                    foreach (var f in enemies)
                        if (f != e && Measure.Horizontal(e.Position, f.Position) < ability.areaRadius * 2f) spots.Add((e.Position + f.Position) / 2f);
                }

                Vector3? bestSpot = null;
                int bestHits = 0;
                foreach (var spot in spots)
                {
                    if (ActiveAbilities.WhyCannotUse(user, ability, targetPoint: spot) != null) continue;
                    var caught = all.Where(s => Measure.ToPoint(s, spot) <= ability.areaRadius && BlastCheck.Reaches(spot, s)).ToList();
                    if (caught.Any(s => s.Unit != null && s.Unit.Side == unit.Side)) continue;   // never hit our own
                    int hits = caught.Count;
                    if (hits > bestHits)
                    {
                        bestHits = hits;
                        bestSpot = spot;
                    }
                }
                if (bestSpot.HasValue)
                    return new AIAction
                    {
                        Kind = AIActionKind.Ability, Ability = ability, User = user, TargetPoint = bestSpot,
                        Reason = $"{bestHits} enemy soldier(s) in the blast"
                    };
            }
            return null;
        }

        /// <summary>Moves soldiers' transforms to where an activation has placed them (instant movement; tests and Skip).</summary>
        public static void ApplyPositions(UnitMoveActivation activation)
        {
            foreach (var s in activation.Unit.LivingSoldiers)
                if (activation.Positions.TryGetValue(s, out var p)) s.transform.position = p;
        }
    }
}
