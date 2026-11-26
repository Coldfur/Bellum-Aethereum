using System.Collections.Generic;
using System.Linq;
using Eldoria.Core;
using Eldoria.Gameplay;
using Eldoria.Rules;
using Eldoria.Terrain;
using Eldoria.Units;
using UnityEngine;

namespace Eldoria.AI
{
    /// <summary>What a unit has been told to do with its move this turn.</summary>
    public enum AIRole
    {
        /// <summary>Push toward the nearest enemy.</summary>
        Advance,
        /// <summary>Stay near <see cref="AIMoveIntent.Goal"/> in a good firing position.</summary>
        Hold,
        /// <summary>Keep close behind the unit leading the push.</summary>
        Escort,
        /// <summary>Swing around to <see cref="AIMoveIntent.Goal"/> on a side of the enemy, then attack.</summary>
        Flank,
        /// <summary>Close in on <see cref="AIMoveIntent.Target"/> until it can shoot it.</summary>
        Hunt,
        /// <summary>Badly hurt: back off into cover.</summary>
        Fallback,
        /// <summary>Get a unit leader onto the objective.</summary>
        Objective,
        /// <summary>A single officer or caster: stay a few metres behind the fighting units (see <see cref="AIPlanner"/>).</summary>
        Support
    }

    public class AIMoveIntent
    {
        public AIRole Role = AIRole.Advance;
        public Vector3? Goal;
        public Unit Target;
        /// <summary>For Hold: how far from the goal it may wander for a better spot.</summary>
        public float HoldRadius = 5f;
        public bool NoSprint;

        public static AIMoveIntent Default => new AIMoveIntent();
        public override string ToString() => Role + (Target != null ? $" → {Target.DisplayName}" : "") + (Goal.HasValue ? $" @ {Goal.Value:0}" : "");
    }

    /// <summary>How a plan that adapts is leaning: as planned, dug in (losing badly) or pressing (winning big).</summary>
    public enum AIPosture { AsPlanned, Defensive, Aggressive }

    /// <summary>
    /// One side's AI: its plan (<see cref="AIPlan"/>, one per faction and difficulty) and each turn's orders. At the start of
    /// each AI turn (<see cref="BeginTurn"/>) it looks at the battle and gives every unit a role from the plan's rules;
    /// <see cref="AIPlanner"/> then scores move spots and targets with it and the plan's settings. A unit told to hold only
    /// holds once it has something in range; until then it closes in without sprinting. A plan with focus fire picks the
    /// enemy unit the whole army concentrates on each turn; one that adapts digs in when losing badly and presses when
    /// winning big. The AI's own random choices use their own dice, so they never change the battle's dice rolls.
    /// </summary>
    public class AIBrain
    {
        private static readonly Dictionary<Side, AIBrain> Brains = new Dictionary<Side, AIBrain>();

        /// <summary>The AI for a side: configured for this battle, or the menu's difficulty and that side's faction's plan.</summary>
        public static AIBrain For(Side side)
        {
            if (!Brains.TryGetValue(side, out var brain))
            {
                var plan = side == Side.AI && ArmySelection.AIPlanId != null ? AIPlans.ById(ArmySelection.AIPlanId) : null;
                brain = new AIBrain(side, plan, AISettings.Difficulty);
                Brains[side] = brain;
            }
            return brain;
        }

        /// <summary>Sets a side's AI to a plan (a new battle, or a test).</summary>
        public static AIBrain Configure(Side side, AIPlan plan, int seed = 1)
        {
            var brain = new AIBrain(side, plan, plan != null ? plan.Difficulty : AISettings.Difficulty, seed);
            Brains[side] = brain;
            return brain;
        }

        /// <summary>Sets a side's AI to a difficulty; its plan is its faction's, found when it first plays.</summary>
        public static AIBrain Configure(Side side, AIDifficulty difficulty, int seed = 1)
        {
            var brain = new AIBrain(side, null, difficulty, seed);
            Brains[side] = brain;
            return brain;
        }

        /// <summary>Forgets every side's AI (each battle starts fresh).</summary>
        public static void ResetAll()
        {
            Brains.Clear();
            UnitProfile.ClearCache();
        }

        public Side Side { get; }
        public AIDifficulty Difficulty { get; }
        /// <summary>The plan (null until the side's faction is known: then its faction's plan for the difficulty).</summary>
        public AIPlan Plan { get; private set; }
        public AIPosture Posture { get; private set; }
        /// <summary>With focus fire: the enemy unit the whole army concentrates on this turn.</summary>
        public Unit Focus { get; private set; }
        /// <summary>The unit leading the push, if the plan has one.</summary>
        public Unit PushLead { get; private set; }
        /// <summary>No damage done by either side for two of its turns: it stops waiting for the enemy to come.</summary>
        public bool Stalled { get; private set; }
        private float lastTotalHealth = -1f;
        private int quietTurns;

        /// <summary>Lines for the battle log (the plan's announcement, a change of posture), taken by the turn controller.</summary>
        public readonly List<string> Announcements = new List<string>();

        private readonly System.Random rng;
        private readonly Dictionary<Unit, AIMoveIntent> intents = new Dictionary<Unit, AIMoveIntent>();
        private int plannedTurn = -1;
        private int flankSign;
        private bool announced;

        private AIBrain(Side side, AIPlan plan, AIDifficulty difficulty, int seed = 1)
        {
            Side = side;
            Plan = plan;
            Difficulty = plan != null ? plan.Difficulty : difficulty;
            rng = new System.Random(seed * 7919 + (int)side * 104729);
        }

        /// <summary>The plan's settings, falling back to the general plan for the difficulty before the faction is known.</summary>
        public AIPlan Settings => Plan ?? AIPlans.For((string)null, Difficulty);

        public bool IsEasy => Difficulty == AIDifficulty.Easy;
        public bool IsHard => Difficulty == AIDifficulty.Hard;

        /// <summary>A random nudge to move scores (a plan with move noise doesn't always find the best spot).</summary>
        public float MoveNoise() => Settings.MoveNoise > 0f ? (float)(rng.NextDouble() * 2.0 - 1.0) * Settings.MoveNoise : 0f;

        /// <summary>A unit hesitating instead of moving: true with the plan's dither rate.</summary>
        public bool Dithers() => Settings.DitherRate > 0 && rng.NextDouble() < Settings.DitherRate;

        /// <summary>A blunder: true with the plan's mistake rate.</summary>
        public bool Blunder() => Settings.MistakeRate > 0 && rng.NextDouble() < Settings.MistakeRate;

        public int Pick(int count) => rng.Next(count);

        /// <summary>The role a unit was given this turn (Advance if it wasn't planned for).</summary>
        public AIMoveIntent IntentFor(Unit unit)
        {
            EnsurePlanned();
            return unit != null && intents.TryGetValue(unit, out var i) ? i : AIMoveIntent.Default;
        }

        /// <summary>Plans this turn if it hasn't been yet (e.g. a test asking for one unit's move).</summary>
        public void EnsurePlanned()
        {
            if (plannedTurn != Turns.Current) BeginTurn();
        }

        // ------------------------------------------------------------------ Planning

        /// <summary>Looks at the battle and gives every unit its role for this turn.</summary>
        public void BeginTurn()
        {
            plannedTurn = Turns.Current;
            intents.Clear();
            Focus = null;
            var own = Units(Side).Where(u => !u.IsEmbarked).ToList();
            var enemy = Units(Opponent).Where(u => !u.IsEmbarked && !u.Hidden).ToList();
            if (own.Count == 0 || enemy.Count == 0) return;
            if (Plan == null) Plan = AIPlans.For(own.Select(u => u.Faction).FirstOrDefault(f => f != null), Difficulty);
            var plan = Plan;
            float totalHealth = own.Concat(enemy).Sum(u => u.LivingSoldiers.Sum(s => (float)s.Health));
            quietTurns = lastTotalHealth >= 0f && Mathf.Abs(totalHealth - lastTotalHealth) < 0.5f ? quietTurns + 1 : 0;
            lastTotalHealth = totalHealth;
            Stalled = quietTurns >= 2;

            if (!announced)
            {
                announced = true;
                if (!string.IsNullOrEmpty(plan.Announcement)) Announcements.Add(plan.Announcement);
            }
            if (plan.Adapt && Turns.Current > 1) Adapt(own, enemy);

            var ownCentre = Centre(own);
            var enemyCentre = Centre(enemy);
            var forward = enemyCentre - ownCentre; forward.y = 0f;
            forward = forward.sqrMagnitude > 0.01f ? forward.normalized : (Side == Side.Player ? Vector3.forward : Vector3.back);
            var right = new Vector3(forward.z, 0f, -forward.x);

            var fighting = new List<Unit>();
            foreach (var u in own)
            {
                if (AIPlanner.IsSupport(u)) { intents[u] = new AIMoveIntent { Role = AIRole.Support }; continue; }
                if (plan.FallbackBelow > 0f && Strength(u) < plan.FallbackBelow && u.Template != null && u.Template.Size > 1)
                {
                    intents[u] = new AIMoveIntent { Role = AIRole.Fallback };
                    continue;
                }
                fighting.Add(u);
            }

            if (plan.FocusFire) Focus = ChooseFocus(own, enemy);

            // An objective on the map: attackers send their fastest half at it; defenders hold around it.
            var marker = Object.FindObjectsByType<ObjectiveMarker>(FindObjectsSortMode.None).FirstOrDefault();
            if (marker != null && !IsEasy)
            {
                if (marker.CapturingSide == Side)
                {
                    foreach (var u in fighting.OrderByDescending(u => UnitProfile.Of(u).Speed).Take(Mathf.Max(1, fighting.Count / 2)).ToList())
                    {
                        intents[u] = new AIMoveIntent { Role = AIRole.Objective, Goal = marker.transform.position };
                        fighting.Remove(u);
                    }
                }
                else
                {
                    foreach (var u in fighting)
                        intents[u] = new AIMoveIntent { Role = AIRole.Hold, Goal = HoldSpot(u, marker.transform.position, 14f), HoldRadius = 8f, NoSprint = true };
                    return;
                }
            }

            // The plan's rules: each picks units of a kind that aren't taken yet.
            var roles = new Dictionary<Unit, PlanRole>();
            var remaining = fighting.ToList();
            bool leadChosen = false;
            foreach (var rule in plan.Rules)
            {
                var matching = remaining.Where(u => Matches(u, rule.Kind)).ToList();
                if (matching.Count == 0) continue;
                if (rule.Role == PlanRole.PushLead)
                {
                    if (leadChosen) continue;
                    var lead = PushLead != null && matching.Contains(PushLead) ? PushLead
                        : matching.OrderByDescending(u => UnitProfile.Of(u).Durability * Strength(u)).First();
                    roles[lead] = PlanRole.PushLead;
                    remaining.Remove(lead);
                    PushLead = lead;
                    leadChosen = true;
                    continue;
                }
                int take = Mathf.Clamp(Mathf.CeilToInt(rule.Share * matching.Count), 0, matching.Count);
                foreach (var u in Ordered(matching, rule.Kind).Take(take).ToList())
                {
                    roles[u] = rule.Role;
                    remaining.Remove(u);
                }
            }
            foreach (var u in remaining) roles[u] = plan.DefaultRole;
            if (!leadChosen) PushLead = null;

            // Adapting: dug in, everyone holds; pressing, holders advance.
            if (Posture == AIPosture.Defensive)
                foreach (var u in roles.Keys.ToList()) roles[u] = PlanRole.Hold;
            else if (Posture == AIPosture.Aggressive)
                foreach (var u in roles.Keys.ToList()) if (roles[u] == PlanRole.Hold) roles[u] = PlanRole.Advance;

            if (flankSign == 0) flankSign = FlankSide(enemyCentre, right);
            var flankGoal = ClampToBattlefield(enemyCentre + right * flankSign * plan.FlankDistance);
            var hunted = new Dictionary<Unit, int>();
            int escorts = 0;
            foreach (var kv in roles.OrderBy(kv => kv.Value == PlanRole.PushLead ? 0 : 1).ToList())
            {
                var u = kv.Key;
                switch (kv.Value)
                {
                    case PlanRole.Hold:
                        // Hold only once something is in reach; until then close in, without sprinting.
                        intents[u] = HasTargetInReach(u, enemy)
                            ? new AIMoveIntent { Role = AIRole.Hold, Goal = u.Leader.Position, HoldRadius = 4f, NoSprint = true }
                            : new AIMoveIntent { Role = AIRole.Advance, NoSprint = true };
                        break;
                    case PlanRole.PushLead:
                        intents[u] = new AIMoveIntent { Role = AIRole.Advance, NoSprint = true };
                        break;
                    case PlanRole.Escort:
                        if (PushLead == null || PushLead == u) { intents[u] = new AIMoveIntent { Role = AIRole.Advance, NoSprint = !plan.AllowSprint }; break; }
                        float side = (escorts % 2 == 0 ? 1f : -1f) * (3f + 3f * (escorts / 2));
                        escorts++;
                        intents[u] = new AIMoveIntent
                        {
                            Role = AIRole.Escort, Goal = PushLead.Leader.Position - forward * 5f + right * side,
                            NoSprint = Dist(u, PushLead) < 25f || !plan.AllowSprint
                        };
                        break;
                    case PlanRole.Flank:
                        intents[u] = Measure.Horizontal(u.Leader.Position, flankGoal) > 10f
                            ? new AIMoveIntent { Role = AIRole.Flank, Goal = flankGoal, NoSprint = !plan.AllowSprint }
                            : new AIMoveIntent { Role = AIRole.Advance, NoSprint = !plan.AllowSprint };
                        break;
                    case PlanRole.Hunt:
                        var prey = ChoosePrey(u, enemy, hunted, plan.MaxHuntersPerTarget);
                        if (prey != null) hunted[prey] = hunted.TryGetValue(prey, out int n) ? n + 1 : 1;
                        intents[u] = prey != null
                            ? new AIMoveIntent { Role = AIRole.Hunt, Target = prey, NoSprint = !plan.AllowSprint }
                            : new AIMoveIntent { Role = AIRole.Advance, NoSprint = !plan.AllowSprint };
                        break;
                    default:
                        intents[u] = new AIMoveIntent { Role = AIRole.Advance, NoSprint = !plan.AllowSprint };
                        break;
                }
            }
        }

        private static bool Matches(Unit u, UnitKind kind)
        {
            var p = UnitProfile.Of(u);
            switch (kind)
            {
                case UnitKind.Vehicle: return p.IsVehicle;
                case UnitKind.Fast: return p.IsFast;
                case UnitKind.LongRange: return p.IsLongRange;
                case UnitKind.ShortRange: return p.Range < 20f;
                case UnitKind.AntiArmor: return p.IsAntiArmor;
                case UnitKind.Infantry: return !p.IsVehicle;
                case UnitKind.Melee: return p.IsMelee;
                default: return true;
            }
        }

        /// <summary>Which units of a kind a rule with a share takes first: the fastest flank, the longest-ranged hold, and so on.</summary>
        private static IEnumerable<Unit> Ordered(List<Unit> units, UnitKind kind)
        {
            switch (kind)
            {
                case UnitKind.Fast: return units.OrderByDescending(u => UnitProfile.Of(u).Speed + Mathf.Min(20f, UnitProfile.Of(u).Durability / 5f));
                case UnitKind.LongRange: return units.OrderByDescending(u => UnitProfile.Of(u).Range);
                case UnitKind.AntiArmor: return units.OrderByDescending(u => UnitProfile.Of(u).VsArmor);
                default: return units.OrderByDescending(u => UnitProfile.Of(u).Durability);
            }
        }

        /// <summary>The enemy unit a hunter goes after: one it matches well (anti-armor for vehicles), nearby, not already taken by enough hunters.</summary>
        private Unit ChoosePrey(Unit u, List<Unit> enemy, Dictionary<Unit, int> hunted, int maxPerTarget)
        {
            var p = UnitProfile.Of(u);
            Unit best = null;
            float bestScore = float.MinValue;
            foreach (var e in enemy)
            {
                hunted.TryGetValue(e, out int n);
                if (n >= maxPerTarget) continue;
                var ep = UnitProfile.Of(e);
                float match = ep.IsVehicle ? p.VsArmor : p.VsInfantry;
                float score = match / (1f + n * 0.8f) - Dist(u, e) * 0.12f + (e == Focus ? 1.5f : 0f);
                if (score > bestScore) { bestScore = score; best = e; }
            }
            return best;
        }

        /// <summary>Can the unit shoot (and hurt) any enemy unit from where it stands?</summary>
        private static bool HasTargetInReach(Unit u, List<Unit> enemy) => enemy.Any(e => AIPlanner.ExpectedVolley(u, e) > 0f);

        /// <summary>Losing badly → dig in; winning big → press on; otherwise back to the plan.</summary>
        private void Adapt(List<Unit> own, List<Unit> enemy)
        {
            float ours = own.Sum(Value), theirs = enemy.Sum(Value);
            if (theirs <= 0f) return;
            float ratio = ours / theirs;
            // (Digging in when behind only locks in the loss, so it doesn't: the side that's behind has to take risks.)
            var next = ratio > 1.5f ? AIPosture.Aggressive : AIPosture.AsPlanned;
            if (next == Posture) return;
            Posture = next;
            if (next == AIPosture.Defensive) Announcements.Add("The enemy pulls back and digs in.");
            else if (next == AIPosture.Aggressive) Announcements.Add("The enemy presses its advantage.");
        }

        /// <summary>The enemy unit the army can do the most to, relative to what it has left.</summary>
        private Unit ChooseFocus(List<Unit> own, List<Unit> enemy)
        {
            Unit best = null;
            float bestScore = 0f;
            foreach (var e in enemy)
            {
                float damage = own.Where(u => !AIPlanner.IsSupport(u)).Sum(u => AIPlanner.ExpectedVolley(u, e));
                float left = Mathf.Max(1f, e.LivingSoldiers.Sum(s => s.Health));
                float score = damage / left + (e.Template != null ? e.Template.supplyCost / 400f : 0f);
                if (damage > 0f && score > bestScore) { bestScore = score; best = e; }
            }
            return best;
        }

        // ------------------------------------------------------------------ Order of play

        /// <summary>
        /// The order the side's units act in: auras first, then (with focus fire) units that mark targets, then the push's
        /// lead, then (with focus fire) units that can hit the focus target, most damage first, then the rest, then support.
        /// A plan without smart targeting (Easy) keeps the simple order.
        /// </summary>
        public List<Unit> ActivationOrder(List<Unit> baseOrder)
        {
            EnsurePlanned();
            var plan = Settings;
            if (!plan.SmartTargets) return baseOrder;
            int Rank(Unit u)
            {
                if (AIPlanner.HasAuraUnit(u)) return 0;
                if (AIPlanner.IsSupport(u)) return 6;
                if (plan.FocusFire && AIPlanner.CanDesignate(u)) return 1;
                if (u == PushLead) return 2;
                if (plan.FocusFire && Focus != null && AIPlanner.ExpectedVolley(u, Focus) > 0f) return 3;
                return 4;
            }
            float FocusDamage(Unit u) => plan.FocusFire && Focus != null ? AIPlanner.ExpectedVolley(u, Focus) : 0f;
            return baseOrder.Select((u, i) => (u, i)).OrderBy(x => Rank(x.u)).ThenByDescending(x => FocusDamage(x.u)).ThenBy(x => x.i).Select(x => x.u).ToList();
        }

        // ------------------------------------------------------------------ Helpers

        private Side Opponent => Side == Side.Player ? Side.AI : Side.Player;

        private static List<Unit> Units(Side side) =>
            Object.FindObjectsByType<Unit>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(u => u.Side == side && !u.IsDestroyed && u.Leader != null).ToList();

        /// <summary>Health left as a share of the unit's full health (0 to 1).</summary>
        public static float Strength(Unit u)
        {
            float max = u.Soldiers.Where(s => s != null).Sum(s => s.MaxHealth);
            return max > 0f ? u.LivingSoldiers.Sum(s => s.Health) / max : 0f;
        }

        /// <summary>What a unit is still worth: its Supply Cost times its strength.</summary>
        private static float Value(Unit u) => (u.Template != null ? Mathf.Max(10, u.Template.supplyCost) : 50) * Strength(u);

        private static Vector3 Centre(List<Unit> units)
        {
            var points = units.SelectMany(u => u.LivingSoldiers).Select(s => s.Position).ToList();
            if (points.Count == 0) return Vector3.zero;
            var sum = Vector3.zero;
            foreach (var p in points) sum += p;
            return sum / points.Count;
        }

        private static float Dist(Unit a, Unit b) =>
            a.Leader != null && b.Leader != null ? Measure.Horizontal(a.Leader.Position, b.Leader.Position) : 999f;

        /// <summary>The flank with fewer enemy soldiers near it (+1 right, −1 left), ties broken at random.</summary>
        private int FlankSide(Vector3 enemyCentre, Vector3 right)
        {
            var enemies = Units(Opponent).SelectMany(u => u.LivingSoldiers).ToList();
            int r = enemies.Count(s => Vector3.Dot(s.Position - enemyCentre, right) > 0f);
            int l = enemies.Count - r;
            if (r == l) return rng.Next(2) == 0 ? 1 : -1;
            return r < l ? 1 : -1;
        }

        /// <summary>A defensive spot for a unit within <paramref name="radius"/> of a point: on the line from the point toward the unit.</summary>
        private static Vector3 HoldSpot(Unit u, Vector3 point, float radius)
        {
            if (u.Leader == null) return point;
            var d = u.Leader.Position - point; d.y = 0f;
            return d.magnitude <= radius ? u.Leader.Position : point + d.normalized * radius;
        }

        private static Vector3 ClampToBattlefield(Vector3 p)
        {
            float hw = BattlefieldScale.BoardWidth / 2f - 3f, hd = BattlefieldScale.BoardDepth / 2f - 3f;
            return new Vector3(Mathf.Clamp(p.x, -hw, hw), p.y, Mathf.Clamp(p.z, -hd, hd));
        }
    }
}
